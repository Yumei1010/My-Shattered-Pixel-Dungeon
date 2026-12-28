using MyShatteredPixelDungeon.scripts.simulation.buffs;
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
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class EquipmentAndInventoryTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_item_tests_" + Guid.NewGuid().ToString("N"));

    public EquipmentAndInventoryTests()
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

    [Theory]
    [InlineData(ItemDefinitionId.WornShortsword)]
    [InlineData(ItemDefinitionId.ArmorCloth)]
    [InlineData(ItemDefinitionId.WandWarding)]
    [InlineData(ItemDefinitionId.HornOfPlenty)]
    [InlineData(ItemDefinitionId.RingMight)]
    public void UnidentifiedEquipmentShowsNameWithoutHiddenLevelOrCurse(string id)
    {
        var types = new RunIdentificationTable();
        types.MarkTypeIdentified(id);
        var item = ItemInstance.Create(1, id, 1, 3, identified: false, cursed: true);
        Assert.Equal(item.Definition.NameZh, item.FormatDisplayNameZh(types));
        item.CursedKnown = true;
        var prefix = item.Definition.Category == ItemCategory.Wand ? "" : "诅咒";
        Assert.Equal(prefix + item.Definition.NameZh, item.FormatDisplayNameZh(types));
    }

    [Theory]
    [InlineData(ItemDefinitionId.RingMight)]
    [InlineData(ItemDefinitionId.PotionHealing)]
    [InlineData(ItemDefinitionId.ScrollUpgrade)]
    public void UnknownTypesOnlyShowTheirRunAppearance(string id)
    {
        var types = new RunIdentificationTable();
        var item = ItemInstance.Create(1, id, 1, 0, identified: false, cursed: false);
        Assert.True(types.TryGetAppearance(id, out var appearance));
        Assert.Equal(appearance.UnidentifiedNameZh, item.FormatDisplayNameZh(types));
        types.MarkTypeIdentified(id);
        Assert.Equal(item.Definition.NameZh, item.FormatDisplayNameZh(types));
    }

    [Theory]
    [InlineData(ItemDefinitionId.VelvetPouch, ItemDefinitionId.SeedFirebloom)]
    [InlineData(ItemDefinitionId.PotionBandolier, ItemDefinitionId.PotionStrength)]
    [InlineData(ItemDefinitionId.ScrollHolder, ItemDefinitionId.ScrollUpgrade)]
    [InlineData(ItemDefinitionId.MagicalHolster, ItemDefinitionId.ThrowingStone)]
    public void P301_AutoSortSplitTransferAndStaleReferences(string bagId, string definition)
    {
        var gear = new HeroBelongingsState();
        var stack = new ItemInstance { ItemId = 1, DefinitionId = definition, Quantity = 4 };
        Assert.True(gear.TryCollect(stack));
        gear.QuickSlots.BindItem(3, stack);
        Assert.True(gear.TryCollect(new ItemInstance { ItemId = 2, DefinitionId = bagId }));
        Assert.Equal(2, stack.ContainerId);
        Assert.Equal(0, gear.UsedSlots);
        Assert.False(gear.TryCollect(stack));
        Assert.False(gear.TryTransfer(1, 99));
        Assert.False(gear.TryTransfer(2, 2));
        Assert.False(gear.TryConsumeOneFromBackpack(2, out _));
        Assert.False(gear.TrySplitOrRemoveFromBackpack(1, 2, () => 2, out _));
        Assert.Equal(4, stack.Quantity);
        Assert.True(gear.TryTransfer(1, 0));
        Assert.True(gear.TryTransfer(1, 2));
        Assert.True(gear.TryDetachForGround(1, 2, () => 3, out var part));
        Assert.Equal(0, part!.ContainerId);
        Assert.Equal(2, stack.Quantity);
        Assert.True(gear.TryCollect(part));
        Assert.False(gear.TryCollect(part));
        Assert.Equal(4, stack.Quantity);
        Assert.Equal(3, gear.QuickSlots.FindSlotForItem(1));
        for (int i = 0; i < 4; i++) Assert.True(gear.TryConsumeOneFromBackpack(1, out _));
        Assert.False(gear.TryCollect(stack));
        Assert.False(gear.TryTransfer(1, 0));
        Assert.Equal(QuickSlotBindingKind.Placeholder, gear.QuickSlots.GetSlot(3).Kind);
        Assert.True(gear.TryCollect(stack.CloneWithNewId(4, 1)));
        Assert.Equal(3, gear.QuickSlots.FindSlotForItem(4));
    }

    [Fact]
    public void P301_MergingIntoBoundStackCannotDuplicateItsBinding()
    {
        var gear = new HeroBelongingsState();
        ItemInstance Stone(int id, int level) => new() { ItemId = id, DefinitionId = ItemDefinitionId.ThrowingStone, Level = level };
        var a = Stone(1, 0);
        var b = Stone(2, 1);
        Assert.True(gear.TryCollect(a));
        Assert.True(gear.TryCollect(b));
        gear.QuickSlots.BindItem(0, a);
        gear.QuickSlots.BindItem(1, b);
        Assert.True(gear.TryConsumeOneFromBackpack(1, out _));
        Assert.True(gear.TryCollect(b.CloneWithNewId(3, 1)));
        Assert.Single(gear.QuickSlots.Slots, s => s.ItemId == 2);
        Assert.Equal(1, gear.QuickSlots.FindSlotForItem(2));
        Assert.True(gear.TryCollect(a.CloneWithNewId(4, 1)));
        Assert.Equal(0, gear.QuickSlots.FindSlotForItem(4));
    }

    [Fact]
    public void P301_TransferMergesWornMissilesAndRebindsQuickSlot()
    {
        var gear = new HeroBelongingsState();
        var stack = new ItemInstance { ItemId = 2, DefinitionId = ItemDefinitionId.ThrowingStone, Quantity = 3, Durability = 40 };
        Assert.True(gear.TryCollect(new ItemInstance { ItemId = 1, DefinitionId = ItemDefinitionId.MagicalHolster }));
        Assert.True(gear.TryCollect(stack));
        gear.QuickSlots.BindItem(4, stack);
        Assert.True(gear.TryDetachForGround(2, 1, () => 3, out var single));
        Assert.Equal(100f, single!.Durability);
        Assert.Equal(40f, stack.Durability);
        Assert.True(gear.TryTransfer(2, 0));
        single.Durability = 80;
        Assert.True(gear.TryCollect(single));
        Assert.True(gear.TryTransfer(2, 1));
        Assert.Null(gear.FindInBackpack(2));
        Assert.Equal(4, gear.QuickSlots.FindSlotForItem(3));
        Assert.Equal(3, single.Quantity);
        Assert.Equal(20f, single.Durability);
        Assert.False(gear.TryCollect(stack));
    }

    [Fact]
    public void P301_FullContainersMergeFallbackAndAtomicFailure()
    {
        var gear = new HeroBelongingsState();
        ItemInstance New(int id, string def) => new() { ItemId = id, DefinitionId = def };
        Assert.True(gear.TryCollect(New(1, ItemDefinitionId.MagicalHolster)));
        var stone = New(2, ItemDefinitionId.ThrowingStone);
        Assert.True(gear.TryCollect(stone));
        for (int i = 3; i <= 20; i++) Assert.True(gear.TryCollect(New(i, ItemDefinitionId.WandMagicMissile)));
        Assert.Equal(19, gear.Backpack.Count(i => i.ContainerId == 1));
        Assert.True(gear.TryCollect(New(21, ItemDefinitionId.WandMagicMissile)));
        Assert.False(gear.TryTransfer(21, 1));
        for (int i = 22; i <= 40; i++) Assert.True(gear.TryCollect(New(i, ItemDefinitionId.Shortsword)));
        Assert.False(gear.TryTransfer(2, 0));
        Assert.Equal(1, stone.ContainerId);
        var wand = New(41, ItemDefinitionId.WandMagicMissile);
        Assert.False(gear.CanCollect(wand));
        Assert.False(gear.TryCollect(wand));
        Assert.Equal(0, wand.MaxCharges);
        Assert.False(gear.TryCollect(New(42, ItemDefinitionId.ThrowingStone)));
        Assert.True(gear.TryCollect(stone.CloneWithNewId(42, 1)));
        Assert.Equal(2, stone.Quantity);
        Assert.True(gear.TryCollect(New(43, ItemDefinitionId.ScrollHolder)));
        Assert.True(gear.TryCollect(New(44, ItemDefinitionId.ScrollUpgrade)));
        Assert.False(gear.TryTransfer(44, 1));
        Assert.Equal(43, gear.FindInBackpack(44)!.ContainerId);
        Assert.True(EquipmentRules.MissileWear(stone.Definition, 0, gear, true) <
                    EquipmentRules.MissileWear(stone.Definition, 0, gear));
        Assert.True(WandAndRingRules.ComputeWandChargeGainPerTurn(0, 3, true, 1, false, true) >
                    WandAndRingRules.ComputeWandChargeGainPerTurn(0, 3, true, 1, false));
    }

    [Fact]
    public void EquipmentRules_StrReqCurveWeaponStatsArmorDrAndEncumbrance_MatchUpstreamV403()
    {
        // STRReq 降阶节点：+1 / +3 / +6 / +10 / +15（Tier 2 皮甲基础力量需求 12）
        var leather = ItemCatalog.Get(ItemDefinitionId.ArmorLeather);
        Assert.Equal(12, EquipmentRules.ComputeStrReq(leather, 0));
        Assert.Equal(11, EquipmentRules.ComputeStrReq(leather, 1));
        Assert.Equal(11, EquipmentRules.ComputeStrReq(leather, 2));
        Assert.Equal(10, EquipmentRules.ComputeStrReq(leather, 3));
        Assert.Equal(10, EquipmentRules.ComputeStrReq(leather, 5));
        Assert.Equal(9, EquipmentRules.ComputeStrReq(leather, 6));
        Assert.Equal(9, EquipmentRules.ComputeStrReq(leather, 9));
        Assert.Equal(8, EquipmentRules.ComputeStrReq(leather, 10));
        Assert.Equal(7, EquipmentRules.ComputeStrReq(leather, 15));

        // 武器数值校验
        var shortsword = ItemCatalog.Get(ItemDefinitionId.WornShortsword);
        Assert.Equal(1, EquipmentRules.ComputeWeaponMin(shortsword, 0));
        Assert.Equal(10, EquipmentRules.ComputeWeaponMax(shortsword, 0));
        Assert.Equal(3, EquipmentRules.ComputeWeaponMin(shortsword, 2));
        Assert.Equal(14, EquipmentRules.ComputeWeaponMax(shortsword, 2));

        var gloves = ItemCatalog.Get(ItemDefinitionId.Gloves);
        Assert.Equal(0.5f, gloves.DelayFactor);
        Assert.Equal(5, EquipmentRules.ComputeWeaponMax(gloves, 0));

        var spear = ItemCatalog.Get(ItemDefinitionId.Spear);
        Assert.Equal(2, spear.Reach);
        Assert.Equal(1.5f, spear.DelayFactor);
        Assert.Equal(2, EquipmentRules.ComputeWeaponMin(spear, 0));
        Assert.Equal(20, EquipmentRules.ComputeWeaponMax(spear, 0));
        Assert.Equal(24, EquipmentRules.ComputeWeaponMax(spear, 1));

        var sword = ItemCatalog.Get(ItemDefinitionId.Sword);
        Assert.Equal(3, EquipmentRules.ComputeWeaponMin(sword, 0));
        Assert.Equal(20, EquipmentRules.ComputeWeaponMax(sword, 0));

        // 护甲 DRMin / DRMax 校验
        var plate = ItemCatalog.Get(ItemDefinitionId.ArmorPlate);
        Assert.Equal(0, EquipmentRules.ComputeArmorDrMin(plate, 0));
        Assert.Equal(10, EquipmentRules.ComputeArmorDrMax(plate, 0));
        Assert.Equal(3, EquipmentRules.ComputeArmorDrMin(plate, 3));
        Assert.Equal(25, EquipmentRules.ComputeArmorDrMax(plate, 3));

        // 超重惩罚（STR=10 拿 Tier 2 STRReq=12 的长矛 => enc=2）
        Assert.Equal(2, EquipmentRules.ComputeWeaponEncumbrance(spear, 0, heroStrength: 10));
        Assert.False(EquipmentRules.CanWeaponSurpriseAttack(spear, 0, heroStrength: 10));
        Assert.Equal((float)(1.0 / Math.Pow(1.5, 2)), EquipmentRules.ComputeWeaponAccuracyFactor(spear, 0, heroStrength: 10), 4);
        Assert.Equal((float)(1.5 * Math.Pow(1.2, 2)), EquipmentRules.ComputeWeaponDelayFactor(spear, 0, heroStrength: 10), 4);

        // 力量溢出加成（STR=13 拿 Tier 1 STRReq=10 的短剑 => 额外上限 +3）
        Assert.Equal(3, EquipmentRules.ComputeWeaponExcessStrBonusMax(shortsword, 0, heroStrength: 13));
        Assert.True(EquipmentRules.CanWeaponSurpriseAttack(shortsword, 0, heroStrength: 13));

        // 护甲超重惩罚（STR=10 穿皮甲 STRReq=12 => enc=2）
        Assert.Equal(4, EquipmentRules.ComputeArmorDrPenalty(leather, 0, heroStrength: 10));
        Assert.Equal((float)(1.0 / Math.Pow(1.5, 2)), EquipmentRules.ComputeArmorEvasionMultiplier(leather, 0, heroStrength: 10), 4);
        Assert.Equal((float)Math.Pow(1.2, 2), EquipmentRules.ComputeArmorMoveDelayMultiplier(leather, 0, heroStrength: 10), 4);
    }

    [Fact]
    public async Task Item01_FullBackpack_RejectsNonStackablePickupLeavingGroundIntact_WhileMergingStackableItem()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301001L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;

            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = dungeon.AllocateItemId(runId), DefinitionId = ItemDefinitionId.PotionHealing
            }));
            while (hero.Belongings.UsedSlots < HeroBelongingsState.BackpackCapacity)
            {
                var added = hero.Belongings.TryCollect(new ItemInstance
                {
                    ItemId = dungeon.AllocateItemId(runId),
                    DefinitionId = ItemDefinitionId.Shortsword,
                    Quantity = 1,
                    Identified = false
                });
                Assert.True(added);
            }
            Assert.Equal(HeroBelongingsState.BackpackCapacity, hero.Belongings.UsedSlots);
            Assert.True(hero.Belongings.IsBackpackFull);

            var potionsBefore = hero.HealingPotions;

            // 在英雄脚下同时放置 1 件不可堆叠长剑和 1 瓶可堆叠治疗药水
            var groundSwordId = dungeon.AllocateItemId(runId);
            var groundPotionId = dungeon.AllocateItemId(runId);
            floor.Items.Add(new GroundItemState
            {
                ItemId = groundSwordId,
                Kind = GroundItemKind.Equipment,
                DefinitionId = ItemDefinitionId.Sword,
                Quantity = 1,
                Level = 1,
                Identified = false,
                Cell = hero.Cell
            });
            floor.Items.Add(new GroundItemState
            {
                ItemId = groundPotionId,
                Kind = GroundItemKind.HealingPotion,
                DefinitionId = ItemDefinitionId.PotionHealing,
                Quantity = 2,
                Identified = true,
                Cell = hero.Cell
            });

            // 原地等待触发拾取
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));

            // 可堆叠治疗药水即便满包也合法合并，槽位数保持 20/20；不可堆叠长剑必须留在地面完好无损！
            Assert.Equal(HeroBelongingsState.BackpackCapacity, hero.Belongings.UsedSlots);
            Assert.Equal(potionsBefore + 2, hero.HealingPotions);
            Assert.DoesNotContain(floor.Items, i => i.ItemId == groundPotionId);
            var remainingSword = Assert.Single(floor.Items, i => i.ItemId == groundSwordId);
            Assert.Equal(ItemDefinitionId.Sword, remainingSword.DefinitionId);
            Assert.Equal(1, remainingSword.Level);
            Assert.Equal(HeroBelongingsState.BackpackCapacity, latest!.Hero.UsedBackpackSlots);
            Assert.Single(latest.Hero.Backpack, i => i.Category == ItemCategory.Bag);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task P301Review_FourBagsResumeSameCommands()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var expected = new List<HeroSnapshot>();
        foreach (var resume in new[] { false, true })
        {
            var arch = RunTestArchitecture.CreateWithProductionModule(store);
            await arch.InitializeAsync();
            try
            {
                var ctx = arch.Context;
                if (resume) await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
                else await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
                var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
                RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
                if (!resume) await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
                var dungeon = ctx.GetModel<DungeonModel>()!;
                var gear = dungeon.Hero!.Belongings;
                if (!resume)
                {
                    foreach (var id in new[] { ItemDefinitionId.ScrollHolder, ItemDefinitionId.PotionBandolier,
                        ItemDefinitionId.MagicalHolster, ItemDefinitionId.ScrollIdentify, ItemDefinitionId.PotionStrength,
                        ItemDefinitionId.SeedFirebloom })
                        Assert.True(gear.TryCollect(ItemInstance.Create(dungeon.AllocateItemId(run), id, 1, 0, true, false)));
                    await ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
                    var doc = JsonNode.Parse(await File.ReadAllTextAsync(store.GetPrimaryPath(SaveFormatConstants.DefaultSlotId)))!;
                    var items = doc["dungeon"]!["hero"]!["backpack"]!.AsArray();
                    foreach (var item in items) item!.AsObject().Remove("containerId");
                    Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
                }
                Assert.Equal(4, gear.Backpack.Where(i => i.ContainerId != 0).Select(i => i.ContainerId).Distinct().Count());
                var stone = gear.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
                var parent = stone.ContainerId;
                int step = 0;
                foreach (var intent in new[] { HeroIntent.Transfer(stone.ItemId, 0), HeroIntent.Transfer(stone.ItemId, parent),
                    HeroIntent.Drop(stone.ItemId, 2), HeroIntent.Wait() })
                {
                    await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
                    var snapshot = dungeon.BuildViewSnapshot().Hero;
                    if (resume) Assert.Equal(expected[step], snapshot);
                    else expected.Add(snapshot);
                    Assert.Equal(step == 0 ? 0 : parent, stone.ContainerId);
                    Assert.Equal(step == 2 ? 1 : 3, stone.Quantity);
                    Assert.Equal(0, gear.QuickSlots.FindSlotForItem(stone.ItemId));
                    AssertUniqueItemIdsEverywhere(dungeon);
                    step++;
                }
            }
            finally { await arch.DestroyAsync(); }
        }
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("drop")]
    [InlineData("consume")]
    public async Task P301Review_GroundOwnershipAndSpentReferences(string action)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301002L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            var gear = hero.Belongings;
            async Task Send(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            int cell = hero.Cell + 1;
            floor.Terrain[cell] = TerrainType.Empty;
            if (action == "throw")
            {
                var stone = gear.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
                var holster = new ItemInstance { ItemId = dungeon.AllocateItemId(run), DefinitionId = ItemDefinitionId.MagicalHolster };
                Assert.True(gear.TryCollect(holster));
                await Send(HeroIntent.Throw(stone.ItemId, cell));
                await Send(HeroIntent.Throw(stone.ItemId, cell));
                Assert.Equal(1, stone.Quantity);
                Assert.Equal(holster.ItemId, stone.ContainerId);
                Assert.Equal(0, gear.QuickSlots.FindSlotForItem(stone.ItemId));
                var pile = Assert.Single(floor.Items, i => i.Cell == cell && i.DefinitionId == stone.DefinitionId);
                Assert.Equal(2, pile.Quantity);
                Assert.NotEqual(stone.ItemId, pile.ItemId);
            }
            else
            {
                var item = new ItemInstance { ItemId = dungeon.AllocateItemId(run),
                    DefinitionId = action == "drop" ? ItemDefinitionId.Sword : ItemDefinitionId.PotionHealing };
                Assert.True(gear.TryCollect(item));
                await Send(action == "drop" ? HeroIntent.Drop(item.ItemId) : HeroIntent.Throw(item.ItemId, cell));
                Assert.Null(gear.FindOwnedAnywhere(item.ItemId));
                Assert.Equal(action == "drop" ? 1 : 0, floor.Items.Count(i => i.ItemId == item.ItemId));
                Assert.False(gear.TryCollect(item));
                if (action == "drop")
                {
                    await Send(HeroIntent.Wait());
                    var picked = gear.FindInBackpack(item.ItemId);
                    Assert.NotNull(picked);
                    Assert.NotSame(item, picked);
                    Assert.DoesNotContain(floor.Items, i => i.ItemId == item.ItemId);
                }
            }
            AssertUniqueItemIdsEverywhere(dungeon);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Fact]
    public async Task EquippedGroundActions_RejectInvalidTargetsAndCurses_ThenTransferOnce()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301002L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var gear = hero.Belongings;
            var armor = gear.EquippedArmor!;
            var sword = gear.EquippedWeapon!;
            var floor = dungeon.CurrentFloor;
            async Task Send(HeroIntent intent) => await ctx.SendCommandAsync(
                new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), intent));

            armor.Cursed = true;
            await Send(HeroIntent.Drop(armor.ItemId));
            await Send(HeroIntent.Throw(armor.ItemId, hero.Cell + 1));
            await Send(HeroIntent.Throw(sword.ItemId, hero.Cell));
            Assert.Same(armor, gear.EquippedArmor);
            Assert.Same(sword, gear.EquippedWeapon);
            Assert.DoesNotContain(floor.Items, i => i.ItemId == armor.ItemId || i.ItemId == sword.ItemId);
            armor.Cursed = false;
            await Send(HeroIntent.Drop(armor.ItemId));
            await Send(HeroIntent.Throw(sword.ItemId, hero.Cell + 1));
            Assert.False(gear.TryCollect(armor));
            Assert.False(gear.TryCollect(sword));
            Assert.Null(gear.FindOwnedAnywhere(armor.ItemId));
            Assert.Null(gear.FindOwnedAnywhere(sword.ItemId));
            Assert.Single(floor.Items, i => i.ItemId == armor.ItemId && i.Cell == hero.Cell);
            Assert.Single(floor.Items, i => i.ItemId == sword.ItemId);
            AssertUniqueItemIdsEverywhere(dungeon);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Item02_DropSplitQuantityConservation_UniqueOwnership_AndCurseLockUntilUpgrade()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            var results = new List<RunRequestResultEvent>();
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301002L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;

            // 将背包中的口粮堆叠到 5 份，测试拆 1 / 拆部分(2) / 移出全部(2) 的数量守恒与唯一归属。
            var ration = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.Ration)!;
            ration.Quantity = 5;
            var originalRationId = ration.ItemId;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Drop(originalRationId, 1)));
            Assert.Equal(4, hero.Rations);
            var dropped1 = Assert.Single(floor.Items, i => i.Cell == hero.Cell && i.DefinitionId == ItemDefinitionId.Ration);
            Assert.NotEqual(originalRationId, dropped1.ItemId);
            Assert.Equal(1, dropped1.Quantity);

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Drop(originalRationId, 2)));
            Assert.Equal(2, hero.Rations);
            Assert.Equal(3, floor.Items.Where(i => i.Cell == hero.Cell && i.DefinitionId == ItemDefinitionId.Ration).Sum(i => i.Quantity));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Drop(originalRationId, 2)));
            Assert.Equal(0, hero.Rations);
            Assert.Null(hero.Belongings.FindInBackpack(originalRationId));
            Assert.Equal(5, Assert.Single(floor.Items, i => i.Cell == hero.Cell && i.DefinitionId == ItemDefinitionId.Ration).Quantity);
            AssertUniqueItemIdsEverywhere(dungeon);

            // 放入一件未鉴定且带诅咒的皮甲（隐藏等级 +0，STRReq=12）以及一张升级卷轴
            var cursedArmorId = dungeon.AllocateItemId(runId);
            var upgradeScrollId = dungeon.AllocateItemId(runId);
            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = cursedArmorId,
                DefinitionId = ItemDefinitionId.ArmorLeather,
                Quantity = 1,
                Level = 0,
                Identified = false,
                Cursed = true
            }));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = upgradeScrollId,
                DefinitionId = ItemDefinitionId.ScrollUpgrade,
                Quantity = 1,
                Identified = true
            }));

            // 未鉴定且在背包中时，UI 快照绝不泄露诅咒标记！
            var preEquipSnap = dungeon.BuildViewSnapshot();
            var bpArmorSnap = Assert.Single(preEquipSnap.Hero.Backpack, i => i.ItemId == cursedArmorId);
            Assert.False(bpArmorSnap.Identified);
            Assert.False(bpArmorSnap.Cursed);

            // 装备皮甲：护甲外观阶数从 1 切到 2，且装备后玩家立即知晓诅咒并无法卸下！
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(cursedArmorId)));
            Assert.Equal(2, latest!.Hero.ArmorTier);
            Assert.Equal(cursedArmorId, latest.Hero.EquippedArmor!.ItemId);
            Assert.True(latest.Hero.EquippedArmor.Cursed);
            AssertUniqueItemIdsEverywhere(dungeon);

            var unequipReq = RequestId.NewId();
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, unequipReq), HeroIntent.UnequipArmor()));
            var unequipRes = Assert.Single(results, r => r.RequestId == unequipReq);
            Assert.Equal(RunRequestStatus.Rejected, unequipRes.Status);
            Assert.Equal(cursedArmorId, hero.EquippedArmor!.ItemId);

            // 升级解除已知的绑定，真实需求降至 11，未鉴定详情仍使用基础等级。
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UseItem(upgradeScrollId, cursedArmorId)));
            Assert.Equal(1, hero.EquippedArmor!.Level);
            Assert.Equal(0, latest.Hero.EquippedArmor!.Level);
            Assert.False(latest.Hero.EquippedArmor.Identified);
            Assert.Equal(12, latest.Hero.EquippedArmor.StrReq);
            Assert.False(latest.Hero.EquippedArmor.Cursed);
            Assert.Equal(11, latest.Hero.ArmorStrReq);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.ItemUpgraded);

            // 解咒后可正常卸下皮甲回背包！
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.UnequipArmor()));
            Assert.Null(latest.Hero.EquippedArmor);
            Assert.Equal(0, latest.Hero.ArmorTier);
            Assert.Contains(latest.Hero.Backpack, i => i.ItemId == cursedArmorId && !i.Identified && i.Level == 0 && !i.Cursed);
            AssertUniqueItemIdsEverywhere(dungeon);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task Item03_TypeIdentificationIsolation_AndSchemaV2PersistenceRoundtripAndValidation()
    {
        // 1. 纯容器单局鉴定表共享与跨局隔离
        var run1Belongings = new HeroBelongingsState();
        var nextId = 1;
        run1Belongings.InitializeStarterLoadout("mage", () => nextId++);
        var run2Belongings = new HeroBelongingsState();
        run2Belongings.InitializeStarterLoadout("mage", () => nextId++);

        run1Belongings.MarkTypeIdentified(ItemDefinitionId.Gold);
        Assert.True(run1Belongings.IsTypeIdentified(ItemDefinitionId.Gold));
        Assert.False(run2Belongings.IsTypeIdentified(ItemDefinitionId.Gold));

        // 2. 完整单局操作（力量药水 + 鉴定卷轴 + 换装长矛/皮甲 + 丢弃物品）后 Schema v2 存盘并跨架构恢复
        var store = new AtomicFileRunSaveStore(_tempDir);
        RunId savedRunId;
        int expectedWeaponId;
        int expectedArmorId;
        int expectedStrength;
        int expectedBackpackCount, bagId, seedId;
        string savedJson;

        var archA = RunTestArchitecture.CreateWithProductionModule(store);
        await archA.InitializeAsync();
        try
        {
            var ctx = archA.Context;
            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301003L));
            savedRunId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), "rogue"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;

            var strPotId = dungeon.AllocateItemId(savedRunId);
            var idScrollId = dungeon.AllocateItemId(savedRunId);
            expectedWeaponId = dungeon.AllocateItemId(savedRunId);
            expectedArmorId = dungeon.AllocateItemId(savedRunId);

            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = strPotId, DefinitionId = ItemDefinitionId.PotionStrength, Quantity = 1, Identified = true }));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = idScrollId, DefinitionId = ItemDefinitionId.ScrollIdentify, Quantity = 1, Identified = true }));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = expectedWeaponId, DefinitionId = ItemDefinitionId.Spear, Quantity = 1, Level = 1, Identified = false }));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = expectedArmorId, DefinitionId = ItemDefinitionId.ArmorLeather, Quantity = 1, Level = 0, Identified = true }));

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.UseItem(strPotId)));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.UseItem(idScrollId, expectedWeaponId)));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.Equip(expectedWeaponId)));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.Equip(expectedArmorId)));

            expectedStrength = hero.Strength;
            bagId = Assert.Single(hero.Belongings.Backpack, i => i.DefinitionId == ItemDefinitionId.VelvetPouch).ItemId;
            seedId = dungeon.AllocateItemId(savedRunId);
            Assert.False(hero.Belongings.TryCollect(ItemInstance.Create(dungeon.AllocateItemId(savedRunId),
                ItemDefinitionId.VelvetPouch, 1, 0, true, false)));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance { ItemId = seedId, DefinitionId = ItemDefinitionId.SeedFirebloom }));
            async Task Transfer(int to) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(savedRunId, RequestId.NewId()), HeroIntent.Transfer(seedId, to)));
            await Transfer(0);
            Assert.Equal(0, hero.Belongings.FindInBackpack(seedId)!.ContainerId);
            await Transfer(bagId);
            await Transfer(expectedArmorId);
            Assert.Equal(bagId, hero.Belongings.FindInBackpack(seedId)!.ContainerId);
            expectedBackpackCount = hero.Belongings.UsedSlots;
            Assert.Equal(11, expectedStrength);

            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(savedRunId, RequestId.NewId()), "m3_slot"));
            Assert.NotNull(saveEvt);
            Assert.True(saveEvt!.Success, saveEvt.DiagnosticMessage);
            savedJson = await File.ReadAllTextAsync(store.GetPrimaryPath("m3_slot"));
        }
        finally
        {
            await archA.DestroyAsync();
        }

        // 3. 在全新架构中恢复并验证全部 M3-01 装备与背包字段一致
        var archB = RunTestArchitecture.CreateWithProductionModule(store);
        await archB.InitializeAsync();
        try
        {
            var ctx = archB.Context;
            DungeonViewSnapshot? restoredSnap = null;
            RunLoadCompletedEvent? loadEvt = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => restoredSnap = e.Snapshot);
            ctx.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);

            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "m3_slot"));
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);
            Assert.NotNull(restoredSnap);

            var heroSnap = restoredSnap!.Hero;
            Assert.Equal(expectedStrength, heroSnap.Strength);
            Assert.Equal(expectedWeaponId, heroSnap.EquippedWeapon!.ItemId);
            Assert.Equal(ItemDefinitionId.Spear, heroSnap.EquippedWeapon.DefinitionId);
            Assert.Equal(1, heroSnap.EquippedWeapon.Level);
            Assert.True(heroSnap.EquippedWeapon.Identified);
            Assert.Equal(2, heroSnap.WeaponReach);
            Assert.Equal(expectedArmorId, heroSnap.EquippedArmor!.ItemId);
            Assert.Equal(2, heroSnap.ArmorTier);
            Assert.Equal(expectedBackpackCount, heroSnap.UsedBackpackSlots);
            Assert.Equal(bagId, heroSnap.Backpack.Single(i => i.ItemId == seedId).ContainerId);
            Assert.Equal(19, heroSnap.Backpack.Single(i => i.ItemId == bagId).Capacity);
            foreach (int invalid in new[] { seedId, expectedArmorId, -1, int.MaxValue })
            {
                var node = JsonNode.Parse(savedJson)!;
                var items = node["dungeon"]!["hero"]!["backpack"]!.AsArray();
                items.Single(i => i!["itemId"]!.GetValue<int>() == seedId)!["containerId"] = invalid;
                Assert.False(RunSaveCodec.DeserializeAndValidate(node.ToJsonString()).Success);
            }
        }
        finally
        {
            await archB.DestroyAsync();
        }

        // 4. Schema v2 坏档校验（SAVE-04）：重复 ItemId、未知定义 ID、背包越界 > 20 均必须在入模前拒绝！
        var dupIdNode = JsonNode.Parse(savedJson)!.AsObject();
        var eqWeaponId = dupIdNode["dungeon"]!["hero"]!["equippedWeapon"]!["itemId"]!.GetValue<int>();
        dupIdNode["dungeon"]!["hero"]!["backpack"]![0]!["itemId"] = eqWeaponId;
        var dupRes = RunSaveCodec.DeserializeAndValidate(dupIdNode.ToJsonString());
        Assert.False(dupRes.Success);
        Assert.Equal(SaveErrorCode.ValidationFailed, dupRes.ErrorCode);

        var badDefNode = JsonNode.Parse(savedJson)!.AsObject();
        badDefNode["dungeon"]!["hero"]!["backpack"]![0]!["definitionId"] = "nonexistent_artifact";
        var badDefRes = RunSaveCodec.DeserializeAndValidate(badDefNode.ToJsonString());
        Assert.False(badDefRes.Success);
        Assert.Equal(SaveErrorCode.ValidationFailed, badDefRes.ErrorCode);

        var overflowBagNode = JsonNode.Parse(savedJson)!.AsObject();
        var bpArr = overflowBagNode["dungeon"]!["hero"]!["backpack"]!.AsArray();
        var syntheticId = 9000;
        while (bpArr.Count <= HeroBelongingsState.BackpackCapacity + 2)
        {
            bpArr.Add(new JsonObject
            {
                ["itemId"] = syntheticId++,
                ["definitionId"] = ItemDefinitionId.Shortsword,
                ["quantity"] = 1,
                ["level"] = 0,
                ["identified"] = true,
                ["cursed"] = false
            });
        }
        overflowBagNode["dungeon"]!["nextItemId"] = syntheticId + 1;
        var overflowRes = RunSaveCodec.DeserializeAndValidate(overflowBagNode.ToJsonString());
        Assert.False(overflowRes.Success);
        Assert.Equal(SaveErrorCode.ValidationFailed, overflowRes.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gameplay_SpearReach2Attack_AndIdentifyRejectsAlreadyIdentifiedItem(bool blockedLine)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            var results = new List<RunRequestResultEvent>();
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;

            // 给英雄 2 力量药水使其达到 STR=12，能够无超重惩罚挥舞长矛，并放入已鉴定长矛 + 鉴定卷轴
            hero.Strength = 12;
            var spearId = dungeon.AllocateItemId(runId);
            var idScrollId = dungeon.AllocateItemId(runId);
            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = spearId,
                DefinitionId = ItemDefinitionId.Spear,
                Quantity = 1,
                Level = 0,
                Identified = true
            }));
            Assert.True(hero.Belongings.TryCollect(new ItemInstance
            {
                ItemId = idScrollId,
                DefinitionId = ItemDefinitionId.ScrollIdentify,
                Quantity = 1,
                Identified = true
            }));

            // 尝试用鉴定卷轴鉴定已经鉴定的初始布甲：应被拒绝且不消耗卷轴！
            var alreadyIdArmor = hero.EquippedArmor!.ItemId;
            var wasteReq = RequestId.NewId();
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, wasteReq), HeroIntent.UseItem(idScrollId, alreadyIdArmor)));
            var wasteRes = Assert.Single(results, r => r.RequestId == wasteReq);
            Assert.Equal(RunRequestStatus.Rejected, wasteRes.Status);
            Assert.Equal(1, hero.IdentifyScrolls);

            // 装备长矛（Reach=2, DelayFactor=1.5f）
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Equip(spearId)));
            Assert.Equal(2, latest!.Hero.WeaponReach);

            // 先清理英雄右侧 2 格并原地等待 1 回合刷新 FOV，再将沉睡怪物置于距离 2 格处（确保测试前未在等待回合惊醒）
            var hp = floor.Size.CellToPoint(hero.Cell);
            var midCell = floor.Size.PointToCell(hp.X + 1, hp.Y);
            var dist2Cell = floor.Size.PointToCell(hp.X + 2, hp.Y);
            floor.Terrain[midCell] = TerrainType.Empty;
            floor.Terrain[dist2Cell] = TerrainType.Empty;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.True(floor.Visibility.IsVisible(dist2Cell));
            if (blockedLine)
            {
                // 保留可见性，隔离射程计算。直线受阻，仍能沿对角线两步到达。
                floor.Terrain[midCell] = TerrainType.Wall;
                floor.Terrain[midCell + floor.Size.Width] = TerrainType.Empty;
            }

            var mob = floor.Mobs.Values.First(m => m.IsAlive);
            mob.Cell = dist2Cell;
            mob.AiState = MobAiState.Sleeping;
            mob.SawHeroLastTurn = false;
            mob.DefenseSkill = 9999;

            var heroCellBefore = hero.Cell;
            var nowBefore = ctx.GetModel<SimulationModel>()!.Now;

            // 直接点击距离 2 格的怪物：英雄不动，原地长矛偷袭命中，耗时 1.5f！
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.MoveTo(dist2Cell)));
            Assert.Equal(heroCellBefore, hero.Cell);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.HeroSurpriseHit && f.TargetCell == dist2Cell);
            Assert.Equal(nowBefore + 1.5f, ctx.GetModel<SimulationModel>()!.Now, 3);
            Assert.Equal(nowBefore + 1.5f, latest.SimulationNow, 3);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Theory]
    [InlineData("bolas", BuffKind.Cripple)]
    [InlineData("tomahawk", BuffKind.Bleeding)]
    [InlineData("shuriken", BuffKind.ShurikenCooldown)]
    public async Task P302_MissileHitAndCooldown(string id, BuffKind effect)
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            hero.Strength = 20;
            var stack = ItemInstance.Create(dungeon.AllocateItemId(run), id, 2, 1, true, false);
            Assert.True(hero.Belongings.TryCollect(stack));
            var mob = floor.Mobs.Values.First(m => m.IsAlive);
            mob.Cell = hero.Cell + 1;
            floor.Terrain[mob.Cell] = TerrainType.Empty;
            mob.Hp = mob.MaxHp = 100;
            mob.AiState = MobAiState.Sleeping;
            mob.SawHeroLastTurn = false;
            var clock = ctx.GetModel<SimulationModel>()!;
            var before = clock.Now;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Throw(stack.ItemId, mob.Cell)));
            Assert.Equal(1, stack.Quantity);
            Assert.True(stack.Durability < 100);
            Assert.Equal(id, Assert.Single(mob.StuckMissiles).DefinitionId);
            Assert.True(mob.Hp < 100);
            if (effect == BuffKind.ShurikenCooldown)
            {
                Assert.Equal(before, clock.Now);
                Assert.Equal(19f, BuffRules.GetBuff(hero.Buffs, effect)!.Remaining);
                await ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
                await arch.DestroyAsync();
                arch = RunTestArchitecture.CreateWithProductionModule(store);
                await arch.InitializeAsync();
                var next = arch.Context;
                RunLoadCompletedEvent? loaded = null;
                next.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
                await next.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
                Assert.True(loaded!.Success, loaded.DiagnosticMessage);
                var saved = next.GetModel<DungeonModel>()!;
                var restored = saved.Hero!;
                Assert.NotSame(hero, restored);
                Assert.Equal(id, Assert.Single(saved.CurrentFloor.Mobs[mob.ActorId].StuckMissiles).DefinitionId);
                Assert.Equal(19f, BuffRules.GetBuff(restored.Buffs, effect)!.Remaining);
                Assert.Equal(stack.Durability, restored.Belongings.FindInBackpack(stack.ItemId)!.Durability);
                var request = RunRequestContext.Create(next.GetModel<RunModel>()!.CurrentRunId!.Value, RequestId.NewId());
                await next.SendCommandAsync(new SubmitHeroIntentCommand(request, HeroIntent.Throw(stack.ItemId, mob.Cell)));
                Assert.Equal(before + 1f, next.GetModel<SimulationModel>()!.Now);
            }
            else Assert.True(BuffRules.HasBuff(mob.Buffs, effect));
        }
        finally { await arch.DestroyAsync(); }
    }

    [Fact]
    public async Task P302Review_UpgradeRestoresWornMissiles()
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 302002L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var gear = dungeon.Hero!.Belongings;
            var stones = gear.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
            stones.Durability = 17f;
            var scroll = ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.ScrollUpgrade, 1, 0, true, false);
            Assert.True(gear.TryCollect(scroll));
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.UseItem(scroll.ItemId, stones.ItemId)));
            Assert.Null(gear.FindOwnedAnywhere(scroll.ItemId));
            var upgraded = gear.FindInBackpack(stones.ItemId)!;
            Assert.Equal(1, upgraded.Level);
            Assert.Equal(3, upgraded.Quantity);
            Assert.Equal(100f, upgraded.Durability);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData(false, false, 1, false)]
    [InlineData(true, false, 1, false)]
    [InlineData(false, true, 1, false)]
    [InlineData(false, false, 3, false)]
    [InlineData(false, false, 1, true)]
    public async Task P302_CubeSettlesOnce(bool broken, bool self, int count, bool empty)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            hero.Strength = 17;
            hero.AttackSkill = 10000;
            hero.Hp = hero.MaxHp = 100;
            var cube = ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.ForceCube, count, 0, true, false);
            if (broken) cube.Durability = 1f;
            Assert.True(hero.Belongings.TryCollect(cube));
            var center = self ? hero.Cell : hero.Cell + 2;
            floor.Terrain[hero.Cell + 1] = floor.Terrain[center] = TerrainType.Empty;
            var mobs = floor.Mobs.Values.Where(m => m.IsAlive).Take(2).ToArray();
            Assert.Equal(2, mobs.Length);
            for (var i = 0; i < mobs.Length; i++)
            {
                var mob = mobs[i];
                mob.Cell = center + (i == 0 ? floor.Size.Width : -floor.Size.Width) * (empty ? 2 : 1);
                floor.Terrain[mob.Cell] = TerrainType.Empty;
                mob.AiState = MobAiState.Sleeping;
                mob.SawHeroLastTurn = false;
                mob.Hp = mob.MaxHp = 100;
                mob.AttackSkill = 0;
            }
            var clock = ctx.GetModel<SimulationModel>()!;
            var before = clock.Now;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Throw(cube.ItemId, center)));
            Assert.Equal(before + 1f, clock.Now);
            if (count == 1) Assert.Null(hero.Belongings.FindOwnedAnywhere(cube.ItemId));
            else
            {
                Assert.Equal(count - 1, cube.Quantity);
                Assert.Equal(79.999f, cube.Durability, 3);
            }
            if (empty) Assert.All(mobs, m => Assert.Equal(100, m.Hp));
            else Assert.All(mobs, m => Assert.InRange(m.Hp, 75, 99));
            if (self) Assert.InRange(hero.Hp, 88, 99);
            else Assert.Equal(100, hero.Hp);
            var drops = floor.Items.Where(i => i.DefinitionId == ItemDefinitionId.ForceCube);
            if (broken) Assert.Empty(drops);
            else
            {
                var drop = Assert.Single(drops);
                Assert.Equal(center, drop.Cell);
                Assert.Equal(count == 1 ? 79.999f : 100f, drop.Durability, 3);
            }
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P302Review_CubeSelfThrowAndRecovery(bool lethal)
    {
        var arch = RunTestArchitecture.CreateWithProductionModule();
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            hero.Strength = lethal ? 100 : 17;
            hero.AttackSkill = 10000;
            hero.MaxHp = 100;
            hero.Hp = lethal ? 1 : 100;
            var cube = ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.ForceCube, 3, lethal ? 6 : 0, true, false);
            Assert.True(hero.Belongings.TryCollect(cube));
            var near = hero.Cell + floor.Size.Width + 1;
            var far = hero.Cell + 2;
            foreach (var cell in new[] { near, far })
                floor.Traps[cell] = new TrapRuntimeState { Cell = cell, Kind = TrapKind.Alarm, Active = true };
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Throw(cube.ItemId, hero.Cell)));
            Assert.False(floor.Traps[near].Active);
            Assert.True(floor.Traps[far].Active);
            Assert.Equal(2, cube.Quantity);
            var drop = Assert.Single(floor.Items, item => item.DefinitionId == ItemDefinitionId.ForceCube);
            Assert.Equal(hero.Cell, drop.Cell);
            Assert.Equal(lethal, dungeon.IsGameOver);
            if (lethal)
            {
                Assert.Equal(0, hero.Hp);
                Assert.Contains("震爆方石", dungeon.DeathCauseZh);
                return;
            }
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Wait()));
            Assert.DoesNotContain(floor.Items, item => item.ItemId == drop.ItemId);
            var recovered = Assert.Single(hero.Belongings.Backpack, item => item.DefinitionId == ItemDefinitionId.ForceCube);
            Assert.Equal(cube.ItemId, recovered.ItemId);
            Assert.Equal(3, recovered.Quantity);
            Assert.Equal(79.999f, recovered.Durability, 3);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task P302_UpgradeAcrossSaveKeepsOtherSets(bool legacy, bool transmute)
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 302002L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var bag = dungeon.Hero!.Belongings;
            var stones = bag.FindFirstInBackpackByDefinition(ItemDefinitionId.ThrowingStone)!;
            var other = ItemInstance.Create(dungeon.AllocateItemId(run), stones.DefinitionId, 2, 0, true, false);
            Assert.False(stones.CanStackWith(other));
            dungeon.CurrentFloor.Items.Add(GroundItemState.FromItemInstance(other, dungeon.Hero.Cell));
            var scroll = ItemInstance.Create(dungeon.AllocateItemId(run), transmute ? ItemDefinitionId.ScrollTransmutation : ItemDefinitionId.ScrollUpgrade, 1, 0, true, false);
            Assert.True(bag.TryCollect(scroll));
            if (!legacy)
            {
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Drop(stones.ItemId, 1)));
                Assert.Equal(2, stones.Quantity);
                Assert.Equal(2, dungeon.CurrentFloor.Items.Count(i => i.Cell == dungeon.Hero.Cell && i.DefinitionId == stones.DefinitionId));
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.UseItem(scroll.ItemId, stones.ItemId)));
                Assert.Equal(transmute ? 2 : 3, stones.Quantity);
                Assert.Equal(transmute ? 0 : 1, stones.Level);
                Assert.Equal(transmute, stones.DefinitionId != other.DefinitionId);
            }
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
            var path = store.GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
            var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
            var hero = doc["dungeon"]!["hero"]!;
            var saved = hero["backpack"]!.AsArray().Single(i => i!["itemId"]!.GetValue<int>() == stones.ItemId)!;
            if (legacy)
            {
                hero.AsObject().Remove("missileUpgrades");
                saved.AsObject().Remove("missileSetId");
                saved["quantity"] = 6;
                await File.WriteAllTextAsync(path, doc.ToJsonString());
            }
            else
            {
                Assert.Equal(stones.MissileSetId, saved["missileSetId"]!.GetValue<int>());
                var history = hero["missileUpgrades"]!;
                history[stones.MissileSetId.ToString()] = 2;
                Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
                history[stones.MissileSetId.ToString()] = 1;
                saved["missileSetId"] = -1;
                Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
            }
            await arch.DestroyAsync();
            arch = RunTestArchitecture.CreateWithProductionModule(store);
            await arch.InitializeAsync();
            var next = arch.Context;
            RunLoadCompletedEvent? loaded = null;
            next.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
            await next.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
            Assert.True(loaded!.Success, loaded.DiagnosticMessage);
            run = next.GetModel<RunModel>()!.CurrentRunId!.Value;
            var restored = next.GetModel<DungeonModel>()!;
            var gear = restored.Hero!.Belongings;
            if (legacy)
                await next.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.UseItem(scroll.ItemId, stones.ItemId)));
            await next.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Wait()));
            var upgraded = gear.FindInBackpack(stones.ItemId)!;
            Assert.Equal(legacy ? 6 : transmute ? 2 : 3, upgraded.Quantity);
            Assert.Equal(transmute ? 0 : 1, upgraded.Level);
            Assert.Equal(stones.DefinitionId, upgraded.DefinitionId);
            Assert.Equal(2, gear.FindInBackpack(other.ItemId)!.Quantity);
            Assert.Equal(2, gear.Backpack.Count(i => i.Definition.Category == ItemCategory.MissileWeapon));
            Assert.Equal(0, gear.QuickSlots.FindSlotForItem(stones.ItemId));
            Assert.DoesNotContain(restored.CurrentFloor.Items, i => i.Cell == restored.Hero.Cell && i.DefinitionId == other.DefinitionId);
            AssertUniqueItemIdsEverywhere(restored);
        }
        finally { await arch.DestroyAsync(); }
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("miss")]
    [InlineData("break")]
    [InlineData("resume")]
    [InlineData("full")]
    [InlineData("moved")]
    [InlineData("occupied")]
    [InlineData("upgrade")]
    [InlineData("stairs")]
    public async Task P302_BoomerangFlight(string scenario)
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 301004L));
            var run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(run, RequestId.NewId());
            async Task Act(HeroIntent intent) => await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;
            var floor = dungeon.CurrentFloor;
            hero.Strength = 15;
            hero.AttackSkill = 10000;
            hero.Hp = hero.MaxHp = 100;
            int origin = hero.Cell, target = origin + 1;
            floor.Terrain[target] = TerrainType.Empty;
            var mob = floor.Mobs.Values.First(m => m.IsAlive);
            if (scenario != "empty")
            {
                mob.Cell = target;
                mob.Hp = mob.MaxHp = 100;
                mob.AiState = MobAiState.Sleeping;
                mob.AttackSkill = 0;
                if (scenario == "miss") mob.DefenseSkill = 1_000_000;
                mob.SawHeroLastTurn = false;
            }
            // 普通装备池也可能生成重型回旋镖，逐组检查，原有掉落必须保持原样。
            var otherDrops = floor.Items.Where(i => i.DefinitionId == ItemDefinitionId.HeavyBoomerang)
                .Select(i => (i.ItemId, i.MissileSetId, i.Cell, i.Quantity, i.Durability)).ToArray();
            var item = ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.HeavyBoomerang,
                scenario == "upgrade" ? 2 : 1, 0, true, false);
            if (scenario == "break") item.Durability = 1;
            Assert.True(hero.Belongings.TryCollect(item));
            hero.Belongings.QuickSlots.BindItem(4, item);
            await Act(HeroIntent.Throw(item.ItemId, target));
            AssertUniqueItemIdsEverywhere(dungeon);
            if (scenario is "empty" or "break")
            {
                Assert.Empty(floor.ReturningBoomerangs);
                if (scenario == "empty") Assert.Contains(floor.Items, i => i.ItemId == item.ItemId && i.Cell == target);
                else Assert.DoesNotContain(floor.Items, i => i.ItemId == item.ItemId);
                return;
            }
            var flight = Assert.Single(floor.ReturningBoomerangs);
            Assert.Equal((target, origin, 4), (flight.From, flight.Destination, flight.Remaining));
            Assert.DoesNotContain(floor.Items, i => i.ItemId == flight.Item.ItemId);
            Assert.Equal(scenario == "miss", mob.Hp == 100);
            if (scenario == "resume")
            {
                await ctx.SendCommandAsync(new SaveActiveRunCommand(Request()));
                var doc = JsonNode.Parse(await File.ReadAllTextAsync(store.GetPrimaryPath(SaveFormatConstants.DefaultSlotId)))!;
                var saved = doc["dungeon"]!["floors"]![0]!["returningBoomerangs"]![0]!;
                saved["remaining"] = 0;
                Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
                saved["remaining"] = 4;
                saved["item"]!["itemId"] = hero.EquippedWeapon!.ItemId;
                Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
                await arch.DestroyAsync();
                arch = RunTestArchitecture.CreateWithProductionModule(store);
                await arch.InitializeAsync();
                ctx = arch.Context;
                RunLoadCompletedEvent? loaded = null;
                ctx.RegisterEvent<RunLoadCompletedEvent>(e => loaded = e);
                await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
                Assert.True(loaded!.Success, loaded.DiagnosticMessage);
                run = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
                dungeon = ctx.GetModel<DungeonModel>()!;
                floor = dungeon.CurrentFloor;
                hero = dungeon.Hero!;
                Assert.Equal(4, Assert.Single(floor.ReturningBoomerangs).Remaining);
                var unrelated = ItemInstance.Create(dungeon.AllocateItemId(run), item.DefinitionId, 1, 0, true, false);
                Assert.True(hero.Belongings.TryCollect(unrelated));
                Assert.Equal(QuickSlotBindingKind.Placeholder, hero.Belongings.QuickSlots.GetSlot(4).Kind);
                hero.Belongings.QuickSlots.BindItem(5, unrelated);
                Assert.Equal(QuickSlotBindingKind.Placeholder, hero.Belongings.QuickSlots.GetSlot(4).Kind);
            }
            if (scenario == "stairs")
            {
                hero.Cell = floor.ExitCell;
                await Act(HeroIntent.Descend());
                Assert.Equal(2, dungeon.CurrentDepth);
                await Act(HeroIntent.Wait());
                Assert.Equal(4, Assert.Single(floor.ReturningBoomerangs).Remaining);
                await Act(HeroIntent.Ascend());
                Assert.Equal(1, dungeon.CurrentDepth);
                hero.Cell = origin;
            }
            if (scenario == "full")
                while (!hero.Belongings.IsBackpackFull)
                    Assert.True(hero.Belongings.TryCollect(ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.Sword, 1, 0, true, false)));
            if (scenario == "upgrade")
            {
                var scroll = ItemInstance.Create(dungeon.AllocateItemId(run), ItemDefinitionId.ScrollUpgrade, 1, 0, true, false);
                Assert.True(hero.Belongings.TryCollect(scroll));
                await Act(HeroIntent.UseItem(scroll.ItemId, item.ItemId));
                Assert.Equal(3, item.Quantity);
            }
            for (int i = scenario == "upgrade" ? 2 : 3; i > 0; i--) await Act(HeroIntent.Wait());
            Assert.Equal(1, Assert.Single(floor.ReturningBoomerangs).Remaining);
            if (scenario is "moved" or "occupied")
            {
                hero.Cell = origin + floor.Size.Width;
                floor.Terrain[hero.Cell] = TerrainType.Empty;
                if (scenario == "occupied") mob.Cell = origin;
            }
            var before = mob.Hp;
            await Act(HeroIntent.Wait());
            Assert.Empty(floor.ReturningBoomerangs);
            AssertUniqueItemIdsEverywhere(dungeon);
            if (scenario is "moved" or "occupied" or "full")
            {
                var drop = Assert.Single(floor.Items, i => i.ItemId == item.ItemId);
                Assert.Equal(origin, drop.Cell);
                Assert.Equal(scenario == "occupied" ? 59.998f : 79.999f, drop.Durability, 3);
                if (scenario == "occupied") Assert.True(mob.Hp < before);
            }
            else
            {
                var caught = hero.Belongings.FindInBackpack(item.ItemId)!;
                Assert.Equal(scenario == "upgrade" ? 3 : 1, caught.Quantity);
                Assert.Equal(scenario is "upgrade" or "miss" ? 100f : 79.999f, caught.Durability, 3);
                Assert.Equal(4, hero.Belongings.QuickSlots.FindSlotForItem(item.ItemId));
                Assert.DoesNotContain(floor.Items, i => i.MissileSetId == item.MissileSetId);
                Assert.Equal(otherDrops, floor.Items.Where(i => i.DefinitionId == item.DefinitionId)
                    .Select(i => (i.ItemId, i.MissileSetId, i.Cell, i.Quantity, i.Durability)).ToArray());
            }
        }
        finally { await arch.DestroyAsync(); }
    }

    private static void AssertUniqueItemIdsEverywhere(DungeonModel dungeon)
    {
        var seen = new HashSet<int>();
        foreach (var item in dungeon.Hero!.Belongings.EnumerateAllOwned())
            Assert.True(seen.Add(item.ItemId), $"Duplicate owned ItemId {item.ItemId}");

        foreach (var floor in dungeon.CaptureFloors())
        {
            foreach (var flight in floor.ReturningBoomerangs)
                Assert.True(seen.Add(flight.Item.ItemId), $"Duplicate flying ItemId {flight.Item.ItemId}");
            foreach (var item in floor.Mobs.Values.SelectMany(m => m.StuckMissiles.Concat(m.LootItems))
                         .Concat(floor.Heaps.Values.SelectMany(h => h.Items)))
                Assert.True(seen.Add(item.ItemId), $"Duplicate stored ItemId {item.ItemId}");
            foreach (var ground in floor.Items.Concat(floor.FallingItems))
                Assert.True(seen.Add(ground.ItemId), $"Duplicate ground ItemId {ground.ItemId} on {floor.FloorId}");
        }
    }
}
