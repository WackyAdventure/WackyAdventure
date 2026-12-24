using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._WackyAdventure.Locust;

public sealed partial class LocustExtractHeartActionEvent : EntityTargetActionEvent
{
}

[Serializable, NetSerializable]
public sealed partial class LocustExtractHeartDoAfterEvent : SimpleDoAfterEvent
{
}