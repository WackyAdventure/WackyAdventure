using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared.VentThing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VentHandVisualsComponent : Component
{
    [AutoNetworkedField]
    public List<Vector2> Points = new();

    [AutoNetworkedField]
    public MapId MapId;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VentHandGrabbedComponent : Component
{
    [AutoNetworkedField]
    public EntityUid HandEntity;
}