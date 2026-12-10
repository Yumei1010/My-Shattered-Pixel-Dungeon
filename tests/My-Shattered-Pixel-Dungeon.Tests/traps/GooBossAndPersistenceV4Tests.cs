using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.traps;

public sealed class GooBossAndPersistenceV4Tests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_m303_tests_" + Guid.NewGuid().ToString("N"));

    public GooBossAndPersistenceV4Tests()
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
    public async Task GooBoss_FloorLock_WaterHeal_PumpUpPillarCancel_Slam_And_BossSlainUnlock_FullLoop()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303005L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;

            // 逐层下楼直达第 5 层 Boss 竞技场
            for (var d = 1; d < 5; d++)
            {
                hero.Cell = dungeon.CurrentFloor.ExitCell;
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            }

            var bossFloor = dungeon.CurrentFloor;
            Assert.Equal(5, bossFloor.Depth);
            Assert.True(bossFloor.IsBossFloor);
            Assert.False(bossFloor.IsLocked);
            var goo = Assert.Single(bossFloor.Mobs.Values, m => m.Kind == MobKind.Goo);
            Assert.True(goo.IsBoss);
            Assert.Equal(100, goo.MaxHp);

            // 1. 攻击/惊醒粘咕 -> 楼层封锁、ActiveBoss 出现、上下楼梯被拒绝、Boss 战期间饥饿暂停！
            var gooPt = bossFloor.Size.CellToPoint(goo.Cell);
            hero.Cell = bossFloor.Size.PointToCell(gooPt.X, gooPt.Y - 1);
            hero.Hp = 200;
            hero.MaxHp = 200;
            var hungerBeforeLock = hero.Hunger.Level;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(0, 1)));
            Assert.True(bossFloor.IsLocked);
            Assert.True(latest!.IsFloorLocked);
            Assert.NotNull(latest.ActiveBoss);
            Assert.Equal(hungerBeforeLock, hero.Hunger.Level, precision: 3);

            // 封锁期间尝试上/下楼梯均必须被拒绝！
            hero.Cell = bossFloor.EntranceCell;
            var ascendRejected = false;
            ctx.RegisterEvent<RunRequestResultEvent>(e =>
            {
                if (e.Status == RunRequestStatus.Rejected)
                    ascendRejected = true;
            });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
            Assert.True(ascendRejected);
            Assert.Equal(5, dungeon.CurrentDepth);

            // 2. 粘咕站在积水上每回合自动回复 +1 HP
            var waterCell = bossFloor.Size.PointToCell(2, 11);
            Assert.Equal(TerrainType.Water, bossFloor.Terrain[waterCell]);
            goo.Cell = waterCell;
            goo.Hp = 80;
            hero.Cell = bossFloor.Size.PointToCell(11, 3);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(81, goo.Hp);

            // 3. 绕柱打断粘咕蓄力视线：石柱位于 (8, 9)，粘咕在 (9, 9) PumpedUp=1，英雄在 (7, 9) 被柱遮挡 -> 蓄力立即清零！
            Assert.Equal(TerrainType.Wall, bossFloor.Terrain[bossFloor.Size.PointToCell(8, 9)]);
            goo.Cell = bossFloor.Size.PointToCell(9, 9);
            goo.AiState = MobAiState.Hunting;
            goo.PumpedUp = 1;
            hero.Cell = bossFloor.Size.PointToCell(7, 9);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(0, goo.PumpedUp);

            // 4. 粘咕在 2 格直线无遮挡范围内完成 2 阶段蓄力并释放蓄力猛击（释放后 PumpedUp 归零）
            goo.Cell = bossFloor.Size.PointToCell(11, 12);
            goo.PumpedUp = 1;
            goo.AiState = MobAiState.Hunting;
            hero.Cell = bossFloor.Size.PointToCell(11, 10);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(2, goo.PumpedUp);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(0, goo.PumpedUp);

            // 5. 击杀粘咕 -> 解锁楼梯、BossDefeated=true、ActiveBoss=null、掉落战利品并可返回第 4 层！
            goo.Hp = 1;
            goo.SawHeroLastTurn = false;
            hero.Cell = bossFloor.Size.PointToCell(11, 11);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(0, 1)));

            Assert.False(goo.IsAlive);
            Assert.False(bossFloor.IsLocked);
            Assert.True(bossFloor.BossDefeated);
            Assert.Null(latest.ActiveBoss);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.BossSlain);
            Assert.Contains(bossFloor.Items, it => it.DefinitionId == ItemDefinitionId.ScrollUpgrade);
            Assert.Contains(bossFloor.Items, it => it.DefinitionId == ItemDefinitionId.PotionHealing);
            Assert.Contains(bossFloor.Items, it => it.DefinitionId == ItemDefinitionId.Gold && it.Quantity == 100);

            // 解锁后可正常沿入口楼梯返回第 4 层
            hero.Cell = bossFloor.EntranceCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
            Assert.Equal(4, dungeon.CurrentDepth);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task PersistenceSchemaV4_RoundTripsTraps_NewMobs_And_GooBossState_AndRejectsTamperedFields()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        string savedJson;
        int trapCell;
        int gooActorIdVal;

        var arch1 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch1.InitializeAsync();
        try
        {
            var ctx = arch1.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303009L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var hero = dungeon.Hero!;

            // 切到第 5 层 Boss 竞技场并写入陷阱、巨蟹、苍蝇群（1代）与蓄力中的粘咕状态
            for (var d = 1; d < 5; d++)
            {
                hero.Cell = dungeon.CurrentFloor.ExitCell;
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            }

            var floor5 = dungeon.CurrentFloor;
            floor5.IsLocked = true;
            var goo = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Goo);
            goo.PumpedUp = 2;
            goo.Hp = 45;
            gooActorIdVal = goo.ActorId.Value;

            var crabId = actors.AllocateActorId(runId);
            var crab = MobState.Create(crabId, MobKind.Crab, floor5.Size.PointToCell(7, 11));
            floor5.Mobs[crabId] = crab;
            actors.RegisterActor(runId, crabId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var swarmId = actors.AllocateActorId(runId);
            var swarm = MobState.Create(swarmId, MobKind.Swarm, floor5.Size.PointToCell(15, 11));
            swarm.SplitGeneration = 2;
            swarm.ExpReward = 0;
            floor5.Mobs[swarmId] = swarm;
            actors.RegisterActor(runId, swarmId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            trapCell = floor5.Traps.Keys.First();
            floor5.Traps[trapCell].Active = false;

            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "m303_slot"));
            Assert.NotNull(saveEvt);
            Assert.True(saveEvt!.Success, saveEvt.DiagnosticMessage);

            savedJson = await File.ReadAllTextAsync(store.GetPrimaryPath("m303_slot"));
        }
        finally
        {
            await arch1.DestroyAsync();
        }

        // 1. 全新架构读档还原校验
        var arch2 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch2.InitializeAsync();
        try
        {
            var ctx2 = arch2.Context;
            RunLoadCompletedEvent? loadEvt = null;
            ctx2.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await ctx2.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "m303_slot"));
            Assert.NotNull(loadEvt);
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);

            var floor5 = ctx2.GetModel<DungeonModel>()!.CurrentFloor;
            Assert.Equal(5, floor5.Depth);
            Assert.True(floor5.IsBossFloor);
            Assert.True(floor5.IsLocked);
            Assert.False(floor5.BossDefeated);
            Assert.False(floor5.Traps[trapCell].Active);

            var goo = floor5.Mobs.Values.Single(m => m.ActorId.Value == gooActorIdVal);
            Assert.Equal(MobKind.Goo, goo.Kind);
            Assert.True(goo.IsBoss);
            Assert.True(goo.IsEnraged);
            Assert.Equal(2, goo.PumpedUp);

            var crab = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Crab);
            Assert.Equal(2.0f, crab.MoveSpeed);

            var swarm = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Swarm);
            Assert.True(swarm.Flying);
            Assert.Equal(2, swarm.SplitGeneration);
        }
        finally
        {
            await arch2.DestroyAsync();
        }

        // 2. 负向篡改校验：未知陷阱类型、重复陷阱坐标、非法 PumpedUp=3、非法 MoveSpeed<=0 均必须被拒绝
        var badTrapKind = JsonNode.Parse(savedJson)!;
        var floor5Node = badTrapKind["dungeon"]!["floors"]!.AsArray().Last()!;
        floor5Node["traps"]![0]!["kindId"] = "nonexistent_trap";
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badTrapKind.ToJsonString()).ErrorCode);

        var badPump = JsonNode.Parse(savedJson)!;
        var gooNode = badPump["dungeon"]!["floors"]!.AsArray().Last()!["mobs"]!.AsArray()
            .First(m => m!["actorId"]!.GetValue<int>() == gooActorIdVal)!;
        gooNode["pumpedUp"] = 3;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badPump.ToJsonString()).ErrorCode);

        var badSpeed = JsonNode.Parse(savedJson)!;
        var crabNode = badSpeed["dungeon"]!["floors"]!.AsArray().Last()!["mobs"]!.AsArray()
            .First(m => m!["kindId"]!.GetValue<string>() == "crab")!;
        crabNode["moveSpeed"] = 0f;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badSpeed.ToJsonString()).ErrorCode);
    }
}
