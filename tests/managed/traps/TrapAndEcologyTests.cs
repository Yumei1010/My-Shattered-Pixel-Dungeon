using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.traps;

public sealed class TrapAndEcologyTests
{
    [Fact]
    public void TrapCatalog_AtlasCoords_And_PoisonDuration_MatchUpstreamV403()
    {
        Assert.Equal((7, 5), TrapCatalog.GetAtlasTileCoords(TrapKind.WornDart, active: true));
        Assert.Equal((8, 5), TrapCatalog.GetAtlasTileCoords(TrapKind.WornDart, active: false));
        Assert.Equal((3, 5), TrapCatalog.GetAtlasTileCoords(TrapKind.PoisonDart, active: true));
        Assert.Equal((3, 0), TrapCatalog.GetAtlasTileCoords(TrapKind.Ooze, active: true));
        Assert.Equal((1, 0), TrapCatalog.GetAtlasTileCoords(TrapKind.Burning, active: true));
        Assert.Equal((0, 0), TrapCatalog.GetAtlasTileCoords(TrapKind.Alarm, active: true));
        Assert.Equal((8, 0), TrapCatalog.GetAtlasTileCoords(TrapKind.Alarm, active: false));

        Assert.Equal(10, TrapCatalog.ComputePoisonDartDuration(1));
        Assert.Equal(10, TrapCatalog.ComputePoisonDartDuration(2));
        Assert.Equal(11, TrapCatalog.ComputePoisonDartDuration(3));
        Assert.Equal(12, TrapCatalog.ComputePoisonDartDuration(4));
        Assert.Equal(12, TrapCatalog.ComputePoisonDartDuration(5));

        foreach (var kind in Enum.GetValues<TrapKind>())
        {
            var id = TrapCatalog.ToKindId(kind);
            Assert.True(TrapCatalog.TryParseKindId(id, out var parsed));
            Assert.Equal(kind, parsed);
        }
        Assert.False(TrapCatalog.TryParseKindId("unknown_trap", out _));
    }

    [Fact]
    public async Task Traps_SearchReveal_ThrowTrigger_PoisonDart_Ooze_Burning_And_Alarm_WorkDeterministically()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303001L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;

