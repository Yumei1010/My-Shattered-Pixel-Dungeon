using System.Text.Json;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.Tests.items;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerRunTests
{
    internal static readonly long[] Seeds = [0, 1, 4, 11, 86, 301004, 431, 137, 2];

    [Fact]
    public void ContinuousRunsRestoreParentAndReplayThroughEachBoundary()
    {
        var rows = new List<string>();
        int retried = 0;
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
                if (floor.Trace!.LayoutAttempts > 1) retried++;
                var actual = Snapshot(seed, floor).ToArray();
                Assert.Equal(actual, Snapshot(seed, SewerFloorGenerator.Generate(seed, depth)));
                rows.AddRange(actual);
                previous = floor.Generation;
            }
        }
        Assert.True(retried > 0, "The locked seeds must exercise layout retries.");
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

    internal static IEnumerable<string> Snapshot(long seed, SewerFloorData floor)
    {
        var t = Assert.IsType<SewerGenerationTrace>(floor.Trace);
        var state = Assert.IsType<SewerGenerationState>(floor.Generation);
        var deck = state.Deck;
        string feeling = state.Feeling == SewerFeeling.Normal ? "NONE" : state.Feeling.ToString().ToUpperInvariant();
        yield return $"floor {seed} {floor.Depth} {feeling} {floor.Size.Width} {floor.Size.Height} {floor.EntranceCell} {floor.ExitCell}";
        yield return $"selection {t.Selection}";
        if (floor.Depth < 5) yield return $"attempts {t.LayoutAttempts}";
        yield return $"layout {t.Layout}";
        yield return $"paint {t.Paint}";
        yield return $"mobs {t.Mobs}";
        yield return $"next {t.Next}";
        yield return "special " + string.Join(",", deck.Specials.Select(s => s + "Room"));
        yield return "secret " + string.Join(",", deck.Secrets.Select(s => s + "Room"));
        yield return $"remaining [{string.Join(", ", deck.Remaining)}] {deck.PitNeededDepth} {deck.Labs}";
        if (!t.PaintTrace.IsDefault)
            for (int i = 0; i < t.PaintTrace.Length; i++)
            {
                var (id, next) = t.PaintTrace[i];
                yield return $"draw {i} {RoomName(t.Rooms[id])} {next}";
            }
        foreach (var room in t.Rooms)
        {
            var r = room.Bounds;
            yield return $"room {RoomName(room)} {r.Left} {r.Top} {r.Right} {r.Bottom}";
        }
        foreach (int cell in t.Passages.Select(p => floor.Size.PointToCell(p.Position)).Distinct())
            yield return $"door {cell} {(int)floor.Terrain[cell]}";
        foreach (var m in floor.MobSpawns)
        {
            var kind = m.Variant == MobVariant.None ? m.Kind.ToString() : m.Variant.ToString();
            if (m.Kind == MobKind.SadGhost) kind = "Ghost";
            if (m.Kind == MobKind.Statue && m.CarriedLoot.Length == 2) kind = "ArmoredStatue";
            yield return $"mob {kind} {m.Cell}";
            if (m.CarriedLoot.IsDefault) continue;
            if (m.Kind == MobKind.SadGhost)
            {
                var w = m.CarriedLoot[0];
                var a = m.CarriedLoot[1];
                yield return $"ghost {Describe(w with { Modifier = null })} {Describe(a with { Glyph = null })} {w.Modifier?.Id ?? "-"} {a.Glyph?.Id ?? "-"}";
            }
            else foreach (var item in m.CarriedLoot) yield return $"carry {m.Cell} {Describe(item)}";
        }
        foreach (var trap in floor.Traps)
            yield return $"trap {(trap.Kind == TrapKind.ToxicVent ? "ToxicVent" : trap.Kind + "Trap")} {trap.Cell} {Bool(trap.Visible)} {Bool(trap.Active)}";
        if (!floor.PlantSpawns.IsDefault)
            foreach (var plant in floor.PlantSpawns) yield return $"plant {plant.Kind} {plant.Cell}";
        if (floor.SacrificePrize is { } prize)
            yield return $"altar {prize.Cell} {6 + 4 * floor.Depth} {Describe(prize)}";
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
        $"{item.ResolvedDefinitionId}:{item.Quantity}:{item.Level}:{Bool(item.Cursed)}:{Bool(item.CursedKnown)}:{Bool(item.Identified)}:{item.Glyph?.Id ?? item.Modifier?.Id ?? "-"}";
}

public sealed class SewerContinuationTests : EquipmentCommandFixture
{
    private long _seed;
    protected override long RunSeed => _seed;

