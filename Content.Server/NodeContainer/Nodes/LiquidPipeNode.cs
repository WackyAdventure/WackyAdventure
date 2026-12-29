using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.NodeContainer;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._WackyAdventure.Liquids;

/// <summary>
/// Направленный узел жидкостной трубы, объединяющийся в LiquidPipeNet.
/// </summary>
[DataDefinition]
[Virtual]
public partial class LiquidPipeNode : Node, IRotatableNode
{
    [DataField("pipeDirection")]
    public PipeDirection OriginalPipeDirection;

    public PipeDirection CurrentPipeDirection { get; private set; }

    [DataField("rotationsEnabled")]
    public bool RotationsEnabled { get; set; } = true;

    [DataField("connectionsEnabled")]
    private bool _connectionsEnabled = true;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool ConnectionsEnabled
    {
        get => _connectionsEnabled;
        set
        {
            _connectionsEnabled = value;
            if (NodeGroup != null)
                IoCManager.Resolve<IEntityManager>().System<NodeGroupSystem>().QueueRemakeGroup((BaseNodeGroup) NodeGroup);
        }
    }

    /// <summary>
    /// Вместимость этой секции трубы (в единицах реагента).
    /// </summary>
    [DataField("volume")]
    public float Volume { get; set; } = 50f;

    [ViewVariables]
    public LiquidPipeNet? LiquidNet => NodeGroup as LiquidPipeNet;

    public override bool Connectable(IEntityManager entMan, TransformComponent? xform = null)
    {
        return _connectionsEnabled && base.Connectable(entMan, xform);
    }

    public override void Initialize(EntityUid owner, IEntityManager entMan)
    {
        base.Initialize(owner, entMan);

        if (!RotationsEnabled)
        {
            CurrentPipeDirection = OriginalPipeDirection;
            return;
        }

        var xform = entMan.GetComponent<TransformComponent>(owner);
        CurrentPipeDirection = OriginalPipeDirection.RotatePipeDirection(xform.LocalRotation);
    }

    bool IRotatableNode.RotateNode(in MoveEvent ev)
    {
        if (OriginalPipeDirection == PipeDirection.Fourway)
            return false;

        if (!RotationsEnabled)
        {
            if (CurrentPipeDirection == OriginalPipeDirection)
                return false;

            CurrentPipeDirection = OriginalPipeDirection;
            return true;
        }

        var oldDirection = CurrentPipeDirection;
        CurrentPipeDirection = OriginalPipeDirection.RotatePipeDirection(ev.NewRotation);
        return oldDirection != CurrentPipeDirection;
    }

    public override void OnAnchorStateChanged(IEntityManager entityManager, bool anchored)
    {
        if (!anchored)
            return;

        if (!RotationsEnabled)
        {
            CurrentPipeDirection = OriginalPipeDirection;
            return;
        }

        var xform = entityManager.GetComponent<TransformComponent>(Owner);
        CurrentPipeDirection = OriginalPipeDirection.RotatePipeDirection(xform.LocalRotation);
    }

    public override IEnumerable<Node> GetReachableNodes(
        TransformComponent xform,
        EntityQuery<NodeContainerComponent> nodeQuery,
        EntityQuery<TransformComponent> xformQuery,
        MapGridComponent? grid,
        IEntityManager entMan)
    {
        if (!xform.Anchored || grid == null || xform.GridUid is not { } gridUid)
            yield break;

        var mapSystem = entMan.System<SharedMapSystem>();
        var pos = mapSystem.TileIndicesFor(gridUid, grid, xform.Coordinates);

        for (var i = 0; i < PipeDirectionHelpers.PipeDirections; i++)
        {
            var pipeDir = (PipeDirection) (1 << i);
            if (!CurrentPipeDirection.HasDirection(pipeDir))
                continue;

            var offsetPos = pos.Offset(pipeDir.ToDirection());
            foreach (var entity in mapSystem.GetAnchoredEntities(gridUid, grid, offsetPos))
            {
                if (!nodeQuery.TryGetComponent(entity, out var container))
                    continue;

                foreach (var node in container.Nodes.Values)
                {
                    if (node is LiquidPipeNode otherPipe
                        && otherPipe.NodeGroupID == NodeGroupID
                        && otherPipe.CurrentPipeDirection.HasDirection(pipeDir.GetOpposite()))
                    {
                        yield return otherPipe;
                    }
                }
            }
        }
    }
}