// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), RegularLevel.createMobs, MobSpawner, Ghost.spawn.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.visibility;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum SewerEnemy
{
    Rat, Snake, Gnoll, Crab, Swarm, Slime, Thief,
    Albino, GnollExile, HermitCrab, CausticSlime, Bandit
}

public readonly record struct EnemyPlacement(SewerEnemy Kind, int Cell)
{
    public bool ThiefArtifact { get; init; }
}
public readonly record struct PrizeRequest(int Depth, int Cell, string Source, VaultPrize? Vault = null);
public sealed record PrizeResponse(PrizeRequest Request, string DefinitionId, int Quantity = 1);

public sealed record SewerPlacement(PaintedSewerFloor Floor, ImmutableArray<EnemyPlacement> Enemies,
    ImmutableArray<GroundItemSpec> Resources, ImmutableArray<PrizeResponse> Prizes, GhostPlacement? Ghost)
{
    public SewerGenerationState? Generation { get; internal init; }
    public IEnumerable<RoomContent> RoomActors => Floor.Content.Where(IsActor);

    public IEnumerable<int> ActorCells
    {
        get
        {
            foreach (var actor in RoomActors) yield return actor.Cell;
            foreach (var enemy in Enemies) yield return enemy.Cell;
            if (Ghost is not { Completed: false } ghost) yield break;
            yield return ghost.Cell;
            if (ghost.TargetCell is int target) yield return target;
        }
    }

    public IEnumerable<(int Cell, TerrainType Kind)> Obstacles =>
        Floor.Terrain.Select((kind, cell) => (cell, kind)).Where(t => t.kind is TerrainType.LockedDoor
            or TerrainType.CrystalDoor or TerrainType.Barricade or TerrainType.LockedExit or TerrainType.SecretDoor);

    internal static bool IsActor(RoomContent slot) => slot.Kind is C.Piranha or C.PhantomPiranha or C.AnimatedStatue
        or C.Mimic or C.GooBoss or C.RatKing or C.SentryTurret || slot.Vault?.Mimic == true;

    public static SewerPlacement Replay(long seed, int depth, bool ghostSpawned, ImmutableArray<PrizeResponse> responses)
    {
        int index = 0;
        var result = SewerFloorGenerator.GeneratePlacement(seed, depth, ghostSpawned, request =>
            index < responses.Length && responses[index].Request == request
            ? responses[index++]
            : throw new InvalidDataException($"Prize request {index} diverged at {request}."));
        if (index != responses.Length) throw new InvalidDataException($"Unused prize response at {index}.");
        return result;
    }
}

public static partial class SewerFloorGenerator
{
    // 仅向成功的候选请求内容。响应不接触楼层随机流，也不在失败重试间共享占格。
    public static SewerPlacement GeneratePlacement(long seed, int depth, bool ghostSpawned,
        Func<PrizeRequest, PrizeResponse> respond, CancellationToken token = default)
    {
        if (depth is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(depth));
        var context = new RuleRandomContext(seed);
        var previous = ReplayPlans(seed, depth - 1, context).LastOrDefault();
        return PlaceNext(seed, depth, previous, ghostSpawned, respond, token);
    }

    internal static SewerPlacement PlaceNext(long seed, int depth, SewerGenerationState? previous,
        bool ghostSpawned, Func<PrizeRequest, PrizeResponse> respond, CancellationToken token)
    {
        var context = new RuleRandomContext(seed);
        return FloorCreation.Run<SewerFloorPlan, SewerPlacement>(seed, FloorId.Create(depth), context,
            creation => SewerFloorPlan.Prepare(seed, creation, previous),
            (creation, plan) =>
            {
                var options = new SewerPaintOptions(depth, plan.State.Feeling);
                var floor = depth == 5 ? GenerateBossTerrain(context, cancellationToken: token)
                    : SewerPainter.PaintFloor(plan.BuildLayout(creation).Layout!, context, options);
                var result = Place(floor, options, context, ghostSpawned, respond);
                return result is null ? null : result with { Generation = plan.State };
            }, 32, token);
    }

