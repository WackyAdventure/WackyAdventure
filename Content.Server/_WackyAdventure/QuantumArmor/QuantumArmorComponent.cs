using Content.Shared.Alert;
using Content.Shared.Damage;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._WackyAdventure.QuantumArmor;

[RegisterComponent]
public sealed partial class QuantumArmorComponent : Component
{
    /// <summary>
    /// Максимальная стабильность матрицы.
    /// </summary>
    [DataField]
    public float MaxStability = 100f;

    /// <summary>
    /// Текущая стабильность матрицы.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Stability = 100f;

    /// <summary>
    /// Сколько стабильности снимает каждое попадание (1 пуля, 1 дробинка или 1 луч).
    /// Например, при 20: 5 попаданий сносят в 0 (дробовик или пулемёт выбивают за секунду).
    /// </summary>
    [DataField]
    public float DrainPerHit = 20f;

    /// <summary>
    /// Сколько стабильности восстанавливается в секунду.
    /// </summary>
    [DataField]
    public float RechargeRate = 5f;

    /// <summary>
    /// Задержка (в секундах) после последнего попадания перед началом восстановления.
    /// </summary>
    [DataField]
    public float RechargeDelay = 4f;

    /// <summary>
    /// Множитель входящего урона, когда броня дестабилизирована (Stability <= 0).
    /// </summary>
    [DataField]
    public float DestabilizedDamageMultiplier = 1.5f;

    /// <summary>
    /// Радиационный урон при попытке снять дестабилизированную броню.
    /// </summary>
    [DataField]
    public DamageSpecifier UnequipRadiationDamage = new()
    {
        DamageDict =
        {
            { "Radiation", 35 }
        }
    };

    /// <summary>
    /// Находится ли броня в состоянии пробоя (стабильность упала до 0).
    /// </summary>
    [ViewVariables]
    public bool IsDestabilized;

    /// <summary>
    /// Время следующего тика восстановления.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextRechargeTime;

    /// <summary>
    /// Текущий носитель брони.
    /// </summary>
    [ViewVariables]
    public EntityUid? Wearer;

    /// <summary>
    /// ID алерта в интерфейсе игрока.
    /// </summary>
    [DataField]
    public ProtoId<AlertPrototype> StabilityAlert = "QuantumStability";
}