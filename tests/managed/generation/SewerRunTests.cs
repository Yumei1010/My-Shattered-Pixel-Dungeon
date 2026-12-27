using System.Text.Json;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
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
        foreach (var item in floor.GroundItems
                     .Concat(floor.HeapSpawns.IsDefault ? [] : floor.HeapSpawns.SelectMany(h => h.Items))
                     .Concat(floor.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot)))
            if (item.SpellbookPages != null) yield return $"book {item.Cell} {item.SpellbookPages}";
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewlyCreatedFloorsRespectArtifactsObtainedBetweenFloors(bool exhausted)
    {
        static IEnumerable<string> Artifacts(FloorRuntimeState f) =>
            f.Items.Concat(f.FallingItems).Where(i => i.Artifact != null).Select(i => i.DefinitionId)
                .Concat(f.Heaps.Values.SelectMany(h => h.Items).Concat(f.Mobs.Values.SelectMany(m => m.LootItems))
                    .Where(i => i.Artifact != null).Select(i => i.DefinitionId));
        _seed = 20260505;
        await StartHero("warrior");
        // 该双神器样本与预览使用同一解锁进度，炼金房不放残页。
        for (int i = 0; i < 4; i++)
        {
            var page = ItemInstance.Create(Dungeon.AllocateItemId(Run), ItemDefinitionId.AlchemyPage, 1, 0, true, false);
            Floor.Items.Add(GroundItemState.FromItemInstance(page, Hero.Cell, i));
            await Act(HeroIntent.PickUp(Hero.Cell, page.ItemId));
        }
        var original = SewerFloorGenerator.Generate(_seed, 3);
        var natural = original.GroundItems.Concat(original.HeapSpawns.SelectMany(h => h.Items))
            .Concat(original.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot))
            .Where(i => ItemCatalog.Get(i.ResolvedDefinitionId).Category == ItemCategory.Artifact)
            .Select(i => i.ResolvedDefinitionId).ToArray();
        Assert.Equal(2, natural.Length);
        for (int depth = 2; depth <= 5; depth++)
        {
            if (depth == 3)
            {
                var reserved = exhausted ? ItemCatalog.All.Where(d => d.Category == ItemCategory.Artifact &&
                    ScrollRules.CanTransmute(d)).Select(d => d.Id).ToArray() : natural;
                foreach (string id in reserved) Give(id);
                await Resume();
            }
            Hero.Cell = Floor.ExitCell;
            await Act(HeroIntent.Descend());
            Assert.Equal(depth, Floor.Depth);
            var ids = Dungeon.CaptureFloors().SelectMany(Artifacts)
                .Concat(Bag.ArtifactIds.Keys).ToArray();
            Assert.Equal(ids.Length, ids.Distinct().Count());
            if (depth == 3)
            {
                Assert.Equal(exhausted ? 0 : 2, Artifacts(Floor).Count());
                Assert.NotEqual(0, Floor.Generation!.Loot!.AdditionalArtifacts);
            }
            await Resume();
        }
    }

    private void CheckRuntime(SewerFloorData expected)
    {
        static void CheckItem(GroundItemSpec spec, ItemInstance item)
        {
            if (spec.ResolvedDefinitionId == ItemDefinitionId.UnstableSpellbook)
            {
                Assert.True(SpellbookRules.ValidPages(spec.SpellbookPages, spec.Level));
                Assert.Equal(spec.SpellbookPages, item.Artifact!.Pages);
            }
            Assert.Equal((spec.ResolvedDefinitionId, spec.Quantity, spec.Level, spec.Cursed, spec.Identified,
                spec.CursedKnown || spec.Identified, spec.Glyph, spec.Modifier),
                (item.DefinitionId, item.Quantity, item.Level, item.Cursed, item.Identified,
                item.CursedKnown, item.Glyph, item.Modifier));
        }
        // 入口指南在生成后追加。炼金残页在房间生成中占位，也须核对实例和页号。
        var ground = Floor.Items.Where(i => i.DefinitionId is not (ItemDefinitionId.Guidebook or ItemDefinitionId.GuidePage))
            .OrderBy(i => i.Cell).ThenBy(i => i.ItemId).ToArray();
        Assert.Equal(expected.GroundItems.Length, ground.Length);
        foreach (var (spec, item) in expected.GroundItems.OrderBy(i => i.Cell).Zip(ground))
        {
            Assert.Equal((spec.Cell, spec.Hidden, spec.Page), (item.Cell, item.Hidden, item.Page));
            CheckItem(spec, item.ToItemInstance());
        }
        Assert.Equal(expected.HeapSpawns.IsDefault ? 0 : expected.HeapSpawns.Length, Floor.Heaps.Count);
        foreach (var spec in expected.HeapSpawns.IsDefault ? [] : expected.HeapSpawns)
        {
            var heap = Floor.Heaps[spec.Cell];
            Assert.Equal(spec.Kind, heap.Kind);
            Assert.Equal(spec.Items.Length, heap.Items.Count);
            foreach (var (prize, item) in spec.Items.Zip(heap.Items)) CheckItem(prize, item);
        }
        var actors = Floor.Mobs.Values.OrderBy(m => m.ActorId.Value).ToArray();
        Assert.Equal(expected.MobSpawns.Length, actors.Length);
        foreach (var (spec, actor) in expected.MobSpawns.Zip(actors))
        {
            Assert.Equal((spec.Kind, spec.Variant, spec.ThiefArtifact), (actor.Kind, actor.Variant, actor.ThiefArtifact));
            // P2-01 A-M1 至 A-M8。检查实例化属性，防止变体沿用基础怪的经验或等级上限。
            (int, int, int, int, int)? stats = spec.Kind switch
            {
                MobKind.Rat when spec.Variant == MobVariant.Albino => (12, 8, 2, 2, 5),
                MobKind.Rat => (8, 8, 2, 1, 5),
                MobKind.Snake => (4, 10, 25, 2, 7),
                MobKind.Gnoll when spec.Variant == MobVariant.GnollExile => (24, 15, 6, 2, 8),
                MobKind.Gnoll => (12, 10, 4, 2, 8),
                MobKind.Swarm => (50, 10, 5, 3, 9),
                MobKind.Crab => (spec.Variant == MobVariant.HermitCrab ? 25 : 15, 12, 5, 4, 9),
                MobKind.Slime => (20, 12, 5, 4, 9),
                MobKind.Thief => (20, 12, 12, 5, 11),
                _ => null
            };
            if (stats.HasValue)
                Assert.Equal(stats.Value, (actor.MaxHp, actor.AttackSkill, actor.DefenseSkill, actor.ExpReward, actor.MaxExpLevel));
            Assert.Equal(spec.CarriedLoot.IsDefault ? 0 : spec.CarriedLoot.Length, actor.LootItems.Count);
            if (!spec.CarriedLoot.IsDefault)
                foreach (var (prize, item) in spec.CarriedLoot.Zip(actor.LootItems)) CheckItem(prize, item);
        }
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
            var expected = SewerFloorGenerator.GenerateNext(seed, depth, prior, journalPages: Hero.Quests.Pages);
            Assert.Equal((depth, expected.FloorSeed, expected.EntranceCell, expected.ExitCell),
                (Floor.Depth, Floor.FloorSeed, Floor.EntranceCell, Floor.ExitCell));
            Assert.Equal(expected.SacrificePrize, Floor.SacrificePrize);
            CheckRuntime(expected);
            string history = JsonSerializer.Serialize(expected.Generation);
            Assert.Equal(history, JsonSerializer.Serialize(Floor.Generation));
            var terrain = Floor.Terrain.ToArray();
            int nextItem = Dungeon.NextItemId;
            await Resume();
            Assert.Equal(terrain, Floor.Terrain);
            Assert.Equal(expected.SacrificePrize, Floor.SacrificePrize);
            CheckRuntime(expected);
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
