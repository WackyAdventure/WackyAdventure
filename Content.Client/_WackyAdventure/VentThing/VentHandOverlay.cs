using System.Numerics;
using Content.Shared.VentThing;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Maths;

namespace Content.Client.VentThing;

public sealed class VentHandClientSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlayManager = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlayManager.AddOverlay(new VentHandOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlayManager.RemoveOverlay<VentHandOverlay>();
    }
}

public sealed class VentHandOverlay : Overlay
{
    [Dependency] private readonly IEntityManager _entMan = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public VentHandOverlay()
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var query = _entMan.EntityQueryEnumerator<VentHandVisualsComponent>();

        while (query.MoveNext(out _, out var visuals))
        {
            if (visuals.MapId != args.MapId || visuals.Points.Count < 2)
                continue;

            for (var i = 0; i < visuals.Points.Count - 1; i++)
            {
                var p1 = visuals.Points[i];
                var p2 = visuals.Points[i + 1];
                var diff = p2 - p1;
                var length = diff.Length();

                if (length <= 0.01f)
                    continue;

                var angle = diff.ToWorldAngle();
                var center = (p1 + p2) * 0.5f;

                var box = new Box2(center - new Vector2(0.11f, length * 0.5f), center + new Vector2(0.11f, length * 0.5f));
                var rotated = new Box2Rotated(box, angle, center);

                handle.DrawRect(rotated, Color.FromHex("#5A181E"));
                handle.DrawCircle(p1, 0.16f, Color.FromHex("#2E0A0E"));
                handle.DrawCircle(p2, 0.14f, Color.FromHex("#2E0A0E"));
            }
        }
    }
}