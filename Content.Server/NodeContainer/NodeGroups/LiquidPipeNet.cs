using System.Linq;
using Content.Server.Fluids.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Shared.Chemistry.Components;
using Content.Shared.NodeContainer;
using Content.Shared.NodeContainer.NodeGroups;

namespace Content.Server._WackyAdventure.Liquids;

/// <summary>
/// Единая сеть жидкостных труб, хранящая общий буфер раствора (Solution).
/// </summary>
[NodeGroup(NodeGroupID.LiquidPipe)]
public sealed class LiquidPipeNet : BaseNodeGroup
{
    /// <summary>
    /// Общий раствор жидкости в этой трубе.
    /// </summary>
    [ViewVariables]
    public Solution Buffer { get; set; } = new();

    /// <summary>
    /// Суммарная вместимость всех труб в этой сети.
    /// </summary>
    [ViewVariables]
    public float MaxVolume { get; private set; }

    private IEntityManager? _entMan;

    public override void Initialize(Node sourceNode, IEntityManager entMan)
    {
        base.Initialize(sourceNode, entMan);
        _entMan = entMan;
    }

    public override void LoadNodes(List<Node> groupNodes)
    {
        base.LoadNodes(groupNodes);

        var totalVolume = 0f;
        foreach (var node in groupNodes)
        {
            if (node is LiquidPipeNode pipeNode)
                totalVolume += pipeNode.Volume;
        }

        MaxVolume = totalVolume;
        Buffer.MaxVolume = MaxVolume;
    }

    public override void RemoveNode(Node node)
    {
        base.RemoveNode(node);

        // Если трубу сломали или открутили гаечным ключом — выливаем её долю жидкости на пол лужей
        if (!node.Deleting || node is not LiquidPipeNode pipe || MaxVolume <= 0f)
            return;

        if (Buffer.Volume <= 0)
            return;

        var ratio = Math.Clamp(pipe.Volume / MaxVolume, 0f, 1f);
        var spillAmount = Buffer.Volume * ratio;

        if (spillAmount > 0)
        {
            var spilled = Buffer.SplitSolution(spillAmount);
            if (_entMan != null && _entMan.TryGetComponent<TransformComponent>(pipe.Owner, out var xform))
            {
                var puddleSys = _entMan.EntitySysManager.GetEntitySystem<PuddleSystem>();
                puddleSys.TrySpillAt(xform.Coordinates, spilled, out _);
            }
        }
    }

    public override void AfterRemake(IEnumerable<IGrouping<INodeGroup?, Node>> newGroups)
    {
        if (Buffer.Volume <= 0)
            return;

        var validNets = new List<LiquidPipeNet>();
        var totalNewCapacity = 0f;

        foreach (var group in newGroups)
        {
            if (group.Key is LiquidPipeNet net && net.MaxVolume > 0f)
            {
                validNets.Add(net);
                totalNewCapacity += net.MaxVolume;
            }
        }

        if (validNets.Count == 0 || totalNewCapacity <= 0f)
            return;

        // Пропорционально распределяем жидкость между новыми сегментами после разрезания/объединения сети
        var initialVolume = Buffer.Volume;
        for (var i = 0; i < validNets.Count; i++)
        {
            var net = validNets[i];
            if (i == validNets.Count - 1)
            {
                net.Buffer.AddSolution(Buffer, null);
                Buffer.RemoveAllSolution();
            }
            else
            {
                var share = net.MaxVolume / totalNewCapacity;
                var split = Buffer.SplitSolution(initialVolume * share);
                net.Buffer.AddSolution(split, null);
            }
        }
    }

    public override string GetDebugData()
    {
        return $"Liquid Volume: {Buffer.Volume} / {MaxVolume}u";
    }
}