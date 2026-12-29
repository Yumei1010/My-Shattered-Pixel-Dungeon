using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.system.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.visibility;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.persistence;

public sealed class RunPersistenceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_save_tests_" + Guid.NewGuid().ToString("N"));

    public RunPersistenceTests()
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

    [Fact]
    public void SaveDirectoryOverrideIsLateBoundAndOptIn()
    {
        string? value = null;
        string? Read(string key)
        {
            Assert.Equal(SaveFormatConstants.SaveDirectoryEnvVar, key);
            return value;
        }

        var store = AtomicFileRunSaveStore.CreateDefault(Read);
        var fallback = store.RootDirectory;
        value = Path.Combine(_tempDir, "smoke");
        Assert.Equal(Path.Combine(value, "slot_1.json"), store.GetPrimaryPath("slot_1"));
        Assert.Equal(_tempDir, new AtomicFileRunSaveStore(_tempDir, readEnvironment: Read).RootDirectory);
        value = " ";
        Assert.Equal(fallback, store.RootDirectory);
    }

    [Fact]
    public async Task P401_R1_AbandonQueuesDeletionBehindFloorAutosave()
    {
        var writing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new AtomicFileRunSaveStore(_tempDir, async (path, payload, token) =>
        {
            writing.SetResult();
            await resume.Task.WaitAsync(token);
            await File.WriteAllTextAsync(path, payload, token);
        });
        var host = RunTestArchitecture.CreateWithProductionModule(store);
        await host.InitializeAsync();
        try
        {
            var ctx = host.Context;
            var events = new List<string>();
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => events.Add($"save:{e.ErrorCode}"));
            ctx.RegisterEvent<SaveSlotSummaryReadyEvent>(e => events.Add($"delete:{e.ErrorCode}"));
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 11));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));

            var save = ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
            await writing.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var delete = ctx.SendCommandAsync(new DeleteSaveSlotCommand(RequestId.NewId()));
            var end = ctx.SendCommandAsync(new EndRunCommand(Request(), "abandoned_from_menu"));
            resume.SetResult();
            await save;
            await delete;
            await end;

            Assert.Equal(new[] { "save:None", "delete:NotFound" }, events);
            Assert.Equal(RunLifecycle.Ended, ctx.GetModel<RunModel>()!.Lifecycle);
            Assert.Empty(Directory.EnumerateFiles(_tempDir));
        }
        finally
        {
            resume.TrySetResult();
            await host.DestroyAsync();
        }
    }

    [Fact]
    public async Task P401_R1_TitleCanDeleteWithoutAnActiveRunAndReportsFailure()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var host = RunTestArchitecture.CreateWithProductionModule(store);
        await host.InitializeAsync();
        try
        {
            var ctx = host.Context;
            var events = new List<SaveSlotSummaryReadyEvent>();
            ctx.RegisterEvent<SaveSlotSummaryReadyEvent>(events.Add);
            await File.WriteAllTextAsync(store.GetPrimaryPath("slot_1"), "saved run");
            Directory.CreateDirectory(store.GetBackupPath("slot_1"));
            await ctx.SendCommandAsync(new DeleteSaveSlotCommand(RequestId.NewId()));
            Assert.Equal(SaveErrorCode.IoFailure, Assert.Single(events).ErrorCode);
            Assert.True(File.Exists(store.GetPrimaryPath("slot_1")));
            Directory.Delete(store.GetBackupPath("slot_1"));
            await ctx.SendCommandAsync(new DeleteSaveSlotCommand(RequestId.NewId()));
            Assert.Equal(2, events.Count);
            Assert.Equal(SaveErrorCode.NotFound, events[1].ErrorCode);
            Assert.Empty(Directory.EnumerateFiles(_tempDir));
        }
        finally
        {
            await host.DestroyAsync();
        }
    }

    [Fact]
    public async Task DeleteSlot_ReportsBackupFailureAndPreservesPrimary()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        await File.WriteAllTextAsync(store.GetPrimaryPath("slot_1"), "saved run");
        Directory.CreateDirectory(store.GetBackupPath("slot_1"));
        Assert.False(await store.DeleteSlotAsync("slot_1"));
        Assert.Equal("saved run", await File.ReadAllTextAsync(store.GetPrimaryPath("slot_1")));
    }

    [Fact]
    public async Task P509_SaveDetailSeparatesSpendingFromCollectedGoldAndPreservesSeedText()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var host = RunTestArchitecture.CreateWithProductionModule(store);
        await host.InitializeAsync();
        try
        {
            var ctx = host.Context;
            RunSaveCompletedEvent? result = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => result = e);
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 11));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            var dungeon = ctx.GetModel<DungeonModel>()!;
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior", customSeed: "12"));
            Assert.False(dungeon.HasActiveDungeon);
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior", customSeed: "1 1"));
            var hero = dungeon.Hero!;
            int coins = dungeon.AllocateItemId(run);
            dungeon.CurrentFloor.Items.Add(new GroundItemState
            {
                ItemId = coins, Kind = GroundItemKind.Gold, DefinitionId = ItemDefinitionId.Gold,
                Quantity = 73, Identified = true, Cell = hero.Cell
            });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.PickUp(hero.Cell, coins)));
            hero.Gold -= 22;
            hero.Warrior = hero.Warrior with { Shield = 3, InitialShield = 3 };
            var view = dungeon.BuildViewSnapshot().Hero;
            Assert.Equal(51, view.Gold);
            Assert.Equal(73, view.GoldCollected);
            Assert.Equal("1 1", view.CustomSeed);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
            var summary = (await store.ReadSummaryAsync("slot_1")).Value;
            Assert.True(result?.Success, result?.DiagnosticMessage);
            Assert.Equal(result!.Summary, summary);
            Assert.Equal(51, summary!.Gold);
            Assert.Equal(73, summary.GoldCollected);
            Assert.Equal(3, summary.Shield);
            Assert.Equal(hero.Strength, summary.BaseStrength);
            Assert.Equal(hero.EffectiveStrength, summary.Strength);
            Assert.Equal("1 1", summary.CustomSeed);
            Assert.Equal(11, summary.Seed);
            var file = JsonNode.Parse(await File.ReadAllTextAsync(store.GetPrimaryPath("slot_1")))!;
            var saved = file["dungeon"]!["hero"]!.AsObject();
            saved["customSeed"] = "12";
            Assert.False(RunSaveCodec.DeserializeAndValidate(file.ToJsonString()).Success);
            saved.Remove("customSeed");
            saved["goldCollected"] = -1;
            Assert.False(RunSaveCodec.DeserializeAndValidate(file.ToJsonString()).Success);
            saved.Remove("goldCollected");
            var legacy = RunSaveCodec.DeserializeAndValidate(file.ToJsonString()).Value!.ToSummary("slot_1");
            Assert.Null(legacy.CustomSeed);
            Assert.True(legacy.IncompleteGoldHistory);
            Assert.Equal(51, legacy.GoldCollected);
        }
        finally
        {
            await host.DestroyAsync();
        }
    }

    [Fact]
    public async Task Save01_SaveAndLoadIntoFreshArchitecture_ContinuesSameInputSequenceBitIdentically()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        RunId runId;
        DungeonViewSnapshot snapshotAtSave;
        float simNowAtSave;
        int nextActorIdAtSave;
        MyShatteredPixelDungeon.scripts.world.random.RandomStackState rngAtSave;
        var recordedTrace = new List<(HeroIntent Intent, DungeonViewSnapshot Snapshot, float SimNow, MyShatteredPixelDungeon.scripts.world.random.RandomStackState Rng)>();

        // 1. 原始架构 Run A：开局、移动几步后于稳定边界存档，再继续执行 25 步录制完整基线轨迹，最后销毁架构。
        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        try
        {
            var ctxA = archA.Context;
            DungeonViewSnapshot? snapA = null;
            RunSaveCompletedEvent? saveEvent = null;
            ctxA.RegisterEvent<DungeonSnapshotReadyEvent>(e => snapA = e.Snapshot);
            ctxA.RegisterEvent<DungeonStateUpdatedEvent>(e => snapA = e.Snapshot);
            ctxA.RegisterEvent<RunSaveCompletedEvent>(e => saveEvent = e);

            await ctxA.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260505L));
            runId = ctxA.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctxA.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));
            await ctxA.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            await ctxA.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Search()));

            var openNeighbor = FindFirstPassableNeighbor(snapA!);
            await ctxA.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.MoveTo(openNeighbor)));

            var revBeforeSave = ctxA.GetModel<RunModel>()!.StateRevision;
            rngAtSave = ctxA.GetModel<RandomModel>()!.CaptureStack(runId);

            await ctxA.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "slot_1"));
            Assert.NotNull(saveEvent);
            Assert.True(saveEvent!.Success, saveEvent.DiagnosticMessage);
            Assert.Equal(SaveErrorCode.None, saveEvent.ErrorCode);
            var summary = await store.ReadSummaryAsync("slot_1");
            Assert.True(summary.Success, summary.DiagnosticMessage);
            Assert.Equal(saveEvent.Summary, summary.Value);
            Assert.Equal(Convert.ToInt64(rngAtSave.RootSeedHex, 16), summary.Value!.Seed);
            Assert.True(summary.Value.DeepestDepth >= summary.Value.Depth);
            Assert.Equal(snapA!.Hero.Exp, summary.Value.Exp);
            // 写盘不得改动业务状态版本或消耗规则随机数。
            Assert.Equal(revBeforeSave, ctxA.GetModel<RunModel>()!.StateRevision);
            Assert.Equal(rngAtSave, ctxA.GetModel<RandomModel>()!.CaptureStack(runId));

            snapshotAtSave = snapA!;
            simNowAtSave = ctxA.GetModel<SimulationModel>()!.Now;
            nextActorIdAtSave = ctxA.GetModel<ActorModel>()!.NextActorIdValue;

            var pathfinder = new GridPathfinder();
            for (var step = 0; step < 25 && !snapA!.IsGameOver; step++)
            {
                var intent = ChooseDeterministicNextIntent(snapA, pathfinder, step);
                await ctxA.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), intent));
                recordedTrace.Add((
                    intent,
                    snapA!,
                    ctxA.GetModel<SimulationModel>()!.Now,
                    ctxA.GetModel<RandomModel>()!.CaptureStack(runId)));
            }
        }
        finally
        {
            await archA.DestroyAsync();
        }

        Assert.NotEmpty(recordedTrace);

        // 2. 全新架构 Run B（模拟进程重启）：从磁盘读档并重放完全相同的 25 步序列，验证每一步都逐位一致！
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            var ctxB = archB.Context;
            DungeonViewSnapshot? snapB = null;
            RunLoadCompletedEvent? loadEvent = null;
            ctxB.RegisterEvent<DungeonSnapshotReadyEvent>(e => snapB = e.Snapshot);
            ctxB.RegisterEvent<DungeonStateUpdatedEvent>(e => snapB = e.Snapshot);
            ctxB.RegisterEvent<RunLoadCompletedEvent>(e => loadEvent = e);

            var loadId = RequestId.NewId();
            var commits = new List<RunStateChangedEvent>();
            ctxB.RegisterEvent<RunStateChangedEvent>(commits.Add);
            await ctxB.SendCommandAsync(new LoadSavedRunCommand(loadId, "slot_1"));
            var commit = Assert.Single(commits);
            Assert.Equal(loadId, commit.RequestId);
            Assert.Equal(RunLifecycle.Active, commit.Snapshot.Lifecycle);
            Assert.NotNull(loadEvent);
            Assert.True(loadEvent!.Success, loadEvent.DiagnosticMessage);
            Assert.Equal(runId, loadEvent.RunId);
            Assert.NotNull(snapB);

            Assert.Equal(simNowAtSave, ctxB.GetModel<SimulationModel>()!.Now);
            Assert.Equal(nextActorIdAtSave, ctxB.GetModel<ActorModel>()!.NextActorIdValue);
            Assert.Equal(rngAtSave, ctxB.GetModel<RandomModel>()!.CaptureStack(runId));
            AssertSnapshotsEquivalent(snapshotAtSave, snapB!);

            foreach (var (intent, expectedSnap, expectedNow, expectedRng) in recordedTrace)
            {
                await ctxB.GetSystem<DungeonGameplaySystem>()!.SubmitHeroIntentAsync(
                    RunRequestContext.Create(runId, RequestId.NewId()), intent, pumpBudget: 1);

                AssertSnapshotsEquivalent(expectedSnap, snapB!);
                Assert.Equal(expectedNow, ctxB.GetModel<SimulationModel>()!.Now);
                Assert.Equal(expectedRng, ctxB.GetModel<RandomModel>()!.CaptureStack(runId));
            }
        }
        finally
        {
            await archB.DestroyAsync();
        }
    }

    // FAST-004 的宽图和高图尺寸。使用合成地形，隔离生成、实体和战斗规则。
    [Theory]
    [InlineData(46, 21, 499, 239)]
    [InlineData(28, 44, 199, 748)]
    public async Task RectangularFloor_RestoresCoordinatesAndPublishesFullSnapshot(
        int width, int height, int entrance, int exit)
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var size = new GridSize(width, height);
        var terrain = Enumerable.Repeat(TerrainType.Wall, size.Length).ToArray();
        for (var y = 1; y < height - 1; y++)
        for (var x = 1; x < width - 1; x++)
            terrain[y * width + x] = TerrainType.Empty;
        terrain[entrance] = TerrainType.Entrance;
        terrain[exit] = TerrainType.Exit;
        var marker = (height - 2) * width + width - 2;
        terrain[marker] = TerrainType.Grass;
        var variance = new byte[size.Length];
        variance[marker] = 73;
        var visibility = new FloorVisibilityState(size);
        visibility.MarkMapped(exit);
        var visible = new bool[size.Length];
        visible[marker] = true;
        visibility.ApplyCurrentFov(visible);

        var writer = RunTestArchitecture.CreateWithProductionModule(store);
        await writer.InitializeAsync();
        try
        {
            var ctx = writer.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 424242L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(id, RequestId.NewId()), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var current = dungeon.CurrentFloor;
            var resized = new FloorRuntimeState
            {
                FloorId = current.FloorId, Depth = current.Depth, FloorSeed = current.FloorSeed, Generation = current.Generation,
                Size = size, Terrain = terrain, TileVariance = variance,
                EntranceCell = entrance, ExitCell = exit, Visibility = visibility
            };
            // 保留调度器引用的 ActorId，将开局怪物放在合成地图首个内部行。
            foreach (var mob in current.Mobs.Values)
            {
                mob.Cell = width + 1 + resized.Mobs.Count;
                resized.Mobs.Add(mob.ActorId, mob);
            }
            dungeon.StoreFloor(id, resized);
            dungeon.Hero!.Cell = marker;
            RunSaveCompletedEvent? saved = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(id, RequestId.NewId()), "wide"));
            Assert.NotNull(saved);
            Assert.True(saved.Success, saved.DiagnosticMessage);
        }
        finally
        {
            await writer.DestroyAsync();
        }

        var json = await File.ReadAllTextAsync(store.GetPrimaryPath("wide"));
        foreach (var field in new[] { "terrain", "tileVariance", "visible", "visited", "mapped" })
        {
            var document = JsonNode.Parse(json)!;
            var floor = document["dungeon"]!["floors"]![0]!;
            floor[field]!.AsArray().RemoveAt(size.Length - 1);
            AssertValidationRejected(document.ToJsonString());
        }

        var reader = RunTestArchitecture.CreateWithProductionModule(store);
        await reader.InitializeAsync();
        try
        {
            var ctx = reader.Context;
            DungeonViewSnapshot? snapshot = null;
            RunLoadCompletedEvent? loaded = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => snapshot = e.Snapshot);
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "wide"));
            Assert.NotNull(loaded);
            Assert.True(loaded.Success, loaded.DiagnosticMessage);
            Assert.NotNull(snapshot);
            Assert.Equal(size, snapshot.Size);
            Assert.Equal(entrance, snapshot.EntranceCell);
            Assert.Equal(exit, snapshot.ExitCell);
            Assert.Equal(marker, snapshot.Hero.Cell);
            Assert.Equal(new GridPoint(width - 2, height - 2), snapshot.Size.CellToPoint(snapshot.Hero.Cell));
            Assert.Equal(marker, snapshot.Size.PointToCell(width - 2, height - 2));
            Assert.Equal(terrain, snapshot.Terrain.ToArray());
            Assert.Equal(variance, snapshot.TileVariance.ToArray());
            Assert.Equal(visible, snapshot.Visible.ToArray());
            var restored = ctx.GetModel<DungeonModel>()!.CurrentFloor.Visibility;
            Assert.Equal(visible, restored.CaptureVisited().ToArray());
            Assert.True(restored.IsMapped(exit));
            Assert.False(restored.IsMapped(marker));
            var known = (bool[])visible.Clone();
            known[exit] = true;
            Assert.Equal(known, snapshot.Visited.ToArray());
        }
        finally
        {
            await reader.DestroyAsync();
        }
    }

    [Fact]
    public async Task Save02_SameDepthDifferentBranch_RemainsSeparatedAcrossSaveAndReload()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        RunId runId;
        long mainFloorSeed;
        long branchFloorSeed;

        try
        {
            // 此用例对比不隐藏入口的独立预览层。为两个分支共用的英雄预置已收集的搜索页。
            await SewerTestProfile.LoadKnownSearch(archA, _tempDir);
            var ctx = archA.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 424242L));
            runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));

            var dungeonModel = ctx.GetModel<DungeonModel>()!;
            mainFloorSeed = dungeonModel.CurrentFloor.FloorSeed;

            // 构造同 depth=1 但 branch=1 的独立支线层，写入独特 FloorSeed 与 Visited 标记。
            var branchData = SewerFloorGenerator.Generate(rootSeed: 999999L, depth: 1);
            branchFloorSeed = branchData.FloorSeed;
            var branchVis = new FloorVisibilityState(branchData.Size);
            branchVis.MarkMapped(branchData.EntranceCell);
            var branchFloor = new FloorRuntimeState
            {
                FloorId = FloorId.Create(depth: 1, branch: 1),
                Depth = 1,
                FloorSeed = branchFloorSeed,
                Size = branchData.Size,
                Terrain = [.. branchData.Terrain],
                TileVariance = [.. branchData.TileVariance],
                EntranceCell = branchData.EntranceCell,
                ExitCell = branchData.ExitCell,
                Visibility = branchVis
            };
            dungeonModel.StoreFloor(runId, branchFloor);

            RunSaveCompletedEvent? saved = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "branch_slot"));
            Assert.True(saved!.Success, saved.DiagnosticMessage);
        }
        finally
        {
            await archA.DestroyAsync();
        }

        // 在全新架构读档后，验证 (1,0) 与 (1,1) 完整分离且各自保留原始种子与探索状态。
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            var ctx = archB.Context;
            RunLoadCompletedEvent? loaded = null;
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "branch_slot"));

            Assert.True(loaded!.Success, loaded.DiagnosticMessage);
            var restoredDungeon = ctx.GetModel<DungeonModel>()!;
            Assert.True(restoredDungeon.TryGetFloor(FloorId.Create(1, 0), out var mainRestored));
            Assert.True(restoredDungeon.TryGetFloor(FloorId.Create(1, 1), out var branchRestored));
            Assert.Equal(mainFloorSeed, mainRestored.FloorSeed);
            Assert.Equal(branchFloorSeed, branchRestored.FloorSeed);
            Assert.NotEqual(mainRestored.FloorSeed, branchRestored.FloorSeed);
            Assert.True(branchRestored.Visibility.IsMapped(branchRestored.EntranceCell));

            var expected = SewerFloorGenerator.Generate(424242L, 2);
            restoredDungeon.Hero!.Cell = mainRestored.ExitCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            var second = restoredDungeon.CurrentFloor;
            Assert.Equal(2, second.Depth);
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(expected.Generation),
                System.Text.Json.JsonSerializer.Serialize(second.Generation));
            Assert.Equal(expected.Terrain.ToArray(), second.Terrain.ToArray());
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
            Assert.Same(mainRestored, restoredDungeon.CurrentFloor);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            Assert.Same(second, restoredDungeon.CurrentFloor);
        }
        finally
        {
            await archB.DestroyAsync();
        }
    }

    [Fact]
    public async Task Save03_CorruptedJson_UnsupportedVersion_AndInterruptedWrite_PreserveLastValidSaveAndDistinguishErrors()
    {
        var goodStore = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(goodStore);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 314159L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "rogue"));

            RunSaveCompletedEvent? firstSave = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => firstSave = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "slot_1"));
            Assert.True(firstSave!.Success);

            // 模拟写入临时文件时中途 IO 中断：已有 slot_1.json 必须保持完好可读！
            var failingStore = new AtomicFileRunSaveStore(_tempDir, async (tmpPath, payload, _) =>
            {
                await File.WriteAllTextAsync(tmpPath, payload[..Math.Min(32, payload.Length)]);
                throw new IOException("Simulated power loss during temp file write.");
            });

            var rawValid = await File.ReadAllTextAsync(goodStore.GetPrimaryPath("slot_1"));
            var parsedDoc = System.Text.Json.JsonSerializer.Deserialize<RunSaveDocument>(
                rawValid,
                new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase })!;
            var failedWrite = await failingStore.WriteSlotAsync("slot_1", parsedDoc, firstSave.Summary!);
            Assert.False(failedWrite.Success);
            Assert.Equal(SaveErrorCode.IoFailure, failedWrite.ErrorCode);
            Assert.False(File.Exists(goodStore.GetTempPath("slot_1")));

            var shortStore = new AtomicFileRunSaveStore(_tempDir,
                (path, payload, token) => File.WriteAllTextAsync(path, payload[..32], token));
            var shortWrite = await shortStore.WriteSlotAsync("slot_1", parsedDoc, firstSave.Summary!);
            Assert.Equal(SaveErrorCode.IoFailure, shortWrite.ErrorCode);
            var invalid = await goodStore.WriteSlotAsync("slot_1", parsedDoc with { Actors = null }, firstSave.Summary!);
            Assert.Equal(SaveErrorCode.ValidationFailed, invalid.ErrorCode);
            Assert.Equal(rawValid, await File.ReadAllTextAsync(goodStore.GetPrimaryPath("slot_1")));

            // 原有效存档未被破坏。
            var stillValid = await goodStore.ReadSlotAsync("slot_1");
            Assert.True(stillValid.Success);
            Assert.Equal(runId, stillValid.Value!.RunId);
        }
        finally
        {
            await arch.DestroyAsync();
        }

        // 区分 NotFound / CorruptedFormat / UnsupportedSchemaVersion / UnsupportedRuleVersion
        var missing = await goodStore.ReadSlotAsync("missing_slot");
        Assert.Equal(SaveErrorCode.NotFound, missing.ErrorCode);

        await File.WriteAllTextAsync(goodStore.GetPrimaryPath("corrupt_slot"), "{ truncated json ...");
        var corrupt = await goodStore.ReadSlotAsync("corrupt_slot");
        Assert.Equal(SaveErrorCode.CorruptedFormat, corrupt.ErrorCode);

        var validJson = await File.ReadAllTextAsync(goodStore.GetPrimaryPath("slot_1"));
        foreach (var field in new[] { "schemaVersion", "ruleVersion" })
        {
            var unversioned = JsonNode.Parse(validJson)!.AsObject();
            Assert.True(unversioned.Remove(field));
            Assert.Equal(SaveErrorCode.CorruptedFormat, RunSaveCodec.DeserializeAndValidate(unversioned.ToJsonString()).ErrorCode);
        }
        var legacy = JsonNode.Parse(validJson)!.AsObject();
        legacy["schemaVersion"] = 5;
        Assert.Equal(SaveErrorCode.UnsupportedSchemaVersion, RunSaveCodec.DeserializeAndValidate(legacy.ToJsonString()).ErrorCode);
        var badSchemaNode = JsonNode.Parse(validJson)!.AsObject();
        badSchemaNode["schemaVersion"] = 999;
        await File.WriteAllTextAsync(goodStore.GetPrimaryPath("bad_schema"), badSchemaNode.ToJsonString());
        var badSchema = await goodStore.ReadSlotAsync("bad_schema");
        Assert.Equal(SaveErrorCode.UnsupportedSchemaVersion, badSchema.ErrorCode);

        var badRuleNode = JsonNode.Parse(validJson)!.AsObject();
        badRuleNode["ruleVersion"] = "legacy-incompatible";
        await File.WriteAllTextAsync(goodStore.GetPrimaryPath("bad_rule"), badRuleNode.ToJsonString());
        var badRule = await goodStore.ReadSlotAsync("bad_rule");
        Assert.Equal(SaveErrorCode.UnsupportedRuleVersion, badRule.ErrorCode);
    }

    [Fact]
    public async Task Save03_CancelAfterTempWrite_PreservesBothFilesUntilRetry()
    {
        const string slot = "slot_1";
        using var cancellation = new CancellationTokenSource();
        var store = new AtomicFileRunSaveStore(_tempDir, async (path, payload, token) =>
        {
            await File.WriteAllTextAsync(path, payload, token);
            if (token == cancellation.Token)
                cancellation.Cancel();
        });
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 314159L));
            var runId = ctx.GetModel<RunModel>().CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(runId, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "rogue"));

            var primary = store.GetPrimaryPath(slot);
            var backup = store.GetBackupPath(slot);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), slot));
            var turnZero = await File.ReadAllBytesAsync(primary);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Wait()));
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), slot));
            var turnOne = await File.ReadAllBytesAsync(primary);
            Assert.Equal(turnZero, await File.ReadAllBytesAsync(backup));
            Assert.NotEqual(turnZero, turnOne);

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Wait()));
            var persistence = ctx.GetSystem<RunPersistenceSystem>();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                persistence.SaveActiveRunAsync(Request(), slot, cancellation.Token));
            Assert.True(cancellation.IsCancellationRequested);
            Assert.False(File.Exists(store.GetTempPath(slot)));
            Assert.Equal(turnZero, await File.ReadAllBytesAsync(backup));
            Assert.Equal(turnOne, await File.ReadAllBytesAsync(primary));
            Assert.Equal(1, (await store.ReadSlotAsync(slot)).Value!.TurnCount);

            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), slot));
            Assert.Equal(turnOne, await File.ReadAllBytesAsync(backup));
            Assert.Equal(2, (await store.ReadSlotAsync(slot)).Value!.TurnCount);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Theory]
    [InlineData("missing-mob")]
    [InlineData("inactive-mob")]
    [InlineData("wrong-current")]
    [InlineData("missing-current")]
    [InlineData("hero-clock")]
    [InlineData("past-mob")]
    public async Task Save04_RejectsInconsistentInputBoundary(string change)
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 112233L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(id, RequestId.NewId()), "warrior"));
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(id, RequestId.NewId()), "valid_base"));
            var json = await File.ReadAllTextAsync(store.GetPrimaryPath("valid_base"));
            Assert.True(RunSaveCodec.DeserializeAndValidate(json).Success);
            var doc = JsonNode.Parse(json)!;
            var entries = doc["actors"]!["entries"]!.AsArray();
            var heroId = doc["dungeon"]!["hero"]!["actorId"]!.GetValue<int>();
            var hero = entries.Single(e => e!["actorId"]!.GetValue<int>() == heroId)!;
            var mob = entries.First(e => e!["actorId"]!.GetValue<int>() != heroId)!;
            switch (change)
            {
                case "missing-mob": entries.Remove(mob); break;
                case "inactive-mob": mob["active"] = false; break;
                case "wrong-current": doc["run"]!["currentActorId"] = mob["actorId"]!.DeepClone(); break;
                case "missing-current": doc["run"]!.AsObject().Remove("currentActorId"); break;
                case "hero-clock": hero["time"] = 1; break;
                case "past-mob": mob["time"] = -1; break;
            }
            AssertValidationRejected(doc.ToJsonString());
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Save04_InvalidReferencesOrDuplicateIds_RejectedBeforeTouchingLiveModels()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        string baseJson;

        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        try
        {
            var ctx = archA.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 112233L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "valid_base"));
            baseJson = await File.ReadAllTextAsync(store.GetPrimaryPath("valid_base"));
        }
        finally
        {
            await archA.DestroyAsync();
        }

        Assert.True(RunSaveCodec.DeserializeAndValidate(baseJson).Success);
        var legacy = JsonNode.Parse(baseJson)!;
        var legacyGeneration = legacy["dungeon"]!["floors"]![0]!["generation"]!.AsObject();
        legacyGeneration["loot"]!.AsObject().Remove("usedArtifacts");
        legacyGeneration["loot"]!.AsObject().Remove("additionalArtifacts");
        Assert.True(RunSaveCodec.DeserializeAndValidate(legacy.ToJsonString()).Success);
        legacyGeneration.Remove("loot");
        Assert.True(RunSaveCodec.DeserializeAndValidate(legacy.ToJsonString()).Success);
        foreach (var change in new[] { "strength", "pit", "order", "intuition", "draw", "remaining", "ghost", "artifactMask", "reserved" })
        {
            var copy = JsonNode.Parse(baseJson)!;
            var generation = copy["dungeon"]!["floors"]![0]!["generation"]!;
            var deck = generation["deck"]!;
            switch (change)
            {
                case "draw":
                    var draws = generation["loot"]!["draws"]!;
                    draws[0] = draws[0]!.GetValue<int>() + 1;
                    break;
                case "remaining":
                    generation["loot"]!["remaining"]![0] = 9;
                    break;
                case "artifactMask":
                    var loot = generation["loot"]!;
                    loot["usedArtifacts"] = (loot["usedArtifacts"]?.GetValue<int>() ?? 0) ^ 1;
                    break;
                case "reserved": generation["loot"]!["additionalArtifacts"] = 1 << 11; break;
                case "ghost": generation["loot"]!["ghostDepth"] = 4; break;
                case "strength": generation["strength"] = 1 - generation["strength"]!.GetValue<int>(); break;
                case "pit": deck["pitNeededDepth"] = deck["pitNeededDepth"]!.GetValue<int>() == -1 ? 2 : -1; break;
                case "intuition": generation["intuition"] = !generation["intuition"]!.GetValue<bool>(); break;
                case "order":
                    var rooms = deck["specials"]!.AsArray();
                    var first = rooms[0]!.DeepClone();
                    rooms[0] = rooms[1]!.DeepClone();
                    rooms[1] = first;
                    break;
            }
            AssertValidationRejected(copy.ToJsonString());
        }

        foreach (var path in new[] { "run/visitedFloors", "dungeon/floors", "dungeon/hero/backpack", "dungeon/hero/quickSlots" })
        {
            var copy = JsonNode.Parse(baseJson)!;
            var list = path.Split('/').Aggregate(copy, (node, key) => node[key]!).AsArray();
            list.Add(null);
            AssertValidationRejected(copy.ToJsonString());
        }

        var ambiguous = JsonNode.Parse(baseJson)!;
        var schedule = ambiguous["actors"]!["entries"]!.AsArray();
        schedule[1]!["registrationOrder"] = schedule[0]!["registrationOrder"]!.DeepClone();
        AssertValidationRejected(ambiguous.ToJsonString());
        schedule[1] = null;
        AssertValidationRejected(ambiguous.ToJsonString());

        var wrongSeed = JsonNode.Parse(baseJson)!.AsObject();
        wrongSeed["dungeon"]!["floors"]![0]!["floorSeed"] = 0;
        AssertValidationRejected(wrongSeed.ToJsonString());
        var corruptDeck = JsonNode.Parse(baseJson)!.AsObject();
        var specials = corruptDeck["dungeon"]!["floors"]![0]!["generation"]!["deck"]!["specials"]!.AsArray();
        specials[0] = specials[1]!.DeepClone();
        AssertValidationRejected(corruptDeck.ToJsonString());
        var missingGeneration = JsonNode.Parse(baseJson)!.AsObject();
        missingGeneration["dungeon"]!["floors"]![0]!["generation"] = null;
        AssertValidationRejected(missingGeneration.ToJsonString());

        // 1. 重复 (Depth, Branch) 楼层
        var dupFloor = JsonNode.Parse(baseJson)!.AsObject();
        var floorsArr = dupFloor["dungeon"]!["floors"]!.AsArray();
        floorsArr.Add(floorsArr[0]!.DeepClone());
        AssertValidationRejected(dupFloor.ToJsonString());

        // 2. Hero 与 Mob 重复 ActorId
        var dupActor = JsonNode.Parse(baseJson)!.AsObject();
        var heroActorId = dupActor["dungeon"]!["hero"]!["actorId"]!.GetValue<int>();
        dupActor["dungeon"]!["floors"]![0]!["mobs"]![0]!["actorId"] = heroActorId;
        AssertValidationRejected(dupActor.ToJsonString());

        // 3. 调度表缺失 Hero ActorId
        var missingHeroSched = JsonNode.Parse(baseJson)!.AsObject();
        var entries = missingHeroSched["actors"]!["entries"]!.AsArray();
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i]!["actorId"]!.GetValue<int>() == heroActorId)
                entries.RemoveAt(i);
        }
        AssertValidationRejected(missingHeroSched.ToJsonString());

        // 4. 未知定义 ID
        var badDef = JsonNode.Parse(baseJson)!.AsObject();
        badDef["dungeon"]!["floors"]![0]!["mobs"]![0]!["kindId"] = "unknown_boss_dragon";
        AssertValidationRejected(badDef.ToJsonString());

        // 5. NextActorIdValue 未严格大于已分配最大 ActorId
        var badNextActor = JsonNode.Parse(baseJson)!.AsObject();
        badNextActor["actors"]!["nextActorIdValue"] = 1;
        AssertValidationRejected(badNextActor.ToJsonString());

        // 6. 非正数、超上限与乘积溢出 GridSize 必须返回 ValidationFailed 而非抛未捕获异常
        foreach (var (badW, badH) in new (int, int)[]
                 {
                     (0, 32), (32, 0), (-4, 32), (32, -4),
                     (257, 32), (32, 257), (100_000, 100_000), (int.MaxValue, int.MaxValue)
                 })
        {
            var badSize = JsonNode.Parse(baseJson)!.AsObject();
            badSize["dungeon"]!["floors"]![0]!["width"] = badW;
            badSize["dungeon"]!["floors"]![0]!["height"] = badH;
            AssertValidationRejected(badSize.ToJsonString());
        }

        // 通过真实 RunPersistenceSystem 加载损坏候选，确认绝不发生半恢复。
        await File.WriteAllTextAsync(store.GetPrimaryPath("invalid_candidate"), badDef.ToJsonString());
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            RunLoadCompletedEvent? loadEvt = null;
            archB.Context.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await archB.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "invalid_candidate"));

            Assert.NotNull(loadEvt);
            Assert.False(loadEvt!.Success);
            Assert.Equal(SaveErrorCode.ValidationFailed, loadEvt.ErrorCode);
            Assert.Equal(RunLifecycle.NoRun, archB.Context.GetModel<RunModel>()!.Lifecycle);
            Assert.False(archB.Context.GetModel<DungeonModel>()!.HasActiveDungeon);
        }
        finally
        {
            await archB.DestroyAsync();
        }
    }

    [Fact]
    public async Task SuspendAndContinueInSameProcess_ResumesExactRunId_WhileEndedRunCannotBeResumed()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            RunSaveCompletedEvent? saveEvt = null;
            RunLoadCompletedEvent? loadEvt = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 888888L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "huntress"));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));

            var savedTurn = latest!.TurnCount;
            var savedCell = latest.Hero.Cell;

            // 保存并挂起回标题页（不关闭 RunId）
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "slot_1"));
            Assert.True(saveEvt!.Success);
            await ctx.SendCommandAsync(new SuspendRunCommand(RunRequestContext.Create(runId, RequestId.NewId())));
            Assert.Equal(RunLifecycle.NoRun, ctx.GetModel<RunModel>()!.Lifecycle);
            Assert.False(ctx.GetModel<DungeonModel>()!.HasActiveDungeon);

            // 同进程内点击“继续冒险”恢复同一 RunId
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "slot_1"));
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);
            Assert.Equal(runId, loadEvt.RunId);
            Assert.Equal(RunLifecycle.Active, ctx.GetModel<RunModel>()!.Lifecycle);
            Assert.Equal(savedTurn, latest!.TurnCount);
            Assert.Equal(savedCell, latest.Hero.Cell);

            // 显式 EndRun 永久关闭后，不能再以同一 RunId 恢复。
            await ctx.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "abandoned"));
            loadEvt = null;
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "slot_1"));
            Assert.False(loadEvt!.Success);
            Assert.Equal(SaveErrorCode.ValidationFailed, loadEvt.ErrorCode);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task SaveOutsideStableBoundary_WhenGameOverOrNotActive_RejectedWithoutWritingFile()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 555555L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;

            // Starting 阶段尚未进入地牢，拒绝写盘。
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "starting_slot"));
            Assert.False(saveEvt!.Success);
            Assert.Equal(SaveErrorCode.UnstableSimulationBoundary, saveEvt.ErrorCode);
            Assert.False(File.Exists(store.GetPrimaryPath("starting_slot")));

            // 进入地牢后标记 GameOver，同样拒绝写盘。
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));
            ctx.GetModel<DungeonModel>()!.MarkGameOver(runId, "test_death");
            saveEvt = null;
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "dead_slot"));
            Assert.False(saveEvt!.Success);
            Assert.Equal(SaveErrorCode.UnstableSimulationBoundary, saveEvt.ErrorCode);
            Assert.False(File.Exists(store.GetPrimaryPath("dead_slot")));
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    private static void AssertValidationRejected(string mutatedJson)
    {
        var result = RunSaveCodec.DeserializeAndValidate(mutatedJson);
        Assert.False(result.Success);
        Assert.Equal(SaveErrorCode.ValidationFailed, result.ErrorCode);
    }

    private static int FindFirstPassableNeighbor(DungeonViewSnapshot snap)
    {
        var pt = snap.Size.CellToPoint(snap.Hero.Cell);
        ReadOnlySpan<(int Dx, int Dy)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)];
        foreach (var (dx, dy) in dirs)
        {
            var nx = pt.X + dx;
            var ny = pt.Y + dy;
            if (!snap.Size.ContainsPoint(nx, ny))
                continue;
            var cell = snap.Size.PointToCell(nx, ny);
            if ((TerrainRules.GetBaseFlags(snap.Terrain[cell]) & TerrainFlags.Passable) != 0)
                return cell;
        }
        throw new InvalidOperationException("No passable neighbor found.");
    }

    private static HeroIntent ChooseDeterministicNextIntent(DungeonViewSnapshot snap, GridPathfinder pathfinder, int stepIndex)
    {
        if (stepIndex % 7 == 0)
            return HeroIntent.Search();

        var adjMob = snap.VisibleMobs.FirstOrDefault(m =>
        {
            var hp = snap.Size.CellToPoint(snap.Hero.Cell);
            var mp = snap.Size.CellToPoint(m.Cell);
            return Math.Abs(hp.X - mp.X) <= 1 && Math.Abs(hp.Y - mp.Y) <= 1;
        });
        if (adjMob is not null)
            return HeroIntent.MoveTo(adjMob.Cell);

        if (snap.Hero.Cell == snap.ExitCell)
            return HeroIntent.Descend();

        var flags = TerrainRules.BuildFlagMap(snap.Terrain.AsSpan());
        var passable = TerrainRules.BuildPassableMask(flags);
        var next = pathfinder.GetStep(snap.Size, snap.Hero.Cell, snap.ExitCell, passable);
        return next is { } cell ? HeroIntent.MoveTo(cell) : HeroIntent.Wait();
    }

    private static void AssertSnapshotsEquivalent(DungeonViewSnapshot expected, DungeonViewSnapshot actual)
    {
        Assert.Equal(expected.RunId, actual.RunId);
        Assert.Equal(expected.FloorId, actual.FloorId);
        Assert.Equal(expected.Depth, actual.Depth);
        Assert.Equal(expected.FloorSeed, actual.FloorSeed);
        Assert.Equal(expected.TurnCount, actual.TurnCount);
        Assert.Equal(expected.IsGameOver, actual.IsGameOver);
        Assert.Equal(expected.Hero, actual.Hero);
        Assert.Equal(expected.Terrain.ToArray(), actual.Terrain.ToArray());
        Assert.Equal(expected.Visible.ToArray(), actual.Visible.ToArray());
        Assert.Equal(expected.Visited.ToArray(), actual.Visited.ToArray());
        Assert.Equal(
            expected.VisibleMobs.OrderBy(m => m.ActorId.Value).ToArray(),
            actual.VisibleMobs.OrderBy(m => m.ActorId.Value).ToArray());
        Assert.Equal(
            expected.KnownItems.OrderBy(i => i.ItemId).ToArray(),
            actual.KnownItems.OrderBy(i => i.ItemId).ToArray());
    }
}
