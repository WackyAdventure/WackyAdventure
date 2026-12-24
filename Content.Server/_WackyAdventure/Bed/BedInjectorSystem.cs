using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server._WackyAdventure.Bed;

public sealed class BedInjectorSystem : EntitySystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BedInjectorComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<BedInjectorComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<BedInjectorComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStrapped(EntityUid uid, BedInjectorComponent component, ref StrappedEvent args)
    {
        component.Target = args.Buckle;
        component.NextInjectTime = _timing.CurTime + component.Interval;
    }

    private void OnUnstrapped(EntityUid uid, BedInjectorComponent component, ref UnstrappedEvent args)
    {
        component.Target = null;
    }

    private void OnShutdown(EntityUid uid, BedInjectorComponent component, ComponentShutdown args)
    {
        component.Target = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<BedInjectorComponent>();

        while (query.MoveNext(out _, out var comp))
        {
            if (comp.Target is not { } target)
                continue;

            if (Deleted(target))
            {
                comp.Target = null;
                continue;
            }

            if (curTime < comp.NextInjectTime)
                continue;

            comp.NextInjectTime = curTime + comp.Interval;

            if (_solutionContainer.TryGetInjectableSolution(target, out var solEnt, out _))
            {
                _solutionContainer.TryAddReagent(solEnt.Value, comp.Reagent, comp.Amount);
            }
        }
    }
}