using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._WackyAdventure.Liquids;

[RegisterComponent]
public sealed partial class OilDepositComponent : Component
{
    [DataField]
    public string ReagentId = "Oil1";

    [DataField]
    public float Amount = 15000f;

    [DataField]
    public bool Infinite = false;
}

[RegisterComponent]
public sealed partial class OilDrillKitComponent : Component
{
    [DataField]
    public EntProtoId PumpjackPrototype = "OilPumpjack";

    [DataField]
    public float DeployDelay = 5f;
}

[RegisterComponent]
public sealed partial class OilPumpjackComponent : Component
{
    [DataField]
    public string OutputNodeName = "pipe";

    [DataField]
    public float PumpRate = 10f;
}