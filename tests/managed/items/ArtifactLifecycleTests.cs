using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArtifactLifecycleTests : EquipmentCommandFixture
{
    private async Task<ItemInstance> Equip(string id, int level = 0)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, level, true, false);
        Assert.True(Bag.TryCollect(item));
        await Act(HeroIntent.Equip(item.ItemId));
        return Assert.IsType<ItemInstance>(Bag.Artifact(id));
    }

    private Task Use(ItemInstance item, ArtifactAction action, int target = 0, int option = 0, int cell = -1) =>
        Act(HeroIntent.Artifact(item.ItemId, action, target, cell, option));

    [Theory]
    [InlineData(AlchemistsToolkit, 0, 0)]
    [InlineData(ChaliceOfBlood, 0, 0)]
    [InlineData(CloakOfShadows, 3, 3)]
    [InlineData(DriedRose, 100, 100)]
    [InlineData(EtherealChains, 5, 5)]
    [InlineData(HolyTome, 3, 3)]
    [InlineData(HornOfPlenty, 0, 5)]
    [InlineData(MasterThievesArmband, 0, 5)]
    [InlineData(SandalsOfNature, 0, 100)]
    [InlineData(SkeletonKey, 3, 3)]
    [InlineData(TalismanOfForesight, 0, 100)]
    [InlineData(TimekeepersHourglass, 5, 5)]
    [InlineData(UnstableSpellbook, 2, 2)]
    public async Task P305_AB_OneIdentityAcrossFloorsDroppingAndRestart(string id, int initial, int capacity)
    {
        var given = Give(id);
        int key = given.ItemId;
        Assert.Equal((0, initial, capacity, 0f), (given.Level, given.CurCharges, given.MaxCharges, given.PartialCharge));
        await Act(HeroIntent.Equip(key));
        await Act(HeroIntent.BindQuickSlot(2, key));
        var item = Bag.Artifact(id)!;
        Assert.Equal(key, item.ItemId);
        item.Cursed = true;
        float time = Time;
        await Act(HeroIntent.UnequipArtifact(key));
        await Act(HeroIntent.Drop(key));
        Assert.Equal(time, Time);
        Assert.Same(item, Bag.Artifact(id));
        item.Cursed = false;
        item.CurCharges = 0;
        await Act(HeroIntent.Wait());
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        Assert.Equal(2, Floor.Depth);
        var before = (key, item.Level, item.CurCharges, item.PartialCharge, item.Artifact);
        await Resume();
        var restored = Bag.Artifact(id)!;
        Assert.Equal(before, (restored.ItemId, restored.Level, restored.CurCharges, restored.PartialCharge, restored.Artifact));
        Assert.Equal(2, Bag.QuickSlots.FindSlotForItem(key));
        await Act(HeroIntent.UnequipArtifact(key));
        Assert.Null(Bag.Artifact(id));
        var unequipped = Bag.FindInBackpack(key)!;
        var charge = (unequipped.CurCharges, unequipped.PartialCharge);
        Assert.Equal(0, unequipped.Artifact!.Timer);
        await Act(HeroIntent.Wait());
        Assert.Equal(charge, (unequipped.CurCharges, unequipped.PartialCharge));
        await Act(HeroIntent.Drop(key));
        Assert.Null(Bag.FindOwnedAnywhere(key));
        await Resume();
        Assert.False(Bag.TryCollect(ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, true, false)));
        await Act(HeroIntent.Wait());
        Assert.Equal(key, Bag.FindFirstInBackpackByDefinition(id)!.ItemId);
        await StartHero("warrior");
        Assert.Empty(Bag.ArtifactIds);
        Assert.Empty(Bag.EquippedArtifacts);
        Assert.NotNull(Give(id));
    }

    [Theory]
    [InlineData(AlchemistsToolkit, 0, 0.25)]
    [InlineData(CloakOfShadows, 1f/42, 0.25)]
    [InlineData(DriedRose, 0.2, 4)]
    [InlineData(EtherealChains, 1f/30, 0.5)]
    [InlineData(HolyTome, 1f/42, 0.25)]
    [InlineData(HornOfPlenty, 0, 0.25)]
    [InlineData(MasterThievesArmband, 0, 0.1)]
    [InlineData(SandalsOfNature, 0, 2)]
    [InlineData(SkeletonKey, 1f/97.5f, 0.133)]
    [InlineData(TalismanOfForesight, 0.067, 2)]
    [InlineData(TimekeepersHourglass, 1f/75, 0.25)]
    [InlineData(UnstableSpellbook, 1f/110, 0.1)]
    public async Task P305_AB_NaturalAndExtraChargePerTick(string id, float natural, float extra)
    {
        var item = await Equip(id);
        item.CurCharges = 0;
        float start = item.PartialCharge;
        await Act(HeroIntent.Wait());
        Assert.Equal(start + natural, item.PartialCharge, 5);
        await Resume();
        item = Bag.Artifact(id)!;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.ArtifactRecharge, 5);
        await Act(HeroIntent.Wait());
        Assert.Equal(start + 2 * natural + extra, item.CurCharges + item.PartialCharge, 5);
        item.Cursed = true;
        float value = item.CurCharges + item.PartialCharge;
        await Act(HeroIntent.Wait());
        Assert.Equal(value, item.CurCharges + item.PartialCharge);
    }

    [Fact]
    public async Task ExperienceCrossesStrictThresholdAndReducesOverchargedChainGain()
    {
        var chains = await Equip(EtherealChains);
        var band = await Equip(MasterThievesArmband);
        await Act(HeroIntent.UseItem(Give(PotionExperience).ItemId));
        Assert.Equal((0, 100, 11), (chains.Level, chains.Artifact!.Exp, chains.CurCharges));
        Assert.Equal((2, 1f), (band.CurCharges, band.PartialCharge));
        await Resume();
        await Act(HeroIntent.UseItem(Give(PotionExperience).ItemId));
        chains = Bag.Artifact(EtherealChains)!;
        Assert.Equal((1, 100, 13, 7), (chains.Level, chains.Artifact!.Exp, chains.CurCharges, chains.MaxCharges));
        Assert.Equal(30f / 11 - 2, chains.PartialCharge, 5);
        Assert.Equal(5, Bag.Artifact(MasterThievesArmband)!.CurCharges);
    }

    [Fact]
    public async Task TwoArtifactsAndRingRespectOneSharedSlotAfterLoad()
    {
        var first = await Equip(ChaliceOfBlood);
        var second = await Equip(HornOfPlenty);
        await Act(HeroIntent.Equip(Give(RingEnergy).ItemId));
        await Resume();
        Assert.Equal(first.ItemId, Bag.EquippedArtifact1!.ItemId);
        Assert.Equal(second.ItemId, Bag.EquippedArtifact2!.ItemId);
        Assert.NotNull(Bag.EquippedRing1);
        Assert.Null(Bag.EquippedRing2);
        await Act(HeroIntent.Equip(Give(RingEvasion).ItemId));
        Assert.Equal(RingEvasion, Bag.EquippedRing1!.DefinitionId);
        Assert.Null(Bag.EquippedRing2);
        await Act(HeroIntent.UnequipArtifact(first.ItemId));
        Assert.Equal(second.ItemId, Bag.EquippedArtifact1!.ItemId);
        Assert.Null(Bag.EquippedArtifact2);
        await Act(HeroIntent.Equip(Bag.FindFirstInBackpackByDefinition(RingEnergy)!.ItemId));
        await Resume();
        Assert.NotNull(Bag.EquippedRing2);
        Assert.Null(Bag.EquippedArtifact2);
    }

    [Fact]
    public async Task P305_A_ChargeRunsOncePerTickAcrossResumeAndReequip()
    {
        var sandals = await Equip(SandalsOfNature);
        var talisman = await Equip(TalismanOfForesight);
        await Resume();
        sandals = Bag.Artifact(SandalsOfNature)!;
        talisman = Bag.Artifact(TalismanOfForesight)!;
        await Act(HeroIntent.UnequipArtifact(sandals.ItemId));
        await Act(HeroIntent.Equip(sandals.ItemId));
        sandals = Bag.Artifact(SandalsOfNature)!;
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.ArtifactRecharge, 8);
        float before = talisman.PartialCharge;
        await Act(HeroIntent.Wait());
        Assert.Equal((2, 2), (sandals.CurCharges, talisman.CurCharges));
        Assert.Equal(before + .067f, talisman.PartialCharge, 5);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.MagicImmune, 3);
        await Act(HeroIntent.Wait());
        Assert.Equal((2, 2), (sandals.CurCharges, talisman.CurCharges));
        Assert.Equal(before + .067f, talisman.PartialCharge, 5);
    }

    [Fact]
    public async Task P305_A_ToolkitWarmupEnergyAndPersistentBrew()
    {
        var kit = await Equip(AlchemistsToolkit);
        Assert.Equal(100, kit.Artifact!.Timer);
        Hero.AlchemyEnergy = 55;
        float now = Time;
        await Use(kit, ArtifactAction.Brew);
        await Use(kit, ArtifactAction.Energize, option: 2);
        Assert.Equal((0, 55, 0, now), (kit.Level, Hero.AlchemyEnergy, Hero.ToolkitId, Time));
        await Use(kit, ArtifactAction.Energize, option: 1);
        await Use(kit, ArtifactAction.Energize, option: 8);
        Assert.Equal((9, 1, now), (kit.Level, Hero.AlchemyEnergy, Time));
        await Act(HeroIntent.Wait());
        Assert.Equal(0, kit.Artifact.Timer);
        await Act(HeroIntent.UseItem(Give(PotionExperience).ItemId));
        Assert.Equal(11, kit.CurCharges);
        await Use(kit, ArtifactAction.Brew);
        await Resume();
        now = Time;
        await Act(HeroIntent.Wait());
        await Act(HeroIntent.UnequipArtifact(kit.ItemId));
        Assert.Equal((kit.ItemId, 1, now), (Hero.ToolkitId, Hero.AlchemyEnergy, Time));
        await Use(kit, ArtifactAction.CloseBrew);
        Assert.Equal(0, Hero.ToolkitId);
        await Act(HeroIntent.UnequipArtifact(kit.ItemId));
        await Act(HeroIntent.Equip(kit.ItemId));
        Assert.Equal(100, Bag.Artifact(AlchemistsToolkit)!.Artifact!.Timer);
    }

    [Theory]
    [InlineData(ChaliceOfBlood, "蓄血圣杯", true)]
    [InlineData(SkeletonKey, "骷髅钥匙", true)]
    [InlineData(RosePetal, "干枯花瓣", false)]
    [InlineData(HourglassSandBag, "一包魔力流沙", false)]
    public async Task P305_TextNamesMatchTheItemAndEquipmentLog(string id, string name, bool equip)
    {
        Assert.Equal(name, ItemCatalog.Get(id).NameZh);
        if (!equip) return;
        await Equip(id);
        Assert.Contains(Dungeon.CaptureLogs(), line => line.Contains("装备了") && line.Contains(name));
    }

    [Theory]
    [InlineData(RosePetal, -1, false, -1, "RoseMissing", "你没有玫瑰来添加这片花瓣。")]
    [InlineData(RosePetal, 0, false, 1, "RoseStronger", "你将花瓣放在了玫瑰上。")]
    [InlineData(RosePetal, 0, true, 1, "RoseStronger", "你将花瓣放在了玫瑰上。")]
    [InlineData(RosePetal, 9, false, 10, "RoseMax", "玫瑰再一次完整了！")]
    [InlineData(RosePetal, 10, false, 10, "RoseFull", "你的玫瑰已经放不下这片花瓣了，所以你无视了它。")]
    [InlineData(HourglassSandBag, -1, false, -1, "HourglassMissing", "你没有沙漏来存放这些沙子。")]
    [InlineData(HourglassSandBag, 4, true, 4, "HourglassMissing", "你没有沙漏来存放这些沙子。")]
    [InlineData(HourglassSandBag, 0, false, 1, "HourglassStronger", "你将沙子填入到你的沙漏中。")]
    [InlineData(HourglassSandBag, 4, false, 5, "HourglassMax", "你的沙漏填满了魔法沙子！")]
    [InlineData(HourglassSandBag, 5, false, 5, "HourglassMax", "你的沙漏填满了魔法沙子！")]
    public async Task P305_TextMaterialResultOnceAcrossSaveAndRestart(string id, int level, bool cursed,
        int expected, string action, string message)
    {
        string owner = id == RosePetal ? DriedRose : TimekeepersHourglass;
        ItemInstance? parent = null;
        if (level >= 0)
        {
            parent = ItemInstance.Create(Dungeon.AllocateItemId(Run), owner, 1, level, true, cursed);
            Assert.True(Bag.TryCollect(parent));
        }
        var material = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 1, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(material, Hero.Cell));
        float before = Time;
        bool taken = level >= 0 && (id == RosePetal || !cursed);
        var pick = HeroIntent.PickUp(Hero.Cell, material.ItemId);
        await Act(pick);
        Assert.Equal(taken ? before + 1 : before, Time);
        Assert.Equal(expected, parent?.Level ?? -1);
        Assert.Equal(!taken, Floor.Items.Any(i => i.ItemId == material.ItemId));
        Assert.Null(Bag.FindOwnedAnywhere(material.ItemId));
        Assert.Single(Dungeon.CaptureLogs(), line => line == message);
        var saved = Assert.Single(Dungeon.CaptureMessages(), m => m?.Action.ToString() == action);
        if (taken) await Act(pick);
        await Resume();
        Assert.Equal(parent?.ItemId, Bag.FindFirstInBackpackByDefinition(owner)?.ItemId);
        Assert.Equal(expected, Bag.FindFirstInBackpackByDefinition(owner)?.Level ?? -1);
        Assert.Equal(!taken, Floor.Items.Any(i => i.ItemId == material.ItemId));
        Assert.Single(Dungeon.CaptureMessages(), m => m == saved);
        Assert.Single(Dungeon.CaptureLogs(), line => line == message);
        await StartHero("warrior");
        Assert.DoesNotContain(message, Dungeon.CaptureLogs());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Ankh)]
    [InlineData(BlessedAnkh)]
    public async Task P305_TextChaliceDeathOnlyWhenResurrectionIsUnavailable(string? ankh)
    {
        var cup = await Equip(ChaliceOfBlood, 9);
        if (ankh != null) Give(ankh);
        Hero.Hp = 1;
        await Use(cup, ArtifactAction.Prick, option: 1);
        Assert.Equal(9, cup.Level);
        Assert.Equal(ankh == null, Dungeon.IsGameOver);
        Assert.Equal(ankh == Ankh, Hero.PendingResurrection);
        Assert.Single(Dungeon.CaptureMessages(), m => m?.Action == AdventureAction.ChalicePrick);
        Assert.Equal(ankh == null ? "圣杯将你的生命精华吸噬殆尽了..." : null, Dungeon.DeathCauseZh);
        Assert.Equal(ankh == null ? 1 : 0, Dungeon.CaptureMessages().Count(m => m?.Action.ToString() == "ChaliceDeath"));
    }

    [Fact]
    public async Task P305_AB_ChaliceConfirmationImmunityAndDeath()
    {
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        var cup = await Equip(ChaliceOfBlood);
        Assert.Equal((3, 7), ArtifactRules.PrickRange(0));
        Assert.Equal((206, 290), ArtifactRules.PrickRange(9));
        int hp = Hero.Hp;
        float now = Time;
        await Use(cup, ArtifactAction.Prick);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Invulnerability, 2);
        await Use(cup, ArtifactAction.Prick, option: 1);
        Assert.Equal((0, hp, now), (cup.Level, Hero.Hp, Time));
        BuffRules.RemoveBuff(Hero.Buffs, BuffKind.Invulnerability);
        await Use(cup, ArtifactAction.Prick, option: 1);
        Assert.Equal(1, cup.Level);
        var prick = Assert.Single(snapshot!.Feedback, f => f.HeroDamage != null);
        Assert.Equal(DungeonDamageSource.Magic, prick.DamageSource);
        Assert.Equal(now + 1, Time);
        Assert.Equal(8.003f, ArtifactRules.RegenerationDelay(Bag, false), 3);
        cup.Cursed = true;
        Assert.Equal(15, ArtifactRules.RegenerationDelay(Bag, false));
        Assert.Equal(10, ArtifactRules.RegenerationDelay(Bag, true));
        cup.Cursed = false;
        for (int i = 1; i < 9; i++) ArtifactRules.Upgrade(cup);
        await Resume();
        Hero.Hp = 1;
        await Use(cup, ArtifactAction.Prick, option: 1);
        Assert.False(Hero.IsAlive);
        Assert.Equal(9, Bag.Artifact(ChaliceOfBlood)!.Level);
    }

    [Fact]
    public async Task P305_AB_HornFoodThresholdExperienceAndMeals()
    {
        var horn = await Equip(HornOfPlenty);
        float now = Time;
        var fruit = Give(Blandfruit);
        await Use(horn, ArtifactAction.Eat);
        await Use(horn, ArtifactAction.Store, fruit.ItemId);
        Assert.Equal((now, 0, 1), (Time, horn.Level, fruit.Quantity));
        await Use(horn, ArtifactAction.Store, Give(SmallRation).ItemId);
        Assert.Equal((now + 3, 0, 150), (Time, horn.Level, horn.Artifact!.Exp));
        await Resume();
        horn = Bag.Artifact(HornOfPlenty)!;
        await Use(horn, ArtifactAction.Store, Give(SmallRation).ItemId);
        Assert.Equal((1, 0), (horn.Level, horn.Artifact!.Exp));
        await Use(horn, ArtifactAction.Store, Give(Pasty).ItemId);
        await Use(horn, ArtifactAction.Store, Give(MeatPie).ItemId);
        Assert.Equal((7, 8, 0), (horn.Level, horn.MaxCharges, horn.CurCharges));
        await Act(HeroIntent.UseItem(Give(PotionExperience).ItemId));
        Assert.Equal((5, .625f), (horn.CurCharges, horn.PartialCharge));
        Hero.Hunger.Level = 300;
        await Use(horn, ArtifactAction.Snack);
        Assert.Equal(4, horn.CurCharges);
        Assert.InRange(Hero.Hunger.Level, 210, 220);
        await Use(horn, ArtifactAction.Eat);
        Assert.Equal(2, horn.CurCharges);
        Assert.InRange(Hero.Hunger.Level, 30, 50);
    }

    [Fact]
    public async Task P305_AB_SandalsDistinctSeedThresholdsAndTrample()
    {
        var sandals = await Equip(SandalsOfNature);
        int next = Hero.Cell + 1;
        Floor.SetTerrain(next, TerrainType.HighGrass);
        await Act(HeroIntent.MoveTo(next));
        Assert.Equal(.5f, sandals.PartialCharge);
        for (int level = 0; level < 3; level++)
        {
            int threshold = 3 + 2 * level;
            var seed = Give(SeedRotberry, 2);
            await Use(sandals, ArtifactAction.Feed, seed.ItemId);
            float now = Time;
            await Use(sandals, ArtifactAction.Feed, seed.ItemId);
            Assert.Equal(now, Time);
            Assert.Equal(1, Bag.FindInBackpack(seed.ItemId)!.Quantity);
            await Resume();
            sandals = Bag.Artifact(SandalsOfNature)!;
            Assert.Equal(ArtifactRules.SeedBit(SeedRotberry), sandals.Artifact!.FedSeeds);
            foreach (string id in ItemCatalog.AllSeedIds.Where(s => s != SeedRotberry).Take(threshold - 1))
            {
                Assert.Equal(level, sandals.Level);
                await Use(sandals, ArtifactAction.Feed, Give(id).ItemId);
            }
            Assert.Equal((level + 1, 0), (sandals.Level, sandals.Artifact!.FedSeeds));
            await Act(HeroIntent.Drop(seed.ItemId));
        }
    }

    [Theory]
    [InlineData(SeedRotberry, 8)]
    [InlineData(SeedBlindweed, 12)]
    [InlineData(SeedFadeleaf, 12)]
    [InlineData(SeedMageroyal, 12)]
    [InlineData(SeedEarthroot, 40)]
    [InlineData(SeedStarflower, 40)]
    [InlineData(SeedSungrass, 80)]
    [InlineData(SeedFirebloom, 20)]
    [InlineData(SeedIcecap, 20)]
    [InlineData(SeedSorrowmoss, 20)]
    [InlineData(SeedStormvine, 20)]
    [InlineData(SeedSwiftthistle, 20)]
    public async Task P305_AB_SandalsRootCostRangeAndSeedAfterResume(string seed, int cost)
    {
        var sandals = await Equip(SandalsOfNature);
        await Use(sandals, ArtifactAction.Feed, Give(seed).ItemId);
        await Resume();
        sandals = Bag.Artifact(SandalsOfNature)!;
        Assert.Equal(seed, sandals.Artifact!.Seed);
        float before = Time;
        sandals.CurCharges = cost - 1;
        await Use(sandals, ArtifactAction.Root, cell: Hero.Cell);
        Assert.Equal(before, Time);
        sandals.CurCharges = cost;
        await Use(sandals, ArtifactAction.Root, cell: Hero.Cell + 4);
        Assert.Equal(before, Time);
        await Use(sandals, ArtifactAction.Root, cell: Hero.Cell);
        Assert.Equal(0, sandals.CurCharges);
        await Resume();
        Assert.Equal(0, Bag.Artifact(SandalsOfNature)!.CurCharges);
    }

    [Fact]
    public async Task P305_B_CursedHourglassRollsOnSecondSearchTickAndNotPerCommand()
    {
        var glass = await Equip(TimekeepersHourglass);
        glass.Cursed = true;
        foreach (var mob in Floor.Mobs.Values)
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 20);
        var random = _arch.Context.GetModel<RandomModel>()!;
        for (int i = 0; i < 1000; i++)
        {
            var state = random.CaptureForSave(Run);
            if (random.NextInt(Run, 10) == 0 || random.NextInt(Run, 10) != 0 || random.NextInt(Run, 10) == 0)
                continue;
            random.RestoreForRun(Run, state);
            float now = Time;
            await Act(HeroIntent.Search());
            Assert.Equal(now + 3, Time);
            return;
        }
        Assert.Fail("Missing hourglass delay sequence.");
    }

    [Fact]
    public async Task P305_AB_SandBagNeedsUncursedHourglassAndStopsAtCap()
    {
        int cell = Hero.Cell;
        var sand = ItemInstance.Create(Dungeon.AllocateItemId(Run), HourglassSandBag, 1, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(sand, cell));
        await Act(HeroIntent.MoveTo(cell));
        Assert.Contains(Floor.Items, i => i.ItemId == sand.ItemId);
        var glass = await Equip(TimekeepersHourglass, 4);
        glass.Cursed = true;
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal(4, glass.Level);
        Assert.Contains(Floor.Items, i => i.ItemId == sand.ItemId);
        glass.Cursed = false;
        await Act(HeroIntent.MoveTo(cell));
        Assert.Equal((5, 10, 9), (glass.Level, glass.MaxCharges, glass.CurCharges));
        await Resume();
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == sand.ItemId);
        Assert.Equal(5, Bag.Artifact(TimekeepersHourglass)!.Level);
    }

    [Fact]
    public async Task TransmutationKeepsOneIdentityAndExcludesUncollectedArtifactsOnAnotherFloor()
    {
        var glass = await Equip(TimekeepersHourglass, 3);
        glass.Cursed = true;
        await Act(HeroIntent.BindQuickSlot(2, glass.ItemId));
        foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Artifact &&
                     d.Id is not (TimekeepersHourglass or UnstableSpellbook or CloakOfShadows or HolyTome)))
        {
            var ground = ItemInstance.Create(Dungeon.AllocateItemId(Run), def.Id, 1, 0, true, false);
            Floor.Items.Add(GroundItemState.FromItemInstance(ground, Hero.Cell));
        }
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, glass.ItemId));
        Assert.Null(Bag.FindOwnedAnywhere(glass.ItemId));
        var book = Bag.Artifact(UnstableSpellbook)!;
        Assert.Equal((6, 2, 5, true, true), (book.Level, book.CurCharges, book.MaxCharges, book.Cursed, book.CursedKnown));
        Assert.True(SpellbookRules.ValidPages(book.Artifact!.Pages, 6));
        Assert.Equal(2, Bag.QuickSlots.FindSlotForItem(book.ItemId));
        await Resume();
        Assert.False(Bag.TryCollect(ItemInstance.Create(Dungeon.AllocateItemId(Run), TimekeepersHourglass, 1, 0, true, false)));
        var scroll = Give(ScrollTransmutation);
        await Act(HeroIntent.UseItem(scroll.ItemId, book.ItemId));
        Assert.NotNull(Bag.FindInBackpack(scroll.ItemId));
        await Act(HeroIntent.UseItem(Give(ScrollRemoveCurse).ItemId, book.ItemId));
        await Act(HeroIntent.UseItem(scroll.ItemId, book.ItemId));
        Assert.Empty(Bag.EquippedArtifacts);
        var ring = Assert.Single(Bag.EnumerateAllOwned(), i => i.Definition.Category == ItemCategory.Ring);
        Assert.Equal((1, false, true), (ring.Level, ring.Cursed, ring.CursedKnown));
        Assert.Equal(-1, Bag.QuickSlots.FindSlotForItem(book.ItemId));
        await Resume();
        Assert.Equal(2, Bag.ArtifactIds.Count);
        Assert.NotNull(Bag.FindInBackpack(ring.ItemId));
    }

    [Theory]
    [InlineData(HolyTome)]
    [InlineData(CloakOfShadows)]
    public async Task TransmutationRejectsClassArtifactsWithoutSpendingScroll(string id)
    {
        var item = await Equip(id);
        var scroll = Give(ScrollTransmutation);
        Bag.MarkTypeIdentified(ScrollTransmutation);
        float now = Time;
        await Act(HeroIntent.UseItem(scroll.ItemId, item.ItemId));
        Assert.Equal(now, Time);
        Assert.Same(scroll, Bag.FindInBackpack(scroll.ItemId));
        Assert.Same(item, Bag.Artifact(id));
    }

    [Theory]
    [InlineData(SandalsOfNature, 2, 0, 32, 256, 9)]
    [InlineData(SandalsOfNature, 3, 0, 48, 256, 14)]
    [InlineData(HornOfPlenty, 6, 8, 192, 240, 15)]
    [InlineData(ChaliceOfBlood, 7, 0, 240, 240, 15)]
    [InlineData(DriedRose, 5, 100, 80, 256, 14)]
    public async Task SpriteReflectsInstanceForBagEquipmentShortcutsAndGround(string id, int level, int charges, int x, int y, int height)
    {
        var item = await Equip(id, level);
        item.CurCharges = charges;
        await Act(HeroIntent.BindQuickSlot(2, item.ItemId));
        await Resume();
        var view = Dungeon.BuildViewSnapshot();
        var sprite = view.Hero.EquippedArtifact1!.SpriteRect;
        Assert.Equal((x, y, height), (sprite.X, sprite.Y, sprite.Height));
        Assert.Equal(sprite, view.Hero.QuickSlots[2].SpriteRect);
        await Act(HeroIntent.UnequipArtifact(item.ItemId));
        Assert.Equal(sprite, Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == item.ItemId).SpriteRect);
        await Act(HeroIntent.Drop(item.ItemId));
        Assert.Equal(sprite, Dungeon.BuildViewSnapshot().KnownItems.Single(i => i.ItemId == item.ItemId).SpriteRect);
    }

    [Fact]
    public async Task P305_B_CorruptArtifactDataCannotEnterTheRun()
    {
        await Equip(HornOfPlenty);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var json = await File.ReadAllTextAsync(path);
        void Reject(Action<JsonNode> tamper)
        {
            var root = JsonNode.Parse(json)!;
            tamper(root["dungeon"]!["hero"]!["equippedArtifact1"]!);
            Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        }
        Reject(item => item["level"] = 11);
        Reject(item => item["curCharges"] = 6);
        Reject(item => item["curChargeKnown"] = false);
        Reject(item => item["artifact"] = null);
        Reject(item => item["artifact"]!["exp"] = 300);
        Reject(item => item["artifact"]!["active"] = true);
        Reject(item => item["artifact"]!["pages"] = "");
        Reject(item => item["artifact"]!["timer"] = 1);
        Reject(item => item["artifact"]!["seed"] = SeedSungrass);
        var root = JsonNode.Parse(json)!;
        var hero = root["dungeon"]!["hero"]!;
        hero["artifactIds"]![DriedRose] = Bag.Artifact(HornOfPlenty)!.ItemId;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
        hero["artifactIds"]![DriedRose] = Hero.EquippedWeapon!.ItemId;
        Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success);
    }
}
