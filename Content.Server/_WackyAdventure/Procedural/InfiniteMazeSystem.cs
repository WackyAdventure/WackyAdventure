using System.Numerics;
using Content.Server.Administration;
using Content.Server.Decals;
using Content.Shared.Administration;
using Content.Shared.Construction.Events;
using Content.Shared.Damage;
using Content.Shared.Decals;
using Content.Shared.Ghost;
using Content.Shared.Hands;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Procedural;
using Robust.Shared.Console;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Procedural;

public sealed class InfiniteMazeSystem : EntitySystem
{
    [Dependency] private readonly IConsoleHost _console = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly DecalSystem _decals = default!;
    [Dependency] private readonly DungeonSystem _dungeon = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private const float UpdateInterval = 0.25f;

    public override void Initialize()
    {
        base.Initialize();

        _console.RegisterCommand(
            "mazegen",
            "Запускает бесконечную генерацию лабиринта чанками 16x16 на указанной карте.",
            "Использование: mazegen <mapId> <chunkSetId> [seed]",
            OnMazeGenCommand,
            OnMazeGenCompletion);

        // Отслеживание любых изменений игроками, чтобы не выгружать затронутые чанки
        SubscribeLocalEvent<InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<DidEquipHandEvent>(OnHandChanged);
        SubscribeLocalEvent<DidUnequipHandEvent>(OnHandChanged);
        SubscribeLocalEvent<DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<EntitySpawningEvent>(OnEntitySpawning);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _console.UnregisterCommand("mazegen");
    }

    #region Команда администратора (AdminFlags.Fun)

    [AdminCommand(AdminFlags.Fun)]
    private void OnMazeGenCommand(IConsoleShell shell, string argstr, string[] args)
    {
        if (args.Length < 2 || args.Length > 3)
        {
            shell.WriteError("Неверное количество аргументов. Использование: mazegen <mapId> <chunkSetId> [seed]");
            return;
        }

        if (!int.TryParse(args[0], out var mapInt) || mapInt <= 0)
        {
            shell.WriteError($"Некорректный ID карты: {args[0]}");
            return;
        }

        if (!_prototype.TryIndex<MazeChunkSetPrototype>(args[1], out var chunkSet))
        {
            shell.WriteError($"Набор чанков '{args[1]}' не найден в прототипах.");
            return;
        }

        if (chunkSet.Chunks.Count == 0)
        {
            shell.WriteError($"Набор чанков '{args[1]}' пуст.");
            return;
        }

        int seed;
        if (args.Length == 3)
        {
            if (!int.TryParse(args[2], out seed))
            {
                shell.WriteError($"Некорректный сид: {args[2]}");
                return;
            }
        }
        else
        {
            seed = new Random().Next();
        }

        var mapId = new MapId(mapInt);
        EntityUid mapUid;

        if (_maps.MapExists(mapId))
        {
            mapUid = _maps.GetMapOrInvalid(mapId);
        }
        else
        {
            mapUid = _maps.CreateMap(mapId);
        }

        // Создаём или находим основной грид лабиринта (без MapGridComponent стены и тайлы не ставятся!)
        EntityUid gridUid;
        if (!TryComp<MapGridComponent>(mapUid, out _))
        {
            // Проверяем, нет ли уже созданного грида на этой карте
            gridUid = EntityUid.Invalid;
            var gridQuery = AllEntityQuery<MapGridComponent, TransformComponent>();
            while (gridQuery.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.MapID == mapId)
                {
                    gridUid = uid;
                    break;
                }
            }

            if (gridUid == EntityUid.Invalid)
            {
                gridUid = EntityManager.CreateEntityUninitialized(null, new EntityCoordinates(mapUid, Vector2.Zero));
                AddComp<MapGridComponent>(gridUid);
                EntityManager.InitializeAndStartEntity(gridUid, mapId);
            }
        }
        else
        {
            gridUid = mapUid;
        }

        var mazeComp = EnsureComp<InfiniteMazeComponent>(mapUid);
        mazeComp.GridUid = gridUid;
        mazeComp.ChunkSet = chunkSet.ID;
        mazeComp.Seed = seed;
        mazeComp.ResolvedChunks.Clear();
        mazeComp.LoadedChunks.Clear();
        mazeComp.ModifiedChunks.Clear();

