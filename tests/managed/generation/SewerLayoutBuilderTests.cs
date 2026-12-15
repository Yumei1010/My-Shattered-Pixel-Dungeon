using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerLayoutBuilderTests
{
    private static readonly Dictionary<string, string[][]> Cases = ReadCases("layouts.txt");
    private static readonly Dictionary<string, string[][]> Regional = ReadCases("regional-layouts.txt");

    private static Dictionary<string, string[][]> ReadCases(string file) => File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", file))
        .Split("seed ", StringSplitOptions.RemoveEmptyEntries)
        .Select(block => block.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ')).ToArray()).ToDictionary(rows => rows[0][0]);

    internal static ImmutableArray<SewerRoomSpec> BasicRooms(IRandomStream random)
    {
        random.NextFloat();
        random.NextFloat();
        var budget = SewerRoomFactory.RollStandardBudget(random, false);
        var rooms = ImmutableArray.CreateBuilder<SewerRoomSpec>();
        rooms.Add(new(DungeonRoomKind.Entrance));
        rooms.Add(new(DungeonRoomKind.Exit));
        for (int i = 0; i < budget; i++)
        {
            random.NextFloat();
            random.NextFloat();
            rooms.Add(new(DungeonRoomKind.Standard));
        }
        return rooms.ToImmutable();
    }

    public static TheoryData<int> Seeds => new(Enumerable.Range(0, 101));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void FromSeed_MatchesJvmBeforePainting(int seed)
    {
        Verify(seed, Cases[seed.ToString()], BasicRooms);
    }

    public static IEnumerable<object[]> Floors =>
        from depth in Enumerable.Range(1, 4)
        from large in new[] { false, true }
        from seed in Enumerable.Range(0, 16).Concat([17, 22])
        select new object[] { depth, large, seed };

    [Theory]
    [MemberData(nameof(Floors))]
    public void RegionalRooms_MatchJvmBeforePainting(int depth, bool large, int seed)
    {
        var rows = Regional[$"{seed},{depth},{(large ? "large" : "normal")}"];
        Verify(seed, rows, new SewerRoomFactory(depth, large).Create);
    }

    private static string Name(SewerRoomSpec spec)
    {
        var role = spec.Kind == DungeonRoomKind.Standard ? "" : spec.Kind.ToString();
        return $"{spec.Style}{role}Room";
    }

    private static void Verify(int seed, string[][] rows, Func<IRandomStream, ImmutableArray<SewerRoomSpec>> factory)
    {
        string[] Field(string key) => rows.Single(r => r[0] == key);
        var rng = new JavaRandomStream(seed);
        int calls = 0;
        var result = SewerLayoutBuilder.Build(rng, stream =>
        {
            calls++;
            var input = factory(stream);
            Assert.Equal(int.Parse(Field("budget")[1]), input.Sum(r => r.StandardCost));
            var specs = rows.Where(r => r[0] == "spec").ToArray();
            if (specs.Length > 0)
            {
                Assert.Equal(specs.Length, input.Length);
                for (int i = 0; i < specs.Length; i++)
                {
                    Assert.Equal(specs[i][1], Name(input[i]));
                    Assert.Equal(specs[i][2], input[i].Category.ToString().ToUpperInvariant());
                }
            }
            return input;
        });
        Assert.Equal(1, calls);
        Assert.Equal(Field("builder")[1], result.Kind + "Builder");
        Assert.Equal(Field("shuffle").Skip(1).Select(int.Parse), result.InitialOrder);
        Assert.Equal(int.Parse(Field("attempts")[1]), result.Attempts);
        Assert.Equal(rows.Where(r => r[0] == "retry").Select(r => int.Parse(r[2])), result.FailedAttemptLinkCounts);
        var graph = result.Layout;
        Assert.NotNull(graph);
        var rooms = rows.Where(r => r[0] == "layout").ToArray();
        Assert.Equal(rooms.Length, graph.RoomCount);
        for (int i = 0; i < rooms.Length; i++)
        {
            if (graph.Spec(i).Style == SewerRoomStyle.Plain)
                Assert.Equal(RoomLayoutTests.ParseRoom(rooms[i], i), graph[i]);
            else
            {
                Assert.Equal(rooms[i][2], Name(graph.Spec(i)));
                var r = graph[i];
                Assert.Equal(rooms[i].Skip(3).Select(int.Parse), new[] { r.Left, r.Top, r.Right, r.Bottom });
            }
            Assert.Equal(int.Parse(rooms[i][1]), i < result.InitialOrder.Length ? result.InitialOrder[i] : -1);
            var expected = rows.Where(r => r[0] == "link" && int.Parse(r[1]) == i).Select(r => int.Parse(r[2]));
            Assert.Equal(expected, graph.Connections(i));
        }
        Assert.Equal(long.Parse(Field("next")[1]), rng.NextLong());
    }

    [Fact]
    public void UnsupportedDepthAndInvalidRoomSet_AreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SewerRoomFactory(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SewerRoomFactory(5));
        var random = new JavaRandomStream(5);
        Assert.Throws<ArgumentException>(() => SewerLayoutBuilder.Build(random, _ =>
            [new(DungeonRoomKind.Entrance), new(DungeonRoomKind.Entrance), new(DungeonRoomKind.Standard)]));
    }

    [Fact]
    public void Exhaustion_DiscardsAllCandidatesAndDoesNotResetCallerStream()
    {
        var random = new JavaRandomStream(86);
        var before = random.Capture();
        var result = SewerLayoutBuilder.Build(random, BasicRooms, 15);
        Assert.False(result.Succeeded);
        Assert.Null(result.Layout);
        Assert.Equal(15, result.Attempts);
        Assert.NotEqual(before, random.Capture());
        Assert.True(SewerLayoutBuilder.Build(new JavaRandomStream(86), BasicRooms, 16).Succeeded);
    }

    [Fact]
    public void InvalidLimitAndCancellation_LeaveStreamUntouched()
    {
        var random = new JavaRandomStream(4);
        var before = random.Capture();
        Assert.Throws<ArgumentOutOfRangeException>(() => SewerLayoutBuilder.Build(random, BasicRooms, 0));
        Assert.Throws<OperationCanceledException>(() =>
            SewerLayoutBuilder.Build(random, BasicRooms, cancellationToken: new CancellationToken(true)));
        Assert.Equal(before, random.Capture());
    }
}
