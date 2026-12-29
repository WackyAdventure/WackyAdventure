using Content.Server.Power.Components;
using Content.Shared._WackyAdventure.Liquids;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.NodeContainer;
using Content.Shared.Popups;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Server._WackyAdventure.Liquids;

public sealed class OilMiningSystem : EntitySystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<OilDrillKitComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<OilDrillKitComponent, OilDrillDeployDoAfterEvent>(OnDeployDoAfter);
        SubscribeLocalEvent<OilDepositComponent, ExaminedEvent>(OnDepositExamined);
        SubscribeLocalEvent<OilPumpjackComponent, ExaminedEvent>(OnPumpjackExamined);
    }

    private void OnDepositExamined(Entity<OilDepositComponent> ent, ref ExaminedEvent args)
    {
        var amountText = ent.Comp.Infinite ? "неисчерпаемый" : $"{ent.Comp.Amount:F0} ед.";
        args.PushMarkup($"Запас сырой нефти: [color=yellow]{amountText}[/color]");
    }

    private void OnPumpjackExamined(Entity<OilPumpjackComponent> ent, ref ExaminedEvent args)
    {
        var powered = !TryComp<ApcPowerReceiverComponent>(ent.Owner, out var p) || p.Powered;
        args.PushMarkup(powered ? "Питание: [color=green]ПОДАНО[/color]" : "Питание: [color=red]ОТСУТСТВУЕТ[/color]");

        if (TryComp<NodeContainerComponent>(ent.Owner, out var nodes) &&
            nodes.Nodes.TryGetValue(ent.Comp.OutputNodeName, out var node) &&
            node is LiquidPipeNode { LiquidNet: { } net })
        {
            args.PushMarkup($"В выходной трубе: [color=cyan]{net.Buffer.Volume} / {net.MaxVolume} ед.[/color]");
        }
    }

    private void OnAfterInteract(Entity<OilDrillKitComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<OilDepositComponent>(target))
            return;

        var doArgs = new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.DeployDelay,
            new OilDrillDeployDoAfterEvent(),
            target: target,
            used: ent.Owner,
            eventTarget: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true
        };

        if (_doAfter.TryStartDoAfter(doArgs))
        {
            _popup.PopupEntity("Развёртывание нефтяной вышки...", args.User, args.User);
            args.Handled = true;
        }
    }

    private void OnDeployDoAfter(Entity<OilDrillKitComponent> ent, ref OilDrillDeployDoAfterEvent args)
    {
        if (args.Cancelled || args.Target is not { } deposit)
            return;

        if (!HasComp<OilDepositComponent>(deposit))
            return;

        var coords = Transform(deposit).Coordinates;
        Spawn(ent.Comp.PumpjackPrototype, coords);
        QueueDel(ent.Owner);

        _popup.PopupEntity("Нефтяная вышка успешно смонтирована!", args.User, args.User, PopupType.Medium);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<OilPumpjackComponent, NodeContainerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pumpjack, out var nodeContainer, out var xform))
        {
            if (TryComp<ApcPowerReceiverComponent>(uid, out var power) && !power.Powered)
                continue;

            if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
                continue;

            if (!nodeContainer.Nodes.TryGetValue(pumpjack.OutputNodeName, out var node) ||
                node is not LiquidPipeNode { LiquidNet: { } net })
                continue;

            var freeSpace = net.Buffer.AvailableVolume.Float();
            if (freeSpace <= 0.01f)
                continue;

            // Ищем месторождение по закреплённым сущностям на этом же тайле сетки
            OilDepositComponent? deposit = null;
            var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
            foreach (var entOnTile in _map.GetAnchoredEntities(gridUid, grid, tile))
            {
                if (TryComp<OilDepositComponent>(entOnTile, out var found))
                {
                    deposit = found;
                    break;
                }
            }

            if (deposit == null)
                continue;

            var toExtract = MathF.Min(pumpjack.PumpRate * frameTime, freeSpace);
            if (!deposit.Infinite)
            {
                toExtract = MathF.Min(toExtract, deposit.Amount);
                if (toExtract <= 0.001f)
                    continue;

                deposit.Amount -= toExtract;
            }

            net.Buffer.AddReagent(deposit.ReagentId, toExtract);
        }
    }
}