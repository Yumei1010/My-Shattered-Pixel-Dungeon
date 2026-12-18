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
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.magic;

public sealed class IdentificationQuickSlotsAndPersistenceV5Tests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_m304_tests_" + Guid.NewGuid().ToString("N"));

    public IdentificationQuickSlotsAndPersistenceV5Tests()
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
    public void IdTable01_DeterministicPerRunShuffle_36Bijections_ClassStarterKnowledge_AndIsolation()
    {
        var tableA = new RunIdentificationTable();
        tableA.InitializeDeterministic(new JavaRandomStream(123456L), "mage");

        var tableASame = new RunIdentificationTable();
        tableASame.InitializeDeterministic(new JavaRandomStream(123456L), "mage");

        var tableB = new RunIdentificationTable();
        tableB.InitializeDeterministic(new JavaRandomStream(987654L), "rogue");

        // 12 药水 + 12 卷轴 + 12 戒指 = 36 项严格双射
        Assert.Equal(12, tableA.PotionLabels.Count);
        Assert.Equal(12, tableA.PotionLabels.Values.Distinct().Count());
        Assert.Equal(12, tableA.ScrollLabels.Count);
        Assert.Equal(12, tableA.ScrollLabels.Values.Distinct().Count());
        Assert.Equal(12, tableA.RingLabels.Count);
        Assert.Equal(12, tableA.RingLabels.Values.Distinct().Count());

        // 同种子确定性一致，不同种子外观洗牌独立
        Assert.Equal(tableA.PotionLabels, tableASame.PotionLabels);
        Assert.Equal(tableA.ScrollLabels, tableASame.ScrollLabels);
        Assert.Equal(tableA.RingLabels, tableASame.RingLabels);
        Assert.NotEqual(tableA.PotionLabels, tableB.PotionLabels);

        // 职业初始知识（原版 HeroClass.java）
        Assert.True(tableA.IsTypeIdentified(ItemDefinitionId.ScrollIdentify));
        Assert.True(tableA.IsTypeIdentified(ItemDefinitionId.ScrollUpgrade));
        Assert.True(tableA.IsTypeIdentified(ItemDefinitionId.PotionLiquidFlame));
        Assert.False(tableA.IsTypeIdentified(ItemDefinitionId.PotionInvisibility));

        Assert.True(tableB.IsTypeIdentified(ItemDefinitionId.ScrollMagicMapping));
        Assert.True(tableB.IsTypeIdentified(ItemDefinitionId.PotionInvisibility));
        Assert.False(tableB.IsTypeIdentified(ItemDefinitionId.ScrollUpgrade));

        // 跨局完全隔离：tableA 识别不会污染 tableASame 或 tableB
        Assert.True(tableA.MarkTypeIdentified(ItemDefinitionId.RingHaste));
        Assert.True(tableA.IsTypeIdentified(ItemDefinitionId.RingHaste));
        Assert.False(tableASame.IsTypeIdentified(ItemDefinitionId.RingHaste));
        Assert.False(tableB.IsTypeIdentified(ItemDefinitionId.RingHaste));
    }

    [Fact]
    public async Task PotionsAndScrolls02_AllTwelvePotionsDrinkOrShatter_AndAllTwelveScrolls()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404101L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var floor = dungeon.CurrentFloor!;
            var hero = dungeon.Hero!;

            // 准备一块空地与一只试验怪
            var pt = floor.Size.CellToPoint(hero.Cell);
            var ox = Math.Clamp(pt.X, 4, floor.Size.Width - 8);
            var oy = Math.Clamp(pt.Y, 4, floor.Size.Height - 5);
            hero.Cell = floor.Size.PointToCell(ox, oy);
            for (var dx = -2; dx <= 4; dx++)
            {
                for (var dy = -2; dy <= 2; dy++)
                    floor.Terrain[floor.Size.PointToCell(ox + dx, oy + dy)] = TerrainType.Empty;
            }
            foreach (var existing in floor.Mobs.Values) existing.Hp = 0;

            var mobCell = floor.Size.PointToCell(ox + 3, oy);
            var mob = MobState.Create(actors.AllocateActorId(runId), MobKind.Rat, mobCell);
            mob.Hp = 200;
            mob.MaxHp = 200;
            mob.AttackSkill = 1;
            mob.DamageMin = 0;
            mob.DamageMax = 1;
            floor.Mobs[mob.ActorId] = mob;
            actors.RegisterActor(runId, mob.ActorId, 0f, 500f, 0, dungeon.AllocateRegistrationOrder(runId));

            // 1. 饮用增益药水（力量 / 灵视 / 隐身 / 极速 / 浮空 / 净化 / 经验 / 治疗）
            var strBefore = hero.Strength;
            var lvlBefore = hero.Level;
            hero.Hp = Math.Max(1, hero.MaxHp - 5);
            string[] drinkPotions =
            [
                ItemDefinitionId.PotionHealing,
                ItemDefinitionId.PotionStrength,
                ItemDefinitionId.PotionMindVision,
                ItemDefinitionId.PotionInvisibility,
                ItemDefinitionId.PotionHaste,
                ItemDefinitionId.PotionLevitation,
                ItemDefinitionId.PotionPurity,
                ItemDefinitionId.PotionExperience
            ];
            foreach (var pId in drinkPotions)
            {
                var itemId = AddSimpleItem(dungeon, hero, pId);
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(itemId)));
                Assert.True(hero.Belongings.IsTypeIdentified(pId), $"Drinking {pId} should identify its type.");
            }
            Assert.Equal(strBefore + 1, hero.Strength);
            Assert.Equal(lvlBefore + 1, hero.Level);
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.MindVision));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Invisibility));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Haste));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.BlobImmunity));

            // 2. 投掷 4 种有害药水碎裂（液火 / 毒气 / 冰霜 / 麻痹）
            string[] throwPotions =
            [
                ItemDefinitionId.PotionLiquidFlame,
                ItemDefinitionId.PotionToxicGas,
                ItemDefinitionId.PotionFrost,
                ItemDefinitionId.PotionParalyticGas
            ];
            foreach (var pId in throwPotions)
            {
                var itemId = AddSimpleItem(dungeon, hero, pId);
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Throw(itemId, mob.Cell)));
                Assert.True(hero.Belongings.IsTypeIdentified(pId), $"Shattering {pId} should identify its type.");
                Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.PotionShattered);
            }
            Assert.False(BuffRules.HasBuff(mob.Buffs, BuffKind.Poison));
            Assert.True(floor.ToxicGas.ContainsKey(mob.Cell));
            Assert.True(mob.Hp < 200);
            Assert.True(floor.ParalyticGas.ContainsKey(mob.Cell));
            Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.Paralysis));

            // 3. 12 种卷轴全部实测：准备法杖与诅咒未鉴定戒指作为目标
            var testWand = new ItemInstance { ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.WandMagicMissile, Level = 0, Identified = true };
            testWand.InitializeMagicState();
            testWand.CurCharges = 1;
            Assert.True(hero.Belongings.TryCollect(testWand));

            var cursedRing = new ItemInstance { ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.RingEvasion, Level = 1, Identified = false, Cursed = true };
            cursedRing.InitializeMagicState();
            Assert.True(hero.Belongings.TryCollect(cursedRing));

            // ScrollIdentify -> 鉴定戒指
            var sId = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollIdentify);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sId, cursedRing.ItemId)));
            Assert.True(cursedRing.Identified);

            // ScrollRemoveCurse -> 解除诅咒
            var sRc = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollRemoveCurse);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sRc, cursedRing.ItemId)));
            Assert.False(cursedRing.Cursed);

            // ScrollUpgrade -> 强化法杖 +1 并提升充能上限
            var maxChBefore = testWand.MaxCharges;
            var sUp = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollUpgrade);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sUp, testWand.ItemId)));
            Assert.Equal(1, testWand.Level);
            Assert.Equal(maxChBefore + 1, testWand.MaxCharges);

            // ScrollRecharging -> 赋予 Recharging 并立刻充能
            var sRe = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollRecharging);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sRe)));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Recharging));

            // ScrollMagicMapping -> 全图映射
            var sMap = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollMagicMapping);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sMap)));
            Assert.True(floor.Visibility.CaptureMapped().Count(m => m) > floor.Size.Length / 4);

            // ScrollLullaby -> 催眠敌人
            mob.AiState = MobAiState.Hunting;
            var sLul = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollLullaby);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sLul)));
            Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.Drowsy));

            // ScrollRage -> 激怒唤醒敌人
            var sRage = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollRage);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sRage)));
            Assert.Equal(MobAiState.Hunting, mob.AiState);

            // ScrollTerror -> 施加恐惧
            var sTer = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollTerror);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sTer)));
            Assert.True(BuffRules.HasBuff(mob.Buffs, BuffKind.Terror));

            // ScrollOfMirrorImage.spawnImages 生成真实盟友
            var sMir = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollMirrorImage);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sMir)));
            Assert.Contains(floor.Mobs.Values, m => m.Kind == MobKind.MirrorImage && m.IsHeroAlly);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Bless));

            // ScrollRetribution -> 伤害视野内敌人并致盲英雄（致盲期间无法继续诵读卷轴，验证原版规则）
            var mobHpBeforeRet = mob.Hp;
            var sRet = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollRetribution);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sRet)));
            Assert.True(mob.Hp < mobHpBeforeRet);
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness));

            // 验证致盲期间拒绝诵读卷轴，不消耗卷轴
            var sTra = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollTransmutation);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sTra, testWand.ItemId)));
            Assert.NotNull(hero.Belongings.FindInBackpack(sTra));

            // PotionOfHealing.cure 解除致盲。净化药剂只提供环境免疫。
            var pCleanse = AddSimpleItem(dungeon, hero, ItemDefinitionId.PotionHealing);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(pCleanse)));
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness));

            // ScrollTransmutation -> 嬗变法杖（保留等级、改变定义）
            var oldWandDef = testWand.DefinitionId;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sTra, testWand.ItemId)));
            Assert.NotEqual(oldWandDef, testWand.DefinitionId);
            Assert.Equal(1, testWand.Level);

            // ScrollTeleportation -> 传送英雄
            var sTel = AddSimpleItem(dungeon, hero, ItemDefinitionId.ScrollTeleportation);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(sTel)));
            Assert.Contains(latest!.Feedback, f => f.Kind == DungeonFeedbackKind.HeroTeleported);

            // 全部 12 药水 + 12 卷轴类型均已记入单局识别表！
            Assert.All(ItemCatalog.AllPotionIds, id => Assert.True(hero.Belongings.IsTypeIdentified(id)));
            Assert.All(ItemCatalog.AllScrollIds, id => Assert.True(hero.Belongings.IsTypeIdentified(id)));
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task QuickSlots03_BindDeduplicateClear_PlaceholderOnDeplete_AutoRebindOnCollect()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404102L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var turnBefore = dungeon.TurnCount;

            // 1. 绑定力量药水到快捷槽 4（索引 3），0 回合消耗
            var potId = AddSimpleItem(dungeon, hero, ItemDefinitionId.PotionStrength);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.BindQuickSlot(3, potId)));
            Assert.Equal(turnBefore, dungeon.TurnCount);
            Assert.Equal(QuickSlotBindingKind.Item, latest!.Hero.QuickSlots[3].Kind);
            Assert.Equal(potId, latest.Hero.QuickSlots[3].ItemId);

            // 2. 将同一物品改绑到槽 5（索引 4），原槽 4 自动去重清空
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.BindQuickSlot(4, potId)));
            Assert.Equal(QuickSlotBindingKind.Empty, latest.Hero.QuickSlots[3].Kind);
            Assert.Equal(QuickSlotBindingKind.Item, latest.Hero.QuickSlots[4].Kind);
            Assert.Equal(potId, latest.Hero.QuickSlots[4].ItemId);

            // 3. 饮用耗尽后，槽 5 自动转为 Placeholder；再次拾取同类药水自动回填绑定新 ItemId！
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(potId)));
            Assert.Equal(QuickSlotBindingKind.Placeholder, latest.Hero.QuickSlots[4].Kind);
            Assert.Equal(ItemDefinitionId.PotionStrength, latest.Hero.QuickSlots[4].DefinitionId);

            var newPotId = AddSimpleItem(dungeon, hero, ItemDefinitionId.PotionStrength);
            Assert.Equal(QuickSlotBindingKind.Item, hero.Belongings.QuickSlots.GetSlot(4).Kind);
            Assert.Equal(newPotId, hero.Belongings.QuickSlots.GetSlot(4).ItemId);

            // 4. 清空槽 5（0 回合消耗）
            var turnBeforeClear = dungeon.TurnCount;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.ClearQuickSlot(4)));
            Assert.Equal(turnBeforeClear, dungeon.TurnCount);
            Assert.Equal(QuickSlotBindingKind.Empty, latest.Hero.QuickSlots[4].Kind);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Persistence04_CurrentSchemaRoundtrip_AndStrictValidationRejection()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        DungeonViewSnapshot? snapshotBeforeSave = null;
        Dictionary<string, string> expectedPotionLabels;
        float expectedPartialCharge;
        string savedJson;

        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        try
        {
            var ctx = archA.Context;
            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshotBeforeSave = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 404103L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "mage"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;

            // 装备双戒指、消耗 1 格法杖充能、制造一个 Placeholder 快捷槽并留一个绑定槽
            var r1 = new ItemInstance { ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.RingMight, Level = 1, Identified = true };
            r1.InitializeMagicState();
            var r2 = new ItemInstance { ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.RingHaste, Level = 2, Identified = false };
            r2.InitializeMagicState();
            r2.UsesLeftToId = 0.42f;
            Assert.True(hero.Belongings.TryCollect(r1));
            Assert.True(hero.Belongings.TryCollect(r2));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(r1.ItemId)));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(r2.ItemId)));

            var wand = ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.WandMagicMissile, 1, 0, true, false);
            Assert.True(hero.Belongings.TryCollect(wand));
            wand.CurCharges = 2;
            wand.PartialCharge = 0.65f;

            var pStr = AddSimpleItem(dungeon, hero, ItemDefinitionId.PotionStrength);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.BindQuickSlot(3, pStr)));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(pStr))); // 变为槽 4 Placeholder
            Assert.True(wand.PartialCharge > 0.65f, "Natural wand recharge should have ticked during potion turn.");
            expectedPartialCharge = wand.PartialCharge;

            expectedPotionLabels = new Dictionary<string, string>(hero.Belongings.Identification.PotionLabels);
            snapshotBeforeSave = dungeon.BuildViewSnapshot();

            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId())));
            Assert.NotNull(saveEvt);
            Assert.True(saveEvt!.Success, saveEvt.DiagnosticMessage);
            savedJson = await File.ReadAllTextAsync(Path.Combine(_tempDir, $"{SaveFormatConstants.DefaultSlotId}.json"));
        }
        finally
        {
            await archA.DestroyAsync();
        }

        // 校验落盘版本为 Schema v6 + spd-v4.0.3-m3-v4
        var docNode = JsonNode.Parse(savedJson)!.AsObject();
        Assert.Equal(6, docNode["schemaVersion"]!.GetValue<int>());
        Assert.Equal("spd-v4.0.3-m3-v4", docNode["ruleVersion"]!.GetValue<string>());

        // 跨架构完整读档，HeroSnapshot（含双戒指、有效力量、法杖充能、7 快捷槽）与 36 项识别表逐项一致！
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            var ctx = archB.Context;
            RunLoadCompletedEvent? loadEvt = null;
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));

            Assert.NotNull(loadEvt);
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);
            Assert.Equal(snapshotBeforeSave!.Hero, loadEvt.Snapshot!.Hero);
            Assert.Equal(36, loadEvt.Snapshot.IdentificationCatalog.Length);

            var restoredDungeon = ctx.GetModel<DungeonModel>()!;
            Assert.Equal(expectedPotionLabels, restoredDungeon.Hero!.Belongings.Identification.PotionLabels);
            var restoredWand = restoredDungeon.Hero.Belongings.Backpack.Single(i => i.DefinitionId == ItemDefinitionId.WandMagicMissile);
            Assert.Equal(2, restoredWand.CurCharges);
            Assert.Equal(expectedPartialCharge, restoredWand.PartialCharge, 4);
            Assert.Equal(QuickSlotBindingKind.Placeholder, restoredDungeon.Hero.Belongings.QuickSlots.GetSlot(3).Kind);
        }
        finally
        {
            await archB.DestroyAsync();
        }

        // 严格篡改拒绝测试
        // 1. 缺失识别表
        var missingId = JsonNode.Parse(savedJson)!.AsObject();
        missingId["dungeon"]!["hero"]!["identification"] = null;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(missingId.ToJsonString()).ErrorCode);

        // 2. 药水颜色映射重复
        var dupLabel = JsonNode.Parse(savedJson)!.AsObject();
        var pMap = dupLabel["dungeon"]!["hero"]!["identification"]!["potionLabels"]!.AsObject();
        var firstVal = pMap.First().Value!.GetValue<string>();
        pMap[pMap.Skip(1).First().Key] = firstVal;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(dupLabel.ToJsonString()).ErrorCode);

        // 3. 法杖 curCharges > maxCharges
        var badWand = JsonNode.Parse(savedJson)!.AsObject();
        foreach (var bp in badWand["dungeon"]!["hero"]!["backpack"]!.AsArray())
        {
            if (bp!["definitionId"]!.GetValue<string>() == ItemDefinitionId.WandMagicMissile)
                bp["curCharges"] = 99;
        }
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badWand.ToJsonString()).ErrorCode);

        // 4. 快捷槽引用不存在的背包 ItemId
        var badSlot = JsonNode.Parse(savedJson)!.AsObject();
        badSlot["dungeon"]!["hero"]!["quickSlots"]![5]!["kindId"] = "item";
        badSlot["dungeon"]!["hero"]!["quickSlots"]![5]!["itemId"] = 999999;
        badSlot["dungeon"]!["hero"]!["quickSlots"]![5]!["definitionId"] = ItemDefinitionId.Ration;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badSlot.ToJsonString()).ErrorCode);

        // 5. EquippedRing1 放入非戒指物品
        var badRing = JsonNode.Parse(savedJson)!.AsObject();
        badRing["dungeon"]!["hero"]!["equippedRing1"]!["definitionId"] = ItemDefinitionId.Dagger;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badRing.ToJsonString()).ErrorCode);
    }

    private static int AddSimpleItem(DungeonModel dungeon, HeroState hero, string defId)
    {
        var id = dungeon.AllocateItemId(dungeon.BoundRunId!.Value);
        var item = new ItemInstance
        {
            ItemId = id,
            DefinitionId = defId,
            Quantity = 1,
            Identified = hero.Belongings.IsTypeIdentified(defId)
        };
        Assert.True(hero.Belongings.TryCollect(item));
        return id;
    }
}
