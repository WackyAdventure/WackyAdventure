using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._WackyAdventure.LocustPosses;

[RegisterComponent]
public sealed partial class LocustHeartEaterComponent : Component
{
    [DataField]
    public EntProtoId ActionId = "ActionLocustExtractHeart";

    [ViewVariables]
    public EntityUid? ActionEntity;

    [DataField]
    public float ExtractDelay = 30f;

    /// <summary>
    /// В какую сущность (тень) превращается Саранча после успешного поглощения сердца.
    /// </summary>
    [DataField]
    public EntProtoId ShadowEntity = "MobLocustShadow";
}