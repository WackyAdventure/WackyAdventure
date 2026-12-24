using System.Linq;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.Power.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.NodeContainer;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Server._WackyAdventure.Liquids;

public sealed class RefinerySystem : EntitySystem
{
    [Dependency] private readonly SharedToolSystem _tool = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly NodeGroupSystem _nodeGroup = default!;

    private float _accumulator;
    private const float UpdateInterval = 0.5f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RefineryModuleComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<RefineryModuleComponent, ExaminedEvent>(OnModuleExamined);
    }

    private void OnPipeExamined(Entity<NodeContainerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || HasComp<RefineryModuleComponent>(ent.Owner))
            return;

        foreach (var (name, node) in ent.Comp.Nodes)
        {
            if (node is LiquidPipeNode pipeNode && pipeNode.LiquidNet != null)
            {
                var net = pipeNode.LiquidNet;
                var contents = net.Buffer.Volume > 0
                    ? string.Join(", ", net.Buffer.Contents.Select(r => $"{r.Reagent.Prototype}: {r.Quantity}u"))
                    : "пусто";
                args.PushMarkup($"Труба [{name}]: [color=cyan]{net.Buffer.Volume}/{net.MaxVolume}u[/color] ({contents})");
            }
        }
    }

    private void OnInteractUsing(Entity<RefineryModuleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!_tool.HasQuality(args.Used, "Screwing"))
            return;

        ent.Comp.Role = ent.Comp.Role switch
        {
            RefineryModuleRole.Body => RefineryModuleRole.Inlet,
            RefineryModuleRole.Inlet => RefineryModuleRole.Outlet,
            _ => RefineryModuleRole.Body
        };

        if (TryComp<NodeContainerComponent>(ent.Owner, out var nodes) &&
            nodes.Nodes.TryGetValue(ent.Comp.PipeNodeName, out var node) &&
            node is LiquidPipeNode pipeNode)
        {
            pipeNode.ConnectionsEnabled = ent.Comp.Role != RefineryModuleRole.Body;
            if (pipeNode.NodeGroup is BaseNodeGroup group)
                _nodeGroup.QueueRemakeGroup(group);
        }

        var roleText = ent.Comp.Role switch
        {
            RefineryModuleRole.Inlet => "Модуль ПРИЁМА сырья (нефти)",
            RefineryModuleRole.Outlet => "Модуль ВЫВОДА продукта (полимера)",
            _ => "Базовый блок реактора"
        };

        _popup.PopupEntity($"Режим переключён: {roleText}", ent.Owner, args.User);
        args.Handled = true;
    }

    private void OnModuleExamined(Entity<RefineryModuleComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var roleName = ent.Comp.Role switch
        {
            RefineryModuleRole.Inlet => "[color=orange]Модуль приёма сырья (Inlet)[/color]",
            RefineryModuleRole.Outlet => "[color=cyan]Модуль вывода продукта (Outlet)[/color]",
            _ => "[color=gray]Корпус реактора (Body)[/color]"
        };

        var powered = !TryComp<ApcPowerReceiverComponent>(ent.Owner, out var p) || p.Powered;
        var powerText = powered ? "[color=green]ЕСТЬ[/color]" : "[color=red]НЕТ[/color]";

        args.PushMarkup($"Режим НПЗ: {roleName} | Питание: {powerText}\nВнутренний буфер блока: Нефть {ent.Comp.StoredOil:F1}u | Полимер {ent.Comp.StoredPolymer:F1}u");
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < UpdateInterval)
            return;

        var dt = _accumulator;
        _accumulator = 0f;

        UpdateRefineryClusters(dt);
        UpdateFluidConverters(dt);
        UpdateSheetExtruders(dt);
    }

    private void UpdateRefineryClusters(float dt)
    {
        var visited = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<RefineryModuleComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (visited.Contains(uid) || !xform.Anchored || xform.GridUid is not { } gridUid)
                continue;

            if (!TryComp<MapGridComponent>(gridUid, out var grid))
                continue;

            var cluster = new List<Entity<RefineryModuleComponent>>();
            var queue = new Queue<EntityUid>();
            queue.Enqueue(uid);
            visited.Add(uid);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!TryComp<RefineryModuleComponent>(current, out var curMod) ||
                    !TryComp<TransformComponent>(current, out var curXform) ||
                    !curXform.Anchored)
                    continue;

                cluster.Add((current, curMod));
                var tile = _map.TileIndicesFor(gridUid, grid, curXform.Coordinates);

                ReadOnlySpan<Vector2i> offsets = [new(0, 1), new(0, -1), new(1, 0), new(-1, 0)];
                foreach (var offset in offsets)
                {
                    foreach (var neighbor in _map.GetAnchoredEntities(gridUid, grid, tile + offset))
                    {
                        if (!visited.Contains(neighbor) && HasComp<RefineryModuleComponent>(neighbor))
                        {
                            visited.Add(neighbor);
                            queue.Enqueue(neighbor);
                        }
                    }
                }
            }

            if (cluster.Count < comp.MinClusterSize)
                continue;

            var inlets = new List<Entity<RefineryModuleComponent>>();
            var outlets = new List<Entity<RefineryModuleComponent>>();
            var hasPower = false;

            foreach (var member in cluster)
            {
                if (!TryComp<ApcPowerReceiverComponent>(member.Owner, out var power) || power.Powered)
                    hasPower = true;

                if (member.Comp.Role == RefineryModuleRole.Inlet)
                    inlets.Add(member);
                else if (member.Comp.Role == RefineryModuleRole.Outlet)
                    outlets.Add(member);
            }

            if (!hasPower || inlets.Count == 0 || outlets.Count == 0)
                continue;

            var master = cluster[0].Comp;
            var totalRate = master.ProcessRatePerBlock * cluster.Count * dt;
            var oilId = new ReagentId(master.InputReagent, null);

            foreach (var inlet in inlets)
            {
                if (master.StoredOil >= 100f)
                    break;

                if (!TryComp<NodeContainerComponent>(inlet.Owner, out var nodes) ||
                    !nodes.Nodes.TryGetValue(inlet.Comp.PipeNodeName, out var node) ||
                    node is not LiquidPipeNode pipeNode || pipeNode.LiquidNet == null)
                    continue;

                var net = pipeNode.LiquidNet;
                var availableOil = net.Buffer.GetReagentQuantity(oilId).Float();
                if (availableOil <= 0.01f)
                    continue;

                var toPull = MathF.Min(totalRate, MathF.Min(availableOil, 100f - master.StoredOil));
                if (toPull > 0.001f)
                {
                    net.Buffer.RemoveReagent(oilId, toPull);
                    master.StoredOil += toPull;
                }
            }

            if (master.StoredOil > 0.001f && master.StoredPolymer < 100f)
            {
                var toProcess = MathF.Min(totalRate, MathF.Min(master.StoredOil, (100f - master.StoredPolymer) / master.ConversionRatio));
                master.StoredOil -= toProcess;
                master.StoredPolymer += toProcess * master.ConversionRatio;
            }

            foreach (var outlet in outlets)
            {
                if (master.StoredPolymer <= 0.001f)
                    break;

                if (!TryComp<NodeContainerComponent>(outlet.Owner, out var nodes) ||
                    !nodes.Nodes.TryGetValue(outlet.Comp.PipeNodeName, out var node) ||
                    node is not LiquidPipeNode pipeNode || pipeNode.LiquidNet == null)
                    continue;

                var net = pipeNode.LiquidNet;
                var freeSpace = net.Buffer.AvailableVolume.Float();
                if (freeSpace <= 0.01f)
                    continue;

                var toPush = MathF.Min(totalRate, MathF.Min(master.StoredPolymer, freeSpace));
                if (toPush > 0.001f)
                {
                    net.Buffer.AddReagent(master.OutputReagent, toPush);
                    master.StoredPolymer -= toPush;
                }
            }
        }
    }
