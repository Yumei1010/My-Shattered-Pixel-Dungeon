using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerPainterTests
{
    private static readonly Dictionary<int, string[][]> Cases = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "base-paint.txt"))
        .Split("seed ", StringSplitOptions.RemoveEmptyEntries)
        .Select(block => block.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ')).ToArray()).ToDictionary(rows => int.Parse(rows[0][0]));

    public static TheoryData<int> Seeds => new(Enumerable.Range(0, 101));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void FromSeed_MatchesBaseTerrainPassagesAndContinuation(int seed)
    {
        var rows = Cases[seed];
        string[] Field(string key) => rows.Single(row => row[0] == key);
        var rng = new JavaRandomStream(seed);
        var graph = SewerLayoutBuilder.Build(rng, SewerLayoutBuilderTests.BasicRooms).Layout!;
        var map = SewerPainter.PaintBase(graph, rng, 3);
        Assert.Equal(int.Parse(Field("trapBudget")[1]), map.TrapBudget);
        Assert.Equal(Field("paintOrder").Skip(1).Select(int.Parse), map.PaintOrder);
        Assert.Equal(Field("map").Skip(1).Select(int.Parse), new[]
            { map.Frame.Size.Width, map.Frame.Size.Height, map.EntranceCell, map.ExitCell });
        var edges = rows.Where(row => row[0] == "edge").ToArray();
        Assert.Equal(edges.Length, map.Passages.Length);
        foreach (var edge in edges)
        {
            int a = int.Parse(edge[1]), b = int.Parse(edge[2]);
            var door = map.Passages.Single(p => p.A == a && p.B == b);
            Assert.Equal(new GridPoint(int.Parse(edge[3]), int.Parse(edge[4])), door.Position);
            Assert.Equal(edge[5] switch
            {
                "REGULAR" => PassageKind.Merged,
                "TUNNEL" => PassageKind.Tunnel,
                "UNLOCKED" => PassageKind.Door,
                "HIDDEN" => PassageKind.SecretDoor,
                _ => throw new InvalidDataException(edge[5])
            }, door.Kind);
            Assert.True(graph.TryGetConnection(a, b, out var original));
            Assert.Null(original);
        }
        Assert.Equal(long.Parse(Field("environmentFirst")[1]), new JavaRandomStream(map.EnvironmentSeed).NextLong());
        Assert.Equal(long.Parse(Field("next")[1]), rng.NextLong());
        var terrain = rows.Where(row => row[0] == "row").Select(row => row[1]).ToArray();
        Assert.Equal(map.Frame.Size.Height, terrain.Length);
        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        for (int y = 0; y < terrain.Length; y++)
        {
            string actual = new(map.Terrain.AsSpan(y * map.Frame.Size.Width, map.Frame.Size.Width)
                .ToArray().Select(tile => digits[(int)tile]).ToArray());
            Assert.True(terrain[y] == actual, $"Seed {seed}, row {y}: expected {terrain[y]}, got {actual}");
        }
    }

    [Fact]
    public void Repaint_RespectsPinnedDoorAndDoesNotPublishUnfinishedState()
    {
        var graph = new RoomLayout(1);
        Assert.True(graph.TryPlace(new(10, DungeonRoomKind.Entrance, -8, -2, -4, 2)));
        Assert.True(graph.TryPlace(new(30, DungeonRoomKind.Standard, -4, -2, 0, 2)));
        Assert.True(graph.TryPlace(new(50, DungeonRoomKind.Exit, 0, -2, 4, 2)));
        Assert.True(graph.TryConnect(10, 30));
        Assert.True(graph.TryConnect(30, 50));
        var fixedDoor = new GridPoint(-4, 1);
        Assert.True(graph.TrySetDoor(10, 30, fixedDoor));

        var normal = SewerPainter.PaintBase(graph, new JavaRandomStream(7), 1);
        var tutorial = SewerPainter.PaintBase(graph, new JavaRandomStream(7), 1, hideEntranceDoors: true);
        var repeat = SewerPainter.PaintBase(graph, new JavaRandomStream(7), 1);
        var cell = normal.Frame.Size.PointToCell(normal.Frame.ToGrid(fixedDoor));
        Assert.Equal(TerrainType.Door, normal.Terrain[cell]);
        Assert.Equal(TerrainType.SecretDoor, tutorial.Terrain[cell]);
        Assert.Equal(normal.Terrain.ToArray(), repeat.Terrain.ToArray());
        Assert.Equal(normal.Passages.ToArray(), repeat.Passages.ToArray());
        Assert.Equal(normal.EnvironmentSeed, repeat.EnvironmentSeed);
        Assert.True(graph.TryGetConnection(30, 50, out var pending));
        Assert.Null(pending);
        Assert.True(graph.TryGetConnection(30, 10, out var pinned));
        Assert.Equal(fixedDoor, pinned);
    }

    [Fact]
    public void InvalidOptionsOrIncompleteLayout_FailsBeforeSampling()
    {
        var rng = new JavaRandomStream(0);
        var graph = SewerLayoutBuilder.Build(rng, new SewerRoomFactory(3).Create).Layout!;
        var before = rng.Capture();
        Assert.Throws<ArgumentOutOfRangeException>(() => SewerFloorGenerator.GenerateTerrain(
            rng, new SewerPaintOptions(3, TrapRevealChance: float.NaN)));
        Assert.Throws<ArgumentException>(() => SewerPainter.PaintBase(new RoomLayout(1), rng, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SewerPainter.PaintBase(graph, rng, 5));
        Assert.Equal(before, rng.Capture());
    }

    private static RoomLayout SuspiciousChestLayout()
    {
        // 构造含 SuspiciousChestRoom 的最小合法布局，确保绘制中触发 OnRoomContent 回调。
        var layout = new RoomLayout(1);
        Assert.True(layout.TryPlace(new(0, DungeonRoomKind.Entrance, 0, 0, 4, 4), new SewerRoomSpec(DungeonRoomKind.Entrance)));
        Assert.True(layout.TryPlace(new(1, DungeonRoomKind.Standard, 4, 0, 9, 5),
            new SewerRoomSpec(DungeonRoomKind.Standard, RoomSizeCategory.Normal, SewerRoomStyle.SuspiciousChest)));
        Assert.True(layout.TryPlace(new(2, DungeonRoomKind.Exit, 9, 0, 13, 4), new SewerRoomSpec(DungeonRoomKind.Exit)));
        Assert.True(layout.TryConnect(0, 1));
        Assert.True(layout.TryConnect(1, 2));

        return layout;
    }

    [Fact]
    public void GEN04_LatePaintFailureDoesNotPublishReservationsOrDuplicateThemOnRetry()
    {
        var layout = SuspiciousChestLayout();
        var published = new List<RoomContent>();
        int requests = 0;
        void Paint(bool fail)
        {
            var result = SewerPainter.PaintFloor(layout, new JavaRandomStream(9999), new(3,
                OnRoomContent: (_, _) => requests++,
                ObserveStage: (stage, _) =>
                {
                    if (fail && stage == PaintStage.Decoration)
                        throw new InvalidOperationException("Decoration failed.");
                }));
            published.AddRange(result.Content);
        }
        var error = Assert.Throws<InvalidOperationException>(() => Paint(true));
        Assert.Equal("Decoration failed.", error.Message);
        Assert.Equal(1, requests);
        Assert.Empty(published);
        Paint(false);
        Assert.Equal(2, requests);
        Assert.Single(published);
    }

    [Fact]
    public void GEN04_ContentCallbackFailure_LeavesInputLayoutAndParentRandomScopeIntact()
    {
        var layout = SuspiciousChestLayout();
        var ctx = new RuleRandomContext(7777L);
        var beforeStack = ctx.CaptureStack();

        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            using (ctx.PushSeed(9999L))
            {
                SewerPainter.PaintFloor(layout, ctx, new SewerPaintOptions(
                    Depth: 3,
                    OnRoomContent: (_, _) => throw new InvalidOperationException("Simulated content failure.")));
            }
        });
        Assert.Contains("Simulated content failure", ex.Message);

        // 随机作用域已完全弹出，父流状态未受污染，且输入布局未被写入门位或破坏连接。
        Assert.Equal(beforeStack, ctx.CaptureStack());
        Assert.True(layout.TryGetConnection(0, 1, out var door01));
        Assert.Null(door01);
        Assert.True(layout.TryGetConnection(1, 2, out var door12));
        Assert.Null(door12);
    }

    [Fact]
    public void Environment_MatchesJvmTerrainTrapsAndContinuation()
    {
        var fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "sewer-depth3.txt"));
        foreach (var block in fixture.Split("seed ", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var random = new JavaRandomStream(long.Parse(lines[0]));
            var layout = SewerLayoutBuilder.Build(random, SewerLayoutBuilderTests.BasicRooms).Layout!;
            var floor = SewerPainter.PaintFloor(layout, random, new(3));
            var terrain = lines.Where(l => l.StartsWith('['))
                .SelectMany(l => l.Trim('[', ']').Split(',').Select(int.Parse)).ToArray();
            Assert.Equal(terrain, floor.Terrain.Select(t => (int)t));
            Assert.Equal(lines.Where(l => l.StartsWith("trap ")), floor.Traps.Select(t => $"trap {t.Cell} {t.Kind}Trap"));
            Assert.Equal(lines.Single(l => l.StartsWith("next ")), $"next {random.NextLong()}");
        }
    }
}
