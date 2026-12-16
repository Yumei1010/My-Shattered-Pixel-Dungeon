using System.Text.Json;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.Tests.pathfinding;

public sealed class GridTerrainAndPathfinderTests
{
    private static string FixturePath(params string[] segments)
    {
        var path = Path.Combine([AppContext.BaseDirectory, "fixtures", .. segments]);
        Assert.True(File.Exists(path), $"Fixture not found: '{path}'.");
        return path;
    }

    [Fact]
    public void GRID01_GridSizeConversionsDistancesAndOverflowGuards()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridSize(0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridSize(5, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridSize(-2, 5));
        Assert.Throws<OverflowException>(() => new GridSize(50000, 50000));

        var size = new GridSize(7, 5);
        Assert.Equal(35, size.Length);
        Assert.True(size.ContainsCell(0));
        Assert.True(size.ContainsCell(34));
        Assert.False(size.ContainsCell(-1));
        Assert.False(size.ContainsCell(35));

        // 外圈格子是有效索引但不是内部格子。
        Assert.False(size.IsInterior(0, 0));
        Assert.False(size.IsInterior(6, 4));
        Assert.False(size.IsInteriorCell(0));
        Assert.True(size.IsInterior(1, 1));
        Assert.True(size.IsInterior(5, 3));
        Assert.True(size.IsInteriorCell(size.PointToCell(3, 2)));

        var cell = size.PointToCell(4, 3);
        Assert.Equal(25, cell);
        Assert.Equal(new GridPoint(4, 3), size.CellToPoint(cell));

        var diag = size.PointToCell(5, 4);
        Assert.Equal(1, size.ChebyshevDistance(cell, diag));
        Assert.True(size.AreAdjacent(cell, diag));
        Assert.Equal(2, size.EuclideanDistanceSquared(cell, diag));
        Assert.Equal(MathF.Sqrt(2f), size.EuclideanDistance(cell, diag), precision: 5);
    }

    [Fact]
    public void GRID02_TerrainFlagsPreserveUpstreamCombinationsIncludingClosedDoor()
    {
        var door = TerrainRules.GetBaseFlags(TerrainType.Door);
        Assert.True((door & TerrainFlags.Passable) != 0);
        Assert.True((door & TerrainFlags.Solid) != 0);
        Assert.True((door & TerrainFlags.LosBlocking) != 0);
        Assert.True((door & TerrainFlags.Flammable) != 0);

        var openDoor = TerrainRules.GetBaseFlags(TerrainType.OpenDoor);
        Assert.Equal(TerrainFlags.Passable | TerrainFlags.Flammable, openDoor);

        var chasm = TerrainRules.GetBaseFlags(TerrainType.Chasm);
        Assert.Equal(TerrainFlags.Avoid | TerrainFlags.Pit, chasm);

        var secretDoor = TerrainRules.GetBaseFlags(TerrainType.SecretDoor);
        Assert.Equal(TerrainFlags.LosBlocking | TerrainFlags.Solid | TerrainFlags.Secret, secretDoor);

        var water = TerrainRules.GetBaseFlags(TerrainType.Water);
        Assert.Equal(TerrainFlags.Passable | TerrainFlags.Liquid, water);

        var highGrass = TerrainRules.GetBaseFlags(TerrainType.HighGrass);
        Assert.Equal(TerrainFlags.Passable | TerrainFlags.LosBlocking | TerrainFlags.Flammable, highGrass);

        var map = new[] { TerrainType.Wall, TerrainType.Door, TerrainType.Chasm, TerrainType.Water };
        var flags = TerrainRules.BuildFlagMap(map);
        Assert.Equal([false, true, false, true], TerrainRules.BuildPassableMask(flags, allowAvoid: false));
        Assert.Equal([false, true, true, true], TerrainRules.BuildPassableMask(flags, allowAvoid: true));
        Assert.Equal([true, true, false, false], TerrainRules.BuildLosBlockingMask(flags));
    }

