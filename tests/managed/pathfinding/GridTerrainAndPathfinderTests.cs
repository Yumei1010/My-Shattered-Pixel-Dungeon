using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;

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
