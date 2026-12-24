using System.Numerics;
using Content.Goobstation.Shared.LightDetection.Components;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.Preconditions;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Server.VentThing;

public sealed partial class ShouldRetreatPrecondition : HTNPrecondition
{
    [Dependency] private readonly IEntityManager _entMan = default!;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        if (_entMan.TryGetComponent<VentHandAnchorComponent>(owner, out var anchor) && anchor.GrabbedTarget != null)
            return true;

        if (_entMan.TryGetComponent<LightDetectionComponent>(owner, out var light) && light.OnLight)
            return true;

        return false;
    }
}

public sealed partial class PickDarkTargetOperator : HTNOperator
{
    [Dependency] private readonly IEntityManager _entMan = default!;
    private EntityLookupSystem _lookup = default!;
    private SharedTransformSystem _xform = default!;
    private MobStateSystem _mobState = default!;

    [DataField]
    public float SearchRange = 25f;

    [DataField]
    public string TargetKey = "Target";

    [DataField]
    public string TargetCoordsKey = "TargetCoords";

    public override void Initialize(IEntitySystemManager sysManager)
    {
        base.Initialize(sysManager);
        _lookup = sysManager.GetEntitySystem<EntityLookupSystem>();
        _xform = sysManager.GetEntitySystem<SharedTransformSystem>();
        _mobState = sysManager.GetEntitySystem<MobStateSystem>();
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!_entMan.TryGetComponent<VentHandAnchorComponent>(owner, out var anchor) ||
            !_entMan.TryGetComponent<TransformComponent>(owner, out var ownerXform))
            return HTNOperatorStatus.Failed;

        var ownerPos = _xform.GetWorldPosition(ownerXform);
        var anchorPos = _xform.ToMapCoordinates(anchor.AnchorCoords).Position;
        EntityUid? bestTarget = null;
        EntityCoordinates? bestCoords = null;
        var bestDistSq = float.MaxValue;

        foreach (var candidate in _lookup.GetEntitiesInRange<MobStateComponent>(ownerXform.Coordinates, SearchRange))
        {
            var uid = candidate.Owner;
            if (uid == owner || _mobState.IsDead(uid))
                continue;

            var targetXform = _entMan.GetComponent<TransformComponent>(uid);
            var targetPos = _xform.GetWorldPosition(targetXform);

            if (Vector2.Distance(anchorPos, targetPos) > anchor.MaxLength)
                continue;

            var distSq = Vector2.DistanceSquared(ownerPos, targetPos);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestTarget = uid;
                bestCoords = targetXform.Coordinates;
            }
        }

        if (bestTarget == null || bestCoords == null)
            return HTNOperatorStatus.Failed;

        blackboard.SetValue(TargetKey, bestTarget.Value);
        blackboard.SetValue(TargetCoordsKey, bestCoords.Value);
        return HTNOperatorStatus.Finished;
    }
}

public sealed partial class VentHandGrabOperator : HTNOperator
{
    [Dependency] private readonly IEntityManager _entMan = default!;
    private VentHandAnchorSystem _handSys = default!;

    [DataField]
    public string TargetKey = "Target";

    [DataField]
    public string TargetCoordsKey = "TargetCoords";

    public override void Initialize(IEntitySystemManager sysManager)
    {
        base.Initialize(sysManager);
        _handSys = sysManager.GetEntitySystem<VentHandAnchorSystem>();
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entMan))
            return HTNOperatorStatus.Failed;

        if (!_entMan.TryGetComponent<VentHandAnchorComponent>(owner, out var anchor))
            return HTNOperatorStatus.Failed;

        blackboard.Remove<EntityUid>(TargetKey);
        blackboard.Remove<EntityCoordinates>(TargetCoordsKey);

        return _handSys.TryGrab(owner, target, anchor)
            ? HTNOperatorStatus.Finished
            : HTNOperatorStatus.Failed;
    }
}