        // Сразу прогружаем стартовую область вокруг (0, 0), чтобы админ мог телепортироваться на карту и не упасть в космос
        var grid = Comp<MapGridComponent>(gridUid);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                EnsureChunkLoaded(mapUid, mazeComp, grid, chunkSet, new Vector2i(x, y));
            }
        }

        shell.WriteLine($"Бесконечный лабиринт запущен на карте {mapId} (Grid: {gridUid}) с набором '{chunkSet.ID}' и сидом {seed}.");
    }

    private CompletionResult OnMazeGenCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(CompletionHelper.MapIds(EntityManager), "<id карты>");

        if (args.Length == 2)
            return CompletionResult.FromHintOptions(CompletionHelper.PrototypeIDs<MazeChunkSetPrototype>(proto: _prototype), "<набор чанков>");

        if (args.Length == 3)
            return CompletionResult.FromHint("<сид (опционально)>");

        return CompletionResult.Empty;
    }

    #endregion

    #region Цикл прогрузки и выгрузки чанков

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var mazeQuery = EntityQueryEnumerator<InfiniteMazeComponent>();
        while (mazeQuery.MoveNext(out var mapUid, out var maze))
        {
            maze.UpdateAccumulator += frameTime;
            if (maze.UpdateAccumulator < UpdateInterval)
                continue;

            maze.UpdateAccumulator = 0f;
            UpdateMazeChunks(mapUid, maze);
        }
    }

    private void UpdateMazeChunks(EntityUid mapUid, InfiniteMazeComponent maze)
    {
        if (!Exists(maze.GridUid) || !TryComp<MapGridComponent>(maze.GridUid, out var grid))
            return;

        if (!_prototype.TryIndex(maze.ChunkSet, out var chunkSet))
            return;

        var mapId = Transform(mapUid).MapID;
        var chunkSize = chunkSet.ChunkSize;

        // Собираем координаты всех сущностей с игроком (живые + агосты, но НЕ обычные призраки)
        var loaderChunks = new List<Vector2i>();
        var actorQuery = EntityQueryEnumerator<ActorComponent, TransformComponent>();

        while (actorQuery.MoveNext(out var actorUid, out _, out var xform))
        {
            if (xform.MapID != mapId)
                continue;

            // Обычные призраки имеют GhostComponent; агосты (AdminObserver) и живые персонажи — нет.
            if (HasComp<GhostComponent>(actorUid))
                continue;

            var localPos = _transform.GetInvWorldMatrix(maze.GridUid).Transform(_transform.GetWorldPosition(xform));
            var chunkCoord = new Vector2i(
                (int) MathF.Floor(localPos.X / chunkSize),
                (int) MathF.Floor(localPos.Y / chunkSize));

            loaderChunks.Add(chunkCoord);
        }

        // Если на карте никого нет, не прогружаем новые чанки, но можем выгрузить нетронутые
        var desiredChunks = new HashSet<Vector2i>();
        foreach (var center in loaderChunks)
        {
            for (var dx = -chunkSet.LoadRadius; dx <= chunkSet.LoadRadius; dx++)
            {
                for (var dy = -chunkSet.LoadRadius; dy <= chunkSet.LoadRadius; dy++)
                {
                    desiredChunks.Add(new Vector2i(center.X + dx, center.Y + dy));
                }
            }
        }

        // 1. Прогружаем недостающие чанки
        foreach (var coord in desiredChunks)
        {
            if (maze.LoadedChunks.Contains(coord))
                continue;

            EnsureChunkLoaded(mapUid, maze, grid, chunkSet, coord);
        }

        // 2. Выгружаем нетронутые чанки, которые вышли за UnloadRadius от всех игроков
        var toUnload = new List<Vector2i>();
        foreach (var loadedCoord in maze.LoadedChunks)
        {
            if (maze.ModifiedChunks.Contains(loadedCoord))
                continue;

            var keepLoaded = false;
            foreach (var center in loaderChunks)
            {
                if (Math.Abs(loadedCoord.X - center.X) <= chunkSet.UnloadRadius &&
                    Math.Abs(loadedCoord.Y - center.Y) <= chunkSet.UnloadRadius)
                {
                    keepLoaded = true;
                    break;
                }
            }

            if (!keepLoaded)
                toUnload.Add(loadedCoord);
        }

        foreach (var coord in toUnload)
        {
            UnloadChunk(maze, grid, chunkSet, coord);
        }
    }

    private void EnsureChunkLoaded(
        EntityUid mapUid,
        InfiniteMazeComponent maze,
        MapGridComponent grid,
        MazeChunkSetPrototype chunkSet,
        Vector2i chunkCoord)
    {
        var resolved = ResolveChunkAt(maze, chunkSet, chunkCoord);
        if (!_prototype.TryIndex(resolved.RoomId, out var roomProto))
            return;

        var chunkSize = chunkSet.ChunkSize;
        var origin = new Vector2i(chunkCoord.X * chunkSize, chunkCoord.Y * chunkSize);
        var rotation = new Angle(resolved.RotationSteps * (Math.PI / 2.0));

        // Матрица трансформации точно повторяет DungeonSystem.SpawnRoom(origin, ...)
        var originTransform = Matrix3Helpers.CreateTranslation(origin.X, origin.Y);
        var roomTransform = Matrix3Helpers.CreateTransform((Vector2) roomProto.Size / 2f, rotation);
        var finalTransform = Matrix3x2.Multiply(roomTransform, originTransform);

        maze.IsSpawningChunk = true;
        try
        {
            _dungeon.SpawnRoom(maze.GridUid, grid, finalTransform, roomProto, reservedTiles: null, clearExisting: true);
        }
        finally
        {
            maze.IsSpawningChunk = false;
        }

        maze.LoadedChunks.Add(chunkCoord);
    }

    private void UnloadChunk(
        InfiniteMazeComponent maze,
        MapGridComponent grid,
        MazeChunkSetPrototype chunkSet,
        Vector2i chunkCoord)
    {
        var chunkSize = chunkSet.ChunkSize;
        var minTile = new Vector2i(chunkCoord.X * chunkSize, chunkCoord.Y * chunkSize);
        var maxTile = minTile + new Vector2i(chunkSize, chunkSize);

        // 1. Удаляем все сущности в границах чанка (кроме игроков и самой карты/грида)
        var bounds = new Box2(minTile, maxTile);
        var entities = _lookup.GetEntitiesIntersecting(maze.GridUid, bounds, LookupFlags.Uncontained);
        foreach (var ent in entities)
        {
            if (ent == maze.GridUid || HasComp<ActorComponent>(ent))
                continue;

            QueueDel(ent);
        }

        // 2. Удаляем декали в границах чанка
        if (TryComp<DecalGridComponent>(maze.GridUid, out var decalGrid))
        {
            foreach (var (decalUid, _) in _decals.GetDecalsIntersecting(maze.GridUid, bounds, decalGrid))
            {
                _decals.RemoveDecal(maze.GridUid, decalUid, decalGrid);
            }
        }

        // 3. Очищаем тайлы чанка (Tile.Empty)
        var emptyTiles = new List<(Vector2i, Tile)>(chunkSize * chunkSize);
        for (var x = minTile.X; x < maxTile.X; x++)
        {
            for (var y = minTile.Y; y < maxTile.Y; y++)
            {
                emptyTiles.Add((new Vector2i(x, y), Tile.Empty));
            }
        }

        _maps.SetTiles(maze.GridUid, grid, emptyTiles);
        maze.LoadedChunks.Remove(chunkCoord);
    }

    #endregion

    #region Детерминированный выбор чанка и стыковка выходов

    private ResolvedMazeChunk ResolveChunkAt(
        InfiniteMazeComponent maze,
        MazeChunkSetPrototype chunkSet,
        Vector2i coord)
    {
        if (maze.ResolvedChunks.TryGetValue(coord, out var existing))
            return existing;

        // Проверяем ограничения от уже рассчитанных соседей
        var requiredOpen = DirectionFlag.None;
        var requiredClosed = DirectionFlag.None;

        CheckNeighborConstraint(maze, coord + new Vector2i(0, 1), DirectionFlag.South, DirectionFlag.North, ref requiredOpen, ref requiredClosed);
        CheckNeighborConstraint(maze, coord + new Vector2i(0, -1), DirectionFlag.North, DirectionFlag.South, ref requiredOpen, ref requiredClosed);
        CheckNeighborConstraint(maze, coord + new Vector2i(1, 0), DirectionFlag.West, DirectionFlag.East, ref requiredOpen, ref requiredClosed);
        CheckNeighborConstraint(maze, coord + new Vector2i(-1, 0), DirectionFlag.East, DirectionFlag.West, ref requiredOpen, ref requiredClosed);

        var mustHaveAnyExit = coord == Vector2i.Zero;

        // Определяем, является ли эта координата особой точкой по сетке
        var isSpecial = chunkSet.SpecialChunks.Count > 0 && IsSpecialChunkCoord(maze.Seed, coord, chunkSet);
        var activePool = isSpecial ? chunkSet.SpecialChunks : chunkSet.Chunks;

        var candidates = new List<(ResolvedMazeChunk Chunk, float Weight)>();
        var totalWeight = 0f;

        foreach (var entry in activePool)
        {
            var maxRotations = entry.AllowRotate ? 4 : 1;
            for (var rot = 0; rot < maxRotations; rot++)
            {
                var rotatedOpenings = RotateDirectionFlag(entry.Openings, rot);

                if (mustHaveAnyExit && rotatedOpenings == DirectionFlag.None)
                    continue;

                if ((rotatedOpenings & requiredOpen) != requiredOpen)
                    continue;

                if ((rotatedOpenings & requiredClosed) != DirectionFlag.None)
                    continue;

                var candidate = new ResolvedMazeChunk(entry.Room, rotatedOpenings, rot);
                candidates.Add((candidate, entry.Weight));
                totalWeight += entry.Weight;
            }
        }

        // Если для особого чанка не нашлось идеального стыка — откатываемся к обычным коридорам, чтобы не сломать геометрию лабиринта
        if (candidates.Count == 0 && isSpecial)
        {
            foreach (var entry in chunkSet.Chunks)
            {
                var maxRotations = entry.AllowRotate ? 4 : 1;
                for (var rot = 0; rot < maxRotations; rot++)
                {
                    var rotatedOpenings = RotateDirectionFlag(entry.Openings, rot);
                    if ((rotatedOpenings & requiredOpen) != requiredOpen)
                        continue;

                    if ((rotatedOpenings & requiredClosed) != DirectionFlag.None)
                        continue;

                    var candidate = new ResolvedMazeChunk(entry.Room, rotatedOpenings, rot);
                    candidates.Add((candidate, entry.Weight));
                    totalWeight += entry.Weight;
                }
            }
        }


        // Крайний фоллбэк: берём первый чанк из списка
        if (candidates.Count == 0)
        {
            var fallback = chunkSet.Chunks[0];
            var resolvedFallback = new ResolvedMazeChunk(fallback.Room, fallback.Openings, 0);
            maze.ResolvedChunks[coord] = resolvedFallback;
            return resolvedFallback;
        }

        // Детерминированный RNG от (Seed, X, Y)
        var chunkSeed = HashCode.Combine(maze.Seed, coord.X, coord.Y);
        var rng = new Random(chunkSeed);
        var roll = rng.NextFloat(0f, totalWeight);

        var chosen = candidates[^1].Chunk;
        var cumulative = 0f;
        foreach (var (chunk, weight) in candidates)
        {
            cumulative += weight;
            if (roll <= cumulative)
            {
                chosen = chunk;
                break;
            }
        }

        maze.ResolvedChunks[coord] = chosen;
        return chosen;
    }

    private static void CheckNeighborConstraint(
        InfiniteMazeComponent maze,
        Vector2i neighborCoord,
        DirectionFlag neighborSideFacingUs,
        DirectionFlag ourSideFacingNeighbor,
        ref DirectionFlag requiredOpen,
        ref DirectionFlag requiredClosed)
    {
        if (!maze.ResolvedChunks.TryGetValue(neighborCoord, out var neighbor))
            return;

        if ((neighbor.Openings & neighborSideFacingUs) != 0)
            requiredOpen |= ourSideFacingNeighbor;
        else
            requiredClosed |= ourSideFacingNeighbor;
    }

    /// <summary>
    /// Поворачивает битовую маску сторон света против часовой стрелки на rotSteps * 90° (стандарт для Angle в RobustToolbox).
    /// </summary>
    private static DirectionFlag RotateDirectionFlag(DirectionFlag flags, int rotSteps)
    {
        var result = flags;
        for (var i = 0; i < (rotSteps & 3); i++)
        {
            var next = DirectionFlag.None;
            if ((result & DirectionFlag.East) != 0) next |= DirectionFlag.North;
            if ((result & DirectionFlag.North) != 0) next |= DirectionFlag.West;
            if ((result & DirectionFlag.West) != 0) next |= DirectionFlag.South;
            if ((result & DirectionFlag.South) != 0) next |= DirectionFlag.East;
            result = next;
        }

        return result;
    }

    #endregion

    #region Фиксация изменений игроков в чанке

    private void OnInteractHand(InteractHandEvent ev)
    {
        if (HasComp<ActorComponent>(ev.User))
            MarkModifiedAtEntity(ev.Target);
    }

    private void OnInteractUsing(InteractUsingEvent ev)
    {
        if (HasComp<ActorComponent>(ev.User))
            MarkModifiedAtEntity(ev.Target);
    }

    private void OnHandChanged(DidEquipHandEvent ev)
    {
        if (HasComp<ActorComponent>(ev.User))
            MarkModifiedAtEntity(ev.User);
    }

    private void OnHandChanged(DidUnequipHandEvent ev)
    {
        if (HasComp<ActorComponent>(ev.User))
            MarkModifiedAtEntity(ev.User);
    }

    private void OnDamageChanged(DamageChangedEvent ev)
    {
        if (ev.Origin != null && HasComp<ActorComponent>(ev.Origin.Value))
            MarkModifiedAtEntity(ev.Entity);
    }

    private void OnEntitySpawning(EntitySpawningEvent ev)
    {
        // Если сущность спавнится не самим генератором чанков (например, игрок поставил стену, выкинул предмет или выстрелил)
        if (!ev.Coordinates.IsValid(EntityManager))
            return;

        var mapId = _transform.GetMapId(ev.Coordinates);
        if (!_maps.MapExists(mapId))
            return;

        var mapUid = _maps.GetMapOrInvalid(mapId);
        if (!TryComp<InfiniteMazeComponent>(mapUid, out var maze) || maze.IsSpawningChunk)
            return;

        if (!_prototype.TryIndex(maze.ChunkSet, out var chunkSet))
            return;

        var localPos = _transform.GetInvWorldMatrix(maze.GridUid).Transform(_transform.ToMapCoordinates(ev.Coordinates).Position);
        var chunkCoord = new Vector2i(
            (int) MathF.Floor(localPos.X / chunkSet.ChunkSize),
            (int) MathF.Floor(localPos.Y / chunkSet.ChunkSize));

        if (maze.LoadedChunks.Contains(chunkCoord))
            maze.ModifiedChunks.Add(chunkCoord);
    }

    private void MarkModifiedAtEntity(EntityUid target)
    {
        if (!Exists(target))
            return;

        var xform = Transform(target);
        if (xform.GridUid == null)
            return;

        var mapUid = _maps.GetMapOrInvalid(xform.MapID);
        if (!TryComp<InfiniteMazeComponent>(mapUid, out var maze) || maze.IsSpawningChunk)
            return;

        if (xform.GridUid != maze.GridUid)
            return;

        if (!_prototype.TryIndex(maze.ChunkSet, out var chunkSet))
            return;

        var localPos = _transform.GetInvWorldMatrix(maze.GridUid).Transform(_transform.GetWorldPosition(xform));
        var chunkCoord = new Vector2i(
            (int) MathF.Floor(localPos.X / chunkSet.ChunkSize),
            (int) MathF.Floor(localPos.Y / chunkSet.ChunkSize));

        if (maze.LoadedChunks.Contains(chunkCoord))
            maze.ModifiedChunks.Add(chunkCoord);
    }

    #endregion
}