    public static SewerPlacement? Place(PaintedSewerFloor floor, SewerPaintOptions options,
        IRandomStream rng, bool ghostSpawned, Func<PrizeRequest, PrizeResponse> respond)
    {
        options.Validate(allowBossDepth: true);
        int depth = options.Depth;
        var map = floor.Base;
        var size = map.Frame.Size;
        var terrain = floor.Terrain.ToArray();
        var flags = TerrainRules.BuildFlagMap(size, terrain);
        var finder = new GridPathfinder();
        var distances = finder.BuildDistanceMap(size, map.EntranceCell, TerrainRules.BuildPassableMask(flags));
        if (depth == 5)
        {
            int front = map.ExitCell + size.Width;
            if (!size.ContainsCell(front) || distances[front] == GridPathfinder.UnreachableDistance ||
                distances[floor.Content.Single(s => s.Kind == C.GooBoss).Cell] == GridPathfinder.UnreachableDistance)
                return null;
        }
        else if (distances[map.ExitCell] == GridPathfinder.UnreachableDistance ||
                 !SideRoomsAccessible(floor, terrain, finder)) return null;

        var blocked = floor.Content.Where(SewerPlacement.IsActor).Select(s => s.Cell).ToHashSet();
        var enemies = new List<EnemyPlacement>();
        int ghost = -1;
        if (depth is >= 2 and <= 4 && !ghostSpawned && rng.NextInt(5 - depth) == 0)
        {
            var exit = floor.Rooms.Single(r => r.Bounds.Kind == DungeonRoomKind.Exit);
            var open = TerrainRules.BuildOpenSpaceMask(size, flags);
            for (int i = 0; i < 256; i++)
            {
                int cell = PickCell(exit.Bounds, size, rng);
                if (cell == map.ExitCell || !open[cell] || flags[cell].HasFlag(TerrainFlags.Solid)
                    || !blocked.Add(cell)) continue;
                ghost = cell;
                break;
            }
            if (ghost < 0) return null;
        }
        // 幽灵可与陷阱或植物同格，普通怪不可。
        blocked.UnionWith(floor.Traps.Select(t => t.Cell));
        blocked.UnionWith(floor.Content.Where(s => s.Kind is C.Plant or C.SungrassPlant or C.StarflowerPlant)
            .Select(s => s.Cell));
        if (depth < 5 && !PlaceBatch(floor, options, rng, flags, blocked, enemies)) return null;
        foreach (int cell in enemies.Select(e => e.Cell).Append(ghost))
            if (cell >= 0 && terrain[cell] is TerrainType.HighGrass or TerrainType.FurrowedGrass)
                terrain[cell] = TerrainType.Grass;

        blocked.UnionWith(floor.Content.Select(s => s.Cell));
        var resources = new List<GroundItemSpec>();
        if (!TryPlaceFloorBonuses(floor, terrain, distances, blocked, [], resources, rng)) return null;
        var prizes = ImmutableArray.CreateBuilder<PrizeResponse>();
        PrizeResponse Request(PrizeRequest request)
        {
            var response = respond(request);
            if (response is null || response.Request != request || response.Quantity < 1 ||
                string.IsNullOrWhiteSpace(response.DefinitionId))
                throw new InvalidDataException($"Invalid prize response at {request}.");
            prizes.Add(response);
            return response;
        }
        foreach (var slot in floor.Content)
            if (slot.Kind is C.RingPrize or C.TombPrize or C.StudyPrize or C.Potion or C.Scroll or C.Chest
                or C.Mimic or C.LockedChest or C.CrystalChest or C.SkeletonHeap or C.AnimatedStatue
                or C.WeaponOrArmor or C.MissileItem or C.FoodItem or C.SeedPod ||
                slot is { Kind: C.GoldPile, Amount: 0 })
                Request(new(depth, slot.Cell, slot.Kind.ToString(), slot.Vault));
        GhostPlacement? quest = ghost < 0 ? null : new(depth, ghost,
            Request(new(depth, ghost, "GhostArmor")), Request(new(depth, ghost, "GhostWeapon")));
        return new(floor with { Terrain = [.. terrain] }, [.. enemies], [.. resources], prizes.ToImmutable(), quest);
    }

    internal static int PickCell(DungeonRoom room, GridSize size, IRandomStream rng) =>
        size.PointToCell(rng.IntRange(room.InnerLeft, room.InnerRight), rng.IntRange(room.InnerTop, room.InnerBottom));

