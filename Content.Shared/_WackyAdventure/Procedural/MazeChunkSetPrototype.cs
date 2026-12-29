using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Procedural;

[Prototype]
public sealed partial class MazeChunkSetPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField]
    public int ChunkSize = 16;

    [DataField]
    public int LoadRadius = 2;

    [DataField]
    public int UnloadRadius = 3;

    [DataField(required: true)]
    public List<MazeChunkEntry> Chunks = new();
}

[DataDefinition, Serializable]
public sealed partial class MazeChunkEntry
{
    [DataField(required: true)]
    public ProtoId<DungeonRoomPrototype> Room;

    [DataField]
    public DirectionFlag Openings = DirectionFlag.None;

    [DataField]
    public float Weight = 1f;

    [DataField]
    public bool AllowRotate = true;

    [DataField]
    public int SpecialGridStep = 6;

    [DataField]
    public int SpecialPadding = 1;

    [DataField]
    public List<MazeChunkEntry> SpecialChunks = new();
}