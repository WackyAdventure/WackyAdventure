using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Goobstation.Server._WackyAdventure.Bed;

[RegisterComponent]
public sealed partial class BedInjectorComponent : Component
{
    [DataField]
    public string Reagent = "Sarin2";

    [DataField]
    public float Amount = 5f;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public EntityUid? Target;

    [ViewVariables]
    public TimeSpan NextInjectTime;
}