private void UpdateFluidConverters(float dt)
    {
        var query = EntityQueryEnumerator<PolymerFluidConverterComponent, NodeContainerComponent>();
        while (query.MoveNext(out var uid, out var conv, out var nodes))
        {
            if (TryComp<ApcPowerReceiverComponent>(uid, out var power) && !power.Powered)
                continue;

            if (!nodes.Nodes.TryGetValue(conv.InletNodeName, out var inNode) ||
                inNode is not LiquidPipeNode inPipe || inPipe.LiquidNet == null)
                continue;

            if (!nodes.Nodes.TryGetValue(conv.OutletNodeName, out var outNode) ||
                outNode is not LiquidPipeNode outPipe || outPipe.LiquidNet == null)
                continue;

            var inNet = inPipe.LiquidNet;
            var outNet = outPipe.LiquidNet;

            var inputId = new ReagentId(conv.InputReagent, null);
            var availInput = inNet.Buffer.GetReagentQuantity(inputId).Float();
            var freeOut = outNet.Buffer.AvailableVolume.Float();
            if (availInput <= 0.01f || freeOut <= 0.01f)
                continue;

            var toConvert = MathF.Min(conv.ProcessRate * dt, MathF.Min(availInput, freeOut / conv.ConversionRatio));
            if (toConvert <= 0.001f)
                continue;

            inNet.Buffer.RemoveReagent(inputId, toConvert);
            outNet.Buffer.AddReagent(conv.OutputReagent, toConvert * conv.ConversionRatio);
        }
    }

    private void UpdateSheetExtruders(float dt)
    {
        var query = EntityQueryEnumerator<PolymerSheetExtruderComponent, NodeContainerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var ext, out var nodes, out var xform))
        {
            if (TryComp<ApcPowerReceiverComponent>(uid, out var power) && !power.Powered)
                continue;

            if (!nodes.Nodes.TryGetValue(ext.InletNodeName, out var inNode) ||
                inNode is not LiquidPipeNode inPipe || inPipe.LiquidNet == null)
                continue;

            var inNet = inPipe.LiquidNet;
            var inputId = new ReagentId(ext.InputReagent, null);
            var availInput = inNet.Buffer.GetReagentQuantity(inputId).Float();
            if (availInput > 0.01f)
            {
                var toPull = MathF.Min(ext.ProcessRate * dt, availInput);
                inNet.Buffer.RemoveReagent(inputId, toPull);
                ext.AccumulatedPolymer += toPull;
            }

            while (ext.AccumulatedPolymer >= ext.ReagentPerSheet)
            {
                ext.AccumulatedPolymer -= ext.ReagentPerSheet;
                Spawn(ext.SheetPrototype, xform.Coordinates);
            }
        }
    }
}