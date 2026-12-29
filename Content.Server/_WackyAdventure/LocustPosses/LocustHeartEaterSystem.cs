using Content.Server.Administration.Logs;
using Content.Server.Body.Systems;
using Content.Shared._WackyAdventure.Locust;
using Content.Shared.Actions;
using Content.Shared.Bed.Sleep;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.GameObjects;

namespace Content.Server._WackyAdventure.LocustPosses;

public sealed class LocustHeartEaterSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly IAdminLogManager _adminLogger = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LocustHeartEaterComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<LocustHeartEaterComponent, LocustExtractHeartActionEvent>(OnAction);
        SubscribeLocalEvent<LocustHeartEaterComponent, LocustExtractHeartDoAfterEvent>(OnDoAfter);
    }

    private void OnStartup(Entity<LocustHeartEaterComponent> ent, ref ComponentStartup args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.ActionId);
    }

    private bool TryGetHeart(EntityUid target, out EntityUid heartUid)
    {
        heartUid = default;

        foreach (var (organUid, _) in _body.GetBodyOrgans(target))
        {
            if (_tag.HasTag(organUid, "Heart"))
            {
                heartUid = organUid;
                return true;
            }

            var protoId = MetaData(organUid).EntityPrototype?.ID;
            if (protoId != null && protoId.Contains("Heart", StringComparison.OrdinalIgnoreCase))
            {
                heartUid = organUid;
                return true;
            }
        }

        return false;
    }

    private bool CanExtractHeart(EntityUid target)
    {
        var isAsleep = HasComp<SleepingComponent>(target);
        var isIncapacitated = _mobState.IsIncapacitated(target);

        if (!isAsleep && !isIncapacitated)
            return false;

        return TryGetHeart(target, out _);
    }

    private void OnAction(Entity<LocustHeartEaterComponent> ent, ref LocustExtractHeartActionEvent args)
    {
        if (args.Handled)
            return;

        var target = args.Target;

        if (!CanExtractHeart(target))
        {
            _popup.PopupEntity("Жертва должна спать или быть обездвижена, и у неё должно быть сердце!", ent.Owner, ent.Owner);
            return;
        }

        var doArgs = new DoAfterArgs(
            EntityManager,
            ent.Owner,
            ent.Comp.ExtractDelay,
            new LocustExtractHeartDoAfterEvent(),
            target: target,
            eventTarget: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = 1.5f
        };

        if (_doAfter.TryStartDoAfter(doArgs))
        {
            _adminLogger.Add(LogType.Action, LogImpact.High,
                $"{ToPrettyString(ent.Owner):user} начал поглощать сердце у {ToPrettyString(target):target}");
            Log.Info($"[LocustHeartEater] {ToPrettyString(ent.Owner)} начал извлечение сердца у {ToPrettyString(target)}");

            _popup.PopupEntity("Саранча начинает вытягивать сердце...", ent.Owner, PopupType.LargeCaution);
            args.Handled = true;
        }
    }

    private void OnDoAfter(Entity<LocustHeartEaterComponent> ent, ref LocustExtractHeartDoAfterEvent args)
    {
        if (args.Cancelled)
        {
            Log.Info($"[LocustHeartEater] {ToPrettyString(ent.Owner)} прервал извлечение сердца");
            return;
        }

        if (args.Target is not { } target || !TryGetHeart(target, out var heartUid))
            return;

        QueueDel(heartUid);

        _mobState.ChangeMobState(target, MobState.Dead, origin: ent.Owner);

        _adminLogger.Add(LogType.Damaged, LogImpact.Extreme,
            $"{ToPrettyString(ent.Owner):user} поглотил сердце и мгновенно убил {ToPrettyString(target):target}");
        Log.Info($"[LocustHeartEater] {ToPrettyString(ent.Owner)} поглотил сердце и убил {ToPrettyString(target)}");

        var coords = Transform(ent.Owner).Coordinates;
        var shadow = Spawn(ent.Comp.ShadowEntity, coords);

        if (_mind.TryGetMind(ent.Owner, out var mindId, out var mind))
            _mind.TransferTo(mindId, shadow, mind: mind);

        QueueDel(ent.Owner);
    }
}