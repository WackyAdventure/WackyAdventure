using System.Numerics;
using Content.Goobstation.Shared.LightDetection.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.VentThing;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.VentThing;

public sealed class VentHandAnchorSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _xform = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VentHandAnchorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<VentHandGrabbedComponent, ComponentStartup>(OnGrabbedStart);
        SubscribeLocalEvent<VentHandGrabbedComponent, ComponentShutdown>(OnGrabbedEnd);
        SubscribeLocalEvent<VentHandGrabbedComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<VentHandGrabbedComponent, UpdateCanMoveEvent>(OnMoveAttempt);
        SubscribeLocalEvent<VentHandGrabbedComponent, InteractionAttemptEvent>(OnInteractAttempt);
    }

    private void OnStartup(Entity<VentHandAnchorComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.AnchorCoords = Transform(ent).Coordinates;
    }

    private void OnGrabbedStart(Entity<VentHandGrabbedComponent> ent, ref ComponentStartup args)
    {
        _standing.Down(ent);
        _blocker.UpdateCanMove(ent);
    }

    private void OnGrabbedEnd(Entity<VentHandGrabbedComponent> ent, ref ComponentShutdown args)
    {
        _blocker.UpdateCanMove(ent);
    }

    private void OnStandAttempt(Entity<VentHandGrabbedComponent> ent, ref StandAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnMoveAttempt(Entity<VentHandGrabbedComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }

    private void OnInteractAttempt(Entity<VentHandGrabbedComponent> ent, ref InteractionAttemptEvent args)
    {
        if (TryComp<HandsComponent>(ent, out var hands) &&
            (hands.ActiveHandId == "hand_left" || hands.ActiveHandId == "hand_right"))
        {
            args.Cancelled = true;
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<VentHandAnchorComponent, VentHandVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var visuals, out var handXform))
        {
            var handPos = _xform.GetWorldPosition(handXform);
            var anchorPos = _xform.ToMapCoordinates(comp.AnchorCoords).Position;
            var onLight = TryComp<LightDetectionComponent>(uid, out var handLight) && handLight.OnLight;

            if (comp.GrabbedTarget is { } target)
            {
                if (!Exists(target) || _mobState.IsDead(target))
                {
                    ReleaseTarget(uid, comp);
                    continue;
                }

                if (onLight || (TryComp<LightDetectionComponent>(target, out var targetLight) && targetLight.OnLight))
                {
                    ReleaseTarget(uid, comp, "Яркий свет обжигает конечность — пальцы с визгом разжимаются!");
                    continue;
                }

                MoveTowards(handXform, handPos, anchorPos, 2.2f * frameTime);
                handPos = _xform.GetWorldPosition(handXform);

                var targetXform = Transform(target);
                var targetPos = _xform.GetWorldPosition(targetXform);
                var diff = handPos - targetPos;
                if (diff.Length() > 0.65f)
                {
                    var step = diff.Normalized() * Math.Min(diff.Length(), 2.5f * frameTime);
                    _xform.SetWorldPosition(targetXform, targetPos + step);
                }

                _stun.TryKnockdown(target, TimeSpan.FromSeconds(0.5f), true);

                if (Vector2.Distance(anchorPos, handPos) <= 1.1f && _timing.CurTime >= comp.NextDamageTime)
                {
                    comp.NextDamageTime = _timing.CurTime + TimeSpan.FromSeconds(2.0f);
                    _damageable.TryChangeDamage(target, new DamageSpecifier { DamageDict = { ["Slash"] = 5 } });
                }

                UpdateVisualLine(uid, comp, visuals, handXform);
                continue;
            }

            if (onLight)
            {
                MoveTowards(handXform, handPos, anchorPos, 4.0f * frameTime);
                UpdateVisualLine(uid, comp, visuals, handXform);
                continue;
            }

            var prey = FindNearestTarget(uid, handXform, anchorPos, comp.MaxLength);
            if (prey != null)
            {
                var preyPos = _xform.GetWorldPosition(Transform(prey.Value));

                MoveTowards(handXform, handPos, preyPos, 3.2f * frameTime);
                handPos = _xform.GetWorldPosition(handXform);

                if (Vector2.Distance(handPos, preyPos) <= 1.3f)
                {
                    TryGrab(uid, prey.Value, comp);
                }
            }
            else
            {
                MoveTowards(handXform, handPos, anchorPos, 2.0f * frameTime);
            }

            UpdateVisualLine(uid, comp, visuals, handXform);
        }
    }

    private void MoveTowards(TransformComponent xform, Vector2 currentPos, Vector2 targetPos, float maxStep)
    {
        var diff = targetPos - currentPos;
        var dist = diff.Length();
        if (dist <= 0.05f)
            return;

        var step = diff.Normalized() * Math.Min(dist, maxStep);
        _xform.SetWorldPosition(xform, currentPos + step);
    }

    private EntityUid? FindNearestTarget(EntityUid hand, TransformComponent handXform, Vector2 anchorPos, float maxLength)
    {
        EntityUid? best = null;
        var bestDistSq = float.MaxValue;
        var handPos = _xform.GetWorldPosition(handXform);

        foreach (var candidate in _lookup.GetEntitiesInRange<MobStateComponent>(handXform.Coordinates, maxLength))
        {
            var uid = candidate.Owner;
            if (uid == hand || _mobState.IsDead(uid))
                continue;

            var targetPos = _xform.GetWorldPosition(Transform(uid));
            if (Vector2.Distance(anchorPos, targetPos) > maxLength)
                continue;

            var distSq = Vector2.DistanceSquared(handPos, targetPos);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = uid;
            }
        }

        return best;
    }

    public bool TryGrab(EntityUid hand, EntityUid target, VentHandAnchorComponent comp)
    {
        if (_timing.CurTime < comp.NextGrabTime || comp.GrabbedTarget != null)
            return false;

        comp.GrabbedTarget = target;
        comp.NextGrabTime = _timing.CurTime + TimeSpan.FromSeconds(comp.GrabCooldown);

        var grabbed = EnsureComp<VentHandGrabbedComponent>(target);
        grabbed.HandEntity = hand;
        Dirty(target, grabbed);

        _stun.TryKnockdown(target, TimeSpan.FromSeconds(1.5f), true);
        _popup.PopupEntity("Огромная бледная рука смыкается на вас и тащит в темноту!", target, target, PopupType.LargeCaution);
        return true;
    }

    public void ReleaseTarget(EntityUid hand, VentHandAnchorComponent comp, string? message = null)
    {
        if (comp.GrabbedTarget is { } target && Exists(target))
        {
            if (message != null)
                _popup.PopupEntity(message, target, target, PopupType.MediumCaution);

            RemComp<VentHandGrabbedComponent>(target);
        }

        comp.GrabbedTarget = null;
    }

    private void UpdateVisualLine(EntityUid hand, VentHandAnchorComponent comp, VentHandVisualsComponent visuals, TransformComponent handXform)
    {
        var anchorMap = _xform.ToMapCoordinates(comp.AnchorCoords);
        var handMap = _xform.GetMapCoordinates(handXform);

        if (anchorMap.MapId != handMap.MapId)
            return;

        visuals.MapId = handMap.MapId;
        visuals.Points.Clear();
        visuals.Points.Add(anchorMap.Position);
        visuals.Points.Add(handMap.Position);
        Dirty(hand, visuals);
    }
}