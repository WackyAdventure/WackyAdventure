using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._WackyAdventure.Locust;

public sealed partial class LocustPossessActionEvent : EntityTargetActionEvent
{
}

[Serializable, NetSerializable]
public sealed partial class LocustPossessDoAfterEvent : SimpleDoAfterEvent
{
}