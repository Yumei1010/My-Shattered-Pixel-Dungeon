using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class DungeonGameplaySystemTests : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    [Fact]
    public async Task EnterDungeon_ActivatesRunAndComputesFovDeterministically()
    {
        var ctx = _architecture.Context;
        DungeonSnapshotReadyEvent? ready = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => ready = e);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260401L));
        var runModel = ctx.GetModel<RunModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        Assert.Equal(RunLifecycle.Starting, runModel.Lifecycle);
        var random = ctx.GetModel<RandomModel>()!;
        var parent = random.CaptureStack(runId);

        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

        Assert.Equal(parent, random.CaptureStack(runId));
        Assert.Equal(RunLifecycle.Active, runModel.Lifecycle);
        Assert.NotNull(ready);
        Assert.NotNull(ready!.Snapshot);
        Assert.Equal(1, ready.Snapshot!.Depth);
        Assert.Equal("战士", ready.Snapshot.Hero.NameZh);
        Assert.Equal(ready.Snapshot.EntranceCell, ready.Snapshot.Hero.Cell);
        Assert.True(ready.Snapshot.Visible[ready.Snapshot.Hero.Cell]);
        Assert.True(ready.Snapshot.Visited[ready.Snapshot.Hero.Cell]);
    }

    [Fact]
    public async Task Descend_ActorIdExhaustionDuringAssemblyLeavesLiveFloorAndScheduleIntact()
    {
        var ctx = _architecture.Context;
        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 0));
        var run = ctx.GetModel<RunModel>()!;
        var id = run.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(id, RequestId.NewId()), "warrior"));
        var dungeon = ctx.GetModel<DungeonModel>()!;
        var actors = ctx.GetModel<ActorModel>()!;
        var random = ctx.GetModel<RandomModel>()!;
        var original = dungeon.CurrentFloor;
        dungeon.Hero!.Cell = original.ExitCell;
        // 只剩一个合法 ID，第二个怪物装配时溢出。
        var sentinel = ActorId.Create(int.MaxValue - 2);
        actors.RegisterActor(id, sentinel, 0, 1, 0, dungeon.AllocateRegistrationOrder(id));
        actors.RemoveActor(id, sentinel);
        var schedule = actors.CaptureEntries();
        var parent = random.CaptureStack(id);
        var counters = (actors.NextActorIdValue, dungeon.NextItemId, dungeon.NextRegistrationOrder);
        await Assert.ThrowsAsync<OverflowException>(async () =>
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Descend())));
        Assert.Equal(counters, (actors.NextActorIdValue, dungeon.NextItemId, dungeon.NextRegistrationOrder));
        Assert.Equal(schedule.ToArray(), actors.CaptureEntries().ToArray());
        Assert.Same(original, dungeon.CurrentFloor);
        Assert.Equal(original.ExitCell, dungeon.Hero.Cell);
        Assert.False(dungeon.TryGetFloor(2, out _));
        Assert.Equal(parent, random.CaptureStack(id));
        Assert.Equal(RunLifecycle.Active, run.Lifecycle);
    }

    [Fact]
    public async Task HeroExploration_PathfindingWalk_Wait_Search_DescendAndAscend_AndEndRunCleanup()
    {
        var ctx = _architecture.Context;
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 777777L));
        var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));
        Assert.NotNull(latest);

        // 执行等待与搜索回合
        var initialTurn = latest!.TurnCount;
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
        Assert.Equal(initialTurn + 1, latest.TurnCount);

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Search()));
        Assert.Equal(initialTurn + 2, latest.TurnCount);

        // 使用真实 GridPathfinder 沿一步步走到出口（若遇怪自动接战，血低喝治疗药水）
        var pathfinder = new GridPathfinder();
        var reachedExit = false;
        for (var step = 0; step < 160 && !latest.IsGameOver; step++)
        {
            if (latest.Hero.Cell == latest.ExitCell)
            {
                reachedExit = true;
                break;
            }

            if (latest.Hero.Hp <= 10 && latest.Hero.HealingPotions > 0)
            {
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.Use(QuickItemKind.HealingPotion)));
                continue;
            }

            // 若周围有可见怪物，优先直接步进攻击；否则朝出口走 1 步。
            var adjacentMob = latest.VisibleMobs.FirstOrDefault(m =>
            {
                var hp = latest.Size.CellToPoint(latest.Hero.Cell);
                var mp = latest.Size.CellToPoint(m.Cell);
                return Math.Abs(hp.X - mp.X) <= 1 && Math.Abs(hp.Y - mp.Y) <= 1;
            });

            if (adjacentMob is not null)
            {
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.MoveTo(adjacentMob.Cell)));
            }
            else
            {
                var flags = TerrainRules.BuildFlagMap(latest.Terrain.AsSpan());
                var passable = TerrainRules.BuildPassableMask(flags);
                var next = pathfinder.GetStep(latest.Size, latest.Hero.Cell, latest.ExitCell, passable);
                Assert.True(next.HasValue, "Exit must remain reachable.");
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                    RunRequestContext.Create(runId, RequestId.NewId()),
                    HeroIntent.MoveTo(next!.Value)));
            }
        }

        Assert.True(reachedExit, "Hero should reach floor 1 exit cleanly.");

        // 下楼到第 2 层，再上楼返回第 1 层（回到第 1 层出口格）
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
        Assert.Equal(2, latest.Depth);
        Assert.Equal(latest.EntranceCell, latest.Hero.Cell);

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
        Assert.Equal(1, latest.Depth);
        Assert.Equal(latest.ExitCell, latest.Hero.Cell);

        // 结束单局必须同步清空 DungeonModel
        await ctx.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "test_completed"));
        Assert.False(ctx.GetModel<DungeonModel>()!.HasActiveDungeon);
    }

    [Fact]
    public async Task SurpriseAttack_OnSleepingMob_AlwaysHits()
    {
        var ctx = _architecture.Context;
        DungeonViewSnapshot? latest = null;
        ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
        ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 123456L));
        var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "rogue"));

        // 将一只沉睡怪物置于英雄相邻格，验证偷袭必中反馈（HeroSurpriseHit）。
        var dungeonModel = ctx.GetModel<DungeonModel>()!;
        var floor = dungeonModel.CurrentFloor;
        var hero = dungeonModel.Hero!;
        var mob = floor.Mobs.Values.First();
        var heroPt = floor.Size.CellToPoint(hero.Cell);
        var adjCell = floor.Size.PointToCell(heroPt.X + 1, heroPt.Y);
        floor.Terrain[adjCell] = TerrainType.Empty;
        mob.Cell = adjCell;
        mob.AiState = MobAiState.Sleeping;
        mob.DefenseSkill = 9999; // 极高闪避以证明突袭必中

        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
            RunRequestContext.Create(runId, RequestId.NewId()),
            HeroIntent.Step(1, 0)));

        Assert.NotNull(latest);
        Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.HeroSurpriseHit);
    }

    [Fact]
    public async Task RejectedHeroIntents_DoNotMutateModelsOrAdvanceRevision()
    {
        var ctx = _architecture.Context;
        var results = new List<MyShatteredPixelDungeon.scripts.cqrs.run.events.RunRequestResultEvent>();
        ctx.RegisterEvent<MyShatteredPixelDungeon.scripts.cqrs.run.events.RunRequestResultEvent>(e => results.Add(e));

        await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 998877L));
        var runModel = ctx.GetModel<RunModel>()!;
        var dungeonModel = ctx.GetModel<DungeonModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

        var revBefore = runModel.StateRevision;
        var turnBefore = dungeonModel.TurnCount;
        var dewBefore = dungeonModel.Hero!.DewCharges;
        var depthBefore = dungeonModel.CurrentDepth;

        var descReq = RequestId.NewId();
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, descReq), HeroIntent.Descend()));
        var descResult = Assert.Single(results, r => r.RequestId == descReq);
        Assert.Equal(RunRequestStatus.Rejected, descResult.Status);
        Assert.False(descResult.StateChanged);
        Assert.Equal(revBefore, runModel.StateRevision);
        Assert.Equal(turnBefore, dungeonModel.TurnCount);
        Assert.Equal(depthBefore, dungeonModel.CurrentDepth);

        var waterReq = RequestId.NewId();
        await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, waterReq), HeroIntent.Use(QuickItemKind.Waterskin)));
        var waterResult = Assert.Single(results, r => r.RequestId == waterReq);
        Assert.Equal(RunRequestStatus.Rejected, waterResult.Status);
        Assert.False(waterResult.StateChanged);
        Assert.Equal(revBefore, runModel.StateRevision);
        Assert.Equal(turnBefore, dungeonModel.TurnCount);
        Assert.Equal(dewBefore, dungeonModel.Hero.DewCharges);
    }
}
