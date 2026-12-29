using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.ui.spd;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.presentation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.entities;

public sealed class KeysWellsBarricadeAndStatueTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_stage4_tests_" + Guid.NewGuid().ToString("N"));

    public KeysWellsBarricadeAndStatueTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static (int C0, int C1, int C2) PrepareOpenLine(FloorRuntimeState floor, HeroState hero)
    {
        floor.Mobs.Clear();
        floor.Traps.Clear();
        floor.Plants.Clear();
        floor.Heaps.Clear();
        floor.Wells.Clear();
        floor.Items.Clear();

        var y = floor.Size.Height / 2;
        var x = Math.Max(3, floor.Size.Width / 2 - 2);
        var c0 = floor.Size.PointToCell(x, y);
        var c1 = floor.Size.PointToCell(x + 1, y);
        var c2 = floor.Size.PointToCell(x + 2, y);
        foreach (var c in new[] { c0, c1, c2 })
            floor.SetTerrain(c, TerrainType.Empty);
        hero.Cell = c0;
        return (c0, c1, c2);
    }

    [Fact]
    public async Task WeakFloor_SaveInFlight_FallIntoPitAndRevisitTransfersOnce()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var seed = Enumerable.Range(1, 128).First(n => SewerFloorGenerator.Generate(n, 1).WeakFloor != null);
        int distantWell;
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        int itemId;
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: seed));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(runId, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            var weak = floor.WeakFloor!.Value;
            distantWell = Assert.IsType<int>(floor.DistantWellCell);
            var well = floor.Size.CellToPoint(distantWell);
            Assert.True(weak.ContainsInterior(well.X, well.Y));
            Assert.Equal(TerrainType.Chasm, floor.Terrain[distantWell]);
            var gap = floor.Size.PointToCell(weak.Center);
            floor.SetTerrain(gap, TerrainType.Chasm);
            hero.Cell = gap - 1;
            floor.SetTerrain(hero.Cell, TerrainType.EmptySp);
            itemId = dungeon.AllocateItemId(runId);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = itemId, DefinitionId = ItemDefinitionId.RingMight, Quantity = 1 });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Throw(itemId, gap)));
            Assert.Equal(itemId, Assert.Single(floor.FallingItems).ItemId);
            Assert.DoesNotContain(floor.Items, i => i.ItemId == itemId);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 2f);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Step(1, 0)));
            Assert.Equal(gap, hero.Cell);
            RunSaveCompletedEvent? save = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => save = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), "fall"));
            Assert.True(save?.Success, save?.DiagnosticMessage);
            var invalid = JsonNode.Parse(await File.ReadAllTextAsync(store.GetPrimaryPath("fall")))!;
            var items = invalid["dungeon"]!["floors"]![0]!["items"]!.AsArray();
            items.Single(i => i!["falling"]?.GetValue<bool>() == true)!["cell"] = floor.EntranceCell;
            var rejected = RunSaveCodec.DeserializeAndValidate(invalid.ToJsonString());
            Assert.False(rejected.Success);
            Assert.Contains("Invalid falling item", rejected.DiagnosticMessage);
        }
        finally { await arch.DestroyAsync(); }

        var restored = RunTestArchitecture.CreateWithProductionModule(store);
        await restored.InitializeAsync();
        try
        {
            var ctx = restored.Context;
            RunLoadCompletedEvent? load = null;
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => load = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "fall"));
            Assert.True(load?.Success, load?.DiagnosticMessage);
            var run = ctx.GetModel<RunModel>()!;
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var source = dungeon.CurrentFloor;
            Assert.NotNull(source.WeakFloor);
            Assert.Equal(distantWell, source.DistantWellCell);
            var hero = dungeon.Hero!;
            var hp = hero.Hp;
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(
                new SubmitHeroIntentCommand(RunRequestContext.Create(run.CurrentRunId!.Value, RequestId.NewId()), intent));
            await Act(HeroIntent.Wait());
            Assert.Equal(2, dungeon.CurrentDepth);
            var below = dungeon.CurrentFloor;
            Assert.Equal(below.FloorId, run.CurrentFloorId);
            var point = below.Size.CellToPoint(hero.Cell);
            Assert.True(below.PitRoom!.Value.ContainsInterior(point.X, point.Y));
            Assert.Equal(hp - Math.Max(0, hp / 2 - hero.ShieldLimit), hero.Hp);
            var actors = ctx.GetModel<ActorModel>()!;
            Assert.Equal(1 + below.Mobs.Values.Count(m => m.IsAlive), actors.Count);
            Assert.All(source.Mobs.Keys, actor => Assert.False(actors.TryGetEntry(actor, out _)));
            Assert.True(actors.TryGetEntry(hero.ActorId, out _));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Cripple));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Bleeding));
            Assert.True(below.Visibility.IsVisited(hero.Cell) && below.Visibility.IsVisible(hero.Cell));
            Assert.DoesNotContain(below.Mobs.Values, m => m.IsAlive && m.Cell == hero.Cell);
            Assert.Empty(source.FallingItems);
            var landed = Assert.Single(below.Items, i => i.ItemId == itemId);
            hero.Cell = below.EntranceCell;
            await Act(HeroIntent.Ascend());
            Assert.Same(source, dungeon.CurrentFloor);
            await Act(HeroIntent.Descend());
            Assert.Same(below, dungeon.CurrentFloor);
            Assert.Same(landed, Assert.Single(below.Items, i => i.ItemId == itemId));
            RunSaveCompletedEvent? saved = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(
                RunRequestContext.Create(run.CurrentRunId!.Value, RequestId.NewId()), "landed"));
            Assert.True(saved?.Success, saved?.DiagnosticMessage);
            var result = RunSaveCodec.DeserializeAndValidate(await File.ReadAllTextAsync(store.GetPrimaryPath("landed")));
            Assert.True(result.Success, result.DiagnosticMessage);
            Assert.Empty(result.Value!.Floors.Single(f => f.Depth == 1).FallingItems);
            Assert.Single(result.Value.Floors.Single(f => f.Depth == 2).Items, i => i.ItemId == itemId);
        }
        finally { await restored.DestroyAsync(); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FallReview_SeedDeliveryAndFatalFall(bool fatal)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var run = ctx.GetModel<RunModel>()!;
            var id = run.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var source = dungeon.CurrentFloor;
            hero.Cell = source.ExitCell;
            await Act(HeroIntent.Descend());
            var below = dungeon.CurrentFloor;
            await Act(HeroIntent.Ascend());
            var (_, gap, _) = PrepareOpenLine(source, hero);
            source.SetTerrain(gap, TerrainType.Chasm);
            below.Mobs.Clear();
            below.Heaps.Clear();
            for (int i = 0; i < below.Size.Length; i++) below.SetTerrain(i, TerrainType.Wall);
            int landing = Enumerable.Range(1, below.Size.Width - 2).Select(x => below.Size.PointToCell(x, 1))
                .First(i => i != below.EntranceCell && i != below.ExitCell);
            below.SetTerrain(landing, TerrainType.Empty);
            below.SetTerrain(below.EntranceCell, TerrainType.Entrance);
            if (fatal)
            {
                hero.Hp = 1;
                hero.Warrior = hero.Warrior with { Cooldown = 100, Shield = 0, Barrier = 0 };
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 1f);
                int start = hero.Cell;
                await Act(HeroIntent.Step(1, 0));
                Assert.Equal((start, 1, false), (hero.Cell, hero.Hp, dungeon.IsGameOver));
                await Act(HeroIntent.Jump(source.Depth, start, gap));
                Assert.True(dungeon.IsGameOver);
                Assert.Equal(0, hero.Hp);
                Assert.Equal(SimulationPhase.Stopped, ctx.GetModel<SimulationModel>()!.Phase);
                var turns = dungeon.TurnCount;
                await Act(HeroIntent.Wait());
                Assert.Equal(turns, dungeon.TurnCount);
            }
            else
            {
                var seed = dungeon.AllocateItemId(id);
                hero.Belongings.TryCollect(new ItemInstance { ItemId = seed, DefinitionId = ItemDefinitionId.SeedFirebloom });
                await Act(HeroIntent.Throw(seed, gap));
                Assert.Equal(seed, Assert.Single(source.FallingItems).ItemId);
                hero.Cell = source.ExitCell;
                await Act(HeroIntent.Descend());
                Assert.Equal(PlantKind.Firebloom, below.Plants[landing].Kind);
                Assert.DoesNotContain(below.Items, it => it.ItemId == seed);
                Assert.Empty(source.FallingItems);
            }
            Assert.Same(below, dungeon.CurrentFloor);
            Assert.Equal(below.FloorId, run.CurrentFloorId);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData(TerrainType.Water)]
    [InlineData(TerrainType.Empty)]
    public async Task FallReview_InterruptedSearch_CleansesOnlyInWaterAndTransfersStack(TerrainType terrain)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var source = dungeon.CurrentFloor;
            hero.Cell = source.ExitCell;
            await Act(HeroIntent.Descend());
            var below = dungeon.CurrentFloor;
            await Act(HeroIntent.Ascend());
            var (start, gap, _) = PrepareOpenLine(source, hero);
            source.SetTerrain(start, TerrainType.Chasm);
            source.SetTerrain(gap, TerrainType.Chasm);
            below.Mobs.Clear();
            below.Heaps.Clear();
            for (int i = 0; i < below.Size.Length; i++) below.SetTerrain(i, TerrainType.Wall);
            int landing = Enumerable.Range(1, below.Size.Width - 2).Select(x => below.Size.PointToCell(x, 1))
                .First(i => i != below.EntranceCell && i != below.ExitCell);
            below.SetTerrain(landing, terrain);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 2f);
            var item = new ItemInstance { ItemId = dungeon.AllocateItemId(id), DefinitionId = ItemDefinitionId.Ration, Quantity = 3 };
            hero.Belongings.TryCollect(item);
            var stack = hero.Belongings.Backpack.First(i => i.DefinitionId == ItemDefinitionId.Ration);
            var count = stack.Quantity;
            await Act(HeroIntent.Drop(stack.ItemId, 2));
            var pending = Assert.Single(source.FallingItems);
            Assert.Equal(count - 2, stack.Quantity);
            Assert.Equal(2, pending.Quantity);
            BuffRules.ApplyOoze(hero.Buffs);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Cripple, 4f);
            var turns = dungeon.TurnCount;
            var before = ctx.GetModel<SimulationModel>()!.Now;
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal((start, turns), (hero.Cell, dungeon.TurnCount));
            // 移动中浮空会到期，必须先确认。留在深渊上搜索仍应在第一刻被坠落打断。
            await Act(HeroIntent.Search());
            Assert.Equal(before + 1f, ctx.GetModel<SimulationModel>()!.Now);
            Assert.Same(below, dungeon.CurrentFloor);
            Assert.Equal(turns + 1, dungeon.TurnCount);
            Assert.Equal(landing, hero.Cell);
            Assert.Empty(source.FallingItems);
            Assert.Equal(2, Assert.Single(below.Items, i => i.ItemId == pending.ItemId).Quantity);
            Assert.Equal(terrain != TerrainType.Water, BuffRules.HasBuff(hero.Buffs, BuffKind.Ooze));
            var simulation = ctx.GetModel<SimulationModel>()!;
            Assert.Equal(simulation.Now + 1f, hero.NextBuffTickTime);
            Assert.True(ctx.GetModel<ActorModel>()!.TryGetEntry(hero.ActorId, out var entry));
            Assert.Equal(simulation.Now, entry.Time);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData(TerrainType.Wall)]
    [InlineData(TerrainType.Door)]
    public async Task Fall_NoFreeCellKeepsQueue_ThenUsesExistingFloorOnce(TerrainType blocked)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var run = ctx.GetModel<RunModel>()!;
            var id = run.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var source = dungeon.CurrentFloor;
            hero.Cell = source.ExitCell;
            await Act(HeroIntent.Descend());
            var below = dungeon.CurrentFloor;
            Assert.Equal(2, below.Depth);
            await Act(HeroIntent.Ascend());
            Assert.Same(source, dungeon.CurrentFloor);
            var (_, gap, _) = PrepareOpenLine(source, hero);
            source.SetTerrain(gap, TerrainType.Chasm);
            var itemId = dungeon.AllocateItemId(id);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = itemId, DefinitionId = ItemDefinitionId.PotionLiquidFlame, Quantity = 1 });
            await Act(HeroIntent.Throw(itemId, gap));
            Assert.Single(source.FallingItems);
            for (int i = 0; i < below.Size.Length; i++) below.SetTerrain(i, TerrainType.Wall);
            below.Mobs.Clear();
            below.Heaps.Clear();
            var candidate = Enumerable.Range(1, below.Size.Width - 2).Select(x => below.Size.PointToCell(x, 1))
                .First(i => i != below.EntranceCell && i != below.ExitCell);
            below.SetTerrain(candidate, blocked);
            var hp = hero.Hp;
            var before = (hero.Cell, hp, dungeon.TurnCount, run.StateRevision);
            await Act(HeroIntent.Jump(source.Depth, hero.Cell, gap));
            Assert.Same(source, dungeon.CurrentFloor);
            Assert.Equal(before, (hero.Cell, hero.Hp, dungeon.TurnCount, run.StateRevision));
            Assert.Equal(itemId, Assert.Single(source.FallingItems).ItemId);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 2f);
            await Act(HeroIntent.Step(1, 0));
            Assert.Equal(gap, hero.Cell);
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            await Act(HeroIntent.Wait());
            // 下层没有落点时补一刻浮空。腾出落点后下次等待只释放一次落物。
            Assert.Equal(1f, BuffRules.GetBuff(hero.Buffs, BuffKind.Levitation)!.Remaining);
            Assert.Same(source, dungeon.CurrentFloor);
            Assert.Equal(source.FloorId, run.CurrentFloorId);
            Assert.Equal(gap, hero.Cell);
            Assert.Equal(hp, hero.Hp);
            Assert.Equal(itemId, Assert.Single(source.FallingItems).ItemId);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Cripple));
            var landing = candidate;
            below.SetTerrain(landing, TerrainType.HighGrass);
            await Act(HeroIntent.Wait());
            Assert.Same(below, dungeon.CurrentFloor);
            Assert.Equal(landing, hero.Cell);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            Assert.Equal(TerrainType.Grass, below.Terrain[landing]);
            Assert.Equal(2, below.LiquidFire[landing]);
            Assert.Empty(source.FallingItems);
            Assert.DoesNotContain(below.Items, item => item.ItemId == itemId);
            Assert.True(hero.Hp < hp);
            await Act(HeroIntent.Wait());
            Assert.Equal(1, below.LiquidFire[landing]);
            await Act(HeroIntent.Wait());
            Assert.Equal(TerrainType.Embers, below.Terrain[landing]);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Fact]
    public async Task FailedFall_SaveAndReload_RetryMatchesUninterruptedRun()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        int itemId, landing;
        (int Hp, int Turns, float Time, RandomStackState Random) expected;
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var source = dungeon.CurrentFloor;
            hero.Cell = source.ExitCell;
            await Act(HeroIntent.Descend());
            var below = dungeon.CurrentFloor;
            await Act(HeroIntent.Ascend());
            Assert.Same(source, dungeon.CurrentFloor);

            // 保留两层楼梯和居民，关闭下层所有普通落点。
            landing = Enumerable.Range(0, below.Size.Length).First(c => below.Terrain[c] == TerrainType.Empty
                && !below.Mobs.Values.Any(m => m.Cell == c) && !below.Heaps.ContainsKey(c));
            for (int i = 0; i < below.Size.Length; i++)
                if (i != below.EntranceCell && i != below.ExitCell && !below.Mobs.Values.Any(m => m.Cell == i))
                    below.SetTerrain(i, TerrainType.Wall);
            hero.Cell = Enumerable.Range(0, source.Size.Length).First(c => source.Terrain[c] == TerrainType.Empty
                && !source.Mobs.Values.Any(m => m.Cell == c) && !source.Heaps.ContainsKey(c));
            source.SetTerrain(hero.Cell, TerrainType.Chasm);
            itemId = dungeon.AllocateItemId(id);
            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = itemId, DefinitionId = ItemDefinitionId.RingMight, Quantity = 1 }));
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 1f);
            await Act(HeroIntent.Drop(itemId));
            Assert.Same(source, dungeon.CurrentFloor);
            Assert.Equal(itemId, Assert.Single(source.FallingItems).ItemId);

            RunSaveCompletedEvent? save = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => save = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), "blocked"));
            Assert.True(save?.Success, save?.DiagnosticMessage);
            expected = await Retry(arch);
        }
        finally { await arch.DestroyAsync(); }

        var restored = RunTestArchitecture.CreateWithProductionModule(store);
        await restored.InitializeAsync();
        try
        {
            RunLoadCompletedEvent? load = null;
            restored.Context.RegisterEvent<RunLoadCompletedEvent>(e => load = e);
            await restored.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "blocked"));
            Assert.True(load?.Success, load?.DiagnosticMessage);
            Assert.Equal(expected, await Retry(restored));
        }
        finally { await restored.DestroyAsync(); }

        async Task<(int Hp, int Turns, float Time, RandomStackState Random)> Retry(RunTestArchitecture current)
        {
            var ctx = current.Context;
            var run = ctx.GetModel<RunModel>()!;
            var id = run.CurrentRunId!.Value;
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var source = dungeon.CurrentFloor;
            var sim = ctx.GetModel<SimulationModel>()!;
            Assert.Equal(1, source.Depth);
            Assert.Equal(TerrainType.Chasm, source.Terrain[hero.Cell]);
            Assert.Equal(1f, BuffRules.GetBuff(hero.Buffs, BuffKind.Levitation)!.Remaining);
            Assert.Equal(itemId, Assert.Single(source.FallingItems).ItemId);
            Assert.True(dungeon.TryGetFloor(2, out var below));
            Assert.Equal(TerrainType.Wall, below.Terrain[landing]);
            below.SetTerrain(landing, TerrainType.Empty);
            var before = (sim.Now, dungeon.TurnCount);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Same(below, dungeon.CurrentFloor);
            Assert.Equal(below.FloorId, run.CurrentFloorId);
            Assert.Equal((before.Now + 1f, before.TurnCount + 1), (sim.Now, dungeon.TurnCount));
            Assert.Equal(landing, hero.Cell);
            Assert.Empty(source.FallingItems);
            Assert.Equal(landing, Assert.Single(below.Items, i => i.ItemId == itemId).Cell);
            var actors = ctx.GetModel<ActorModel>()!;
            Assert.All(source.Mobs.Keys, actor => Assert.False(actors.TryGetEntry(actor, out _)));
            Assert.True(actors.TryGetEntry(hero.ActorId, out var entry));
            Assert.Equal(sim.Now, entry.Time);
            return (hero.Hp, dungeon.TurnCount, sim.Now, ctx.GetModel<RandomModel>()!.CaptureStack(id));
        }
    }

    [Fact]
    public async Task Landing_PressesTrapOnce_AndWaterCleansesAtEdge()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            PrepareOpenLine(floor, hero);
            int corner = floor.Size.PointToCell(1, 1);
            hero.Cell = corner;
            floor.SetTerrain(corner, TerrainType.SecretTrap);
            floor.SetTerrain(corner + 1, TerrainType.Water);
            floor.SetTerrain(corner + floor.Size.Width, TerrainType.Barricade);
            var trap = new TrapRuntimeState { Cell = corner, Kind = TrapKind.Burning, Active = true, Visible = false };
            floor.Traps[corner] = trap;
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 2f);
            await Act(HeroIntent.Wait());
            Assert.True(trap.Active);
            await Act(HeroIntent.Wait());
            Assert.False(trap.Active);
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));
            Assert.Equal(TerrainType.Embers, floor.Terrain[corner + floor.Size.Width]);
            await Act(HeroIntent.Step(1, 0));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));
            await Act(HeroIntent.Step(-1, 0));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));
            Assert.Equal(TerrainType.InactiveTrap, floor.Terrain[corner]);

            int gas = dungeon.AllocateItemId(id);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = gas, DefinitionId = ItemDefinitionId.PotionToxicGas, Quantity = 1 });
            int target = corner + floor.Size.Width;
            floor.SetTerrain(target + 1, TerrainType.Barricade);
            floor.Plants[target] = new PlantRuntimeState { Cell = target, Kind = PlantKind.Firebloom };
            await Act(HeroIntent.Throw(gas, target));
            Assert.False(floor.Plants.ContainsKey(target));
            Assert.Null(hero.Belongings.FindOwnedAnywhere(gas));
            Assert.Equal(TerrainType.Embers, floor.Terrain[target + 1]);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Poison));
            Assert.True(floor.ToxicGas.ContainsKey(target));
            Assert.True(floor.ToxicGas.ContainsKey(hero.Cell));
        }
        finally { await arch.DestroyAsync(); }
    }

    [Fact]
    public async Task Levitation_EndsOnSolidIslandWithoutTeleporting()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40406L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            PrepareOpenLine(floor, hero);
            int start = floor.EntranceCell;
            int dx = floor.Size.CellToPoint(start).X < floor.Size.Width / 2 ? 1 : -1;
            int gap = start + dx, island = gap + dx;
            for (int i = 0; i < floor.Size.Length; i++) floor.SetTerrain(i, TerrainType.Wall);
            floor.SetTerrain(start, TerrainType.Entrance);
            floor.SetTerrain(gap, TerrainType.Chasm);
            floor.SetTerrain(island, TerrainType.EmptySp);
            hero.Cell = start;
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(
                new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), intent));
            await Act(HeroIntent.Wait());
            await Act(HeroIntent.Step(dx, 0));
            Assert.Equal(start, hero.Cell);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 3f);
            await Act(HeroIntent.MoveTo(island));
            Assert.Equal(gap, hero.Cell);
            await Act(HeroIntent.Step(dx, 0));
            Assert.Equal(island, hero.Cell);
            await Act(HeroIntent.Wait());
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            Assert.Equal(island, hero.Cell);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public void HudKeys_CollapsePreviousFloorsAndTrimLargestGroupsWithoutChangingTheJournal()
    {
        JournalKey[] keys = [new(1, KeyKind.Golden, 2), new(2, KeyKind.Iron, 1),
            new(3, KeyKind.Iron, 3), new(3, KeyKind.Golden, 2), new(3, KeyKind.Crystal, 2),
            new(3, KeyKind.Worn, 1), new(4, KeyKind.Crystal, 1)];
        int[] slots = new int[HudKeyDisplay.Capacity];
        Assert.Equal(6, HudKeyDisplay.Fill(new(3, 0), keys, slots));
        Assert.Equal([0, 1, 2, 2, 3, 4], slots);
        Assert.Equal(3, keys[2].Count);
        Assert.Equal(1, HudKeyDisplay.Fill(new(3, 1), keys, slots));
        Assert.Equal(0, slots[0]);
        Assert.Equal(2, HudKeyDisplay.Fill(new(1, 0), keys, slots));
        Assert.Equal([3, 3], slots[..2]);
        Assert.Equal(0, HudKeyDisplay.Fill(new(1, 0), keys.AsSpan(1), slots));
    }

    [Fact]
    public async Task Keys_PickupIntoKeyRing_UnlockDoorsAndChests_ScopedByDepth()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40401L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            var (c0, c1, c2) = PrepareOpenLine(floor, hero);
            var bagCountBefore = hero.Belongings.Backpack.Count;

            // 1. 铁钥匙/金钥匙/水晶钥匙拾取后直接进入钥匙环，不占背包格
            floor.Items.Add(new GroundItemState { ItemId = dungeon.AllocateItemId(runId), Kind = GroundItemKind.Equipment, DefinitionId = ItemDefinitionId.IronKey, Quantity = 1, Identified = true, Cell = c1 });
            floor.Items.Add(new GroundItemState { ItemId = dungeon.AllocateItemId(runId), Kind = GroundItemKind.Equipment, DefinitionId = ItemDefinitionId.GoldenKey, Quantity = 1, Identified = true, Cell = c1 });
            floor.Items.Add(new GroundItemState { ItemId = dungeon.AllocateItemId(runId), Kind = GroundItemKind.Equipment, DefinitionId = ItemDefinitionId.CrystalKey, Quantity = 2, Identified = true, Cell = c1 });

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(bagCountBefore, hero.Belongings.Backpack.Count);
            Assert.Equal(1, hero.KeyRing.GetCount(1, KeyKind.Iron));
            Assert.Equal(1, hero.KeyRing.GetCount(1, KeyKind.Golden));
            Assert.Equal(2, hero.KeyRing.GetCount(1, KeyKind.Crystal));

            var snap = dungeon.BuildViewSnapshot();
            Assert.Equal(1, snap.Hero.IronKeys);
            Assert.Equal(1, snap.Hero.GoldenKeys);
            Assert.Equal(2, snap.Hero.CrystalKeys);

            // 2. 锁门消耗 1 把铁钥匙解锁为普通门，再踏入
            floor.SetTerrain(c2, TerrainType.LockedDoor);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(TerrainType.Door, floor.Terrain[c2]);
            Assert.Equal(0, hero.KeyRing.GetCount(1, KeyKind.Iron));

            // 无铁钥匙时无法解锁另一扇锁门（即便第 2 层有铁钥匙也不能跨层通用）
            hero.KeyRing.AddKey(2, KeyKind.Iron, 1);
            floor.SetTerrain(c2, TerrainType.LockedDoor);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(TerrainType.LockedDoor, floor.Terrain[c2]);
            Assert.Equal(1, hero.KeyRing.GetCount(2, KeyKind.Iron));

            // 3. 水晶门消耗 1 把水晶钥匙开启为 Empty
            floor.SetTerrain(c2, TerrainType.CrystalDoor);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(TerrainType.Empty, floor.Terrain[c2]);
            Assert.Equal(1, hero.KeyRing.GetCount(1, KeyKind.Crystal));

            // 4. 金宝箱消耗金钥匙，水晶宝箱消耗水晶钥匙
            var goldHeap = new GroundHeapState { Cell = c2, Kind = GroundHeapKind.LockedChest };
            goldHeap.Items.Add(new ItemInstance { ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.Gold, Quantity = 55, Identified = true });
            floor.Heaps[c2] = goldHeap;
            var goldBefore = hero.Gold;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(floor.Heaps.ContainsKey(c2));
            Assert.Equal(0, hero.KeyRing.GetCount(1, KeyKind.Golden));
            Assert.Equal(goldBefore + 55, hero.Gold);

            hero.Cell = c1;
            var crystalHeap = new GroundHeapState { Cell = c2, Kind = GroundHeapKind.CrystalChest };
            var ringPrizeId = dungeon.AllocateItemId(runId);
            crystalHeap.Items.Add(new ItemInstance { ItemId = ringPrizeId, DefinitionId = ItemDefinitionId.RingHaste, Quantity = 1, Level = 1, Identified = false });
            floor.Heaps[c2] = crystalHeap;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(floor.Heaps.ContainsKey(c2));
            Assert.Equal(0, hero.KeyRing.GetCount(1, KeyKind.Crystal));
            Assert.Contains(hero.Belongings.Backpack, i => i.ItemId == ringPrizeId);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Barricade_BlocksMovement_AndBurnsViaPotionWandsAndFirebloom()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40402L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            var (c0, c1, c2) = PrepareOpenLine(floor, hero);

            // 1. 直接行走被木质路障阻挡
            floor.SetTerrain(c1, TerrainType.Barricade);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(c0, hero.Cell);
            Assert.Equal(TerrainType.Barricade, floor.Terrain[c1]);

            async Task WaitForFire(int blocked)
            {
                Assert.Equal(TerrainType.Barricade, floor.Terrain[blocked]);
                int turns = floor.LiquidFire[blocked];
                Assert.InRange(turns, 1, 4);
                for (int i = 0; i < turns; i++)
                {
                    Assert.Equal(turns - i, floor.LiquidFire[blocked]);
                    await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                        RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
                }
                Assert.Equal(TerrainType.Embers, floor.Terrain[blocked]);
            }

            // 2. 液火由相邻格蔓延至路障，燃尽才可通行。
            var flamePotId = dungeon.AllocateItemId(runId);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = flamePotId, DefinitionId = ItemDefinitionId.PotionLiquidFlame, Quantity = 1, Identified = true });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(flamePotId, c1)));
            Assert.Equal(4, floor.LiquidFire[c1]);
            await WaitForFire(c1);

            // 3. 焰浪法杖烧毁路障
            floor.SetTerrain(c2, TerrainType.Barricade);
            var fireWandId = dungeon.AllocateItemId(runId);
            var fireWand = new ItemInstance { ItemId = fireWandId, DefinitionId = ItemDefinitionId.WandFireblast, Quantity = 1, Level = 1, Identified = true };
            fireWand.InitializeMagicState();
            hero.Belongings.TryCollect(fireWand);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(fireWandId, c2)));
            await WaitForFire(c2);

            // 4. 解离法杖穿透摧毁路障
            floor.SetTerrain(c2, TerrainType.Barricade);
            var disintWandId = dungeon.AllocateItemId(runId);
            var disintWand = new ItemInstance { ItemId = disintWandId, DefinitionId = ItemDefinitionId.WandDisintegration, Quantity = 1, Level = 1, Identified = true };
            disintWand.InitializeMagicState();
            hero.Belongings.TryCollect(disintWand);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(disintWandId, c2)));
            Assert.Equal(TerrainType.Embers, floor.Terrain[c2]);

            // 5. 火焰花在相邻格触发可蔓延烧毁路障
            floor.SetTerrain(c1, TerrainType.Empty);
            floor.SetTerrain(c2, TerrainType.Barricade);
            floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = PlantKind.Firebloom };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(TerrainType.Embers, floor.Terrain[c2]);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task HealthAndAwarenessWells_AffectHeroAndThrownItems_AndBecomeEmptyWell()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40403L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            var (c0, c1, c2) = PrepareOpenLine(floor, hero);

            var effects = new List<DungeonFeedbackEvent>();
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => effects.AddRange(e.Snapshot.Feedback.Where(f => f.TriggeredWell != null)));
            // 1. 治疗之井：英雄踩入 -> 满血、饱食、清毒、解除穿戴装备诅咒，井变干涸
            hero.Hp = 5;
            hero.Hunger.Level = 350f;
            BuffRules.ApplyPoison(hero.Buffs, 6);
            hero.EquippedWeapon!.Cursed = true;
            floor.SetTerrain(c1, TerrainType.Well);
            floor.Wells[c1] = WellKind.Health;
            floor.Visibility.MarkMapped(c1);

            var snapBefore = dungeon.BuildViewSnapshot();
            Assert.Contains(snapBefore.KnownWells, w => w.Cell == c1 && w.Kind == WellKind.Health);
            var health = Assert.Single(DungeonField.Visible(snapBefore), e => e.Cell == c1 && e.Field.Profile == "healing");
            Assert.Equal(.5f, health.Field.Interval);
            Assert.False(health.Field.Light);

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(hero.MaxHp, hero.Hp);
            Assert.True(hero.Hunger.Level <= 5f);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Poison));
            Assert.False(hero.EquippedWeapon.Cursed);
            Assert.Equal(TerrainType.EmptyWell, floor.Terrain[c1]);
            Assert.False(floor.Wells.ContainsKey(c1));
            Assert.DoesNotContain(DungeonField.Visible(dungeon.BuildViewSnapshot()), e => e.Field.Profile == "healing");
            var healed = Assert.Single(effects);
            Assert.Equal(15, healed.Amount);
            Assert.Equal(20, healed.DisplayAmount);

            // 2. 治疗之井：向井中投掷受诅咒物品 -> 净化诅咒并消耗井水
            hero.Cell = c0;
            floor.SetTerrain(c2, TerrainType.Well);
            floor.Wells[c2] = WellKind.Health;
            var cursedRingId = dungeon.AllocateItemId(runId);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = cursedRingId, DefinitionId = ItemDefinitionId.RingMight, Quantity = 1, Level = 0, Identified = false, Cursed = true });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(cursedRingId, c2)));
            var purifiedGround = floor.Items.Single(i => i.ItemId == cursedRingId);
            Assert.False(purifiedGround.Cursed);
            Assert.Equal(TerrainType.EmptyWell, floor.Terrain[c2]);

            // 3. 洞察之井：投掷未鉴定物品 -> 立即鉴定并消耗井水
            floor.Items.Clear();
            floor.SetTerrain(c2, TerrainType.Well);
            floor.Wells[c2] = WellKind.Awareness;
            var unidSwordId = dungeon.AllocateItemId(runId);
            hero.Belongings.TryCollect(new ItemInstance { ItemId = unidSwordId, DefinitionId = ItemDefinitionId.HandAxe, Quantity = 1, Level = 2, Identified = false });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(unidSwordId, c2)));
            var idGround = floor.Items.Single(i => i.ItemId == unidSwordId);
            Assert.True(idGround.Identified);
            Assert.Equal(TerrainType.EmptyWell, floor.Terrain[c2]);

            // 4. 觉察之泉只感应物堆并揭示暗门和陷阱。
            hero.Cell = c0;
            hero.EquippedArmor!.Identified = false;
            var secretDoorCell = floor.Size.PointToCell(2, 2);
            var secretTrapCell = floor.Size.PointToCell(2, 3);
            floor.SetTerrain(secretDoorCell, TerrainType.SecretDoor);
            floor.SetTerrain(secretTrapCell, TerrainType.SecretTrap);
            floor.Traps[secretTrapCell] = new TrapRuntimeState { Cell = secretTrapCell, Kind = TrapKind.Alarm, Visible = false, Active = true };
            floor.SetTerrain(c1, TerrainType.Well);
            floor.Wells[c1] = WellKind.Awareness;
            var awareness = Assert.Single(DungeonField.Visible(dungeon.BuildViewSnapshot()), e => e.Cell == c1 && e.Field.Profile == "question");
            Assert.Equal(.3f, awareness.Field.Interval);
            var mapped = floor.Visibility.CaptureMapped();

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.True(hero.EquippedArmor.Identified);
            Assert.Equal(TerrainType.Door, floor.Terrain[secretDoorCell]);
            Assert.Equal(TerrainType.Trap, floor.Terrain[secretTrapCell]);
            Assert.True(floor.Traps[secretTrapCell].Visible);
            Assert.Equal(mapped.ToArray(), floor.Visibility.CaptureMapped().ToArray());
            Assert.Equal(new[] { DungeonFeedbackKind.HeroHealed, DungeonFeedbackKind.BuffCleared,
                DungeonFeedbackKind.ItemIdentified, DungeonFeedbackKind.WellUsed }, effects.Select(e => e.Kind));
            Assert.Equal(TerrainType.EmptyWell, floor.Terrain[c1]);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task AnimatedStatue_And_RatKing_Behaviors_AndDepth5Spawn()
    {
        // 验证第 5 层固定在 RatKingRoom 中生成鼠王 NPC
        var depth5 = SewerFloorGenerator.Generate(123456L, depth: 5);
        Assert.Contains(depth5.MobSpawns, m => m.Kind == MobKind.RatKing && m.IsPassiveNpc);

        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40404L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            hero.Hp = 200;
            hero.MaxHp = 200;
            var (c0, c1, c2) = PrepareOpenLine(floor, hero);

            // 1. 活体雕像：待机静止，攻击惊醒，阵亡后必掉已鉴定的携带武器
            var statueId = actors.AllocateActorId(runId);
            var statue = MobState.Create(statueId, MobKind.Statue, c1, depth: 2);
            var statueWeaponId = dungeon.AllocateItemId(runId);
            statue.LootItems.Add(new ItemInstance
            {
                ItemId = statueWeaponId,
                DefinitionId = ItemDefinitionId.Spear,
                Quantity = 1,
                Level = 2,
                Identified = false,
                Cursed = true
            });
            floor.Mobs[statueId] = statue;
            actors.RegisterActor(runId, statueId, sim.Now, 0.5f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            // 等待回合时雕像不主动攻击
            var hpBeforeWait = hero.Hp;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.True(statue.IsPassiveNpc);
            Assert.Equal(hpBeforeWait, hero.Hp);

            // 攻击雕像将其唤醒并击杀 -> 掉落已鉴定无诅咒的武器
            statue.Hp = 1;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(statue.IsPassiveNpc);
            Assert.False(statue.IsAlive);
            var droppedWeapon = floor.Items.Single(i => i.ItemId == statueWeaponId);
            Assert.True(droppedWeapon.Identified);
            Assert.False(droppedWeapon.Cursed);

            // 2. 鼠王 NPC：撞击只对话不掉血、法杖/投掷不伤害、不攻击英雄
            var ratKingId = actors.AllocateActorId(runId);
            var ratKing = MobState.Create(ratKingId, MobKind.RatKing, c1, depth: 5);
            floor.Mobs[ratKingId] = ratKing;
            actors.RegisterActor(runId, ratKingId, sim.Now, 0.5f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var rkHpBefore = ratKing.Hp;
            var talkTurn = dungeon.TurnCount;
            var talkTime = sim.Now;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.True(ratKing.IsAlive);
            Assert.Equal(rkHpBefore, ratKing.Hp);
            Assert.Equal(MobAiState.Wandering, ratKing.AiState);
            Assert.Equal(AdventureAction.RatAwake, dungeon.CaptureMessages()[^1]!.Action);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(AdventureAction.RatBusy, dungeon.CaptureMessages()[^1]!.Action);
            Assert.Equal(talkTurn, dungeon.TurnCount);
            Assert.Equal(talkTime, sim.Now);
            Assert.Equal(c1, ratKing.Cell);

            var wandId = dungeon.AllocateItemId(runId);
            var wand = new ItemInstance { ItemId = wandId, DefinitionId = ItemDefinitionId.WandMagicMissile, Quantity = 1, Level = 3, Identified = true };
            wand.InitializeMagicState();
            hero.Belongings.TryCollect(wand);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(wandId, ratKing.Cell)));
            Assert.True(ratKing.IsAlive);
            Assert.Equal(rkHpBefore, ratKing.Hp);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task SaveV5_RoundTripsKeysWellsStatueRatKing_AndLoadsLegacyV5WithoutNewFields()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        string rawJson;
        int wellCell, statueCell;

        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40405L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            foreach (var existingMob in floor.Mobs.Values.ToList())
                actors.RemoveActor(runId, existingMob.ActorId);
            var (_, c1, c2) = PrepareOpenLine(floor, hero);
            wellCell = c1;
            statueCell = c2;

            hero.KeyRing.AddKey(1, KeyKind.Iron, 2);
            hero.KeyRing.AddKey(1, KeyKind.Crystal, 1);
            hero.KeyRing.AddKey(3, KeyKind.Golden, 1);

            floor.SetTerrain(c1, TerrainType.Well);
            floor.Wells[c1] = WellKind.Awareness;

            var statueId = actors.AllocateActorId(runId);
            var statue = MobState.Create(statueId, MobKind.Statue, c2, depth: 1);
            floor.Mobs[statueId] = statue;
            actors.RegisterActor(runId, statueId, sim.Now, 1f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "stage4_slot"));
            Assert.True(saveEvt?.Success, saveEvt?.DiagnosticMessage);
            rawJson = await File.ReadAllTextAsync(store.GetPrimaryPath("stage4_slot"));
        }
        finally
        {
            await arch.DestroyAsync();
        }

        // 1. 完整读档往返验证
        var arch2 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch2.InitializeAsync();
        try
        {
            var ctx2 = arch2.Context;
            RunLoadCompletedEvent? loadEvt = null;
            ctx2.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await ctx2.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "stage4_slot"));
            Assert.True(loadEvt?.Success, loadEvt?.DiagnosticMessage);

            var dm = ctx2.GetModel<DungeonModel>()!;
            Assert.Equal(2, dm.Hero!.KeyRing.GetCount(1, KeyKind.Iron));
            Assert.Equal(1, dm.Hero.KeyRing.GetCount(1, KeyKind.Crystal));
            Assert.Equal(1, dm.Hero.KeyRing.GetCount(3, KeyKind.Golden));
            Assert.Equal(WellKind.Awareness, dm.CurrentFloor.Wells[wellCell]);
            var loadedStatue = dm.CurrentFloor.Mobs.Values.Single(m => m.Kind == MobKind.Statue);
            Assert.Equal(statueCell, loadedStatue.Cell);
            Assert.True(loadedStatue.IsPassiveNpc);
        }
        finally
        {
            await arch2.DestroyAsync();
        }

        // 2. 验证旧版 v5 存档（不含 keys / wells / isPassiveNpc 字段）仍完全向后兼容
        var node = JsonNode.Parse(rawJson)!.AsObject();
        node["dungeon"]!["hero"]!.AsObject().Remove("keys");
        var f0 = node["dungeon"]!["floors"]![0]!.AsObject();
        f0.Remove("wells");
        foreach (var m in f0["mobs"]!.AsArray())
            m!.AsObject().Remove("isPassiveNpc");
        var legacyResult = RunSaveCodec.DeserializeAndValidate(node.ToJsonString());
        Assert.True(legacyResult.Success, legacyResult.DiagnosticMessage);
        Assert.Empty(legacyResult.Value!.Floors[0].Wells);
    }
}
