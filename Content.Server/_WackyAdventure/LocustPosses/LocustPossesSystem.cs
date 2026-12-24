using Content.Server._CorvaxGoob.PowerToggle;
using Content.Server.Power.Components;
using Content.Shared._WackyAdventure.Locust;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Mind;
using Content.Shared.Power;
using Robust.Shared.GameObjects;

namespace Content.Server._WackyAdventure.LocustPosses;

public sealed class LocustPossessSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LocustPossessComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<LocustPossessComponent, LocustPossessActionEvent>(OnPossessAction);
        SubscribeLocalEvent<LocustPossessComponent, LocustPossessDoAfterEvent>(OnDoAfterFinished);
        SubscribeLocalEvent<LocustPossessComponent, ComponentShutdown>(OnLocustShutdown);
        SubscribeLocalEvent<InfestedConsoleComponent, PowerChangedEvent>(OnConsolePowerChanged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Проверяем все заражённые консоли: если их выключили вручную кнопкой или пропало питание — срываем вселение
        var query = EntityQueryEnumerator<InfestedConsoleComponent>();
        while (query.MoveNext(out var console, out var infested))
        {
            if (!IsConsoleActive(console))
            {
                AbortPossession(console, infested);
            }
        }
    }

    private bool IsConsoleActive(EntityUid console)
    {
        if (!TryComp<ApcPowerReceiverComponent>(console, out var power) || !power.Powered || power.PowerDisabled)
            return false;

        if (TryComp<TogglePowerComponent>(console, out var toggle) && !toggle.IsTurnedOn)
            return false;

        return true;
    }

    private void AbortPossession(EntityUid console, InfestedConsoleComponent infested)
    {
        var user = infested.User;
        if (infested.DoAfterId is { } id && !Deleted(user))
        {
            _doAfter.Cancel(new DoAfterId(user, id));
        }

        CleanupConsole(console);

        if (TryComp<LocustPossessComponent>(user, out var locust))
            locust.CurrentConsole = null;
    }

    private void OnMapInit(Entity<LocustPossessComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, "ActionLocustPossess");
    }

    private void OnPossessAction(Entity<LocustPossessComponent> ent, ref LocustPossessActionEvent args)
    {
        if (args.Handled)
            return;

        var console = args.Target;

        if (!IsConsoleActive(console))
            return;

        if (HasComp<InfestedConsoleComponent>(console))
            return;

        var infested = EnsureComp<InfestedConsoleComponent>(console);
        infested.User = ent.Owner;

        SetConsoleState(console, InfestedConsoleState.Infested);

        var doArgs = new DoAfterArgs(
            EntityManager,
            ent.Owner,
            ent.Comp.PossessDelay,
            new LocustPossessDoAfterEvent(),
            target: console,
            eventTarget: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = false,
            NeedHand = false,
        };

        if (!_doAfter.TryStartDoAfter(doArgs, out var doAfterId))
        {
            CleanupConsole(console);
            return;
        }

        infested.DoAfterId = doAfterId.Value.Index;
        args.Handled = true;
        ent.Comp.CurrentConsole = console;
    }

    private void OnDoAfterFinished(Entity<LocustPossessComponent> ent, ref LocustPossessDoAfterEvent args)
    {
        var console = args.Target ?? ent.Comp.CurrentConsole;

        if (args.Cancelled || console is not { } targetConsole || !HasComp<InfestedConsoleComponent>(targetConsole))
        {
            if (console is { } c)
                CleanupConsole(c);

            ent.Comp.CurrentConsole = null;
            return;
        }

        if (!IsConsoleActive(targetConsole))
        {
            CleanupConsole(targetConsole);
            ent.Comp.CurrentConsole = null;
            return;
        }

        var consoleXform = Transform(targetConsole);
        var direction = consoleXform.LocalRotation.ToWorldVec();
        var spawnCoords = consoleXform.Coordinates.Offset(direction * ent.Comp.SpawnOffset);

        var mob = Spawn(ent.Comp.Entity, spawnCoords);

        if (_mind.TryGetMind(ent.Owner, out var mindId, out var mind))
            _mind.TransferTo(mindId, mob, mind: mind);

        CleanupConsole(targetConsole);
        ent.Comp.CurrentConsole = null;
        QueueDel(ent.Owner);
    }

    private void OnConsolePowerChanged(Entity<InfestedConsoleComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            AbortPossession(ent.Owner, ent.Comp);
    }

    private void OnLocustShutdown(Entity<LocustPossessComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.CurrentConsole is { } console)
            CleanupConsole(console);
    }

    private void CleanupConsole(EntityUid console)
    {
        if (Deleted(console))
            return;

        SetConsoleState(console, InfestedConsoleState.Normal);
        RemComp<InfestedConsoleComponent>(console);
    }

    private void SetConsoleState(EntityUid console, InfestedConsoleState state)
    {
        if (TryComp<AppearanceComponent>(console, out var appearanceComp))
        {
            _appearance.SetData(console, InfestedConsoleVisuals.State, state, appearanceComp);
        }
    }
}