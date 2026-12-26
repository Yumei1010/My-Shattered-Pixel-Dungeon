using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.entities;

public sealed class PlantsHeapsAndEntitiesTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_stage3_tests_" + Guid.NewGuid().ToString("N"));

    public PlantsHeapsAndEntitiesTests()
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

    private static (int BaseCell, int TargetCell) PrepareOpenAdjacentPair(FloorRuntimeState floor, HeroState hero)
    {
        floor.Mobs.Clear();
        floor.Traps.Clear();
        floor.Plants.Clear();
        floor.Heaps.Clear();
        floor.Items.Clear();

        for (var y = 3; y < floor.Size.Height - 3; y++)
        for (var x = 3; x < floor.Size.Width - 3; x++)
        {
            var c0 = floor.Size.PointToCell(x, y);
            var c1 = floor.Size.PointToCell(x + 1, y);
            if (floor.Terrain[c0] == TerrainType.Empty && floor.Terrain[c1] == TerrainType.Empty)
            {
                hero.Cell = c0;
                return (c0, c1);
            }
        }

        var fallback0 = floor.Size.PointToCell(floor.Size.Width / 2, floor.Size.Height / 2);
        var fallback1 = fallback0 + 1;
        floor.SetTerrain(fallback0, TerrainType.Empty);
        floor.SetTerrain(fallback1, TerrainType.Empty);
        hero.Cell = fallback0;
        return (fallback0, fallback1);
    }

    [Fact]
    public async Task AllTwelvePlants_TriggerExpectedEffects_AndSeedThrowingPlants()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40301L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            hero.Hp = 60;
            hero.MaxHp = 100;
            var (c0, c1) = PrepareOpenAdjacentPair(floor, hero);

            // 1. 投掷烈焰花种子在 c1 种植，随后踩踏触发燃烧
            var seedId = dungeon.AllocateItemId(runId);
            hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = seedId,
                DefinitionId = ItemDefinitionId.SeedFirebloom,
                Quantity = 1,
                Identified = true
            });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(seedId, c1)));
            Assert.True(floor.Plants.TryGetValue(c1, out var planted));
            Assert.Equal(PlantKind.Firebloom, planted!.Kind);

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(floor.Plants.ContainsKey(c1));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));

            // 2. 魔皇草按治疗药剂的清单净化，保留燃烧。
            hero.Cell = c0;
            BuffRules.ApplyPoison(hero.Buffs, 6);
            floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = PlantKind.Mageroyal };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Burning));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Poison));

            // 3. 踩踏后的状态，地根草单独记录护甲值。
            foreach (var (kind, expectedBuff) in new[]
                     {
                         (PlantKind.Sungrass, BuffKind.Sungrass),
                         (PlantKind.Swiftthistle, BuffKind.TimeBubble),
                         (PlantKind.Starflower, BuffKind.Bless),
                         (PlantKind.Sorrowmoss, BuffKind.Poison),
                         (PlantKind.Blindweed, BuffKind.Blindness),
                         (PlantKind.Stormvine, BuffKind.Vertigo),
                         (PlantKind.Icecap, BuffKind.Frost)
                     })
            {
                hero.Buffs.Clear();
                hero.Hp = 70;
                hero.Cell = c0;
                floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = kind };
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
                Assert.False(floor.Plants.ContainsKey(c1));
                Assert.True(BuffRules.HasBuff(hero.Buffs, expectedBuff), $"Plant {kind} should apply {expectedBuff}");
            }

            hero.Buffs.Clear();
            hero.Cell = c0;
            floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = PlantKind.Earthroot };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(hero.MaxHp, hero.RootArmor);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Bless));

            // 4. 腐莓枯萎时返种，激活时释放毒气。
            hero.Buffs.Clear();
            hero.Cell = c0;
            floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = PlantKind.Rotberry };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Poison));
            Assert.Contains(c1, floor.ToxicGas.Keys);
            Assert.Contains(floor.Items, it => it.DefinitionId == ItemDefinitionId.SeedRotberry && it.Cell == c1);

            // 5. 消逝叶触发后传送离开原格
            hero.Buffs.Clear();
            hero.Cell = c0;
            floor.Plants[c1] = new PlantRuntimeState { Cell = c1, Kind = PlantKind.Fadeleaf };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.NotEqual(c1, hero.Cell);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Piranha_Mimic_Chest_And_TombWraith_CoreLoopsWorkEndToEnd()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40302L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;
            hero.Hp = 150;
            hero.MaxHp = 150;
            var (c0, c1) = PrepareOpenAdjacentPair(floor, hero);

            // 1. 食人鱼离水立即暴毙并掉落神秘生肉
            var piranhaCell = c1 + 1;
            floor.SetTerrain(piranhaCell, TerrainType.Empty);
            var piranhaId = actors.AllocateActorId(runId);
            var piranha = MobState.Create(piranhaId, MobKind.Piranha, piranhaCell, depth: 2);
            floor.Mobs[piranhaId] = piranha;
            actors.RegisterActor(runId, piranhaId, sim.Now, 0.5f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.False(piranha.IsAlive);
            Assert.Contains(floor.Items, it => it.DefinitionId == ItemDefinitionId.MysteryMeat && it.Cell == piranhaCell);

            // 2. 伪装拟态怪：不主动醒来；触碰后显形并突袭咬伤英雄；击杀后掉落携带战利品
            var mimicId = actors.AllocateActorId(runId);
            var mimic = MobState.Create(mimicId, MobKind.Mimic, c1, depth: 2);
            var prizeItemId = dungeon.AllocateItemId(runId);
            mimic.LootItems.Add(new ItemInstance
            {
                ItemId = prizeItemId,
                DefinitionId = ItemDefinitionId.RingHaste,
                Quantity = 1,
                Level = 1,
                Identified = false
            });
            floor.Mobs[mimicId] = mimic;
            actors.RegisterActor(runId, mimicId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var hpBeforeBump = hero.Hp;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(mimic.IsHiddenMimic);
            Assert.Equal(MobAiState.Hunting, mimic.AiState);
            Assert.True(hero.Hp <= hpBeforeBump);

            mimic.Hp = 1;
            mimic.SawHeroLastTurn = false;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(mimic.IsAlive);
            Assert.Contains(floor.Items, it => it.ItemId == prizeItemId && it.Cell == c1);

            // 3. 古旧墓碑：踩踏开启掉落物品并在四周召唤怨灵（HP=1，飞行）
            floor.Items.Clear();
            var pt1 = floor.Size.CellToPoint(c1);
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                floor.SetTerrain(floor.Size.PointToCell(pt1.X + dx, pt1.Y + dy), TerrainType.Empty);

            var tombLootId = dungeon.AllocateItemId(runId);
            var tombHeap = new GroundHeapState { Cell = c1, Kind = GroundHeapKind.Tomb };
            tombHeap.Items.Add(new ItemInstance
            {
                ItemId = tombLootId,
                DefinitionId = ItemDefinitionId.Gold,
                Quantity = 40,
                Identified = true
            });
            floor.Heaps[c1] = tombHeap;
            var goldBefore = hero.Gold;
            long collected = hero.GoldCollected;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.False(floor.Heaps.ContainsKey(c1));
            Assert.Equal(goldBefore + 40, hero.Gold);
            Assert.Equal(collected + 40, hero.GoldCollected);
            var wraiths = floor.Mobs.Values.Where(m => m.IsAlive && m.Kind == MobKind.Wraith).ToList();
            Assert.NotEmpty(wraiths);
            Assert.All(wraiths, w =>
            {
                Assert.Equal(1, w.MaxHp);
                Assert.True(w.Flying);
            });
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task PersistenceV5_RoundTripsPlantsHeapsAndMimics_AndLoadsLegacyV5WithoutNewFields()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        string savedJson;
        int plantCell, heapCell, mimicLootId;

        var arch1 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch1.InitializeAsync();
        try
        {
            var ctx = arch1.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 40309L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;

            var open = Enumerable.Range(0, floor.Size.Length)
                .Where(c => c != hero.Cell && floor.Terrain[c] == TerrainType.Empty
                    && !floor.Plants.ContainsKey(c) && !floor.Heaps.ContainsKey(c)
                    && floor.Mobs.Values.All(m => m.Cell != c))
                .Take(3)
                .ToArray();
            plantCell = open[0];
            heapCell = open[1];
            var mimicCell = open[2];

            floor.Plants[plantCell] = new PlantRuntimeState { Cell = plantCell, Kind = PlantKind.Starflower };
            var chest = new GroundHeapState { Cell = heapCell, Kind = GroundHeapKind.CrystalChest };
            chest.Items.Add(new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId),
                DefinitionId = ItemDefinitionId.WandFireblast,
                Quantity = 1,
                Level = 1,
                Identified = false
            });
            chest.Items[0].InitializeMagicState();
            floor.Heaps[heapCell] = chest;

            var mimicId = actors.AllocateActorId(runId);
            var mimic = MobState.Create(mimicId, MobKind.Mimic, mimicCell, depth: 1);
            mimicLootId = dungeon.AllocateItemId(runId);
            mimic.LootItems.Add(new ItemInstance
            {
                ItemId = mimicLootId,
                DefinitionId = ItemDefinitionId.Shortsword,
                Quantity = 1,
                Level = 1,
                Identified = false
            });
            floor.Mobs[mimicId] = mimic;
            actors.RegisterActor(runId, mimicId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "stage3_slot"));
            Assert.True(saveEvt?.Success, saveEvt?.DiagnosticMessage);
            savedJson = await File.ReadAllTextAsync(store.GetPrimaryPath("stage3_slot"));
        }
        finally
        {
            await arch1.DestroyAsync();
        }

        // 1. 完整往返读档验证
        var arch2 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch2.InitializeAsync();
        try
        {
            var ctx2 = arch2.Context;
            RunLoadCompletedEvent? loadEvt = null;
            ctx2.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await ctx2.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "stage3_slot"));
            Assert.True(loadEvt?.Success, loadEvt?.DiagnosticMessage);

            var floor = ctx2.GetModel<DungeonModel>()!.CurrentFloor;
            Assert.Equal(PlantKind.Starflower, floor.Plants[plantCell].Kind);
            Assert.Equal(GroundHeapKind.CrystalChest, floor.Heaps[heapCell].Kind);
            Assert.Equal(ItemDefinitionId.WandFireblast, floor.Heaps[heapCell].Items[0].DefinitionId);
            var mimic = floor.Mobs.Values.Single(m => m.Kind == MobKind.Mimic);
            Assert.True(mimic.IsHiddenMimic);
            Assert.Contains(mimic.LootItems, it => it.ItemId == mimicLootId);
        }
        finally
        {
            await arch2.DestroyAsync();
        }

        // 2. 向后兼容测试：剥离 v5 新增字段（plants/heaps/isHiddenMimic/lootItems）后旧版 v5 存档仍可无损解码
        var root = JsonNode.Parse(savedJson)!.AsObject();
        var floorObj = root["dungeon"]!["floors"]![0]!.AsObject();
        floorObj.Remove("plants");
        floorObj.Remove("heaps");
        foreach (var mobNode in floorObj["mobs"]!.AsArray())
        {
            var mObj = mobNode!.AsObject();
            mObj.Remove("isHiddenMimic");
            mObj.Remove("lootItems");
        }
        var legacyResult = RunSaveCodec.DeserializeAndValidate(root.ToJsonString());
        Assert.True(legacyResult.Success, legacyResult.DiagnosticMessage);
        Assert.Empty(legacyResult.Value!.Floors[0].Plants);
        Assert.Empty(legacyResult.Value!.Floors[0].Heaps);
    }

    [Fact]
    public void SewerFloorGenerator_RealFloorsSpawnPlantsPiranhaChestsTombsAndMimics()
    {
        bool sawPlant = false, sawPiranha = false, sawChest = false, sawTomb = false, sawMimic = false;
        for (var seed = 1L; seed <= 80 && !(sawPlant && sawPiranha && sawChest && sawTomb && sawMimic); seed++)
        {
            for (var depth = 2; depth <= 4; depth++)
            {
                var floor = SewerFloorGenerator.Generate(seed, depth);
                if (!floor.PlantSpawns.IsDefaultOrEmpty) sawPlant = true;
                if (floor.MobSpawns.Any(m => m.Kind == MobKind.Piranha)) sawPiranha = true;
                if (floor.MobSpawns.Any(m => m.Kind == MobKind.Mimic)) sawMimic = true;
                if (!floor.HeapSpawns.IsDefaultOrEmpty && floor.HeapSpawns.Any(h => h.Kind == GroundHeapKind.Chest)) sawChest = true;
                if (!floor.HeapSpawns.IsDefaultOrEmpty && floor.HeapSpawns.Any(h => h.Kind == GroundHeapKind.Tomb)) sawTomb = true;
            }
        }

        Assert.True(sawPlant, "Expected PlantsRoom to spawn PlantSpawns across seeds 1..80");
        Assert.True(sawPiranha, "Expected AquariumRoom to spawn Piranha across seeds 1..80");
        Assert.True(sawChest, "Expected SuspiciousChestRoom to spawn Chest across seeds 1..80");
        Assert.True(sawTomb, "Expected GrassyGraveRoom to spawn Tomb across seeds 1..80");
        Assert.True(sawMimic, "Expected SuspiciousChestRoom to spawn Mimic across seeds 1..80");
    }
}
