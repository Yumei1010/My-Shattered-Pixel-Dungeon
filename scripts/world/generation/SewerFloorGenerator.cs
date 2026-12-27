/*
 * Inspired by Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/SewerLevel.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/RegularLevel.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/painters/SewerPainter.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.world.generation;

/// <summary>
/// 无 Godot 依赖的确定性下水道楼层生成器（M1-06）：
/// 第 1–4 层使用区域布局和 Painter，第 5 层使用 Boss 竞技场，后续区域暂用旧布局。
/// </summary>
public static partial class SewerFloorGenerator
{
    public const int DefaultWidth = 32;
    public const int DefaultHeight = 32;

    /// <summary>从布局抽样前的楼层随机流生成地形。调用方负责楼层种子和楼层特性的选择。</summary>
    public static PaintedSewerFloor GenerateTerrain(IRandomStream floorRandom, SewerPaintOptions options,
        int maxAttempts = 256, CancellationToken cancellationToken = default,
        ImmutableArray<SewerRoomSpec> sideRooms = default)
    {
        ArgumentNullException.ThrowIfNull(floorRandom);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        var factory = new SewerRoomFactory(options.Depth, options.Feeling == SewerFeeling.Large, sideRooms);
        var result = SewerLayoutBuilder.Build(floorRandom, factory.Create, maxAttempts, cancellationToken);
        if (result.Layout is not { } layout)
            throw new InvalidOperationException(
                $"Unable to build a {result.Kind} layout for depth {options.Depth} after {result.Attempts} attempts.");
        cancellationToken.ThrowIfCancellationRequested();
        return SewerPainter.PaintFloor(layout, floorRandom, options);
    }

    /// <summary>按原版 SewerBossLevel 规则生成第 5 层 Boss 竞技场地形与房内标记。</summary>
    public static PaintedSewerFloor GenerateBossTerrain(IRandomStream floorRandom, SewerPaintOptions? options = null,
        int maxAttempts = 256, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(floorRandom);
        var paintOptions = options ?? new SewerPaintOptions(Depth: 5);
        if (paintOptions.Depth != 5)
            throw new ArgumentOutOfRangeException(nameof(options), "SewerBossLevel requires Depth == 5.");
        paintOptions.Validate(allowBossDepth: true);

        var result = SewerLayoutBuilder.Build(
            floorRandom,
            SewerRoomFactory.CreateBossRooms,
            SewerLayoutOptions.SewerBoss,
            maxAttempts,
            cancellationToken);
        if (result.Layout is not { } layout)
            throw new InvalidOperationException(
                $"Unable to build a SewerBoss FigureEight layout after {result.Attempts} attempts.");
        cancellationToken.ThrowIfCancellationRequested();
        var painted = SewerPainter.PaintFloor(layout, floorRandom, paintOptions);
        cancellationToken.ThrowIfCancellationRequested();
        return painted;
    }

    public static SewerFloorData Generate(long rootSeed, int depth, RuleRandomContext? randomContext = null)
    {
        if (depth < 1 || depth > 30)
            throw new ArgumentOutOfRangeException(nameof(depth), depth, "Depth must be in [1, 30].");

        var context = randomContext ?? new RuleRandomContext(rootSeed);
        if (depth <= 5)
        {
            // 房内取奖影响后续牌组。单层预览需要重放先前成功的楼层。
            SewerGenerationState? previous = null;
            for (int d = 1; d < depth; d++)
                previous = GenerateNext(rootSeed, d, previous, context).Generation;
            return GenerateNext(rootSeed, depth, previous, context);
        }
        var floorSeed = FloorSeedRules.ForFloor(rootSeed, FloorId.Create(depth));
        var size = new GridSize(DefaultWidth, DefaultHeight);

        using (context.PushSeed(floorSeed))
        {
            IRandomStream rng = context;
            var terrain = new TerrainType[size.Length];
            Array.Fill(terrain, TerrainType.Wall);

            var rooms = PlaceRooms(size, rng);
            CarveRooms(size, terrain, rooms);
            ConnectRooms(size, terrain, rooms, rng);
            PaintWaterAndGrass(size, terrain, rooms, rng);
            PaintDecorations(size, terrain, rng);

            var entranceRoom = rooms[0];
            var exitRoom = rooms[1];
            var entranceCell = size.PointToCell(entranceRoom.Center);
            var exitCell = size.PointToCell(exitRoom.Center);
            terrain[entranceCell] = TerrainType.Entrance;
            terrain[exitCell] = TerrainType.Exit;

            // 保底连通校验：若极端拓扑导致未连通，直接挖掘保底通道并补门。
            EnsureEntranceToExitConnected(size, terrain, entranceCell, exitCell);

            // 生成确定性瓦片变体噪声表（0..99），与 DungeonTileSheet.setupVariance 语义一致。
            var variance = new byte[size.Length];
            for (var i = 0; i < variance.Length; i++)
                variance[i] = (byte)rng.NextInt(100);

            var traps = PlaceTraps(size, terrain, rooms, entranceCell, exitCell, depth, rng);
            var mobSpawns = GenerateMobSpawns(size, terrain, rooms, entranceCell, exitCell, depth, rng);
            var groundItems = GenerateGroundItems(size, terrain, rooms, entranceCell, exitCell, mobSpawns, depth, rng);

            return new SewerFloorData(
                depth,
                floorSeed,
                size,
                [.. terrain],
                [.. variance],
                entranceCell,
                exitCell,
                [.. rooms],
                [.. mobSpawns],
                [.. groundItems],
                [.. traps],
                IsBossFloor: false);
        }
    }

    internal static IEnumerable<SewerGenerationState> ReplayPlans(long rootSeed, int throughDepth, RuleRandomContext context,
        IReadOnlyList<FloorTrinkets>? inputs = null) =>
        ReplayFloorPlans(rootSeed, throughDepth, context, inputs).Select(p => p.State);

    internal static IEnumerable<SewerFloorPlan> ReplayFloorPlans(long rootSeed, int throughDepth, RuleRandomContext context,
        IReadOnlyList<FloorTrinkets>? inputs = null)
    {
        SewerGenerationState? previous = null;
        for (int depth = 1; depth <= throughDepth; depth++)
        {
            var plan = FloorCreation.Run<SewerFloorPlan, SewerFloorPlan>(rootSeed, FloorId.Create(depth), context,
                floor => SewerFloorPlan.Prepare(rootSeed, floor, previous, inputs?[depth - 1] ?? default), (_, selected) => selected, 1);
            previous = plan.State;
            yield return plan;
        }
    }

    internal static SewerFloorData GenerateFirst(long rootSeed, RunIdentificationTable labels, string heroClassId, FloorTrinkets trinkets = default) =>
        FloorCreation.Run<SewerFloorPlan, SewerFloorData>(rootSeed, FloorId.Create(1), new RuleRandomContext(rootSeed),
            floor => SewerFloorPlan.PrepareFirst(rootSeed, floor, labels, heroClassId, trinkets), (floor, plan) => TryBuildSewer(rootSeed, floor, plan), 32);

    public static SewerFloorData GenerateNext(long rootSeed, int depth, SewerGenerationState? previous,
        RuleRandomContext? context = null, CancellationToken token = default, FloorTrinkets trinkets = default,
        ulong journalPages = ulong.MaxValue) =>
        GenerateNext(rootSeed, depth, previous, 0, context, token, trinkets,
            laboratoryPage: RegionalLoot.SewerLaboratoryPage(depth, journalPages));

    internal static SewerFloorData GenerateNext(long rootSeed, int depth, SewerGenerationState? previous,
        int allocatedArtifacts, RuleRandomContext? context = null, CancellationToken token = default,
        FloorTrinkets trinkets = default, bool hideEntranceDoors = false, int? laboratoryPage = null) =>
        FloorCreation.Run<SewerFloorPlan, SewerFloorData>(rootSeed, FloorId.Create(depth),
            context ?? new RuleRandomContext(rootSeed), floor => SewerFloorPlan.Prepare(rootSeed, floor, previous, trinkets),
            (floor, plan) => TryBuildSewer(rootSeed, floor, plan, allocatedArtifacts, hideEntranceDoors, laboratoryPage), 32, token);

    private static SewerFloorData? TryBuildSewer(long rootSeed, FloorCreation creation, SewerFloorPlan plan,
        int allocatedArtifacts = 0, bool hideEntranceDoors = false, int? laboratoryPage = null)
    {
        var (id, seed, rng, token) = creation;
        int depth = id.Depth;
        if (depth == 5)
            return TryBuildGooBossFloor(creation, plan.State);

        var stream = (RuleRandomContext)rng;
        long selection = stream.PeekLong();
        var result = plan.BuildLayout(creation);
        var layout = result.Layout!;
        long built = stream.PeekLong();
        token.ThrowIfCancellationRequested();
        var loot = new SewerLoot(rootSeed, plan, rng, allocatedArtifacts);
        var options = new SewerPaintOptions(depth, plan.State.Feeling, hideEntranceDoors,
            TrapRevealChance: .1f * plan.State.Trinkets.Mechanism, Trinkets: plan.State.Trinkets)
            { Loot = loot, LaboratoryPage = laboratoryPage };
        var floor = SewerPainter.PaintFloor(layout, rng, options);
        long painted = stream.PeekLong();
        var finder = new GridPathfinder();
        var map = floor.Base;
        var size = map.Frame.Size;
        var terrain = floor.Terrain.ToArray();
        var traps = new List<TrapSpawnSpec>();
        foreach (var trap in floor.Traps)
        {
            TrapKind kind = trap.Kind switch
            {
                SewerTrapType.Alarm => TrapKind.Alarm,
                SewerTrapType.Burning => TrapKind.Burning,
                SewerTrapType.Ooze => TrapKind.Ooze,
                SewerTrapType.PoisonDart => TrapKind.PoisonDart,
                SewerTrapType.WornDart => TrapKind.WornDart,
                SewerTrapType.Chilling => TrapKind.Chilling,
                SewerTrapType.Shocking => TrapKind.Shocking,
                SewerTrapType.Toxic => TrapKind.Toxic,
                SewerTrapType.Confusion => TrapKind.Confusion,
                SewerTrapType.Flock => TrapKind.Flock,
                SewerTrapType.Summoning => TrapKind.Summoning,
                SewerTrapType.Teleportation => TrapKind.Teleportation,
                SewerTrapType.Gateway => TrapKind.Gateway,
                SewerTrapType.Gripping => TrapKind.Gripping,
                SewerTrapType.Rockfall => TrapKind.Rockfall,
                SewerTrapType.Explosive => TrapKind.Explosive,
                SewerTrapType.ToxicVent => TrapKind.ToxicVent,
                _ => throw new InvalidOperationException($"Unsupported sewer trap {trap.Kind}.")
            };
            traps.Add(new(kind, trap.Cell, trap.Visible, trap.Active));
        }

        var passable = TerrainRules.BuildPassableMask(TerrainRules.BuildFlagMap(terrain));
        if (plan.State.Feeling == SewerFeeling.Secrets)
            for (int i = 0; i < terrain.Length; i++)
                passable[i] |= terrain[i] == TerrainType.SecretDoor;
        else if (hideEntranceDoors)
        {
            // 只为生成阶段的可达性检查打开搜索教学暗门。实际通行和视野仍按暗门处理。
            int entrance = floor.Rooms.Single(r => r.Bounds.Kind == DungeonRoomKind.Entrance).Bounds.Id;
            foreach (var passage in map.Passages)
            {
                if (passage.A != entrance && passage.B != entrance) continue;
                int cell = size.PointToCell(passage.Position);
                passable[cell] |= terrain[cell] == TerrainType.SecretDoor;
            }
        }
        var distances = finder.BuildDistanceMap(size, map.EntranceCell, passable);
        if (distances[map.ExitCell] == GridPathfinder.UnreachableDistance) return null;
        if (!SideRoomsAccessible(floor, terrain, finder)) return null;

        var reserved = floor.Content.Where(c => SewerPlacement.IsActor(c) ||
            c.Kind is RoomContentKind.Plant or RoomContentKind.Bee).Select(c => c.Cell).ToHashSet();
        foreach (var trap in floor.Traps) reserved.Add(trap.Cell);
        for (int i = 0; i < distances.Length; i++)
            if (passable[i] && distances[i] == GridPathfinder.UnreachableDistance) reserved.Add(i);

        var rooms = floor.Rooms.Select(r => r.Bounds).ToList();
        var spawnRooms = rooms.Where(r => r.Kind is DungeonRoomKind.Entrance
            or DungeonRoomKind.Standard or DungeonRoomKind.Exit).ToList();
        var mobs = new List<MobSpawnSpec>();
        var items = new List<GroundItemSpec>();
        var wells = new List<WellSpawnSpec>();
        var plants = new List<PlantSpawnSpec>();
        var heaps = new List<GroundHeapSpec>();
        PopulateRoomEntitiesAndRewards(floor, depth, mobs, items, plants, heaps, wells);
        if (!SpawnPopulation(floor, options, loot, terrain, mobs, reserved, rng)) return null;
        long spawned = stream.PeekLong();
        // 生怪排除所有陷阱，物品允许落在不会破坏物品的隐形陷阱上。
        foreach (var trap in traps)
            if (!trap.Visible && trap.Kind is not (TrapKind.Burning or TrapKind.Chilling or TrapKind.Explosive)
                && distances[trap.Cell] != GridPathfinder.UnreachableDistance) reserved.Remove(trap.Cell);
        reserved.UnionWith(floor.Content.Select(c => c.Cell));
        if (!PlaceLoot(floor, options, loot, terrain, mobs, items, heaps, reserved, rng)) return null;
        var variance = new byte[size.Length];
        var visual = new JavaRandomStream(seed);
        for (int i = 0; i < variance.Length; i++) variance[i] = (byte)visual.NextInt(100);
        if (!AddTrinketRewards(plan, size, terrain, spawnRooms, reserved, mobs, items, heaps, rng,
                map.EntranceCell, map.ExitCell, loot)) return null;
        DungeonRoom? Bounds(SewerRoomStyle style) =>
            floor.Rooms.Where(r => r.Spec.Style == style).Select(r => (DungeonRoom?)r.Bounds).SingleOrDefault();
        return new(depth, seed, size, [.. terrain], [.. variance], map.EntranceCell, map.ExitCell,
            [.. rooms], [.. mobs], [.. items], [.. traps], IsBossFloor: false, [.. plants], [.. heaps], [.. wells],
            plan.State with
            {
                Loot = loot.Capture(),
                LaboratoryPage = Bounds(SewerRoomStyle.Laboratory) != null ? laboratoryPage : null
            },
            Bounds(SewerRoomStyle.WeakFloor), Bounds(SewerRoomStyle.Pit))
        {
            SacrificePrize = floor.Content.SingleOrDefault(c => c.Kind == RoomContentKind.SacrificeAltar).Prize,
            DistantWellCell = floor.Content.Where(c => c.Kind == RoomContentKind.DistantWell)
                .Select(c => (int?)c.Cell).SingleOrDefault(),
            Trace = new(selection, built, painted, spawned, stream.PeekLong(), floor.Rooms, map.Passages, [.. loot.PaintTrace],
                result.Attempts, [.. floor.Content.Where(c => c.Prize != null || c.Kind is RoomContentKind.GoldPile or RoomContentKind.TombGold)
                    .Select(c => c.Cell)])
        };
    }

    // 将 PaintedSewerFloor.Content 落地为真实植物、食人鱼、宝箱、墓碑、拟态怪及房间奖励。
    private static void PopulateRoomEntitiesAndRewards(
        PaintedSewerFloor floor,
        int depth,
        List<MobSpawnSpec> mobs,
        List<GroundItemSpec> items,
        List<PlantSpawnSpec> plants,
        List<GroundHeapSpec> heaps, List<WellSpawnSpec> wells)
    {
        foreach (var slot in floor.Content)
        {
            if (slot.Prize is { } reward)
            {
                var item = reward with { Cell = slot.Cell };
                if (slot.Kind == RoomContentKind.SacrificeAltar) continue;
                if (slot.Kind == RoomContentKind.Bee)
                {
                    mobs.Add(new(MobKind.Bee, slot.Cell, depth));
                    items.Add(item);
                }
                else if (slot.Vault?.Mimic == true)
                    mobs.Add(new(MobKind.Mimic, slot.Cell, depth, HiddenMimic: true, CarriedLoot: [item], Variant: MobVariant.CrystalMimic));
                else if (slot.Kind == RoomContentKind.LooseItem) items.Add(item);
                else if (slot.Kind == RoomContentKind.Mimic)
                    mobs.Add(new(MobKind.Mimic, slot.Cell, depth, HiddenMimic: true, CarriedLoot: [item, slot.Extra!.Value with { Cell = slot.Cell }]));
                else if (slot.Kind == RoomContentKind.AnimatedStatue)
                    mobs.Add(new(MobKind.Statue, slot.Cell, depth, CarriedLoot: slot.Extra is { } armor
                        ? [item, armor with { Cell = slot.Cell }] : [item], IsPassiveNpc: true));
                else
                {
                    var kind = slot.Kind switch
                    {
                        RoomContentKind.Chest => GroundHeapKind.Chest,
                        RoomContentKind.TombPrize => GroundHeapKind.Tomb,
                        RoomContentKind.LockedChest => GroundHeapKind.LockedChest,
                        RoomContentKind.CrystalChest => GroundHeapKind.CrystalChest,
                        RoomContentKind.SkeletonHeap => GroundHeapKind.Skeleton,
                        _ => throw new InvalidOperationException($"Unexpected reward host {slot.Kind}.")
                    };
                    if (kind == GroundHeapKind.Skeleton && item.Cursed) item = item with { CursedKnown = true };
                    int same = heaps.FindIndex(h => h.Cell == slot.Cell && h.Kind == kind);
                    if (same < 0) heaps.Add(new(kind, slot.Cell, [item]));
                    else heaps[same] = heaps[same] with { Items = heaps[same].Items.Add(item) };
                }
                continue;
            }
            PopulateRoomFeature(slot, depth, mobs, items, plants, heaps, wells);
        }
    }

    /// <summary>
    /// 下水道第 5 层 Boss 粘咕（Goo）原版对齐竞技场（SewerBossLevel）：
    /// FigureEightBuilder（以 4 变体 GooBossRoom 为核心枢纽）+ SewerBossEntranceRoom + SewerBossExitRoom + 3 标准房 + 隐藏 RatKingRoom。
    /// </summary>
    private static SewerFloorData? TryBuildGooBossFloor(FloorCreation creation, SewerGenerationState state)
    {
        var (_, floorSeed, rng, token) = creation;
        var stream = (RuleRandomContext)rng;
        var shape = SewerLayoutBuilder.Shape.Roll(rng, SewerLayoutKind.FigureEight);
        var input = SewerRoomFactory.CreateBossRooms(rng);
        long selection = stream.PeekLong();
        var layout = SewerLayoutBuilder.BuildSelected(rng, shape, input, SewerLayoutOptions.SewerBoss, 256, token);
        if (layout.Layout is null) throw new InvalidOperationException("Sewer boss layout attempts exhausted.");
        long built = stream.PeekLong();
        var floor = SewerPainter.PaintFloor(layout.Layout, rng, new(5));
        long painted = stream.PeekLong();
        var map = floor.Base;
        var size = map.Frame.Size;
        var terrain = floor.Terrain;

        var gooContent = floor.Content.Single(c => c.Kind == RoomContentKind.GooBoss);
        var king = floor.Content.Single(c => c.Kind == RoomContentKind.RatKing);
        var finder = new GridPathfinder();

        // 校验从入口可步行到达粘咕厅及锁定出口门前（出口本身在击败粘咕前为 LockedExit 实体墙）。
        var passable = TerrainRules.BuildPassableMask(TerrainRules.BuildFlagMap(size, terrain.AsSpan()));
        var distances = finder.BuildDistanceMap(size, map.EntranceCell, passable);
        var exitFront = map.ExitCell + size.Width;
        if (distances[gooContent.Cell] == GridPathfinder.UnreachableDistance
            || !size.ContainsCell(exitFront)
            || distances[exitFront] == GridPathfinder.UnreachableDistance)
            return null;

        // 无跨局遗物时，createItems 仍抽取一次 Bones 子流种子。显示变体独立从楼层种子起算。
        _ = rng.NextLong();
        var visual = new JavaRandomStream(floorSeed);
        var variance = new byte[size.Length];
        for (var i = 0; i < variance.Length; i++)
            variance[i] = (byte)visual.NextInt(100);

        var rooms = floor.Rooms.Select(r => r.Bounds);
        var gold = floor.Content.Where(c => c.Kind == RoomContentKind.RatKingGold)
            .Select(c => new GroundItemSpec(GroundItemKind.Gold, c.Amount, c.Cell, ItemDefinitionId.Gold));

        return new SewerFloorData(
            5,
            floorSeed,
            size,
            terrain,
            [.. variance],
            map.EntranceCell,
            map.ExitCell,
            [.. rooms],
            [new(MobKind.Goo, gooContent.Cell), new(MobKind.RatKing, king.Cell, DepthScale: 5, IsPassiveNpc: true)],
            [.. gold],
            [],
            IsBossFloor: true, Generation: state)
        {
            Trace = new(selection, built, painted, painted, stream.PeekLong(), floor.Rooms, map.Passages)
        };
    }

    private static List<DungeonRoom> PlaceRooms(GridSize size, IRandomStream rng)
    {
        var rooms = new List<DungeonRoom>(10);
        var targetRoomCount = rng.NextInt(7, 10); // 7..9 间（入口 + 出口 + 4..6 标准/特色房 + 可选暗室）

        // 先按对角象限放置入口房与出口房，保证动线拉长。
        var flipX = rng.NextInt(2) == 0;
        var flipY = rng.NextInt(2) == 0;

        var entW = rng.NextInt(6, 8);
        var entH = rng.NextInt(6, 8);
        var entLeft = flipX ? rng.NextInt(2, 6) : rng.NextInt(size.Width - entW - 5, size.Width - entW - 2);
        var entTop = flipY ? rng.NextInt(2, 6) : rng.NextInt(size.Height - entH - 5, size.Height - entH - 2);
        rooms.Add(DungeonRoom.FromSize(0, DungeonRoomKind.Entrance, entLeft, entTop, entW, entH));

        var extW = rng.NextInt(6, 8);
        var extH = rng.NextInt(6, 8);
        var extLeft = flipX ? rng.NextInt(size.Width - extW - 5, size.Width - extW - 2) : rng.NextInt(2, 6);
        var extTop = flipY ? rng.NextInt(size.Height - extH - 5, size.Height - extH - 2) : rng.NextInt(2, 6);
        rooms.Add(DungeonRoom.FromSize(1, DungeonRoomKind.Exit, extLeft, extTop, extW, extH));

        var attempts = 0;
        while (rooms.Count < targetRoomCount && attempts < 240)
        {
            attempts++;
            var isSecret = rooms.Count == targetRoomCount - 1 && rooms.Count >= 6;
            var w = isSecret ? rng.NextInt(5, 7) : rng.NextInt(5, 10);
            var h = isSecret ? rng.NextInt(5, 7) : rng.NextInt(5, 10);
            var left = rng.NextInt(1, size.Width - w - 1);
            var top = rng.NextInt(1, size.Height - h - 1);

            var kind = isSecret
                ? DungeonRoomKind.SecretCache
                : rng.NextInt(10) switch
                {
                    < 3 => DungeonRoomKind.WaterPool,
                    < 5 => DungeonRoomKind.Overgrown,
                    _ => DungeonRoomKind.Standard
                };

            var candidate = DungeonRoom.FromSize(rooms.Count, kind, left, top, w, h);
            var overlaps = false;
            foreach (var existing in rooms)
            {
                if (candidate.Overlaps(existing, padding: 1))
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
                rooms.Add(candidate);
        }

        return rooms;
    }

    private static void CarveRooms(GridSize size, TerrainType[] terrain, List<DungeonRoom> rooms)
    {
        foreach (var room in rooms)
        {
            var fill = room.Kind == DungeonRoomKind.SecretCache ? TerrainType.EmptySp : TerrainType.Empty;
            for (var y = room.InnerTop; y <= room.InnerBottom; y++)
            {
                for (var x = room.InnerLeft; x <= room.InnerRight; x++)
                    terrain[size.PointToCell(x, y)] = fill;
            }
        }
    }

    private static void ConnectRooms(GridSize size, TerrainType[] terrain, List<DungeonRoom> rooms, IRandomStream rng)
    {
        var mainRooms = rooms.Where(r => r.Kind != DungeonRoomKind.SecretCache).ToList();
        var secretRoom = rooms.FirstOrDefault(r => r.Kind == DungeonRoomKind.SecretCache);

        // 按顺时针极角排成环，贴近原版 LoopBuilder 环形探索感。
        var centerX = size.Width * 0.5;
        var centerY = size.Height * 0.5;
        mainRooms.Sort((a, b) =>
        {
            var angA = Math.Atan2(a.Center.Y - centerY, a.Center.X - centerX);
            var angB = Math.Atan2(b.Center.Y - centerY, b.Center.X - centerX);
            return angA.CompareTo(angB);
        });

        for (var i = 0; i < mainRooms.Count; i++)
        {
            var from = mainRooms[i];
            var to = mainRooms[(i + 1) % mainRooms.Count];
            CarveCorridor(size, terrain, from, to, rng, placeSecretDoor: false);
        }

        // 额外增加 1 条跨环捷径，让绕路伏击更像原版。
        if (mainRooms.Count >= 5)
        {
            var a = mainRooms[0];
            var b = mainRooms[mainRooms.Count / 2];
            CarveCorridor(size, terrain, a, b, rng, placeSecretDoor: false);
        }

        // 若存在暗室，仅连接最近的一间普通房并在暗室门槛放暗门。
        if (secretRoom.Width > 0)
        {
            var nearest = mainRooms
                .OrderBy(r => Math.Abs(r.Center.X - secretRoom.Center.X) + Math.Abs(r.Center.Y - secretRoom.Center.Y))
                .First();
            CarveCorridor(size, terrain, nearest, secretRoom, rng, placeSecretDoor: true);
        }

        // 统一清理不合法的悬空门（门必须位于水平或垂直墙夹缝中）。
        SanitizeDoors(size, terrain);
    }

    private static void CarveCorridor(
        GridSize size,
        TerrainType[] terrain,
        DungeonRoom from,
        DungeonRoom to,
        IRandomStream rng,
        bool placeSecretDoor)
    {
        var x = from.Center.X;
        var y = from.Center.Y;
        var tx = to.Center.X;
        var ty = to.Center.Y;
        var horizontalFirst = rng.NextInt(2) == 0;
        var pathCells = new List<GridPoint>(64);

        if (horizontalFirst)
        {
            WalkAxis(ref x, y, tx, isX: true, pathCells);
            WalkAxis(ref y, x, ty, isX: false, pathCells);
        }
        else
        {
            WalkAxis(ref y, x, ty, isX: false, pathCells);
            WalkAxis(ref x, y, tx, isX: true, pathCells);
        }

        var prevWasWall = false;
        foreach (var pt in pathCells)
        {
            if (pt.X <= 0 || pt.X >= size.Width - 1 || pt.Y <= 0 || pt.Y >= size.Height - 1)
                continue;

            var idx = size.PointToCell(pt);
            var isWall = terrain[idx] == TerrainType.Wall;
            var insideTargetRoom = to.ContainsInterior(pt.X, pt.Y);
            var insideFromRoom = from.ContainsInterior(pt.X, pt.Y);

            if (isWall)
            {
                var touchesFromBorder = IsRoomBorderCell(from, pt);
                var touchesToBorder = IsRoomBorderCell(to, pt);
                if (touchesToBorder && placeSecretDoor)
                {
                    terrain[idx] = TerrainType.SecretDoor;
                }
                else if ((touchesFromBorder || touchesToBorder) && !prevWasWall)
                {
                    terrain[idx] = TerrainType.Door;
                }
                else
                {
                    terrain[idx] = TerrainType.Empty;
                }

                prevWasWall = true;
            }
            else
            {
                if (!insideFromRoom && !insideTargetRoom && terrain[idx] == TerrainType.SecretDoor && !placeSecretDoor)
                    terrain[idx] = TerrainType.Door;
                prevWasWall = false;
            }
        }
    }

    private static void WalkAxis(ref int moving, int fixedCoord, int target, bool isX, List<GridPoint> output)
    {
        var step = target >= moving ? 1 : -1;
        while (moving != target)
        {
            moving += step;
            output.Add(isX ? new GridPoint(moving, fixedCoord) : new GridPoint(fixedCoord, moving));
        }
    }

    private static bool IsRoomBorderCell(DungeonRoom room, GridPoint pt)
    {
        var onVerticalWall = (pt.X == room.Left || pt.X == room.Right) && pt.Y >= room.InnerTop && pt.Y <= room.InnerBottom;
        var onHorizontalWall = (pt.Y == room.Top || pt.Y == room.Bottom) && pt.X >= room.InnerLeft && pt.X <= room.InnerRight;
        return onVerticalWall || onHorizontalWall;
    }

    private static void SanitizeDoors(GridSize size, TerrainType[] terrain)
    {
        for (var y = 1; y < size.Height - 1; y++)
        {
            for (var x = 1; x < size.Width - 1; x++)
            {
                var idx = size.PointToCell(x, y);
                if (terrain[idx] is not (TerrainType.Door or TerrainType.SecretDoor))
                    continue;

                var leftWall = IsWallLike(terrain[size.PointToCell(x - 1, y)]);
                var rightWall = IsWallLike(terrain[size.PointToCell(x + 1, y)]);
                var upWall = IsWallLike(terrain[size.PointToCell(x, y - 1)]);
                var downWall = IsWallLike(terrain[size.PointToCell(x, y + 1)]);

                var validHorizontal = leftWall && rightWall && !upWall && !downWall;
                var validVertical = upWall && downWall && !leftWall && !rightWall;
                if (!validHorizontal && !validVertical)
                    terrain[idx] = TerrainType.Empty;
            }
        }
    }

    private static void PaintWaterAndGrass(GridSize size, TerrainType[] terrain, List<DungeonRoom> rooms, IRandomStream rng)
    {
        // 细胞自动机生成平滑下水道积水斑块（约 30%）与高草/短草丛（约 18%）。
        var waterMask = GeneratePatchMask(size, fillProbability: 0.34f, smoothingSteps: 3, rng);
        var grassMask = GeneratePatchMask(size, fillProbability: 0.24f, smoothingSteps: 2, rng);

        foreach (var room in rooms)
        {
            if (room.Kind == DungeonRoomKind.SecretCache)
                continue;

            for (var y = room.InnerTop; y <= room.InnerBottom; y++)
            {
                for (var x = room.InnerLeft; x <= room.InnerRight; x++)
                {
                    var idx = size.PointToCell(x, y);
                    if (terrain[idx] != TerrainType.Empty)
                        continue;

                    if (room.Kind == DungeonRoomKind.WaterPool)
                    {
                        var onRim = x == room.InnerLeft || x == room.InnerRight || y == room.InnerTop || y == room.InnerBottom;
                        if (!onRim || rng.NextInt(3) == 0)
                            terrain[idx] = TerrainType.Water;
                    }
                    else if (room.Kind == DungeonRoomKind.Overgrown)
                    {
                        var roll = rng.NextInt(10);
                        terrain[idx] = roll < 5 ? TerrainType.HighGrass : (roll < 8 ? TerrainType.Grass : TerrainType.Empty);
                    }
                    else if (waterMask[idx])
                    {
                        terrain[idx] = TerrainType.Water;
                    }
                    else if (grassMask[idx])
                    {
                        terrain[idx] = rng.NextInt(10) < 6 ? TerrainType.HighGrass : TerrainType.Grass;
                    }
                }
            }
        }
    }

    private static bool[] GeneratePatchMask(GridSize size, float fillProbability, int smoothingSteps, IRandomStream rng)
    {
        var current = new bool[size.Length];
        var next = new bool[size.Length];
        for (var i = 0; i < current.Length; i++)
            current[i] = rng.NextFloat() < fillProbability;

        for (var step = 0; step < smoothingSteps; step++)
        {
            for (var y = 1; y < size.Height - 1; y++)
            {
                for (var x = 1; x < size.Width - 1; x++)
                {
                    var neighbors = 0;
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            if (current[size.PointToCell(x + dx, y + dy)])
                                neighbors++;
                        }
                    }

                    next[size.PointToCell(x, y)] = neighbors >= 5;
                }
            }

            (current, next) = (next, current);
        }

        return current;
    }

    private static void PaintDecorations(GridSize size, TerrainType[] terrain, IRandomStream rng)
    {
        for (var y = 1; y < size.Height - 1; y++)
        {
            for (var x = 1; x < size.Width - 1; x++)
            {
                var idx = size.PointToCell(x, y);
                if (terrain[idx] == TerrainType.Wall && !IsWallLike(terrain[size.PointToCell(x, y + 1)]) && rng.NextInt(10) == 0)
                {
                    terrain[idx] = TerrainType.WallDeco;
                }
                else if (terrain[idx] == TerrainType.Empty && rng.NextInt(14) == 0)
                {
                    terrain[idx] = TerrainType.EmptyDeco;
                }
            }
        }
    }

    private static void EnsureEntranceToExitConnected(GridSize size, TerrainType[] terrain, int entranceCell, int exitCell)
    {
        var flags = TerrainRules.BuildFlagMap(terrain);
        var passable = TerrainRules.BuildPassableMask(flags);
        var pathfinder = new GridPathfinder();
        if (pathfinder.FindPath(size, entranceCell, exitCell, passable).Status == PathStatus.Found)
            return;

        var start = size.CellToPoint(entranceCell);
        var end = size.CellToPoint(exitCell);
        var x = start.X;
        var y = start.Y;
        while (x != end.X)
        {
            x += end.X > x ? 1 : -1;
            var idx = size.PointToCell(x, y);
            if (terrain[idx] is TerrainType.Wall or TerrainType.WallDeco or TerrainType.SecretDoor)
                terrain[idx] = TerrainType.Empty;
        }
        while (y != end.Y)
        {
            y += end.Y > y ? 1 : -1;
            var idx = size.PointToCell(x, y);
            if (terrain[idx] is TerrainType.Wall or TerrainType.WallDeco or TerrainType.SecretDoor)
                terrain[idx] = TerrainType.Empty;
        }

        terrain[entranceCell] = TerrainType.Entrance;
        terrain[exitCell] = TerrainType.Exit;
    }

    private static List<MobSpawnSpec> GenerateMobSpawns(
        GridSize size,
        TerrainType[] terrain,
        List<DungeonRoom> rooms,
        int entranceCell,
        int exitCell,
        int depth,
        IRandomStream rng, HashSet<int>? reserved = null)
    {
        var occupied = new HashSet<int> { entranceCell, exitCell };
        if (reserved != null) occupied.UnionWith(reserved);
        var result = new List<MobSpawnSpec>();
        var targetMobs = Math.Clamp(4 + depth, 5, 9);
        var candidateRooms = rooms.Where(r => r.Kind is not (DungeonRoomKind.Entrance or DungeonRoomKind.SecretCache)).ToList();
        if (candidateRooms.Count == 0)
            return result;

        var tries = 0;
        while (result.Count < targetMobs && tries < 120)
        {
            tries++;
            var room = candidateRooms[rng.NextInt(candidateRooms.Count)];
            var x = rng.NextInt(room.InnerLeft, room.InnerRight + 1);
            var y = rng.NextInt(room.InnerTop, room.InnerBottom + 1);
            var cell = size.PointToCell(x, y);

            if (occupied.Contains(cell))
                continue;
            if ((TerrainRules.GetBaseFlags(terrain[cell]) & TerrainFlags.Passable) == 0)
                continue;
            if (terrain[cell] is TerrainType.Door or TerrainType.OpenDoor)
                continue;

            var kind = RollMobKind(depth, rng);
            occupied.Add(cell);
            result.Add(new MobSpawnSpec(kind, cell));
        }

        return result;
    }

    private static MobKind RollMobKind(int depth, IRandomStream rng)
    {
        if (depth <= 1)
            return rng.NextInt(10) < 7 ? MobKind.Rat : MobKind.Snake;
        if (depth == 2)
            return rng.NextInt(10) switch
            {
                < 4 => MobKind.Rat,
                < 7 => MobKind.Snake,
                _ => MobKind.Gnoll
            };
        if (depth == 3)
            return rng.NextInt(10) switch
            {
                < 3 => MobKind.Gnoll,
                < 6 => MobKind.Crab,
                < 8 => MobKind.Swarm,
                _ => MobKind.Snake
            };

        return rng.NextInt(10) switch
        {
            < 4 => MobKind.Crab,
            < 7 => MobKind.Swarm,
            _ => MobKind.Gnoll
        };
    }

    private static List<TrapSpawnSpec> PlaceTraps(
        GridSize size,
        TerrainType[] terrain,
        List<DungeonRoom> rooms,
        int entranceCell,
        int exitCell,
        int depth,
        IRandomStream rng)
    {
        var traps = new List<TrapSpawnSpec>();
        var targetCount = rng.NormalIntRange(2, 3 + depth / 2);
        var candidateRooms = rooms.Where(r => r.Kind != DungeonRoomKind.Entrance && r.Kind != DungeonRoomKind.SecretCache).ToList();
        if (candidateRooms.Count == 0)
            return traps;

        var used = new HashSet<int> { entranceCell, exitCell };
        var pathfinder = new GridPathfinder();

        for (var attempt = 0; attempt < 90 && traps.Count < targetCount; attempt++)
        {
            var room = candidateRooms[rng.NextInt(candidateRooms.Count)];
            if (room.InnerRight - room.InnerLeft < 2 || room.InnerBottom - room.InnerTop < 2)
                continue;

            var x = rng.NextInt(room.InnerLeft + 1, room.InnerRight);
            var y = rng.NextInt(room.InnerTop + 1, room.InnerBottom);
            var cell = size.PointToCell(x, y);
            if (used.Contains(cell) || terrain[cell] != TerrainType.Empty)
                continue;

            // 确认四邻均为开阔平地（avoidsClosedSpaces），避免堵死单格走廊或门口。
            var openOrth = 0;
            ReadOnlySpan<(int Dx, int Dy)> orth = [(1, 0), (-1, 0), (0, 1), (0, -1)];
            foreach (var (dx, dy) in orth)
            {
                var n = size.PointToCell(x + dx, y + dy);
                if (terrain[n] == TerrainType.Empty)
                    openOrth++;
            }
            if (openOrth < 3)
                continue;

            var kind = RollTrapKind(depth, rng);
            var def = TrapCatalog.Get(kind);
            var visible = !def.CanBeHidden || rng.NextInt(3) == 0;
            var prevTerrain = terrain[cell];
            terrain[cell] = visible ? TerrainType.Trap : TerrainType.SecretTrap;

            // 可见陷阱不可阻断入口到出口的安全通路（允许绕开）。
            if (visible)
            {
                var flags = TerrainRules.BuildFlagMap(terrain);
                var passable = TerrainRules.BuildPassableMask(flags, allowAvoid: false);
                if (pathfinder.FindPath(size, entranceCell, exitCell, passable).Status != PathStatus.Found)
                {
                    terrain[cell] = prevTerrain;
                    continue;
                }
            }

            used.Add(cell);
            traps.Add(new TrapSpawnSpec(kind, cell, visible));
        }

        return traps;
    }

    private static TrapKind RollTrapKind(int depth, IRandomStream rng)
    {
        if (depth <= 1)
            return TrapKind.WornDart;

        return rng.NextInt(12) switch
        {
            < 4 => TrapKind.WornDart,
            < 7 => TrapKind.Ooze,
            < 9 => TrapKind.Alarm,
            < 11 => TrapKind.PoisonDart,
            _ => TrapKind.Burning
        };
    }

    private static List<GroundItemSpec> GenerateGroundItems(
        GridSize size,
        TerrainType[] terrain,
        List<DungeonRoom> rooms,
        int entranceCell,
        int exitCell,
        List<MobSpawnSpec> mobSpawns,
        int depth,
        IRandomStream rng)
    {
        var used = new HashSet<int> { entranceCell, exitCell };
        foreach (var mob in mobSpawns)
            used.Add(mob.Cell);

        var items = new List<GroundItemSpec>();

        // 暗室优先投放升级卷轴或治疗药水作为高价值奖励。
        var secretIndex = rooms.FindIndex(r => r.Kind == DungeonRoomKind.SecretCache);
        if (secretIndex >= 0)
        {
            var secretCell = size.PointToCell(rooms[secretIndex].Center);
            if (!used.Contains(secretCell))
            {
                used.Add(secretCell);
                items.Add(new GroundItemSpec(GroundItemKind.HealingPotion, 1, secretCell, ItemDefinitionId.PotionHealing));
            }
        }

        var normalRooms = rooms.Where(r => r.Kind != DungeonRoomKind.SecretCache).ToList();
        TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Ration, 1, ItemDefinitionId.Ration, 0, true, false, rng, items);
        TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.HealingPotion, 1, ItemDefinitionId.PotionHealing, 0, true, false, rng, items);

        // 后续区域仍使用旧装备表。
        var weaponId = RollSewerWeaponId(depth, rng);
        var weaponLevel = rng.NextInt(5) == 0 ? 1 : 0;
        var weaponCursed = rng.NextInt(10) == 0;
        PlaceGear(new(GroundItemKind.Equipment, 1, 0, weaponId, weaponLevel, false, weaponCursed));

        var armorId = depth >= 3 && rng.NextInt(2) == 0 ? ItemDefinitionId.ArmorMail : ItemDefinitionId.ArmorLeather;
        var armorLevel = rng.NextInt(4) == 0 ? 1 : 0;
        var armorCursed = rng.NextInt(10) == 0;
        PlaceGear(new(GroundItemKind.Equipment, 1, 0, armorId, armorLevel, false, armorCursed));

        var missileId = RollSewerMissileId(depth, rng);
        var missileQty = missileId == ItemDefinitionId.Dart ? 2 : rng.NextInt(2, 4);
        PlaceGear(new(GroundItemKind.Equipment, missileQty, 0, missileId));

        void PlaceGear(GroundItemSpec item) =>
            TryPlaceItem(size, terrain, normalRooms, used, item, rng, items);

        // M3-04：每层从完整 12 药剂 / 12 卷轴池额外投放 1 瓶随机未知药剂与 1 张随机未知卷轴（走单局识别表外观）
        var randomPotionId = RollSewerRandomPotionId(rng);
        TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Equipment, 1, randomPotionId, 0, identified: false, false, rng, items);

        var randomScrollId = RollSewerRandomScrollId(rng);
        TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Equipment, 1, randomScrollId, 0, identified: false, false, rng, items);

        // M3-04：奇数层投放 1 根随机法杖，偶数层投放 1 枚随机戒指（沿用原版 +0/+1/+2 等级分布与 30% 诅咒率）
        if (depth % 2 == 1)
        {
            var wandId = ItemCatalog.AllWandIds[rng.NextInt(ItemCatalog.AllWandIds.Count)];
            var wandLvl = RollMagicUpgradeLevel(rng);
            var wandCursed = rng.NextFloat() < 0.3f;
            TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Equipment, 1, wandId, wandLvl, identified: false, wandCursed, rng, items);
        }
        else
        {
            var ringId = ItemCatalog.AllRingIds[rng.NextInt(ItemCatalog.AllRingIds.Count)];
            var ringLvl = RollMagicUpgradeLevel(rng);
            var ringCursed = rng.NextFloat() < 0.3f;
            TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Equipment, 1, ringId, ringLvl, identified: false, ringCursed, rng, items);
        }

        var goldPiles = rng.NextInt(2, 4);
        for (var i = 0; i < goldPiles; i++)
            TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Gold, rng.NextInt(8, 22) + depth * 4, ItemDefinitionId.Gold, 0, true, false, rng, items);
        var dewdrops = rng.NextInt(2, 4);
        for (var i = 0; i < dewdrops; i++)
            TryPlaceItem(size, terrain, normalRooms, used, GroundItemKind.Dewdrop, 1, ItemDefinitionId.Dewdrop, 0, true, false, rng, items);

        return items;
    }

    private static string RollSewerWeaponId(int depth, IRandomStream rng)
    {
        if (depth >= 3 && rng.NextInt(3) == 0)
            return rng.NextInt(2) == 0 ? ItemDefinitionId.Sword : ItemDefinitionId.Mace;

        return rng.NextInt(5) switch
        {
            0 => ItemDefinitionId.Shortsword,
            1 => ItemDefinitionId.HandAxe,
            2 => ItemDefinitionId.Spear,
            3 => ItemDefinitionId.Quarterstaff,
            _ => ItemDefinitionId.Dirk
        };
    }

    private static string RollSewerMissileId(int depth, IRandomStream rng)
    {
        if (depth >= 2 && rng.NextInt(2) == 0)
            return rng.NextInt(2) == 0 ? ItemDefinitionId.FishingSpear : ItemDefinitionId.ThrowingClub;

        return rng.NextInt(4) switch
        {
            0 => ItemDefinitionId.ThrowingKnife,
            1 => ItemDefinitionId.ThrowingSpike,
            2 => ItemDefinitionId.Dart,
            _ => ItemDefinitionId.ThrowingStone
        };
    }

    private static string RollSewerRandomPotionId(IRandomStream rng)
    {
        // 排除力量药剂（每章固定配额），从其余 11 种药剂中确定性抽取
        var idx = rng.NextInt(1, ItemCatalog.AllPotionIds.Count);
        return ItemCatalog.AllPotionIds[idx];
    }

    private static string RollSewerRandomScrollId(IRandomStream rng)
    {
        // 排除升级卷轴（每章固定配额），从其余 11 种卷轴中确定性抽取
        var idx = rng.NextInt(1, ItemCatalog.AllScrollIds.Count);
        return ItemCatalog.AllScrollIds[idx];
    }

    /// <summary>
    /// 对应原版 Wand.random / Ring.random 等级分布：+0 (2/3), +1 (4/15), +2 (1/15)。
    /// </summary>
    private static int RollMagicUpgradeLevel(IRandomStream rng)
    {
        var n = 0;
        if (rng.NextInt(3) == 0)
        {
            n++;
            if (rng.NextInt(5) == 0)
                n++;
        }
        return n;
    }

    private static void TryPlaceItem(
        GridSize size,
        TerrainType[] terrain,
        List<DungeonRoom> rooms,
        HashSet<int> used,
        GroundItemKind kind,
        int quantity,
        string definitionId,
        int level,
        bool identified,
        bool cursed,
        IRandomStream rng,
        List<GroundItemSpec> items) =>
        TryPlaceItem(size, terrain, rooms, used,
            new GroundItemSpec(kind, quantity, 0, definitionId, level, identified, cursed), rng, items);

    private static void TryPlaceItem(GridSize size, TerrainType[] terrain, List<DungeonRoom> rooms,
        HashSet<int> used, GroundItemSpec item, IRandomStream rng, List<GroundItemSpec> items)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var room = rooms[rng.NextInt(rooms.Count)];
            var x = rng.NextInt(room.InnerLeft, room.InnerRight + 1);
            var y = rng.NextInt(room.InnerTop, room.InnerBottom + 1);
            var cell = size.PointToCell(x, y);
            if (used.Contains(cell))
                continue;
            if ((TerrainRules.GetBaseFlags(terrain[cell]) & TerrainFlags.Passable) == 0)
                continue;

            used.Add(cell);
            items.Add(item with { Cell = cell });
            return;
        }
    }

    private static bool IsWallLike(TerrainType t) =>
        t is TerrainType.Wall or TerrainType.WallDeco or TerrainType.SecretDoor or TerrainType.Bookshelf;
}