    [Fact]
    public void LimitedSewerDropsScaleWithPriorKillsAndSplitGeneration()
    {
        var prior = new SewerDropCounts(2, 1, 2);
        float Chance(MobKind kind, MobVariant variant = MobVariant.None, int generation = 0) =>
            SewerDropRules.Chance(kind, variant, generation, prior);
        Assert.Equal(.25f, Chance(MobKind.Snake));
        Assert.Equal(.5f, Chance(MobKind.Gnoll));
        Assert.Equal(.167f, Chance(MobKind.Crab));
        Assert.Equal(.5f, Chance(MobKind.Crab, MobVariant.HermitCrab));
        Assert.Equal(.05f, Chance(MobKind.Swarm, generation: 1));
        Assert.Equal(.05f, Chance(MobKind.Slime));
        Assert.Equal(.03f / 9, Chance(MobKind.Thief), 6);
        Assert.Equal(1f / 9, Chance(MobKind.Thief, MobVariant.Bandit), 6);
    }

    [Fact]
    public async Task SacrificeProgressSurvivesSaveAndReleasesTheRolledWeaponOnce()
    {
        for (int i = 0; i < 2; ++i)
        {
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
        }
        var prize = Assert.IsType<GroundItemSpec>(Floor.SacrificePrize);
        Assert.Equal(18, Floor.SacrificeRemaining);
        Assert.DoesNotContain(Floor.Items, i => i.Cell == prize.Cell);
        for (int n = 0; n < 6 && Floor.SacrificeRemaining > 0; ++n)
        {
            Hero.Cell = prize.Cell - 1;
            var mob = Target();
            mob.Hp = 1;
            mob.DrMax = mob.DefenseSkill = 0;
            int before = Floor.SacrificeRemaining;
            await Act(HeroIntent.Step(1, 0));
            Assert.False(mob.IsAlive);
            int left = Floor.SacrificeRemaining;
            Assert.InRange(left, 0, before - 1);
            await Resume();
            Assert.Equal(left, Floor.SacrificeRemaining);
        }
        Assert.Equal(0, Floor.SacrificeRemaining);
        Assert.Null(Floor.SacrificePrize);
        var reward = Assert.Single(Floor.Items, i => i.Cell == prize.Cell && i.DefinitionId == prize.DefinitionId);
        Assert.True(reward.Cursed && reward.CursedKnown);
        Assert.Equal(prize.Level, reward.Level);
    }

    public static IEnumerable<object[]> Cases => SewerRunTests.Seeds.Select(seed => new object[] { seed });

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task SaveAtEachBoundaryAndRevisitKeepsTheSameGenerationHistory(long seed)
    {
        _seed = seed;
        if (seed != 0) await StartHero("warrior");
        SewerGenerationState? prior = null;
        for (int depth = 1; depth <= 5; depth++)
        {
            if (depth > 1)
            {
                Hero.Cell = Floor.ExitCell;
                await Act(HeroIntent.Descend());
            }
            var expected = SewerFloorGenerator.GenerateNext(seed, depth, prior);
            Assert.Equal((depth, expected.FloorSeed, expected.EntranceCell, expected.ExitCell),
                (Floor.Depth, Floor.FloorSeed, Floor.EntranceCell, Floor.ExitCell));
            Assert.Equal(expected.SacrificePrize, Floor.SacrificePrize);
            string history = JsonSerializer.Serialize(expected.Generation);
            Assert.Equal(history, JsonSerializer.Serialize(Floor.Generation));
            var terrain = Floor.Terrain.ToArray();
            int nextItem = Dungeon.NextItemId;
            await Resume();
            Assert.Equal(terrain, Floor.Terrain);
            Assert.Equal(expected.SacrificePrize, Floor.SacrificePrize);
            Assert.Equal(history, JsonSerializer.Serialize(Floor.Generation));
            Assert.Equal(nextItem, Dungeon.NextItemId);
            if (depth is > 1 and < 5)
            {
                Hero.Cell = Floor.EntranceCell;
                await Act(HeroIntent.Ascend());
                Assert.Equal(depth - 1, Floor.Depth);
                Assert.Equal(JsonSerializer.Serialize(prior), JsonSerializer.Serialize(Floor.Generation));
                Hero.Cell = Floor.ExitCell;
                await Act(HeroIntent.Descend());
                Assert.Equal(history, JsonSerializer.Serialize(Floor.Generation));
                Assert.Equal(nextItem, Dungeon.NextItemId);
            }
            if (depth < 5)
            {
                var next = SewerFloorGenerator.GenerateNext(seed, depth + 1, Floor.Generation);
                var reference = SewerFloorGenerator.GenerateNext(seed, depth + 1, expected.Generation);
                Assert.Equal(SewerRunTests.Snapshot(seed, reference), SewerRunTests.Snapshot(seed, next));
            }
            prior = expected.Generation;
        }
    }
}
