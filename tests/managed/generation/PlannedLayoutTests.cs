using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class PlannedLayoutTests
{
    [Fact]
    public void LayoutExhaustionStopsOuterRetries()
    {
        var context = new RuleRandomContext(0);
        var before = context.CaptureStack();
        int calls = 0;
        var error = Assert.Throws<InvalidOperationException>(() =>
            FloorCreation.Run<SewerFloorPlan, SewerLayoutResult>(0, FloorId.Create(1), context,
                floor => SewerFloorPlan.Prepare(0, floor, null), (floor, plan) =>
                {
                    calls++;
                    return plan.BuildLayout(floor, 2);
                }, 32));
        Assert.Contains("exhausted 2", error.Message);
        Assert.Equal(1, calls);
        Assert.Equal(before, context.CaptureStack());
    }

    [Fact]
    public void RegularLayoutsMatchJvmWithSideRooms()
    {
        using var rows = File.OpenText(Path.Combine(AppContext.BaseDirectory, "generation", "planned-layouts.txt"));
        for (int root = 0; root < 64; root++)
        {
            var context = new RuleRandomContext(root);
            SewerGenerationState? previous = null;
            for (int depth = 1; depth <= 4; depth++)
            {
                previous = FloorCreation.Run<SewerFloorPlan, SewerGenerationState>(root, FloorId.Create(depth), context,
                    floor => SewerFloorPlan.Prepare(root, floor, previous), (floor, plan) =>
                    {
                        var styles = plan.Rooms.Select(r => r.Style).ToArray();
                        Assert.Equal(previous?.Deck.PitNeededDepth == depth, styles.Contains(SewerRoomStyle.Pit));
                        Assert.True(styles.Count(RunSpecialRoomDeckState.CrystalKeySpecials.Contains) <= 1);
                        Assert.True(styles.Count(RunSpecialRoomDeckState.PotionSpawnSpecials.Contains) <= 1);
                        if (depth == 4) Assert.DoesNotContain(SewerRoomStyle.WeakFloor, styles);
                        var result = plan.BuildLayout(floor);
                        var feeling = plan.State.Feeling == SewerFeeling.Normal ? "NONE" : plan.State.Feeling.ToString().ToUpperInvariant();
                        Assert.Equal(rows.ReadLine(), $"{root} {depth} {feeling} {result.Attempts}");
                        var graph = result.Layout!;
                        // Isolate door draws from room content, as in LayoutProbe.
                        var doors = new Dictionary<(int, int), GridPoint>();
                        for (int i = 0; i < graph.RoomCount; i++)
                        {
                            var r = graph[i];
                            int index = i < result.InitialOrder.Length ? result.InitialOrder[i] : -1;
                            string line = $"{index} {Name(graph.Spec(i))} {r.Left} {r.Top} {r.Right} {r.Bottom}";
                            foreach (int n in graph.Connections(i))
                            {
                                if (i < n) doors[(i, n)] = graph.RollDoor(i, n, floor.Random);
                                var door = doors[(Math.Min(i, n), Math.Max(i, n))];
                                line += $" {n},{door.X},{door.Y}";
                            }
                            Assert.Equal(rows.ReadLine(), line);
                        }
                        Assert.Equal(rows.ReadLine(), $"next {floor.Random.NextLong()}");
                        return plan.State;
                    }, 1);
            }
        }
        Assert.Null(rows.ReadLine());
    }

    private static string Name(SewerRoomSpec spec) => spec.Kind switch
    {
        DungeonRoomKind.Entrance or DungeonRoomKind.Exit => $"{spec.Style}{spec.Kind}Room",
        DungeonRoomKind.MazeTunnel => "MazeConnectionRoom",
        _ => spec.Style == SewerRoomStyle.Plain ? $"{spec.Kind}Room" : $"{spec.Style}Room"
    };
}
