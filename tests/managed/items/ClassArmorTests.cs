using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.world.items.ArmorAbility;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ClassArmorTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    private async Task Crown(ArmorAbility ability = Shockwave)
    {
        var crown = Give(KingsCrown);
        var id = Armor.ItemId;
        await Act(HeroIntent.WearCrown(crown.ItemId, id, ability));
        Assert.Null(Bag.FindInBackpack(crown.ItemId));
        Assert.Equal(id, Armor.ItemId);
        Assert.Equal(ability, Hero.ArmorAbility);
        Assert.False(Bag.TryCollect(crown));
    }

    [Fact]
    public void AllClassAndTierCombinationsMatchThePinnedJavaUpgrade()
    {
        var result = new StringBuilder();
        string[] classes = ["warrior", "mage", "rogue", "huntress", "duelist", "cleric"];
        string[] bases = [ArmorCloth, ArmorLeather, ArmorMail, ArmorScale, ArmorPlate];
        foreach (string heroClass in classes)
        foreach (string id in bases)
        foreach (bool known in new[] { false, true })
        {
            var hero = new HeroState { ActorId = new(1), HeroClassId = heroClass, NameZh = heroClass };
            var bag = hero.Belongings;
            var choices = ClassArmorRules.Choices(heroClass);
            var armor = ItemInstance.Create(1, id, 1, ItemCatalog.Get(id).Tier - 1, known, !known);
            var glyph = armor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
            var seal = armor.Seal = heroClass == "warrior" ? new SealLink(2, 0) : null;
            armor.Augment = EquipmentAugment.Defense;
            Assert.True(bag.TryCollect(armor));
            Assert.True(bag.TryEquipFromBackpack(1, out _, out _));
            armor.CursedKnown = known;
            Assert.True(bag.TryCollect(ItemInstance.Create(3, KingsCrown, 1, 0, true, false)));
            var rng = new JavaRandomStream(123);
            var before = rng.Capture();
            Assert.True(hero.TryChooseArmorAbility(1, 3, choices[0].Ability, rng));
            Assert.Equal(before, rng.Capture());
            Assert.Equal((EquipmentAugment.Defense, glyph, seal, !known, true, known, 50f),
                (armor.Augment, armor.Glyph, armor.Seal, armor.Cursed, armor.CursedKnown, armor.Identified,
                    armor.ClassArmor!.Value.Charge));
            var names = string.Join(",", choices.Select(c => c.Ability));
            result.Append($"{armor.DefinitionId}/{names}/{armor.Definition.Tier}/{hero.ArmorTier}/" +
                $"{armor.Level}/{hero.ArmorStrReq}/{hero.ArmorDrMin}/{hero.ArmorDrMax}/{(known ? 1 : 0)}\n");
        }
        Assert.Equal("56FF3C4BC5CC239A6EB43108E2219657362245087A9A69520C6F4ED0A512B0EC",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString()))));
    }

    [Theory]
    [InlineData("warrior", WarriorArmor, HeroicLeap, Shockwave, Endure)]
    [InlineData("mage", MageArmor, ElementalBlast, WildMagic, WarpBeacon)]
    [InlineData("rogue", RogueArmor, SmokeBomb, DeathMark, ShadowClone)]
    [InlineData("huntress", HuntressArmor, SpectralBlades, NaturesPower, SpiritHawk)]
    [InlineData("duelist", DuelistArmor, Challenge, ElementalStrike, Feint)]
    [InlineData("cleric", ClericArmor, AscendedForm, Trinity, PowerOfMany)]
    public async Task CrownKeepsStatsAndClassChoicesThroughSave(string heroClass, string expected,
        ArmorAbility first, ArmorAbility second, ArmorAbility third)
    {
        if (heroClass != "warrior") await StartHero(heroClass);
        var crown = Give(KingsCrown);
        var armor = Armor;
        var id = armor.ItemId;
        var seal = armor.Seal;
        armor.Level = 3;
        armor.Augment = EquipmentAugment.Defense;
        armor.Glyph = new(ArmorGlyphRules.Thorns, GlyphGrade.Rare);
        var stats = (Hero.ArmorDrMin, Hero.ArmorDrMax, Hero.ArmorStrReq, Hero.ShieldLimit);
        var snap = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(new[] { first, second, third }, snap.ArmorAbilityChoices.Select(c => c.Ability));
        Assert.False(crown.CanUpgrade);
        var time = Time;
        await Act(HeroIntent.WearCrown(crown.ItemId, id, second));
        Assert.Equal(time + 1, Time);
        Assert.Null(Bag.FindInBackpack(crown.ItemId));
        Assert.Equal(expected, Armor.DefinitionId);
        Assert.Equal(50.2f, Armor.ClassArmor!.Value.Charge, 3);
        await Resume();
        Assert.Equal(id, Armor.ItemId);
        Assert.Equal(expected, Armor.DefinitionId);
        Assert.Equal(second, Hero.ArmorAbility);
        Assert.Equal((3, EquipmentAugment.Defense, seal, armor.Glyph), (Armor.Level, Armor.Augment, Armor.Seal, Armor.Glyph));
        Assert.Equal(stats, (Hero.ArmorDrMin, Hero.ArmorDrMax, Hero.ArmorStrReq, Hero.ShieldLimit));
        snap = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(6, snap.ArmorTier);
        Assert.Equal(1, snap.EquippedArmor!.EquipmentStats!.Tier);
        Assert.Equal(Armor.ClassArmor, snap.EquippedArmor.ClassArmor);
        Assert.Equal(second, snap.ArmorAbility);
        Assert.Empty(snap.ArmorAbilityChoices);
        Assert.Contains("50%", snap.EquippedArmor.StatSummaryZh);
        var charge = Armor.ClassArmor.Value.Charge;
        await Act(HeroIntent.Wait());
        Assert.Equal(charge + 0.2f, Armor.ClassArmor.Value.Charge, 4);
    }

    [Fact]
    public async Task CrownRequiresAnExplicitChoiceAndCurrentArmor()
    {
        var crown = Give(KingsCrown);
        var id = Armor.ItemId;
        var other = Give(ArmorScale);
        var time = Time;
        await Act(new(HeroIntentKind.WearCrown, ItemId: crown.ItemId, TargetItemId: id));
        await Act(HeroIntent.WearCrown(crown.ItemId, id, PowerOfMany));
        await Act(HeroIntent.WearCrown(crown.ItemId, other.ItemId, Shockwave));
        await Act(HeroIntent.WearCrown(other.ItemId, id, Shockwave));
        await Act(HeroIntent.ChooseArmorAbility(id, Shockwave));
        Assert.Null(Hero.ArmorAbility);
        Assert.Null(Armor.ClassArmor);
        Assert.Equal(time, Time);
        Assert.Same(crown, Bag.FindInBackpack(crown.ItemId));
        await Act(HeroIntent.UnequipArmor());
        time = Time;
        await Act(HeroIntent.WearCrownRandomly(crown.ItemId, id));
        Assert.Equal(time, Time);
        Assert.Same(crown, Bag.FindInBackpack(crown.ItemId));
        await Act(HeroIntent.Equip(other.ItemId));
        await Act(HeroIntent.WearCrownRandomly(crown.ItemId, other.ItemId));
        var selected = Hero.ArmorAbility;
        Assert.Contains(selected, new ArmorAbility?[] { HeroicLeap, Shockwave, Endure });
        Assert.Equal(4, Armor.ClassArmor!.Value.Tier);
        time = Time;
        await Act(HeroIntent.WearCrownRandomly(crown.ItemId, other.ItemId));
        await Act(HeroIntent.ChooseArmorAbility(other.ItemId, Endure));
        Assert.Equal(time, Time);
        Assert.Equal(selected, Hero.ArmorAbility);
    }

    [Fact]
    public async Task DirectlyObtainedArmorAllowsOneChoiceWithoutCrown()
    {
        var armor = Give(WarriorArmor);
        Assert.Equal(new ClassArmorState(5, 0), armor.ClassArmor);
        await Act(HeroIntent.ChooseArmorAbility(armor.ItemId, HeroicLeap));
        Assert.Null(Hero.ArmorAbility);
        await Act(HeroIntent.Equip(armor.ItemId));
        Assert.Equal(3, Dungeon.BuildViewSnapshot().Hero.ArmorAbilityChoices.Length);
        var time = Time;
        await Act(HeroIntent.ChooseArmorAbility(armor.ItemId, Endure));
        Assert.Equal(time + 1, Time);
        await Act(HeroIntent.ChooseArmorAbility(armor.ItemId, HeroicLeap));
        Assert.Equal(time + 1, Time);
        await Resume();
        Assert.Equal(Endure, Hero.ArmorAbility);
        Assert.True(Armor.ClassArmor!.Value.Charge < 1);
    }

    [Theory]
    [InlineData(ArmorCloth, 1)]
    [InlineData(ArmorLeather, 2)]
    [InlineData(ArmorMail, 3)]
    [InlineData(ArmorScale, 4)]
    [InlineData(ArmorPlate, 5)]
    public async Task DonationPreservesChargeAndAddsOnlyTheReceiversSealLevel(string definition, int tier)
    {
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, Armor.ItemId));
        await Crown();
        var receiver = Armor;
        var seal = receiver.Seal;
        Assert.Equal(1, seal!.Level);
        receiver.Glyph = new(ArmorGlyphRules.Viscosity, GlyphGrade.Common);
        var donor = Give(definition);
        donor.Level = 2;
        donor.Augment = EquipmentAugment.Evasion;
        donor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
        donor.Cursed = true;
        donor.CursedKnown = donor.Identified = false;
        var charge = receiver.ClassArmor!.Value.Charge;
        var time = Time;
        await Act(HeroIntent.TransferArmor(receiver.ItemId, donor.ItemId));
        Assert.Equal(time + 1, Time);
        Assert.Equal(charge + 0.2f, receiver.ClassArmor.Value.Charge, 4);
        Assert.Null(Bag.FindOwnedAnywhere(donor.ItemId));
        Assert.False(Bag.TryCollect(donor));
        Assert.Equal((tier, 3, seal, donor.Glyph, donor.Augment), (receiver.Definition.Tier, receiver.Level,
            receiver.Seal, receiver.Glyph, receiver.Augment));
        Assert.True(receiver.CursedKnown && receiver.Cursed);
        Assert.False(receiver.Identified);
        Assert.Equal(3 + tier * 2, Hero.ShieldLimit);
        Assert.Equal(EquipmentRules.ComputeStrReq(tier, 3), Hero.ArmorStrReq);
        Assert.Equal(EquipmentRules.ComputeArmorDrMax(donor.Definition, 3, donor.Augment), Hero.ArmorDrMax);
        await Act(HeroIntent.TransferArmor(receiver.ItemId, donor.ItemId));
        await Act(HeroIntent.UnequipArmor());
        Assert.Equal(time + 1, Time);
        await Resume();
        Assert.Equal(WarriorArmor, Armor.DefinitionId);
        Assert.Equal(tier, Armor.Definition.Tier);
        Assert.Equal(receiver.ClassArmor, Armor.ClassArmor);
        Assert.Equal(seal, Armor.Seal);
        Assert.Equal(3, Armor.Level);
        Assert.Equal(Shockwave, Hero.ArmorAbility);
        await Act(HeroIntent.Detach(Armor.ItemId));
        Assert.Equal(2, Armor.Level);
        Assert.Equal(1, Bag.FindInBackpack(seal.ItemId)!.Level);
    }

    [Theory]
    [InlineData(0, GlyphGrade.Common, false)]
    [InlineData(1, GlyphGrade.Common, true)]
    [InlineData(1, GlyphGrade.Rare, false)]
    [InlineData(2, GlyphGrade.Rare, true)]
    public async Task EmptyDonorGlyphUsesSealTransferRank(int rank, GlyphGrade grade, bool follows)
    {
        Hero.Level = 8;
        if (rank > 0) Hero.Warrior = Hero.Warrior with
            { Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.RunicTransference, rank) };
        var glyph = Armor.Glyph = new(grade == GlyphGrade.Common ? ArmorGlyphRules.Potential : ArmorGlyphRules.Thorns, grade);
        await Crown();
        await Act(HeroIntent.TransferArmor(Armor.ItemId, Give(ArmorMail).ItemId));
        Assert.Equal(follows ? glyph : null, Armor.Glyph);
    }

    [Fact]
    public async Task BackpackReceiverCanAbsorbEquippedSealedArmorWithNoFreeSlot()
    {
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, Armor.ItemId));
        var donor = Armor;
        donor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
        var receiver = Give(WarriorArmor);
        while (!Bag.IsBackpackFull) Give(Dagger);
        await Act(HeroIntent.TransferArmor(receiver.ItemId, donor.ItemId));
        Assert.Null(Hero.EquippedArmor);
        Assert.False(Bag.TryCollect(donor));
        Assert.True(Bag.IsBackpackFull);
        Assert.Equal(donor.Seal, receiver.Seal);
        Assert.Equal(donor.Glyph, receiver.Glyph);
        Assert.Equal(1, receiver.Level);
        Assert.Equal(new ClassArmorState(1, 0), receiver.ClassArmor);
        await Resume();
        Assert.Null(Hero.EquippedArmor);
        await Act(HeroIntent.Equip(receiver.ItemId));
        Assert.Equal(1, Armor.Level);
        Assert.Equal(donor.Seal, Armor.Seal);
        Assert.Equal(5, Hero.ShieldLimit);
    }

    [Fact]
    public async Task TransferRequiresDistinctOwnedArmorAndNeverSilentlyDiscardsASecondSeal()
    {
        await Crown();
        var other = Give(ArmorPlate);
        var time = Time;
        var before = Armor.ClassArmor;
        await Act(HeroIntent.TransferArmor(other.ItemId, Armor.ItemId));
        await Act(HeroIntent.TransferArmor(Armor.ItemId, Armor.ItemId));
        await Act(HeroIntent.TransferArmor(Armor.ItemId, Give(Dagger).ItemId));
        await Act(HeroIntent.TransferArmor(Armor.ItemId, int.MaxValue));
        other.Seal = new(Dungeon.AllocateItemId(Run), 0);
        await Act(HeroIntent.TransferArmor(Armor.ItemId, other.ItemId));
        Assert.Equal(time, Time);
        Assert.Equal(before, Armor.ClassArmor);
        Assert.Same(other, Bag.FindInBackpack(other.ItemId));
        Assert.NotEqual(other.Seal, Armor.Seal);
    }

    [Fact]
    public async Task CrownExposesBindingWithoutRevealingLevelOrLiftingCurse()
    {
        var donor = Give(ArmorLeather);
        donor.Level = 2;
        donor.Identified = donor.CursedKnown = false;
        donor.Cursed = true;
        donor.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
        await Act(HeroIntent.Equip(donor.ItemId));
        await Crown(Endure);
        await Resume();
        Assert.False(Armor.Identified);
        Assert.True(Armor.Cursed && Armor.CursedKnown);
        Assert.Equal(2, Armor.Level);
        Assert.Equal(2, Armor.Definition.Tier);
        var snapshot = Dungeon.BuildViewSnapshot().Hero.EquippedArmor!;
        Assert.Equal(0, snapshot.Level);
        Assert.Equal(ArmorGlyphRules.Bulk, snapshot.Glyph!.Id);
        var time = Time;
        await Act(HeroIntent.Equip(Give(ArmorMail).ItemId));
        Assert.Equal(time, Time);
        Assert.Equal(WarriorArmor, Armor.DefinitionId);
        await Act(HeroIntent.UseItem(Give(ScrollIdentify).ItemId, Armor.ItemId));
        Assert.Equal(2, Dungeon.BuildViewSnapshot().Hero.EquippedArmor!.Level);
    }

    [Fact]
    public async Task RechargesOncePerTickOnlyWhenEquippedAndRegenerationIsEnabled()
    {
        await Crown();
        var id = Armor.ItemId;
        float Charge() => Bag.FindOwnedAnywhere(id)!.ClassArmor!.Value.Charge;
        Floor.IsLocked = true;
        var start = Charge();
        await Act(HeroIntent.Wait());
        Assert.Equal(start, Charge());
        Floor.IsLocked = false;
        await Act(HeroIntent.Equip(Give(RingEnergy).ItemId));
        var before = Charge();
        await Act(HeroIntent.Wait());
        Assert.Equal(before + 0.2f * 1.175f, Charge(), 4);
        await Act(HeroIntent.UnequipArmor());
        var paused = Charge();
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.Equal(paused, Charge());
        Assert.Equal(Shockwave, Hero.ArmorAbility);
        await Act(HeroIntent.Equip(id));
        Assert.True(Charge() > paused);
        for (int n = 0; n < 300; n++) ClassArmorRules.Recharge(Bag, true);
        Assert.Equal(100, Charge());
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Equal(100, Charge());
    }

    [Fact]
    public async Task LooseArmorKeepsTierChargeAndSealWithoutChargingOnGround()
    {
        await Crown();
        await Act(HeroIntent.TransferArmor(Armor.ItemId, Give(ArmorMail).ItemId));
        var id = Armor.ItemId;
        var state = Armor.ClassArmor;
        var seal = Armor.Seal;
        Floor.SetTerrain(Hero.Cell + 1, TerrainType.Empty);
        await Act(HeroIntent.Throw(id, Hero.Cell + 1));
        Assert.Null(Hero.EquippedArmor);
        await Resume();
        var dropped = Assert.Single(Floor.Items, item => item.ItemId == id);
        Assert.Equal(state, dropped.ClassArmor);
        Assert.Equal(seal, dropped.Seal);
        Assert.Equal(Shockwave, Hero.ArmorAbility);
        var doc = await ReadSave();
        var ground = doc["dungeon"]!["floors"]![0]!["items"]!.AsArray().Single(n => (int)n!["itemId"]! == id)!;
        ground["classArmor"]!["tier"] = 6;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(state, Bag.FindInBackpack(id)!.ClassArmor);
        await Act(HeroIntent.Equip(id));
        Assert.Equal(3, Armor.Definition.Tier);
        Assert.Equal(seal, Armor.Seal);
        Assert.True(Armor.ClassArmor!.Value.Charge > state!.Value.Charge);
    }

    private async Task<JsonNode> ReadSave()
    {
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        return JsonNode.Parse(await File.ReadAllTextAsync(path))!;
    }

    [Fact]
    public async Task CodecRejectsForgedAbilitiesTiersAndChargeWhileKeepingOldSaves()
    {
        await Resume();
        var old = await ReadSave();
        var hero = old["dungeon"]!["hero"]!;
        Assert.Null(hero["armorAbility"]);
        Assert.Null(hero["equippedArmor"]!["classArmor"]);
        Assert.True(RunSaveCodec.DeserializeAndValidate(old.ToJsonString()).Success);
        hero["equippedArmor"]!["classArmor"] = new JsonObject { ["tier"] = 1, ["charge"] = 17.5 };
        Assert.False(RunSaveCodec.DeserializeAndValidate(old.ToJsonString()).Success);
        await Crown();
        await Resume();
        var doc = await ReadSave();
        void Reject(Action<JsonNode> corrupt)
        {
            var copy = doc.DeepClone();
            corrupt(copy["dungeon"]!["hero"]!);
            Assert.False(RunSaveCodec.DeserializeAndValidate(copy.ToJsonString()).Success);
        }
        Reject(h => h["armorAbility"] = (int)WildMagic);
        Reject(h => h["armorAbility"] = 999);
        Reject(h => h["equippedArmor"]!["classArmor"] = null);
        Reject(h => h["equippedArmor"]!["classArmor"]!["tier"] = 0);
        Reject(h => h["equippedArmor"]!["classArmor"]!["tier"] = 6);
        Reject(h => h["equippedArmor"]!["classArmor"]!["charge"] = -0.1);
        Reject(h => h["equippedArmor"]!["classArmor"]!["charge"] = 100.1);
        Reject(h => h["equippedArmor"]!["classArmor"]!.AsObject().Remove("charge"));
    }
}
