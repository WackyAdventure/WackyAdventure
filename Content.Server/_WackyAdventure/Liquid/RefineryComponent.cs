using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._WackyAdventure.Liquids;

public enum RefineryModuleRole : byte
{
    Body,
    Inlet,
    Outlet
}

[RegisterComponent]
public sealed partial class RefineryModuleComponent : Component
{
    [DataField]
    public RefineryModuleRole Role = RefineryModuleRole.Body;

    [DataField]
    public string PipeNodeName = "pipe";

    [DataField]
    public float ProcessRatePerBlock = 2.5f;

    [DataField]
    public int MinClusterSize = 4;

    [DataField]
    public string InputReagent = "Oil1";

    [DataField]
    public string OutputReagent = "UniversalPolymer";

    [DataField]
    public float ConversionRatio = 1f;

    [ViewVariables]
    public float StoredOil;

    [ViewVariables]
    public float StoredPolymer;
}

[RegisterComponent]
public sealed partial class PolymerFluidConverterComponent : Component
{
    [DataField]
    public string InletNodeName = "inlet";

    [DataField]
    public string OutletNodeName = "outlet";

    [DataField]
    public string InputReagent = "UniversalPolymer";

    [DataField]
    public string OutputReagent = "WeldingFuel";

    [DataField]
    public float ProcessRate = 10f;

    [DataField]
    public float ConversionRatio = 1.5f;
}

[RegisterComponent]
public sealed partial class PolymerSheetExtruderComponent : Component
{
    [DataField]
    public string InletNodeName = "inlet";

    [DataField]
    public string InputReagent = "UniversalPolymer";

    [DataField]
    public float ReagentPerSheet = 10f;

    [DataField]
    public float ProcessRate = 10f;

    [DataField]
    public EntProtoId SheetPrototype = "SheetPlastic1";

    [ViewVariables]
    public float AccumulatedPolymer;
}