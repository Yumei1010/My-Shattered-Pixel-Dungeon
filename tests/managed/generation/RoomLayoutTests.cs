using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.DungeonRoomKind;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class RoomLayoutTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(11)]
    [InlineData(86)]
    public void RecordedLayout_AcceptsAllEdgesAndProjectsEveryRoomAndDoor(int seed)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "sewer-depth3.txt");
        var rows = File.ReadLines(path).SkipWhile(line => line != $"seed {seed}").Skip(1)
            .TakeWhile(line => !line.StartsWith("seed ")).Select(line => line.Split(' ')).ToArray();
        var graph = new RoomLayout(int.Parse(rows.Single(r => r[0] == "budget")[1]));
        foreach (var row in rows.Where(r => r[0] == "layout"))
            Assert.True(graph.TryPlace(ParseRoom(row, graph.RoomCount)), string.Join(' ', row));

        var map = rows.Single(r => r[0] == "map");
        var frame = graph.GetFrame();
        Assert.Equal(new GridSize(int.Parse(map[1]), int.Parse(map[2])), frame.Size);
        var rooms = rows.Where(r => r[0] == "room").ToArray();
        Assert.Equal(graph.RoomCount, rooms.Length);
        foreach (var row in rooms)
        {
            var id = int.Parse(row[1]);
            Assert.Equal(ParseRoom(row, id), frame.ToGrid(graph[id]));
        }

        foreach (var row in rows.Where(r => r[0] == "edge"))
        {
            var a = int.Parse(row[1]);
            var b = int.Parse(row[2]);
            Assert.True(graph.TryConnect(a, b), string.Join(' ', row));
            Assert.True(graph.TryGetConnection(b, a, out var pending));
            Assert.Null(pending);
            var expected = new GridPoint(int.Parse(row[3]), int.Parse(row[4]));
            var door = new GridPoint(expected.X - frame.Offset.X, expected.Y - frame.Offset.Y);
            Assert.True(graph.TrySetDoor(b, a, door));
            Assert.True(graph.TryGetConnection(a, b, out var actual));
            Assert.Equal(expected, frame.ToGrid(actual!.Value));
        }
        Assert.True(graph.IsTopologyComplete());
    }

    [Fact]
    public void ConnectorRolls_MatchJvmBudgetKindSizeAndNextLong()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "room-rolls.txt");
        var rows = File.ReadAllLines(path);
        Assert.Equal(5, rows.Length);
        foreach (var line in rows)
        {
            var row = line.Split(' ');
            var random = new JavaRandomStream(long.Parse(row[0]));
            Assert.Equal(int.Parse(row[1]), SewerRoomFactory.RollStandardBudget(random, false));
            var spec = SewerRoomFactory.RollConnector(random);
            Assert.Equal(ParseKind(row[2]), spec.Kind);
            Assert.True(spec.TryRollSize(random, 6, 8, out var size));
            Assert.Equal((int.Parse(row[3]), int.Parse(row[4])), size);
            Assert.Equal(long.Parse(row[5]), random.NextLong());
        }
    }

    internal static DungeonRoom ParseRoom(string[] row, int id) =>
        new(id, ParseKind(row[2]), int.Parse(row[3]), int.Parse(row[4]), int.Parse(row[5]), int.Parse(row[6]));

    private static DungeonRoomKind ParseKind(string name) => name switch
    {
        "EmptyRoom" => Standard, "EntranceRoom" => Entrance, "ExitRoom" => Exit,
        "TunnelRoom" => Tunnel, "BridgeRoom" => Bridge, "WalkwayRoom" => Walkway,
        "RingBridgeRoom" => RingBridge, "RingTunnelRoom" => RingTunnel,
        _ => throw new InvalidDataException(name)
    };

    [Fact]
    public void SingleCandidate_RejectsCornersAndClearsBothDirectionsOnRemoval()
    {
        var graph = new RoomLayout(2);
        var a = new DungeonRoom(3, Standard, -4, -2, 0, 2);
        var b = new DungeonRoom(8, Standard, 0, 0, 4, 4);
        Assert.False(a.TrySharedWall(b with { Top = 1 }, out _));
        Assert.False(a.TrySharedWall(b with { Top = 2 }, out _));
        Assert.True(a.TrySharedWall(b, out var wall));
        Assert.Equal(1, wall.Count);
        Assert.Equal(new GridPoint(0, 1), wall.Candidate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => wall.Candidate(1));
        Assert.True(graph.TryPlace(a));
        Assert.False(graph.TryPlace(b with { Left = -1 }));
        Assert.Equal(1, graph.RemainingBudget);
        Assert.True(graph.TryPlace(b));
        Assert.True(graph.TryConnect(3, 8));
        Assert.False(graph.TryConnect(8, 3));
        Assert.False(graph.TrySetDoor(3, 8, new(0, 0)));
        Assert.True(graph.TrySetDoor(3, 8, new(0, 1)));
        Assert.False(graph.TrySetDoor(3, 8, new(0, 1)));
        Assert.True(graph.TryRemove(8));
        Assert.Empty(graph.Connections(3));
        Assert.Equal(1, graph.RemainingBudget);
        Assert.True(graph.TryPlace(b));
        Assert.False(graph.TryGetConnection(3, 8, out _));
    }

    [Fact]
    public void SideLimit_RejectsFifthLinkEvenWithFreeTotalCapacity()
    {
        var graph = new RoomLayout(2);
        Assert.True(graph.TryPlace(new(0, Standard, 0, 0, 9, 10), RoomSizeCategory.Large));
        for (var i = 0; i < 5; i++)
        {
            Assert.True(graph.TryPlace(new(i + 1, Tunnel, 9, i * 2, 11, i * 2 + 2)));
            Assert.Equal(i < 4, graph.TryConnect(i + 1, 0));
        }
        Assert.Equal(4, graph.EdgeCount);
        Assert.True(graph.TryRemove(1));
        Assert.True(graph.TryConnect(0, 5));
    }

    [Fact]
    public void AdjacentStairs_NeedAnIndirectRouteAndFullBudget()
    {
        var graph = new RoomLayout(1);
        Assert.True(graph.TryPlace(new(0, Entrance, 0, 0, 4, 4)));
        Assert.True(graph.TryPlace(new(1, Exit, 4, 0, 8, 4)));
        Assert.False(graph.TryConnect(0, 1));
        Assert.False(graph.TryConnect(1, 0));
        Assert.False(graph.TryPlace(new(2, Standard, 0, 4, 13, 17), RoomSizeCategory.Giant));
        Assert.True(graph.TryPlace(new(2, Standard, 0, 4, 8, 8)));
        Assert.True(graph.TryConnect(0, 2));
        Assert.False(graph.IsTopologyComplete());
        Assert.True(graph.TryConnect(1, 2));
        Assert.True(graph.IsTopologyComplete());
        Assert.True(graph.TryPlace(new(3, Tunnel, 0, 8, 2, 10)));
        Assert.True(graph.TryConnect(2, 3));
        Assert.False(graph.IsTopologyComplete());
    }

    [Fact]
    public void PipeRoom_SharesWallButRejectsDoorNextToCorner()
    {
        var layout = new RoomLayout(1);
        var pipe = new DungeonRoom(0, Standard, 0, 0, 6, 6);
        Assert.True(layout.TryPlace(pipe, new SewerRoomSpec(Standard, Style: SewerRoomStyle.SewerPipe)));
        var shortWall = new DungeonRoom(1, Tunnel, 6, 0, 8, 2);
        Assert.True(layout.TryPlace(shortWall));
        Assert.True(pipe.TrySharedWall(shortWall, out _));
        Assert.False(layout.TryDoorRange(1, 0, out _));
        Assert.False(layout.TryConnect(0, 1));
        Assert.True(layout.TryRemove(1));
        Assert.True(layout.TryPlace(shortWall with { Bottom = 6 }));
        Assert.True(layout.TryConnect(1, 0));
        Assert.True(layout.TryDoorRange(0, 1, out var range));
        Assert.Equal(3, range.Count);
        Assert.False(layout.TrySetDoor(1, 0, new(6, 5)));
        Assert.True(layout.TrySetDoor(0, 1, new(6, 4)));
    }

    [Fact]
    public void CircleBasin_RejectsEvenDimensionsAndInsufficientSpace()
    {
        var basin = new SewerRoomSpec(Standard, RoomSizeCategory.Large, SewerRoomStyle.CircleBasin);
        var rng = new JavaRandomStream(7);
        var before = rng.Capture();
        Assert.False(basin.TryRollSize(rng, 10, 14, out _));
        Assert.Equal(before, rng.Capture());
        Assert.False(basin.Fits(DungeonRoom.FromSize(1, Standard, 0, 0, 12, 13)));
        Assert.True(basin.TryRollSize(rng, 12, 12, out var size));
        Assert.Equal((11, 11), size);
    }

    [Fact]
    public void SizeRoll_RejectsWithoutConsumptionAndClampsAfterSampling()
    {
        var rng = new JavaRandomStream(42);
        var baseline = new JavaRandomStream(42);
        var spec = new SewerRoomSpec(RingTunnel);
        Assert.False(spec.TryRollSize(rng, 4, 10, out _));
        Assert.Equal(9, SewerRoomFactory.RollStandardBudget(rng, true));
        Assert.Equal(baseline.Capture(), rng.Capture());
        Assert.True(spec.TryRollSize(rng, 6, 10, out var size));
        Assert.Equal((Math.Min(6, baseline.NormalIntRange(5, 10)), baseline.NormalIntRange(5, 10)), size);
        Assert.Equal(baseline.Capture(), rng.Capture());
    }
}
