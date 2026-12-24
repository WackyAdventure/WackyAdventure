using Robust.Shared.Prototypes;

namespace Content.Server._WackyAdventure.LocustPosses;

[RegisterComponent]
public sealed partial class LocustPossessComponent : Component
{
    [DataField]
    public EntProtoId Entity = "MobLocustEmerging";

    [DataField]
    public TimeSpan PossessDelay = TimeSpan.FromSeconds(60);

    [DataField]
    public float SpawnOffset = 0.7f;
    
    public EntityUid? CurrentConsole = null;
}