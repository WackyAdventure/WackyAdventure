using Robust.Shared.Serialization;

namespace Content.Shared._WackyAdventure.Locust;

[Serializable, NetSerializable]
public enum InfestedConsoleVisuals : byte
{
    State
}

[Serializable, NetSerializable]
public enum InfestedConsoleState : byte
{
    Normal,
    Infested
}