using Content.Shared.Procedural;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Server.Procedural;

[RegisterComponent]
public sealed partial class InfiniteMazeComponent : Component
{
    [DataField]
    public EntityUid GridUid;

    [DataField(required: true)]
    public ProtoId<MazeChunkSetPrototype> ChunkSet;

    [DataField]
    public int Seed;

    public readonly Dictionary<Vector2i, ResolvedMazeChunk> ResolvedChunks = new();

    public readonly HashSet<Vector2i> LoadedChunks = new();

    public readonly HashSet<Vector2i> ModifiedChunks = new();

    public bool IsSpawningChunk;

    public float UpdateAccumulator;
}

public readonly record struct ResolvedMazeChunk(
    ProtoId<DungeonRoomPrototype> RoomId,
    DirectionFlag Openings,
    int RotationSteps); // 0 = 0°, 1 = 90°, 2 = 180°, 3 = 270°