    [Fact]
    public void GRID03_BorderFlags_OpenSpace_TrapOwnership_AndCacheInvalidation()
    {
        // 7x7 网格：外圈故意放 Empty / Chasm，验证地图边框规则强制关闭 Passable / Avoid 并设为 Solid | LosBlocking。
        var size = new GridSize(7, 7);
        var terrain = Enumerable.Repeat(TerrainType.Wall, size.Length).ToArray();
        terrain[size.PointToCell(0, 0)] = TerrainType.Empty;
        terrain[size.PointToCell(6, 3)] = TerrainType.Chasm;

        // 内部 (1,1)..(2,2) 为 2x2 开阔区；(3,2) 为 1 格宽走廊；(4,2) 为关门（Solid|Passable）；(5,2)..(5,3) 与 (4,3) 构成第二个 2x2 区。
        foreach (var (x, y) in new[] { (1, 1), (2, 1), (1, 2), (2, 2), (3, 2), (5, 2), (4, 3), (5, 3) })
            terrain[size.PointToCell(x, y)] = TerrainType.Empty;
        terrain[size.PointToCell(4, 2)] = TerrainType.Door;

        var floor = new FloorRuntimeState
        {
            FloorId = FloorId.Create(1, 0),
            Depth = 1,
            FloorSeed = 1234L,
            Size = size,
            Terrain = terrain,
            TileVariance = new byte[size.Length],
            EntranceCell = size.PointToCell(1, 1),
            ExitCell = size.PointToCell(5, 3),
            Visibility = new FloorVisibilityState(size)
        };

        var cachedFlags = floor.GetCachedFlags();
        var borderEmpty = cachedFlags[size.PointToCell(0, 0)];
        Assert.Equal(TerrainFlags.Solid | TerrainFlags.LosBlocking, borderEmpty);
        var borderChasm = cachedFlags[size.PointToCell(6, 3)];
        Assert.True((borderChasm & (TerrainFlags.Solid | TerrainFlags.LosBlocking)) == (TerrainFlags.Solid | TerrainFlags.LosBlocking));
        Assert.True((borderChasm & (TerrainFlags.Passable | TerrainFlags.Avoid)) == 0);

        var open = floor.GetCachedOpenSpace();
        Assert.False(open[size.PointToCell(0, 0)]);
        Assert.True(open[size.PointToCell(1, 1)]);
        Assert.True(open[size.PointToCell(2, 2)]);
        // 1 格宽走廊不构成 2x2 开放区
        Assert.False(open[size.PointToCell(3, 2)]);
        // 关门虽含 Solid 但同时 Passable，与 (5,2)/(4,3)/(5,3) 构成 2x2 开放区
        Assert.True(open[size.PointToCell(4, 2)]);
        Assert.True(open[size.PointToCell(5, 3)]);

        // 局部堵墙：将 (2,2) 改为 Wall，相邻 2x2 全部失效且增量缓存与全量重建逐格一致。
        var versionBefore = floor.TerrainCacheVersion;
        floor.SetTerrain(size.PointToCell(2, 2), TerrainType.Wall);
        Assert.Equal(versionBefore + 1, floor.TerrainCacheVersion);
        var rebuiltFlags = TerrainRules.BuildFlagMap(size, floor.Terrain);
        var rebuiltOpen = TerrainRules.BuildOpenSpaceMask(size, rebuiltFlags);
        Assert.Equal(rebuiltFlags, floor.GetCachedFlags().ToArray());
        Assert.Equal(rebuiltOpen, floor.GetCachedOpenSpace().ToArray());
        Assert.False(floor.GetCachedOpenSpace()[size.PointToCell(1, 1)]);
        Assert.False(floor.GetCachedOpenSpace()[size.PointToCell(2, 1)]);

        // 恢复空地并验证 Trap 归属：Trap 家族内切换保留对象，改为非陷阱地形立即移除 Traps 条目。
        var trapCell = size.PointToCell(2, 2);
        floor.Traps[trapCell] = new TrapRuntimeState { Cell = trapCell, Kind = TrapKind.Ooze, Visible = false, Active = true };
        floor.SetTerrain(trapCell, TerrainType.SecretTrap);
        Assert.True(floor.Traps.ContainsKey(trapCell));
        Assert.True(floor.GetCachedOpenSpace()[size.PointToCell(1, 1)]);

        floor.SetTerrain(trapCell, TerrainType.Trap);
        Assert.True(floor.Traps.ContainsKey(trapCell));
        floor.SetTerrain(trapCell, TerrainType.InactiveTrap);
        Assert.True(floor.Traps.ContainsKey(trapCell));

        floor.SetTerrain(trapCell, TerrainType.Embers);
        Assert.False(floor.Traps.ContainsKey(trapCell));
        Assert.Equal(TerrainFlags.Passable, floor.GetCachedFlags()[trapCell]);

        // 显式 InvalidateTerrainCache 在外部直接改数组后强制清除旧派生值。
        var wallCell = size.PointToCell(3, 1);
        floor.Terrain[wallCell] = TerrainType.Empty;
        floor.InvalidateTerrainCache();
        Assert.Equal(TerrainFlags.Passable, floor.GetCachedFlags()[wallCell]);
        Assert.True(floor.GetCachedOpenSpace()[size.PointToCell(3, 2)]);
    }