    internal static void ShufflePlacement<T>(List<T> list, IRandomStream rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    internal static bool Standard(PaintedRoom r) =>
        r.Bounds.Kind is DungeonRoomKind.Standard or DungeonRoomKind.Exit or DungeonRoomKind.Entrance;

    internal static bool AllowsActor(PaintedRoom room, TerrainType terrain, TerrainFlags flags,
        bool checkBridgeTerrain = true) =>
        (flags & (TerrainFlags.Passable | TerrainFlags.Solid)) == TerrainFlags.Passable &&
        !(room.Spec.Style == SewerRoomStyle.Aquarium && terrain == TerrainType.Water) &&
        !(checkBridgeTerrain && room.Spec.Style == SewerRoomStyle.WaterBridge &&
          terrain is TerrainType.Water or TerrainType.EmptySp);

    internal static bool OutsideBridge(PaintedRoom room, int cell, int width) =>
        room.BridgeSpace is not { } bridge || !bridge.ContainsInterior(cell % width, cell / width);

    private static bool PlaceBatch(PaintedSewerFloor floor, SewerPaintOptions options, IRandomStream rng,
        TerrainFlags[] flags, HashSet<int> blocked, List<EnemyPlacement> result)
    {
        int depth = options.Depth;
        int count = depth == 1 ? 8 : 3 + depth + rng.NextInt(3);
        if (options.Feeling == SewerFeeling.Large && depth > 1) count = (int)Math.Ceiling(count * 1.33);
        IEnumerable<PaintedRoom> order = options.Loot == null ? floor.Rooms : floor.Base.PaintOrder.Select(id => floor.Rooms[id]);
        var rooms = order.Where(Standard).SelectMany(r => Enumerable.Repeat(r,
            r.Bounds.Kind == DungeonRoomKind.Entrance ? 1 : 1 + (int)r.Spec.Category)).ToList();
        ShufflePlacement(rooms, rng);
        var map = floor.Base;
        var size = map.Frame.Size;
        var visible = ShadowCaster.CastShadow(size, map.EntranceCell, TerrainRules.BuildLosBlockingMask(flags), 8);
        var walk = flags.Select(f => !f.HasFlag(TerrainFlags.Solid)).ToArray();
        var start = rooms.First(r => r.Bounds.Kind == DungeonRoomKind.Entrance).Bounds;
        for (int y = start.InnerTop; y <= start.InnerBottom; y++)
        for (int x = start.InnerLeft; x <= start.InnerRight; x++)
        {
            int cell = size.PointToCell(x, y);
            walk[cell] |= flags[cell].HasFlag(TerrainFlags.Passable);
        }
        var distance = new GridPathfinder().BuildDistanceMap(size, map.EntranceCell, walk, 8);
        var batch = new List<(SewerEnemy Kind, bool Artifact)>();
        while (batch.Count < count)
        {
            foreach (var kind in Rotation(depth, rng, options.Trinkets.Skull))
            {
                bool artifact = kind is SewerEnemy.Thief or SewerEnemy.Bandit && rng.NextInt(2) == 1;
                rng.NextInt(6); // 无冠军挑战仍抽取
                batch.Add((kind, artifact));
                if (batch.Count == count) break;
            }
        }
        bool TryRoom(PaintedRoom room)
        {
            for (int i = 0; i <= 30; i++)
            {
                int cell = PickCell(room.Bounds, size, rng);
                if (i == 30 || visible[cell] || distance[cell] <= 8 || cell == map.ExitCell ||
                    !OutsideBridge(room, cell, size.Width) || !AllowsActor(room, floor.Terrain[cell], flags[cell]) || !blocked.Add(cell)) continue;
                var enemy = batch[result.Count];
                result.Add(new(enemy.Kind, cell) { ThiefArtifact = enemy.Artifact });
                return true;
            }
            return false;
        }
        // 原版外循环无上限。连续四轮无进展则由 FloorCreation 重建候选。
        for (int n = 0, misses = 0; result.Count < count; n++)
        {
            var room = rooms[n % rooms.Count];
            if (!TryRoom(room))
            {
                if (++misses >= rooms.Count * 4) return false;
                continue;
            }
            misses = 0;
            if (depth > 1 && result.Count < count && rng.NextInt(4) == 0) TryRoom(room);
        }
        return true;
    }

    private static List<SewerEnemy> Rotation(int depth, IRandomStream rng, int skull)
    {
        List<SewerEnemy> cards = depth switch
        {
            1 => [SewerEnemy.Rat, SewerEnemy.Rat, SewerEnemy.Rat, SewerEnemy.Snake],
            2 => [SewerEnemy.Rat, SewerEnemy.Rat, SewerEnemy.Snake, SewerEnemy.Gnoll, SewerEnemy.Gnoll],
            3 => [SewerEnemy.Rat, SewerEnemy.Snake, SewerEnemy.Gnoll, SewerEnemy.Gnoll, SewerEnemy.Gnoll, SewerEnemy.Swarm, SewerEnemy.Crab],
            _ => [SewerEnemy.Gnoll, SewerEnemy.Swarm, SewerEnemy.Crab, SewerEnemy.Crab, SewerEnemy.Slime, SewerEnemy.Slime]
        };
        if (depth == 4 && rng.NextFloat() < .025f) cards.Add(SewerEnemy.Thief);
        for (int i = 0; i < cards.Count; i++)
            if (rng.NextFloat() < .02f * (1 + skull))
                cards[i] = cards[i] switch
                {
                    SewerEnemy.Rat => SewerEnemy.Albino, SewerEnemy.Gnoll => SewerEnemy.GnollExile,
                    SewerEnemy.Crab => SewerEnemy.HermitCrab, SewerEnemy.Slime => SewerEnemy.CausticSlime,
                    SewerEnemy.Thief => SewerEnemy.Bandit, _ => cards[i]
                };
        ShufflePlacement(cards, rng);
        return cards;
    }
}
