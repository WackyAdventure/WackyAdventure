using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Procedural;

/// <summary>
/// Набор чанков 16x16 для процедурной бесконечной генерации лабиринта.
/// </summary>
[Prototype]
public sealed partial class MazeChunkSetPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    /// <summary>
    /// Размер одного чанка в тайлах (фиксированно 16x16).
    /// </summary>
    [DataField]
    public int ChunkSize = 16;

    /// <summary>
    /// Радиус прогрузки вокруг игрока в чанках (2 = область 5x5 чанков).
    /// </summary>
    [DataField]
    public int LoadRadius = 2;

    /// <summary>
    /// Радиус выгрузки нетронутых чанков (должен быть больше LoadRadius, чтобы избежать мерцания).
    /// </summary>
    [DataField]
    public int UnloadRadius = 3;

    /// <summary>
    /// Список доступных чанков и их выходов.
    /// </summary>
    [DataField(required: true)]
    public List<MazeChunkEntry> Chunks = new();
}

[DataDefinition, Serializable]
public sealed partial class MazeChunkEntry
{
    /// <summary>
    /// Ссылка на DungeonRoomPrototype, где указаны путь к карте-атласу, Offset и Size (16x16).
    /// </summary>
    [DataField(required: true)]
    public ProtoId<DungeonRoomPrototype> Room;

    /// <summary>
    /// Открытые проходы по сторонам света в исходной ориентации (0 градусов).
    /// </summary>
    [DataField]
    public DirectionFlag Openings = DirectionFlag.None;

    /// <summary>
    /// Вес выбора этого чанка среди подходящих по стыкам.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// Разрешить ли автоматически вращать этот чанк на 90/180/270 градусов.
    /// </summary>
    [DataField]
    public bool AllowRotate = true;

    [DataField]
    public int SpecialGridStep = 6;

    [DataField]
    public int SpecialPadding = 1;

    [DataField]
    public List<MazeChunkEntry> SpecialChunks = new();
}