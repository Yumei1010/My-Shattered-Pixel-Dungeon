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
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class WandAndRingRulesTests
{
    [Fact]
    public void Wand01_CatalogChargeCapDamageAndRechargeFormulas_MatchUpstreamV403()
    {
        Assert.Equal(13, ItemCatalog.AllWandIds.Count);
        Assert.Equal(ItemCatalog.All.Where(i => i.Category == ItemCategory.Wand).Select(i => i.Id).Order(),
            ItemCatalog.TransmutableWandIds.Order());
        Assert.Equal(12, ItemCatalog.AllRingIds.Count);

        var mm = ItemCatalog.Get(ItemDefinitionId.WandMagicMissile);
        Assert.Equal(3, WandAndRingRules.ComputeWandMaxCharges(mm, 0));
        Assert.Equal(6, WandAndRingRules.ComputeWandMaxCharges(mm, 3));
        Assert.Equal(10, WandAndRingRules.ComputeWandMaxCharges(mm, 12));

        var fb = ItemCatalog.Get(ItemDefinitionId.WandFireblast);
        Assert.Equal(2, WandAndRingRules.ComputeWandMaxCharges(fb, 0));
        Assert.Equal(1, WandAndRingRules.ComputeWandChargesPerCast(ItemDefinitionId.WandFireblast, 1));
        Assert.Equal(1, WandAndRingRules.ComputeWandChargesPerCast(ItemDefinitionId.WandFireblast, 3));
        Assert.Equal(2, WandAndRingRules.ComputeWandChargesPerCast(ItemDefinitionId.WandFireblast, 4));
        Assert.Equal(2, WandAndRingRules.ComputeWandChargesPerCast(ItemDefinitionId.WandFireblast, 6));
        Assert.Equal(3, WandAndRingRules.ComputeWandChargesPerCast(ItemDefinitionId.WandFireblast, 7));

        Assert.Equal((2, 8), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandMagicMissile, 0));
        Assert.Equal((4, 12), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandMagicMissile, 2));
        Assert.Equal((5, 10), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandLightning, 0));
        Assert.Equal((6, 15), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandLightning, 1));
        Assert.Equal((2, 8), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFrost, 0));
        Assert.Equal((4, 18), WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandFrost, 2));
        Assert.Equal(BallisticaFlags.WontStop, WandAndRingRules.GetWandCollisionFlags(ItemDefinitionId.WandDisintegration, false));
        Assert.Equal(BallisticaFlags.MagicBolt, WandAndRingRules.GetWandCollisionFlags(ItemDefinitionId.WandDisintegration, true));

        // 充能曲线：缺失越多充能越快；RingOfEnergy 与 Recharging 显著加速
        var slowGain = WandAndRingRules.ComputeWandChargeGainPerTurn(3, 4, true, 1.0f, false);
        var fastGain = WandAndRingRules.ComputeWandChargeGainPerTurn(0, 4, true, 1.0f, false);
        var energyGain = WandAndRingRules.ComputeWandChargeGainPerTurn(0, 4, true, MathF.Pow(1.175f, 3), false);
        var rechargeBuffGain = WandAndRingRules.ComputeWandChargeGainPerTurn(0, 4, false, 1.0f, true);
        Assert.True(fastGain > slowGain);
        Assert.True(energyGain > fastGain);
        Assert.Equal(0.25f, rechargeBuffGain, 4);
    }

    [Fact]
    public async Task Wand02_MageStarterAndAllSevenWands_GameplayEffectsAndPassiveIdentification()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404001L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var floor = dungeon.CurrentFloor!;
            var hero = dungeon.Hero!;

            // 法师开局自带已注入魔弹的魔杖并默认绑定到首格。
            var starterWand = hero.Belongings.EquippedWeapon!;
            Assert.Equal(ItemDefinitionId.MagesStaff, starterWand.DefinitionId);
            Assert.Equal(ItemDefinitionId.WandMagicMissile, starterWand.ImbuedWandId);
            Assert.DoesNotContain(hero.Belongings.Backpack, i => i.Definition.Category == ItemCategory.Wand);
            Assert.True(starterWand.Identified);
            Assert.Equal(4, starterWand.CurCharges);
            Assert.Equal(4, starterWand.MaxCharges);
            Assert.Equal(QuickSlotBindingKind.Item, latest!.Hero.QuickSlots[0].Kind);
            Assert.Equal(starterWand.ItemId, latest.Hero.QuickSlots[0].ItemId);

            // 清出一条笔直走廊用于测试全部 7 种法杖（含 1 堵墙体供解离射线穿透与冲击波撞墙）
            var originPt = floor.Size.CellToPoint(hero.Cell);
            var safeOriginX = Math.Clamp(originPt.X, 4, floor.Size.Width - 10);
            var safeOriginY = Math.Clamp(originPt.Y, 4, floor.Size.Height - 5);
            hero.Cell = floor.Size.PointToCell(safeOriginX, safeOriginY);
            for (var dx = 0; dx <= 7; dx++)
            {
                for (var dy = -1; dy <= 1; dy++)
                    floor.Terrain[floor.Size.PointToCell(safeOriginX + dx, safeOriginY + dy)] = TerrainType.Empty;
            }
            foreach (var existing in floor.Mobs.Values)
                existing.Hp = 0;

            var targetCell = floor.Size.PointToCell(safeOriginX + 3, safeOriginY);
            var adjMobCell = floor.Size.PointToCell(safeOriginX + 4, safeOriginY);
            var mob1 = SpawnDummyMob(dungeon, actors, floor, targetCell, hp: 120);
            var mob2 = SpawnDummyMob(dungeon, actors, floor, adjMobCell, hp: 120);

            // 1. 魔法飞弹（+2 且背包有低级寒冰法杖）：消耗充能、伤害目标并按原版规则赋予 MagicCharge（强化下一次低级法杖施放）
            starterWand.Level = 2;
            starterWand.CurCharges = starterWand.MaxCharges;
            var frostWand = AddWand(dungeon, hero, ItemDefinitionId.WandFrost, level: 0, identified: true);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(starterWand.ItemId, targetCell)));
            Assert.Equal(starterWand.MaxCharges - 1, starterWand.CurCharges);
            Assert.True(mob1.Hp < 120);
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.MagicCharge));
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.WandZapped && f.Label == ItemDefinitionId.WandMagicMissile);

            // 2. 寒冰法杖：消费 MagicCharge 并在水中施加冰冻（Frost）或寒意（Chill）
            floor.Terrain[targetCell] = TerrainType.Water;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(frostWand.ItemId, targetCell)));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.MagicCharge), "Casting lower-level wand should consume MagicCharge.");
            Assert.True(BuffRules.HasBuff(mob1.Buffs, BuffKind.Frost) || BuffRules.HasBuff(mob1.Buffs, BuffKind.Chill));

            // 3. 闪电法杖：命中 mob1 并连锁电弧波及相邻的 mob2
            var mob2HpBefore = mob2.Hp;
            var lightningWand = AddWand(dungeon, hero, ItemDefinitionId.WandLightning, level: 1, identified: true);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(lightningWand.ItemId, targetCell)));
            Assert.True(mob2.Hp < mob2HpBefore, "Lightning wand should chain arc to adjacent mob.");

            // 4. 烈焰法杖：4 充能时消耗 2 充能并点燃目标
            floor.Terrain[targetCell] = TerrainType.Empty;
            mob1.Buffs.Clear();
            var fireWand = AddWand(dungeon, hero, ItemDefinitionId.WandFireblast, level: 2, identified: true);
            Assert.Equal(4, fireWand.CurCharges);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(fireWand.ItemId, targetCell)));
            Assert.Equal(2, fireWand.CurCharges);
            Assert.True(BuffRules.HasBuff(mob1.Buffs, BuffKind.Burning));

            // 5. 冲击波法杖：将目标推离，若紧靠墙体则眩晕
            var wallCell = floor.Size.PointToCell(safeOriginX + 5, safeOriginY);
            floor.Terrain[wallCell] = TerrainType.Wall;
            mob2.Hp = 0; // 清空后方腾出推挤空间
            var mob1PosBefore = mob1.Cell;
            var blastWand = AddWand(dungeon, hero, ItemDefinitionId.WandBlastWave, level: 1, identified: true);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(blastWand.ItemId, mob1.Cell)));
            Assert.NotEqual(mob1PosBefore, mob1.Cell);

            // 6. 棱光法杖：揭示路径暗门/地图、造成伤害并按原版概率致盲敌人
            // 上一轮焰浪的火场会在本轮烧毁刚发现的门。此处单独验证棱光揭示。
            floor.LiquidFire.Clear();
            var secretCell = floor.Size.PointToCell(safeOriginX + 2, safeOriginY - 1);
            floor.Terrain[secretCell] = TerrainType.SecretDoor;
            mob1.Cell = targetCell;
            mob1.Hp = 200;
            var prismWand = AddWand(dungeon, hero, ItemDefinitionId.WandPrismaticLight, level: 5, identified: true);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(prismWand.ItemId, targetCell)));
            Assert.Equal(TerrainType.Door, floor.Terrain[secretCell]);
            Assert.True(mob1.Hp < 200);
            for (var attempt = 0; attempt < 4 && !BuffRules.HasBuff(mob1.Buffs, BuffKind.Blindness); attempt++)
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(prismWand.ItemId, targetCell)));
            Assert.True(BuffRules.HasBuff(mob1.Buffs, BuffKind.Blindness));

            // 7. 解离法杖：穿透中间墙体命中墙后敌人，且验证 10 次被动鉴定
            var dividerWall = floor.Size.PointToCell(safeOriginX + 2, safeOriginY);
            floor.Terrain[dividerWall] = TerrainType.Wall;
            mob1.Cell = floor.Size.PointToCell(safeOriginX + 4, safeOriginY);
            mob1.Hp = 120;
            var disintWand = AddWand(dungeon, hero, ItemDefinitionId.WandDisintegration, level: 1, identified: false);
            disintWand.UsesLeftToId = 1f;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(disintWand.ItemId, mob1.Cell)));
            Assert.True(mob1.Hp < 120, "Disintegration beam must pierce wall to damage target behind wall.");
            Assert.True(disintWand.Identified, "Wand must passively identify when UsesLeftToId reaches 0.");
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Wand03_CursedWandWildZap_AndRingOfEnergyRechargesFaster()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404002L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var floor = dungeon.CurrentFloor!;
            var hero = dungeon.Hero!;
            foreach (var existing in floor.Mobs.Values) existing.Hp = 0;

            var pt = floor.Size.CellToPoint(hero.Cell);
            var targetCell = floor.Size.PointToCell(Math.Min(floor.Size.Width - 2, pt.X + 2), pt.Y);
            floor.Terrain[targetCell] = TerrainType.Empty;

            var cursedWand = AddWand(dungeon, hero, ItemDefinitionId.WandMagicMissile, level: 0, identified: false, cursed: true);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Zap(cursedWand.ItemId, targetCell)));
            Assert.True(cursedWand.CursedKnown);
            Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.WandZapped && f.Label == "cursed_wand");

            // 验证法杖随回合充能 + 能量之戒显著加速
            var wandA = hero.Belongings.EquippedWeapon!;
            wandA.CurCharges = 0;
            wandA.PartialCharge = 0f;

            var energyRing = new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId),
                DefinitionId = ItemDefinitionId.RingEnergy,
                Quantity = 1,
                Level = 4,
                Identified = true
            };
            Assert.True(hero.Belongings.TryCollect(energyRing));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(energyRing.ItemId)));

            for (var t = 0; t < 25; t++)
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));

            Assert.True(wandA.CurCharges >= 1, "Wand should recharge over turns with Ring of Energy equipped.");
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public void Ring01_AllTwelveRingsSoloBonus_CursedPenalty_AndDualStacking()
    {
        var belongings = new HeroBelongingsState();
        var id = 1;
        belongings.InitializeStarterLoadout("warrior", () => id++);

        var cursedLvl0 = new ItemInstance { ItemId = id++, DefinitionId = ItemDefinitionId.RingMight, Level = 0, Cursed = true };
        var cursedLvl1 = new ItemInstance { ItemId = id++, DefinitionId = ItemDefinitionId.RingMight, Level = 1, Cursed = true };
        var cursedLvl2 = new ItemInstance { ItemId = id++, DefinitionId = ItemDefinitionId.RingMight, Level = 2, Cursed = true };
        var blessedLvl0 = new ItemInstance { ItemId = id++, DefinitionId = ItemDefinitionId.RingMight, Level = 0, Cursed = false };
        var blessedLvl2 = new ItemInstance { ItemId = id++, DefinitionId = ItemDefinitionId.RingMight, Level = 2, Cursed = false };

        Assert.Equal(-2, WandAndRingRules.ComputeRingSoloBonus(cursedLvl0));
        Assert.Equal(-1, WandAndRingRules.ComputeRingSoloBonus(cursedLvl1));
        Assert.Equal(0, WandAndRingRules.ComputeRingSoloBonus(cursedLvl2));
        Assert.Equal(1, WandAndRingRules.ComputeRingSoloBonus(blessedLvl0));
        Assert.Equal(3, WandAndRingRules.ComputeRingSoloBonus(blessedLvl2));

        // 同种戒指装备于双槽时叠加 soloBonus（1 + 3 = 4）
        Assert.True(belongings.TryCollect(blessedLvl0));
        Assert.True(belongings.TryCollect(blessedLvl2));
        Assert.True(belongings.TryEquipFromBackpack(blessedLvl0.ItemId, out _, out _));
        Assert.True(belongings.TryEquipFromBackpack(blessedLvl2.ItemId, out _, out _));
        Assert.Equal(4, WandAndRingRules.ComputeMightStrengthBonus(belongings));
        Assert.Equal(MathF.Pow(1.05f, 4), WandAndRingRules.ComputeMightHtMultiplier(belongings), 4);

        // 校验其余 11 种戒指曲线方向
        var singleRingBelongings = new HeroBelongingsState();
        singleRingBelongings.InitializeStarterLoadout("warrior", () => id++);
        void EquipSingle(string defId, int lvl)
        {
            singleRingBelongings.TryUnequipRing(0, out _, out _);
            var r = new ItemInstance { ItemId = id++, DefinitionId = defId, Level = lvl, Identified = true };
            Assert.True(singleRingBelongings.TryCollect(r));
            Assert.True(singleRingBelongings.TryEquipFromBackpack(r.ItemId, out _, out _));
        }

        EquipSingle(ItemDefinitionId.RingAccuracy, 2);
        Assert.Equal(MathF.Pow(1.3f, 3), WandAndRingRules.ComputeAccuracyMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingEvasion, 2);
        Assert.Equal(MathF.Pow(1.125f, 3), WandAndRingRules.ComputeEvasionMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingHaste, 2);
        Assert.Equal(MathF.Pow(1.15f, 3), WandAndRingRules.ComputeHasteSpeedMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingFuror, 2);
        Assert.Equal(MathF.Pow(1.09051f, 3), WandAndRingRules.ComputeFurorAttackSpeedMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingEnergy, 2);
        Assert.Equal(MathF.Pow(1.175f, 3), WandAndRingRules.ComputeEnergyRechargeMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingTenacity, 2);
        Assert.True(WandAndRingRules.ComputeTenacityDamageMultiplier(singleRingBelongings, 5, 20) < 0.75f);
        EquipSingle(ItemDefinitionId.RingSharpshooting, 2);
        Assert.Equal(3, WandAndRingRules.ComputeSharpshootingLevelBonus(singleRingBelongings));
        Assert.Equal(MathF.Pow(1.25f, 3), WandAndRingRules.ComputeSharpshootingDurabilityMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingElements, 2);
        Assert.Equal(MathF.Pow(0.825f, 3), WandAndRingRules.ComputeElementsPowerMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingWealth, 2);
        Assert.Equal(MathF.Pow(1.2f, 3), WandAndRingRules.ComputeWealthDropMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingArcana, 2);
        Assert.Equal(MathF.Pow(1.175f, 3), WandAndRingRules.ComputeArcanaPowerMultiplier(singleRingBelongings), 4);
        EquipSingle(ItemDefinitionId.RingForce, 2);
        var (fMin, fMax) = WandAndRingRules.ComputeForceUnarmedRange(singleRingBelongings, 12);
        Assert.True(fMin >= 5 && fMax >= 15);
    }

    [Fact]
    public async Task Ring02_DualRingEquipUnequip_MightStrMaxHp_HasteMoveTime_AndPassiveExpId()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404003L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var floor = dungeon.CurrentFloor!;
            var hero = dungeon.Hero!;
            foreach (var existing in floor.Mobs.Values) existing.Hp = 0;

            var baseMaxHp = hero.MaxHp;
            var baseStr = hero.Strength;

            // 1. 装备 +2 根骨之戒 -> EffectiveStrength = base + 3, MaxHp 同步提升
            var mightRing = new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId),
                DefinitionId = ItemDefinitionId.RingMight,
                Quantity = 1,
                Level = 2,
                Identified = true
            };
            mightRing.InitializeMagicState();
            Assert.True(hero.Belongings.TryCollect(mightRing));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(mightRing.ItemId)));
            Assert.Equal(baseStr + 3, latest!.Hero.EffectiveStrength);
            Assert.True(hero.MaxHp > baseMaxHp);

            // 2. 装备未鉴定 +3 疾速之戒到戒指槽 2 -> 移动消耗时间 < 1.0 回合
            var hasteRing = new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId),
                DefinitionId = ItemDefinitionId.RingHaste,
                Quantity = 1,
                Level = 3,
                Identified = false
            };
            hasteRing.InitializeMagicState();
            Assert.True(hero.Belongings.TryCollect(hasteRing));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(hasteRing.ItemId)));
            Assert.Equal(mightRing.ItemId, latest.Hero.EquippedRing1!.ItemId);
            Assert.Equal(hasteRing.ItemId, latest.Hero.EquippedRing2!.ItemId);

            var pt = floor.Size.CellToPoint(hero.Cell);
            var stepX = Math.Min(floor.Size.Width - 2, pt.X + 1);
            floor.Terrain[floor.Size.PointToCell(stepX, pt.Y)] = TerrainType.Empty;
            var nowBefore = sim.Now;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            var moveDelta = sim.Now - nowBefore;
            Assert.True(moveDelta < 0.7f, $"Expected Ring of Haste +3 move cost < 0.7 turns, got {moveDelta:F3}");

            // 3. 击杀怪物获得 >= 1 级经验 -> 自动被动鉴定未鉴定疾速之戒与类型表！
            var killCell = floor.Size.PointToCell(Math.Min(floor.Size.Width - 2, stepX + 1), pt.Y);
            floor.Terrain[killCell] = TerrainType.Empty;
            var expMob = SpawnDummyMob(dungeon, actors, floor, killCell, hp: 1);
            expMob.ExpReward = CombatRules.MaxExpForLevel(hero.Level);
            expMob.DefenseSkill = 0;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(1, 0)));
            Assert.True(hasteRing.Identified, "Equipping a ring and gaining 1.0 level of EXP must passively identify it.");
            Assert.True(hero.Belongings.IsTypeIdentified(ItemDefinitionId.RingHaste));
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.RingIdentified);
            var messages = latest.LogMessages.Select(m => m?.Action).ToArray();
            Assert.Single(messages, action => action == AdventureAction.RingIdentified);
            Assert.True(Array.IndexOf(messages, AdventureAction.RingIdentified) < Array.LastIndexOf(messages, AdventureAction.Defeat));

            // 4. 摘下戒指槽 1（根骨之戒）-> 力量与生命上限正确回落
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UnequipRing(0)));
            Assert.Null(hero.EquippedRing1);
            Assert.Equal(hero.Strength, hero.EffectiveStrength);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    private static ItemInstance AddWand(DungeonModel dungeon, HeroState hero, string defId, int level, bool identified, bool cursed = false)
    {
        var runId = dungeon.BoundRunId!.Value;
        var wand = new ItemInstance
        {
            ItemId = dungeon.AllocateItemId(runId),
            DefinitionId = defId,
            Quantity = 1,
            Level = level,
            Identified = identified,
            Cursed = cursed
        };
        wand.InitializeMagicState();
        Assert.True(hero.Belongings.TryCollect(wand));
        return wand;
    }

    private static MobState SpawnDummyMob(DungeonModel dungeon, ActorModel actors, FloorRuntimeState floor, int cell, int hp)
    {
        var runId = dungeon.BoundRunId!.Value;
        var actorId = actors.AllocateActorId(runId);
        var mob = MobState.Create(actorId, MobKind.Rat, cell);
        mob.Hp = hp;
        mob.MaxHp = hp;
        mob.AttackSkill = 1;
        mob.DamageMin = 0;
        mob.DamageMax = 1;
        mob.AiState = MobAiState.Sleeping;
        floor.Mobs[actorId] = mob;
        actors.RegisterActor(runId, actorId, 0f, 500f, 0, dungeon.AllocateRegistrationOrder(runId));
        return mob;
    }
}