    [Fact]
    public void GRID03_LocalEditsMatchRebuildIncludingWallDiscoveryAndSewerBarrels()
    {
        var size = new GridSize(7, 7);
        var floor = new FloorRuntimeState
        {
            FloorId = FloorId.Create(3), Depth = 3, FloorSeed = 1, Size = size,
            Terrain = Enumerable.Repeat(TerrainType.Wall, size.Length).ToArray(),
            TileVariance = new byte[size.Length], EntranceCell = 8, ExitCell = 40,
            Visibility = new FloorVisibilityState(size)
        };
        Assert.DoesNotContain(true, floor.GetCachedDiscoverable().ToArray());
        int center = size.PointToCell(3, 3);
        floor.SetTerrain(center, TerrainType.Door);
        Assert.Equal(9, floor.GetCachedDiscoverable().ToArray().Count(value => value));
        _ = floor.GetCachedOpenSpace();
        foreach (int cell in new[] { center, 0, 6, 42, 48, 8, 9, 15, 16 })
        foreach (var tile in new[] { TerrainType.SecretDoor, TerrainType.Door, TerrainType.OpenDoor,
                     TerrainType.Water, TerrainType.SecretTrap, TerrainType.Trap, TerrainType.InactiveTrap,
                     TerrainType.RegionDeco, TerrainType.RegionDecoAlt, TerrainType.WallDeco, TerrainType.Wall })
        {
            floor.SetTerrain(cell, tile);
            var flags = TerrainRules.BuildFlagMap(size, floor.Terrain);
            Assert.Equal(flags, floor.GetCachedFlags().ToArray());
            Assert.Equal(TerrainRules.BuildOpenSpaceMask(size, flags), floor.GetCachedOpenSpace().ToArray());
            Assert.Equal(TerrainRules.BuildDiscoverableMask(size, floor.Terrain), floor.GetCachedDiscoverable().ToArray());
            if (tile is TerrainType.RegionDeco or TerrainType.RegionDecoAlt)
                Assert.True(flags[cell].HasFlag(TerrainFlags.Flammable));
        }
        floor.Terrain[center] = TerrainType.Water;
        floor.InvalidateTerrainCache();
        Assert.True(floor.GetCachedDiscoverable()[center]);
    }

