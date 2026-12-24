using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.VentThing;

[RegisterComponent]
public sealed partial class VentHandAnchorComponent : Component
{
    [ViewVariables]
    public EntityCoordinates AnchorCoords;

    [DataField]
    public float MaxLength = 30f;

    [ViewVariables]
    public EntityUid? GrabbedTarget;

    [DataField]
    public float GrabCooldown = 4f;

    [ViewVariables]
    public TimeSpan NextGrabTime;

    [ViewVariables]
    public TimeSpan NextDamageTime;
}

[RegisterComponent]
public sealed partial class LightAvoidanceComponent : Component
{
    [DataField]
    public float FearRadius = 2f;

    [DataField]
    public float MinFearedLightEnergy = 0.5f;

    [DataField]
    public string TargetKey = "Target";
}