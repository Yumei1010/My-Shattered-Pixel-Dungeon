using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.buffs;

public sealed class HungerBuffsAndBallisticaTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_m302_tests_" + Guid.NewGuid().ToString("N"));

    public HungerBuffsAndBallisticaTests()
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
    public void Ballistica_WallDoorAndCharCollisions_MatchUpstreamV403()
    {
        var size = new GridSize(11, 5);
        var terrain = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        var occupied = new bool[size.Length];

        var from = size.PointToCell(1, 2);
        var wallCell = size.PointToCell(5, 2);
        var doorCell = size.PointToCell(3, 2);
        var targetBeyond = size.PointToCell(8, 2);

        // 1. 硬墙拦截：CollisionPos 停在墙前一格 (4,2)
        terrain[wallCell] = TerrainType.Wall;
        var wallRes = Ballistica.Cast(size, terrain, occupied, from, targetBeyond, BallisticaFlags.Projectile);
        Assert.Equal(size.PointToCell(4, 2), wallRes.CollisionPos);
        Assert.Equal(3, wallRes.Distance);
        Assert.True(wallRes.Path.Length > wallRes.Distance + 1);

        // 2. 关门（Passable | Solid）：Projectile 停在门格 (3,2)，IgnoreSoftSolid 穿透门停在墙前 (4,2)
        terrain[doorCell] = TerrainType.Door;
        var doorRes = Ballistica.Cast(size, terrain, occupied, from, targetBeyond, BallisticaFlags.Projectile);
        Assert.Equal(doorCell, doorRes.CollisionPos);
        var softIgnoreRes = Ballistica.Cast(size, terrain, occupied, from, targetBeyond, BallisticaFlags.Projectile | BallisticaFlags.IgnoreSoftSolid);
        Assert.Equal(size.PointToCell(4, 2), softIgnoreRes.CollisionPos);

        // 3. 角色拦截：停在角色格 (2,2)
        var mobCell = size.PointToCell(2, 2);
        occupied[mobCell] = true;
        var charRes = Ballistica.Cast(size, terrain, occupied, from, targetBeyond, BallisticaFlags.Projectile);
        Assert.Equal(mobCell, charRes.CollisionPos);
    }

    [Fact]
    public void Ballistica_FireBarrierStopsTerrainChecksButAllowsAnOccupiedTarget()
    {
        var size = new GridSize(7, 3);
        var terrain = Enumerable.Repeat(TerrainType.EmptySp, size.Length).ToArray();
        var occupied = new bool[size.Length];
        int from = size.PointToCell(1, 1), barrier = from + 2, to = from + 4;
        int Hit(BallisticaFlags flags) =>
            Ballistica.Cast(size, terrain, occupied, from, to, flags, [barrier]).CollisionPos;

        Assert.Equal(barrier - 1, Hit(BallisticaFlags.Projectile));
        Assert.Equal(barrier - 1, Hit(BallisticaFlags.MagicBolt | BallisticaFlags.IgnoreSoftSolid));
        Assert.Equal(to, Hit(BallisticaFlags.StopTarget));
        Assert.Equal(to, Ballistica.Cast(size, terrain, occupied, from, to).CollisionPos);
        occupied[barrier] = true;
        Assert.Equal(barrier, Hit(BallisticaFlags.Projectile));
    }

    [Fact]
    public async Task HungerAndRegeneration_ThresholdsStarvationStopRegenSearchPenaltyAndRation_MatchUpstreamV403()
    {
        // 纯规则单元测试：300 Hungry -> 450 Starving（立即扣 1 HP）-> partialDamage > 1 扣血 + 停止自然回血
        var hunger = new HeroHungerState();
        for (var i = 0; i < 299; i++)
        {
            var r = BuffRules.TickHungerOneTurn(hunger, maxHp: 20);
            Assert.False(r.BecameHungry);
            Assert.Equal(0, r.StarvationDamage);
        }

        var hungryTick = BuffRules.TickHungerOneTurn(hunger, maxHp: 20);
        Assert.True(hungryTick.BecameHungry);
        Assert.Equal(HungerStatus.Hungry, hunger.Status);

        for (var i = 0; i < 149; i++)
            BuffRules.TickHungerOneTurn(hunger, maxHp: 20);

        var starveTick = BuffRules.TickHungerOneTurn(hunger, maxHp: 20);
        Assert.True(starveTick.BecameStarving);
        Assert.Equal(1, starveTick.StarvationDamage);
        Assert.Equal(HungerStatus.Starving, hunger.Status);

        // 饿晕时自然回血必须为 0！
        for (var i = 0; i < 15; i++)
            Assert.Equal(0, BuffRules.TickNaturalRegenOneTurn(hunger, currentHp: 10, maxHp: 20));

        // 饱食状态每 10 回合自然回复 1 HP
        BuffRules.AffectHunger(hunger, HeroHungerState.RationEnergy, maxHp: 20);
        Assert.Equal(HungerStatus.Satisfied, hunger.Status);
        var totalRegen = 0;
        for (var i = 0; i < 10; i++)
            totalRegen += BuffRules.TickNaturalRegenOneTurn(hunger, currentHp: 10, maxHp: 20);
        Assert.Equal(1, totalRegen);

        // 真实系统测试：Search 消耗 2f 时间 + 4f 额外饥饿 = 6 点，吃口粮减 300 点且耗时 3f
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 302001L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Search()));
            Assert.Equal(6, latest!.Hero.HungerLevel);

            // 模拟饿晕后吃口粮，确认立刻解除饿晕状态
            var hero = ctx.GetModel<DungeonModel>()!.Hero!;
            hero.Hunger.Level = HeroHungerState.StarvingThreshold;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Use(QuickItemKind.Ration)));
            Assert.Equal(HungerStatus.Satisfied, latest.Hero.HungerStatus);
            Assert.True(latest.Hero.HungerLevel < HeroHungerState.HungryThreshold);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public void Healing_RoundsHalfUpAndDeductsTheSameAmount()
    {
        var healing = new ActorBuffState { Kind = BuffKind.Healing, Remaining = 10, PercentPerTick = .25f };
        var tick = BuffRules.TickBuffOneTurn(healing, 1, false, new JavaRandomStream(1));
        Assert.Equal(3, tick.Healed);
        Assert.Equal(7f, healing.Remaining);
    }

    [Theory]
    [InlineData(0.49f, 0)]
    [InlineData(0.5f, 1)]
    [InlineData(2.5f, 3)]
    public void Bleeding_RoundsHalfUpBeforeDecay(float level, int expected)
    {
        var bleeding = new ActorBuffState { Kind = BuffKind.Bleeding, Remaining = level };
        Assert.Equal(expected == 0, bleeding.IsExpired);
        var tick = BuffRules.TickBuffOneTurn(bleeding, 1, false, new JavaRandomStream(1));
        Assert.Equal(expected, tick.Damage);
        Assert.Equal(bleeding.IsExpired, tick.Expired);
    }

    [Fact]
    public async Task CoreBuffs_PotionHealingCureRules_WaterWashOff_AndMobDotDeath_WorkDeterministically()
    {
        // 1. Burning & Ooze 踩水清洗时机校验（原版 acted=false 首跳后洗，acted=true 立即洗去不扣血）
        var rng = new JavaRandomStream(12345L);
        var burn = new ActorBuffState { Kind = BuffKind.Burning, Remaining = 8f, Acted = false };
        var burnTick1 = BuffRules.TickBuffOneTurn(burn, depth: 1, onWater: false, rng);
        Assert.InRange(burnTick1.Damage, 1, 3);
        Assert.True(burn.Acted);
        Assert.False(burnTick1.Expired);

        var burnWater = BuffRules.TickBuffOneTurn(burn, depth: 1, onWater: true, rng);
        Assert.Equal(0, burnWater.Damage);
        Assert.True(burnWater.WashedOffByWater);
        Assert.True(burnWater.Expired);

        // Poison 伤害曲线 (int)((left-1)/3) + 1
        var poison = new ActorBuffState { Kind = BuffKind.Poison, Remaining = 7f };
        Assert.Equal(3, BuffRules.TickBuffOneTurn(poison, 1, false, rng).Damage); // (7-1)/3 + 1 = 3
        Assert.Equal(2, BuffRules.TickBuffOneTurn(poison, 1, false, rng).Damage); // (6-1)/3 + 1 = 2

        // 2. 真实系统：治疗药水清除流血与中毒但保留苛性淤泥（原版规则），并通过 Healing Buff 逐回合恢复生命
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 302002L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            floor.Terrain[hero.Cell] = TerrainType.Empty;
            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.PotionHealing
            }));
            hero.Hp = 6;
            hero.Buffs.Add(new ActorBuffState { Kind = BuffKind.Bleeding, Remaining = 4f });
            hero.Buffs.Add(new ActorBuffState { Kind = BuffKind.Poison, Remaining = 5f });
            hero.Buffs.Add(new ActorBuffState { Kind = BuffKind.Ooze, Remaining = 10f, Acted = true });

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Use(QuickItemKind.HealingPotion)));

            Assert.DoesNotContain(latest!.Hero.Buffs, b => b.Kind == BuffKind.Bleeding);
            Assert.DoesNotContain(latest.Hero.Buffs, b => b.Kind == BuffKind.Poison);
            Assert.Contains(latest.Hero.Buffs, b => b.Kind == BuffKind.Ooze);
            Assert.Contains(latest.Hero.Buffs, b => b.Kind == BuffKind.Healing);
            Assert.True(latest.Hero.Hp > 6, "Healing buff should heal on first tick after drinking potion.");

            // 给怪物挂高额毒伤并黏附一把飞刀，验证怪物被 DoT 毒死后掉落黏附飞刀且获得经验！
            var mob = floor.Mobs.Values.First(m => m.IsAlive && !m.IsPassiveNpc && !m.IsHiddenMimic && !m.Flying && m.ExpReward > 0);
            mob.Hp = 2;
            mob.Buffs.Add(new ActorBuffState { Kind = BuffKind.Poison, Remaining = 9f });
            var stuckKnifeId = dungeon.AllocateItemId(runId);
            mob.StuckMissiles.Add(new ItemInstance
            {
                ItemId = stuckKnifeId,
                DefinitionId = ItemDefinitionId.ThrowingKnife,
                Quantity = 1,
                Identified = true
            });
            var expBefore = hero.Exp;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.False(mob.IsAlive);
            Assert.True(hero.Exp >= expBefore + mob.ExpReward);
            Assert.Contains(floor.Items, it => it.ItemId == stuckKnifeId && it.Cell == mob.Cell);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task ThrowingWeapons_WallStop_KnifeSurprisePinCushion_AndSchemaV3SaveLoadValidation()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        RunId savedRunId;
        int mobActorIdVal;
        int stuckKnifeItemId;
        string savedJson;

        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        try
        {
            var ctx = archA.Context;
            DungeonViewSnapshot? latest = null;
            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);

            // 盗贼开局自带 3 把飞刀（ThrowingKnife，Sticky=true，突袭下限 75%）
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 302003L));
            savedRunId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), "rogue"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;

            var knives = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingKnife);
            Assert.NotNull(knives);
            Assert.Equal(3, knives!.Quantity);

            // 清理向右 4 格：距离 3 放沉睡高血量豺狼，先刷新 FOV 后再放沉睡怪物测试远程飞刀突袭黏附！
            var hp = floor.Size.CellToPoint(hero.Cell);
            var c1 = floor.Size.PointToCell(hp.X + 1, hp.Y);
            var c2 = floor.Size.PointToCell(hp.X + 2, hp.Y);
            var c3 = floor.Size.PointToCell(hp.X + 3, hp.Y);
            floor.Terrain[c1] = TerrainType.Empty;
            floor.Terrain[c2] = TerrainType.Empty;
            floor.Terrain[c3] = TerrainType.Empty;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.Wait()));

            var mob = floor.Mobs.Values.First(m => m.IsAlive);
            mobActorIdVal = mob.ActorId.Value;
            mob.Cell = c3;
            mob.Hp = 30;
            mob.MaxHp = 30;
            mob.DrMax = 0;
            mob.AiState = MobAiState.Sleeping;
            mob.SawHeroLastTurn = false;
            mob.DefenseSkill = 9999;

            var durBefore = knives.Durability;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(savedRunId, RequestId.NewId()),
                HeroIntent.Throw(knives.ItemId, c3)));

            Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.ProjectileThrown && f.TargetCell == c3);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.HeroSurpriseHit && f.TargetCell == c3);
            Assert.Equal(2, knives.Quantity);
            Assert.True(knives.Durability < durBefore, "Parent stack durability must decrement on hit.");
            var stuck = Assert.Single(mob.StuckMissiles);
            stuckKnifeItemId = stuck.ItemId;
            Assert.Equal(ItemDefinitionId.ThrowingKnife, stuck.DefinitionId);

            // 给英雄附着燃烧 Buff 并推进 1 点饥饿后进行 Schema v3 存盘
            BuffRules.ApplyBurning(hero.Buffs, 6f);
            hero.Hunger.Level = 320f;
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), "m302_slot"));
            Assert.True(saveEvt!.Success, saveEvt.DiagnosticMessage);
            savedJson = await File.ReadAllTextAsync(store.GetPrimaryPath("m302_slot"));
        }
        finally
        {
            await archA.DestroyAsync();
        }

        // 在全新架构恢复 Schema v3 存档并验证饥饿、Buff、飞刀耐久与怪物黏附飞刀完好无损！
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            var ctx = archB.Context;
            DungeonViewSnapshot? restored = null;
            RunLoadCompletedEvent? loadEvt = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => restored = e.Snapshot);
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);

            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "m302_slot"));
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);
            Assert.Equal(HungerStatus.Hungry, restored!.Hero.HungerStatus);
            Assert.Equal(320, restored.Hero.HungerLevel);
            Assert.Contains(restored.Hero.Buffs, b => b.Kind == BuffKind.Burning);

            var restoredDungeon = ctx.GetModel<DungeonModel>()!;
            var restoredMob = restoredDungeon.CurrentFloor.Mobs.Values.Single(m => m.ActorId.Value == mobActorIdVal);
            Assert.Contains(restoredMob.StuckMissiles, s => s.ItemId == stuckKnifeItemId);
        }
        finally
        {
            await archB.DestroyAsync();
        }

        // Schema v3 坏档校验：未知 BuffKind、负饥饿、黏附飞刀重复 ItemId 均必须在入模前拒绝！
        var badBuff = JsonNode.Parse(savedJson)!.AsObject();
        badBuff["dungeon"]!["hero"]!["buffs"]![0]!["kindId"] = "unknown_hex";
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badBuff.ToJsonString()).ErrorCode);

        var badHunger = JsonNode.Parse(savedJson)!.AsObject();
        badHunger["dungeon"]!["hero"]!["hungerLevel"] = -5f;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badHunger.ToJsonString()).ErrorCode);

        var dupStuck = JsonNode.Parse(savedJson)!.AsObject();
        var eqWeaponId = dupStuck["dungeon"]!["hero"]!["equippedWeapon"]!["itemId"]!.GetValue<int>();
        var mobNode = dupStuck["dungeon"]!["floors"]![0]!["mobs"]!.AsArray().First(m => m!["actorId"]!.GetValue<int>() == mobActorIdVal)!;
        mobNode["stuckMissiles"]![0]!["itemId"] = eqWeaponId;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(dupStuck.ToJsonString()).ErrorCode);
    }
}
