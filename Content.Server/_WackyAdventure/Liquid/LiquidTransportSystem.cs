using Content.Server.Power.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.NodeContainer;
using Robust.Shared.GameObjects;

namespace Content.Server._WackyAdventure.Liquids;

public sealed class LiquidTransportSystem : EntitySystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdatePumps(frameTime);
        UpdatePorts(frameTime);
    }

    private void UpdatePumps(float frameTime)
    {
        var query = EntityQueryEnumerator<LiquidPumpComponent, NodeContainerComponent>();
        while (query.MoveNext(out var uid, out var pump, out var nodes))
        {
            if (!pump.Enabled)
                continue;

            if (TryComp<ApcPowerReceiverComponent>(uid, out var power) && !power.Powered)
                continue;

            if (!nodes.Nodes.TryGetValue(pump.InletNodeName, out var inNode) ||
                inNode is not LiquidPipeNode { LiquidNet: { } inNet })
                continue;

            if (!nodes.Nodes.TryGetValue(pump.OutletNodeName, out var outNode) ||
                outNode is not LiquidPipeNode { LiquidNet: { } outNet })
                continue;

            if (inNet == outNet || inNet.Buffer.Volume <= 0)
                continue;

            var freeSpace = outNet.Buffer.AvailableVolume.Float();
            if (freeSpace <= 0.01f)
                continue;

            var toMove = MathF.Min(pump.TransferRate * frameTime, MathF.Min(inNet.Buffer.Volume.Float(), freeSpace));
            if (toMove <= 0.001f)
                continue;

            var split = inNet.Buffer.SplitSolution(toMove);
            outNet.Buffer.AddSolution(split, null);
        }
    }

    private void UpdatePorts(float frameTime)
    {
        var query = EntityQueryEnumerator<LiquidTankPortComponent, NodeContainerComponent>();
        while (query.MoveNext(out var uid, out var port, out var nodes))
        {
            if (!port.Enabled)
                continue;

            if (!nodes.Nodes.TryGetValue(port.NodeName, out var node) ||
                node is not LiquidPipeNode { LiquidNet: { } net })
                continue;

            if (!_solution.TryGetSolution(uid, port.SolutionName, out var solEnt, out var tankSolution) ||
                solEnt is not { } validSol)
                continue;

            if (port.Mode == LiquidPortMode.Push)
            {
                if (tankSolution.Volume <= 0 || net.Buffer.AvailableVolume <= 0)
                    continue;

                var toMove = MathF.Min(port.TransferRate * frameTime,
                    MathF.Min(tankSolution.Volume.Float(), net.Buffer.AvailableVolume.Float()));

                if (toMove <= 0.001f)
                    continue;

                var split = _solution.SplitSolution(validSol, toMove);
                net.Buffer.AddSolution(split, null);
            }
            else
            {
                if (net.Buffer.Volume <= 0 || tankSolution.AvailableVolume <= 0)
                    continue;

                var toMove = MathF.Min(port.TransferRate * frameTime,
                    MathF.Min(net.Buffer.Volume.Float(), tankSolution.AvailableVolume.Float()));

                if (toMove <= 0.001f)
                    continue;

                var split = net.Buffer.SplitSolution(toMove);
                _solution.TryAddSolution(validSol, split);
            }
        }
    }
}