namespace Content.Server._WackyAdventure.LocustPosses;

[RegisterComponent]
public sealed partial class InfestedConsoleComponent : Component
{
    public EntityUid User = EntityUid.Invalid;

    [DataField]
    public string InfestedState = "infested";

    
    [DataField]
    public ushort? DoAfterId = null;
}