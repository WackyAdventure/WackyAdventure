using Content.Shared.Procedural;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Server.Procedural;

/// <summary>
/// Вешается на сущность карты (MapUid) и управляет динамической прогрузкой/выгрузкой чанков 16x16.
/// </summary>
[RegisterComponent]
public sealed partial class InfiniteMazeComponent : Component
{
    /// <summary>
    /// Грид, в который вклеиваются все чанки лабиринта.
    /// </summary>
    [DataField]
    public EntityUid GridUid;

    /// <summary>
    /// Прототип набора чанков.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MazeChunkSetPrototype> ChunkSet;

    /// <summary>
    /// Сид генерации.
    /// </summary>
    [DataField]
    public int Seed;

    /// <summary>
    /// Кэш уже рассчитанных вариантов чанков (координата чанка -> какой чанк и с каким поворотом там стоит).
    /// Позволяет мгновенно проверять стыки без повторного перебора и гарантирует 100% детерминизм.
    /// </summary>
    public readonly Dictionary<Vector2i, ResolvedMazeChunk> ResolvedChunks = new();

    /// <summary>
    /// Координаты чанков, которые прямо сейчас физически заспавнены на гриде.
    /// </summary>
    public readonly HashSet<Vector2i> LoadedChunks = new();

    /// <summary>
    /// Координаты чанков, с объектами которых взаимодействовали игроки (они не выгружаются).
    /// </summary>
    public readonly HashSet<Vector2i> ModifiedChunks = new();

    /// <summary>
    /// Внутренний флаг: идёт ли прямо сейчас спавн чанка системой (чтобы спавн сущностей чанка не помечал его как изменённый игроком).
    /// </summary>
    public bool IsSpawningChunk;

    public float UpdateAccumulator;
}

public readonly record struct ResolvedMazeChunk(
    ProtoId<DungeonRoomPrototype> RoomId,
    DirectionFlag Openings,
    int RotationSteps); // 0 = 0°, 1 = 90°, 2 = 180°, 3 = 270°