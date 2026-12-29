using Robust.Shared.GameObjects;

namespace Content.Server._WackyAdventure.Liquids;

public enum LiquidPortMode : byte
{
    Push, // Выталкивает жидкость из ёмкости (Solution) в трубу (LiquidPipeNet)
    Pull  // Забирает жидкость из трубы (LiquidPipeNet) в ёмкость (Solution)
}

/// <summary>
/// Направленный жидкостный насос между двумя сетями труб (inlet -> outlet).
/// </summary>
[RegisterComponent]
public sealed partial class LiquidPumpComponent : Component
{
    [DataField]
    public string InletNodeName = "inlet";

    [DataField]
    public string OutletNodeName = "outlet";

    [DataField]
    public float TransferRate = 25f;

    [DataField]
    public bool Enabled = true;
}

/// <summary>
/// Порт, связывающий внутренний Solution (бак, канистру, вход/выход НПЗ) с сетью труб.
/// </summary>
[RegisterComponent]
public sealed partial class LiquidTankPortComponent : Component
{
    [DataField]
    public string NodeName = "pipe";

    [DataField]
    public string SolutionName = "tank";

    [DataField]
    public LiquidPortMode Mode = LiquidPortMode.Pull;

    [DataField]
    public float TransferRate = 25f;

    [DataField]
    public bool Enabled = true;
}