    [Fact]
    public void PATH01To04_All22UpstreamR001PathCasesMatchExpectedOrSafeQueueGuard()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath("shattered", "4.0.3", "path", "cases.json")));
        var root = doc.RootElement;
        Assert.Equal(22, root.GetProperty("caseCount").GetInt32());

        var pathfinder = new GridPathfinder();
        var matchedCases = 0;

        foreach (var testCase in root.GetProperty("cases").EnumerateArray())
        {
            var caseId = testCase.GetProperty("caseId").GetString()!;
            var maps = new Dictionary<string, (GridSize Size, bool[] Passable)>(StringComparer.Ordinal);
            foreach (var mapProp in testCase.GetProperty("input").GetProperty("maps").EnumerateObject())
            {
                var width = mapProp.Value.GetProperty("width").GetInt32();
                var height = mapProp.Value.GetProperty("height").GetInt32();
                var rows = mapProp.Value.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToArray();
                var passable = new bool[width * height];
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                        passable[x + y * width] = rows[y][x] != '#';
                }
                maps[mapProp.Name] = (new GridSize(width, height), passable);
            }

            var expectedByCall = testCase.GetProperty("expected").GetProperty("results").EnumerateArray()
                .ToDictionary(e => e.GetProperty("callId").GetString()!, e => e, StringComparer.Ordinal);

            foreach (var call in testCase.GetProperty("input").GetProperty("calls").EnumerateArray())
            {
                var callId = call.GetProperty("callId").GetString()!;
                var api = call.GetProperty("api").GetString()!;
                var expected = expectedByCall[callId];

                if (api == "com.watabou.utils.PathFinder.setMapSize(int,int)")
                    continue;

                var mapId = call.GetProperty("mapId").GetString()!;
                var (size, passable) = maps[mapId];
                var from = call.GetProperty("args")[0].GetInt32();
                var to = call.GetProperty("args")[1].GetInt32();
                var expectedValue = expected.GetProperty("value");

                // path.all-passable-queue-overflow-7x7 是原版静态队列数组溢出的底层探针；
                // 本项目不复制数组越界崩溃，而是在安全 BFS 下返回合法最短路径。
                if (caseId == "path.all-passable-queue-overflow-7x7")
                {
                    Assert.True(expectedValue.TryGetProperty("throws", out _));
                    var safeResult = pathfinder.FindPath(size, from, to, passable);
                    Assert.Equal(PathStatus.Found, safeResult.Status);
                    Assert.Equal(to, safeResult.Steps[^1]);
                    continue;
                }

                if (api == "com.watabou.utils.PathFinder.find(int,int,boolean[])")
                {
                    var result = pathfinder.FindPath(size, from, to, passable);
                    if (from == to)
                    {
                        Assert.Equal(PathStatus.AlreadyAtTarget, result.Status);
                        Assert.Empty(result.Steps);
                    }
                    else if (expectedValue.GetProperty("found").GetBoolean())
                    {
                        var expectedCells = expectedValue.GetProperty("path").GetProperty("cells").EnumerateArray()
                            .Select(c => c.GetInt32())
                            .ToArray();
                        Assert.Equal(PathStatus.Found, result.Status);
                        Assert.Equal<int>(expectedCells, result.Steps);
                    }
                    else
                    {
                        Assert.Equal(PathStatus.Unreachable, result.Status);
                        Assert.Empty(result.Steps);
                    }
                }
                else if (api == "com.watabou.utils.PathFinder.getStep(int,int,boolean[])")
                {
                    var step = pathfinder.GetStep(size, from, to, passable);
                    var expectedStepCell = expectedValue.GetProperty("getStep").GetProperty("cell").GetInt32();
                    if (expectedStepCell < 0)
                        Assert.Null(step);
                    else
                        Assert.Equal(expectedStepCell, step);
                }
            }

            matchedCases++;
        }

        Assert.Equal(22, matchedCases);
    }

    [Fact]
    public void PATH05_InterleavedDifferentMapSizesAndDistanceMapHaveZeroStateLeakage()
    {
        var pathfinder = new GridPathfinder();
        var small = new GridSize(5, 5);
        var large = new GridSize(9, 9);

        var smallMask = Enumerable.Repeat(true, small.Length).ToArray();
        var largeMask = Enumerable.Repeat(true, large.Length).ToArray();
        largeMask[large.PointToCell(4, 4)] = false;

        var distSmall1 = pathfinder.BuildDistanceMap(small, small.PointToCell(0, 0), smallMask);
        var distLarge = pathfinder.BuildDistanceMap(large, large.PointToCell(0, 0), largeMask);
        var distSmall2 = pathfinder.BuildDistanceMap(small, small.PointToCell(0, 0), smallMask);

        Assert.Equal<int>(distSmall1, distSmall2);
        Assert.Equal(0, distSmall1[0]);
        Assert.Equal(GridPathfinder.UnreachableDistance, distLarge[large.PointToCell(4, 4)]);

        // 返回的 ImmutableArray 不可被强转修改。
        Assert.Throws<NotSupportedException>(() => ((IList<int>)distSmall1)[0] = 999);

        // 非法尺寸 / 掩码长度 / cell 必须明确抛异常而非伪造 Unreachable。
        Assert.Throws<ArgumentException>(() => pathfinder.FindPath(small, 0, 1, new bool[3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => pathfinder.FindPath(small, -1, 1, smallMask));
        Assert.Throws<ArgumentOutOfRangeException>(() => pathfinder.FindPath(small, 0, 99, smallMask));
    }
}
