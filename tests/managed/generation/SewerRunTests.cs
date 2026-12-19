using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerRunTests
{
    private static readonly long[] Seeds = [0, 1, 4, 11, 86, 301004, 431, 137, 2];

    [Fact]
    public void ContinuousRunsRestoreParentAndReplayThroughEachBoundary()
    {
        var rows = new List<string>();
        foreach (long seed in Seeds)
        {
            var context = new RuleRandomContext(seed);
            string start = RandomStateCodec.Serialize(context.CaptureForSave());
            SewerGenerationState? previous = null;
            for (int depth = 1; depth <= 5; depth++)
            {
                using var cancelled = new CancellationTokenSource();
                cancelled.Cancel();
                Assert.Throws<OperationCanceledException>(() =>
                    SewerFloorGenerator.GenerateNext(seed, depth, previous, context, cancelled.Token));
                var floor = SewerFloorGenerator.GenerateNext(seed, depth, previous, context);
                Assert.Equal(start, RandomStateCodec.Serialize(context.CaptureForSave()));
                var actual = Snapshot(seed, floor).ToArray();
                Assert.Equal(actual, Snapshot(seed, SewerFloorGenerator.Generate(seed, depth)));
                rows.AddRange(actual);
                previous = floor.Generation;
            }
        }
        if (Environment.GetEnvironmentVariable("SPD_SEWER_TRACE") is { } file)
            File.WriteAllLines(file, rows);
    }

    private static string RoomName(PaintedRoom room) => (room.Spec.Style, room.Bounds.Kind) switch
    {
        (SewerRoomStyle.Plain, DungeonRoomKind.MazeTunnel) => "MazeConnectionRoom",
        (SewerRoomStyle.Plain, var kind) => kind + "Room",
        (SewerRoomStyle.SewerBossEntrance or SewerRoomStyle.SewerBossExit, _) => room.Spec.Style + "Room",
        (_, DungeonRoomKind.Entrance or DungeonRoomKind.Exit) => $"{room.Spec.Style}{room.Bounds.Kind}Room",
        _ => room.Spec.Style + "Room"
    };

    private static IEnumerable<string> Snapshot(long seed, SewerFloorData floor)
    {
        var t = Assert.IsType<SewerGenerationTrace>(floor.Trace);
        var state = Assert.IsType<SewerGenerationState>(floor.Generation);
        var deck = state.Deck;
        string feeling = state.Feeling == SewerFeeling.Normal ? "NONE" : state.Feeling.ToString().ToUpperInvariant();
        yield return $"floor {seed} {floor.Depth} {feeling} {floor.Size.Width} {floor.Size.Height} {floor.EntranceCell} {floor.ExitCell}";
        yield return $"selection {t.Selection}";
        yield return $"layout {t.Layout}";
        yield return $"paint {t.Paint}";
        yield return $"mobs {t.Mobs}";
        yield return $"next {t.Next}";
        yield return "special " + string.Join(",", deck.Specials.Select(s => s + "Room"));
        yield return "secret " + string.Join(",", deck.Secrets.Select(s => s + "Room"));
        yield return $"remaining [{string.Join(", ", deck.Remaining)}] {deck.PitNeededDepth} {deck.Labs}";
        foreach (var room in t.Rooms)
        {
            var r = room.Bounds;
            yield return $"room {RoomName(room)} {r.Left} {r.Top} {r.Right} {r.Bottom}";
        }
        foreach (int cell in t.Passages.Select(p => floor.Size.PointToCell(p.Position)).Distinct())
            yield return $"door {cell} {(int)floor.Terrain[cell]}";
        foreach (var m in floor.MobSpawns)
            yield return $"mob {(m.Variant == MobVariant.None ? m.Kind.ToString() : m.Variant.ToString())} {m.Cell}";
        foreach (var trap in floor.Traps)
            yield return $"trap {trap.Kind}Trap {trap.Cell} {Bool(trap.Visible)} true";
        if (!floor.PlantSpawns.IsDefault)
            foreach (var plant in floor.PlantSpawns) yield return $"plant {plant.Kind} {plant.Cell}";
        foreach (var item in floor.GroundItems)
            yield return $"item {item.Cell} HEAP {Describe(item)}";
        if (!floor.HeapSpawns.IsDefault)
            foreach (var heap in floor.HeapSpawns)
            foreach (var item in heap.Items)
                yield return $"item {heap.Cell} {heap.Kind} {Describe(item)}";
        yield return "map " + new string(floor.Terrain.Select(v => "0123456789abcdefghijklmnopqrstuvwxyzABCD"[(int)v]).ToArray());
    }

    private static string Bool(bool value) => value ? "true" : "false";

    private static string Describe(GroundItemSpec item) =>
        $"{item.ResolvedDefinitionId}:{item.Quantity}:{item.Level}:{Bool(item.Cursed)}:{Bool(item.CursedKnown)}:{Bool(item.Identified)}:{item.Glyph?.ToString() ?? item.Modifier?.ToString() ?? "-"}";
}