            // 构造一块 9x9 开阔测试区，确保 5 种陷阱不受随机墙体干扰。
            var center = floor.Size.CellToPoint(hero.Cell);
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy))
                        continue;
                    floor.Terrain[floor.Size.PointToCell(center.X + dx, center.Y + dy)] = TerrainType.Empty;
                }
            }
            floor.Mobs.Clear();
            floor.Traps.Clear();

            // 1. SecretTrap 搜索发现 + 远程投掷触发 WornDart 命中自身或近邻目标
            var secretCell = floor.Size.PointToCell(center.X + 1, center.Y);
            floor.Terrain[secretCell] = TerrainType.SecretTrap;
            floor.Traps[secretCell] = new TrapRuntimeState { Cell = secretCell, Kind = TrapKind.WornDart, Visible = false, Active = true };

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Search()));
            Assert.True(floor.Traps[secretCell].Visible);
            Assert.Equal(TerrainType.Trap, floor.Terrain[secretCell]);
            Assert.Contains(latest!.KnownTraps, t => t.Cell == secretCell && t.Active);

            var stone = hero.Belongings.FindFirstInBackpackByCategory(ItemCategory.MissileWeapon)!;
            var hpBeforeDart = hero.Hp;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(stone.ItemId, secretCell)));
            Assert.False(floor.Traps[secretCell].Active);
            Assert.Equal(TerrainType.InactiveTrap, floor.Terrain[secretCell]);
            Assert.True(hero.Hp <= hpBeforeDart);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.TrapTriggered && f.TargetCell == secretCell &&
                f.TriggeredTrap == TrapKind.WornDart);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.ProjectileThrown &&
                f.SourceCell == secretCell && f.TargetCell == hero.Cell && f.TriggeredTrap == TrapKind.WornDart);

            // 2. 踩踏 PoisonDart -> 施加 Poison Buff
            hero.Hp = hero.MaxHp;
            var poisonCell = floor.Size.PointToCell(center.X - 1, center.Y);
            floor.Terrain[poisonCell] = TerrainType.Trap;
            floor.Traps[poisonCell] = new TrapRuntimeState { Cell = poisonCell, Kind = TrapKind.PoisonDart, Visible = true, Active = true };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(-1, 0)));
            Assert.False(floor.Traps[poisonCell].Active);
            Assert.Contains(hero.Buffs, b => b.Kind == BuffKind.Poison);
            hero.Buffs.Clear();

            // 3. 淤泥陷阱：影响英雄，但不影响飞行单位 Swarm！
            var swarmId = actors.AllocateActorId(runId);
            var swarmCell = floor.Size.PointToCell(center.X - 2, center.Y + 1);
            var swarm = MobState.Create(swarmId, MobKind.Swarm, swarmCell);
            swarm.AiState = MobAiState.Sleeping;
            floor.Mobs[swarmId] = swarm;
            actors.RegisterActor(runId, swarmId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var oozeCell = floor.Size.PointToCell(center.X - 1, center.Y + 1);
            floor.Terrain[oozeCell] = TerrainType.Trap;
            floor.Traps[oozeCell] = new TrapRuntimeState { Cell = oozeCell, Kind = TrapKind.Ooze, Visible = true, Active = true };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(0, 1)));
            Assert.Contains(hero.Buffs, b => b.Kind == BuffKind.Ooze);
            Assert.Contains(latest.Feedback, f => f.TriggeredTrap == TrapKind.Ooze && f.EffectBuff == BuffKind.Ooze);
            Assert.DoesNotContain(swarm.Buffs, b => b.Kind == BuffKind.Ooze);
            hero.Buffs.Clear();

            // 4. 火焰陷阱：点燃周围高草变为 Embers，且点燃未踩水英雄
            var grassCell = floor.Size.PointToCell(center.X, center.Y + 2);
            floor.Terrain[grassCell] = TerrainType.HighGrass;
            var burnCell = floor.Size.PointToCell(center.X, center.Y + 1);
            floor.Terrain[burnCell] = TerrainType.Trap;
            floor.Traps[burnCell] = new TrapRuntimeState { Cell = burnCell, Kind = TrapKind.Burning, Visible = true, Active = true };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.Equal(TerrainType.Embers, floor.Terrain[grassCell]);
            Assert.Contains(hero.Buffs, b => b.Kind == BuffKind.Burning);

            // 5. 警报陷阱：惊醒远处沉睡怪物并将其 TargetCell 指向陷阱位置
            var farMobId = actors.AllocateActorId(runId);
            var farCell = floor.ExitCell;
            var farMob = MobState.Create(farMobId, MobKind.Rat, farCell);
            farMob.AiState = MobAiState.Sleeping;
            floor.Mobs[farMobId] = farMob;
            actors.RegisterActor(runId, farMobId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var alarmCell = floor.Size.PointToCell(center.X + 1, center.Y + 1);
            floor.Terrain[alarmCell] = TerrainType.Trap;
            floor.Traps[alarmCell] = new TrapRuntimeState { Cell = alarmCell, Kind = TrapKind.Alarm, Visible = true, Active = true };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.NotEqual(MobAiState.Sleeping, farMob.AiState);
            Assert.Single(latest.LogMessages, m => m?.Action == AdventureAction.Alarm);
            Assert.Contains(latest.RecentLogs.Zip(latest.LogMessages), pair =>
                pair.First.Contains("毒镖的剧毒") && pair.Second?.Action == AdventureAction.HistoryOnly);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task CrabDoubleMoveSpeed_And_SwarmSplitAndFlyingOverTrap_WorkDeterministically()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303002L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var floor = dungeon.CurrentFloor;
            var hero = dungeon.Hero!;

            // 开辟水平测试走廊 (heroX..heroX+5, heroY)
            var hPt = floor.Size.CellToPoint(hero.Cell);
            var baseX = Math.Clamp(hPt.X, 2, floor.Size.Width - 7);
            var baseY = Math.Clamp(hPt.Y, 2, floor.Size.Height - 3);
            hero.Cell = floor.Size.PointToCell(baseX, baseY);
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = 0; dx <= 5; dx++)
                    floor.Terrain[floor.Size.PointToCell(baseX + dx, baseY + dy)] = TerrainType.Empty;

            floor.Mobs.Clear();
            floor.Traps.Clear();
            actors.ClearForFloor(runId);
            actors.RegisterActor(runId, hero.ActorId, sim.Now, 0f, ActorPriorities.Hero, dungeon.AllocateRegistrationOrder(runId));

            // 1. 下水道巨蟹（MoveSpeed=2.0f）：英雄等待 1 回合，巨蟹从 +4 连续移动 2 格追至 +2！
            var crabId = actors.AllocateActorId(runId);
            var crabStart = floor.Size.PointToCell(baseX + 4, baseY);
            var crab = MobState.Create(crabId, MobKind.Crab, crabStart);
            crab.AiState = MobAiState.Hunting;
            crab.TargetCell = hero.Cell;
            floor.Mobs[crabId] = crab;
            actors.RegisterActor(runId, crabId, sim.Now, 0.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            var crabX = floor.Size.CellToPoint(crab.Cell).X;
            Assert.True(crabX <= baseX + 2, $"Crab with MoveSpeed=2.0 should advance 2 cells in 1 hero turn, landed at dx={crabX - baseX}.");

            // 2. 苍蝇群飞行越过陷阱不触发 + 受击后分裂出 generation+1 且 ExpReward=0 的子群！
            floor.Mobs.Clear();
            actors.ClearForFloor(runId);
            actors.RegisterActor(runId, hero.ActorId, sim.Now, 0f, ActorPriorities.Hero, dungeon.AllocateRegistrationOrder(runId));

            var trapCell = floor.Size.PointToCell(baseX + 2, baseY);
            floor.Terrain[trapCell] = TerrainType.Trap;
            floor.Traps[trapCell] = new TrapRuntimeState { Cell = trapCell, Kind = TrapKind.WornDart, Visible = true, Active = true };

            var swarmId = actors.AllocateActorId(runId);
            var swarm = MobState.Create(swarmId, MobKind.Swarm, floor.Size.PointToCell(baseX + 3, baseY));
            swarm.AiState = MobAiState.Hunting;
            swarm.TargetCell = hero.Cell;
            BuffRules.ApplyBurning(swarm.Buffs, 6f);
            floor.Mobs[swarmId] = swarm;
            actors.RegisterActor(runId, swarmId, sim.Now, 0.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(trapCell, swarm.Cell);
            Assert.True(floor.Traps[trapCell].Active, "Flying Swarm must not trigger ground trap.");

            // 英雄移动至相邻格后攻击苍蝇群（强制必中突袭：清空 SawHeroLastTurn 并提高命中）
            swarm.Cell = floor.Size.PointToCell(baseX + 1, baseY);
            swarm.SawHeroLastTurn = false;
            var mobsBeforeSplit = floor.Mobs.Count;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));

            Assert.Equal(mobsBeforeSplit + 1, floor.Mobs.Count);
            var clone = floor.Mobs.Values.Single(m => m.ActorId != swarmId);
            Assert.Equal(MobKind.Swarm, clone.Kind);
            Assert.Equal(0, clone.ExpReward);
            Assert.Equal(1, clone.SplitGeneration);
            Assert.True(clone.Hp > 0 && swarm.Hp > 0);
            Assert.Contains(clone.Buffs, b => b.Kind == BuffKind.Burning);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }
}
