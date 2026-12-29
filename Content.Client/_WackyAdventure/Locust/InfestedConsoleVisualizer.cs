using Content.Shared._WackyAdventure.Locust;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._WackyAdventure.Locust;

public enum InfestedConsoleLayers : byte
{
    Overlay,
}

public sealed class InfestedConsoleVisualizer : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;

    private static readonly ResPath OverlayRsi = new("_WackyAdventure/Mobs/VHS/tumper.rsi");
    private const string OverlayState = "console";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AppearanceComponent, AppearanceChangeEvent>(OnAppearanceChange);
    }

    private void OnAppearanceChange(EntityUid uid, AppearanceComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!_appearance.TryGetData(uid, InfestedConsoleVisuals.State, out InfestedConsoleState state))
            return;

        if (state == InfestedConsoleState.Infested)
        {
            if (!args.Sprite.LayerMapTryGet(InfestedConsoleLayers.Overlay, out var layerIdx))
            {
                layerIdx = _sprite.AddLayer((uid, args.Sprite), new SpriteSpecifier.Rsi(OverlayRsi, OverlayState));
                args.Sprite.LayerMapSet(InfestedConsoleLayers.Overlay, layerIdx);
            }

            _sprite.LayerSetVisible((uid, args.Sprite), layerIdx, true);
        }
        else
        {
            if (args.Sprite.LayerMapTryGet(InfestedConsoleLayers.Overlay, out var layerIdx))
            {
                _sprite.RemoveLayer((uid, args.Sprite), layerIdx);
            }
        }
    }
}