using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.world.items.EquipmentBonuses;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class EquipmentBonusTests : EquipmentCommandFixture
{
    private static ItemInstance Gear(string id, int level = 0, int itemId = 1) =>
        ItemInstance.Create(itemId, id, 1, level, true, false);

    [Fact]
    public void UpgradesAndNextDrawMatchJavaAcrossLevelsAndModifierStates()
    {
        var result = new StringBuilder();
        static int Bit(bool flag) => flag ? 1 : 0;
        foreach (string id in new[] { ArmorScale, Greataxe, ThrowingStone })
        for (int level = 0; level <= 12; level++)
        for (int effect = 0; effect < 4; effect++)
        foreach (bool hard in new[] { false, true })
        foreach (bool mastery in new[] { false, true })
        for (int sample = 0; sample < 8; sample++)
        {
            var bag = new HeroBelongingsState();
            var item = Gear(id, level);
            if (hard) Assert.True(TryHarden(item));
            if (mastery) Assert.True(TryApplyMastery(item));
            if (effect > 0)
            {
                if (id == ArmorScale)
                    item.Glyph = effect == 1 ? new(ArmorGlyphRules.Swiftness, GlyphGrade.Common)
                        : new(ArmorGlyphRules.Stench, GlyphGrade.Curse);
                else
                    item.Modifier = new(effect == 1 ? WeaponModifierRules.Chilling : WeaponModifierRules.Wayward);
            }
            item.Cursed = effect >= 2;
            if (effect == 3) Assert.True(TryInfuse(item, new JavaRandomStream(0)));
            Assert.True(bag.TryCollect(item));
            var rng = new JavaRandomStream(sample * 1234567L);
            bag.UpgradeEquipment(item, rng);
            int str = id == ThrowingStone
                ? EquipmentRules.ComputeMissileStrReq(item.Definition, item.EquipmentLevel)
                : EquipmentRules.ComputeStrReq(item.Definition, item.EquipmentLevel);
            result.Append($"{item.Level}/{item.EquipmentLevel}/{str}/{Bit(item.Bonuses.Hardened)}/" +
                $"{Bit(item.Bonuses.CurseInfused)}/{Bit(item.Glyph != null || item.Modifier != null)}/{Bit(item.Cursed)}/{rng.NextInt(1000)}\n");
        }
        var bow = Gear(SpiritBow);
        Assert.True(TryInfuse(bow, new JavaRandomStream(0)));
        for (int i = 1; i <= 30; i++)
        {
            var level = bow.EffectiveLevel(i);
            var (min, max) = SpiritBowRules.Damage(i, 0, bow.Bonuses.CurseInfused);
            result.Append($"{i}/{level}/{EquipmentRules.ComputeStrReq(bow.Definition, level)}/{min}/{max}\n");
        }
        Assert.Equal("00717D1BF7AAA332420DC35473D0F0CF17929A33FDABC18C0DF1844AC645363B",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString()))));
    }

    private static void AllBonuses(ItemInstance item)
    {
        Assert.True(TryHarden(item));
        Assert.True(TryApplyMastery(item));
        Assert.True(TryInfuse(item, new JavaRandomStream(702)));
    }

    [Theory]
    [InlineData(ArmorPlate, true, true, true)]
    [InlineData(Greataxe, true, true, true)]
    [InlineData(ThrowingStone, true, true, true)]
    [InlineData(SpiritBow, false, false, true)]
    [InlineData(Dart, false, true, false)]
    [InlineData(ChillingDart, false, true, false)]
    [InlineData(BrokenSeal, false, false, false)]
    [InlineData(Ration, false, false, false)]
    public void EligibilityAndRepeatedApplications(string id, bool hard, bool master, bool infuse)
    {
        var rng = new JavaRandomStream(123);
        var item = Gear(id);
        item.Identified = false;
        Assert.False(TryHarden(item));
        item.Identified = true;
        item.Cursed = true;
        Assert.False(TryHarden(item));
        item.Cursed = false;
        Assert.Equal(hard, TryHarden(item));
        Assert.False(TryHarden(item));
        Assert.Equal(master, TryApplyMastery(item));
        Assert.False(TryApplyMastery(item));
        Assert.Equal(infuse, TryInfuse(item, rng));
        Assert.Equal(new EquipmentBonuses(hard, infuse, master), item.Bonuses);
        Assert.Equal(infuse, item.Cursed);
        Assert.Equal(infuse ? 1 : 0, item.EquipmentLevel);
        if (DartRules.IsDart(id))
            Assert.Equal(EquipmentRules.ComputeMissileStrReq(ItemCatalog.Get(id), 0) - 2,
                EquipmentRules.ComputeMissileStrReq(item.Definition, 0));
        if (!infuse) Assert.Equal(new JavaRandomStream(123).NextLong(), rng.NextLong());
    }

    [Theory]
    [InlineData(ArmorPlate)]
    [InlineData(Sword)]
    [InlineData(ThrowingStone)]
    [InlineData(SpiritBow)]
    public void FirstInfusionPreservesAnExistingCurseAndSecondReplacesIt(string id)
    {
        var item = Gear(id);
        if (id == ArmorPlate) item.Glyph = new(ArmorGlyphRules.Stench, GlyphGrade.Curse);
        else item.Modifier = new(WeaponModifierRules.Wayward);
        string? Effect() => item.Glyph?.Id ?? item.Modifier?.Id;
        string? original = Effect();
        var rng = new JavaRandomStream(9602);
        Assert.True(TryInfuse(item, rng));
        Assert.Equal(original, Effect());
        Assert.Equal(new JavaRandomStream(9602).NextLong(), rng.NextLong());
        Assert.True(TryInfuse(item, rng));
        Assert.NotNull(Effect());
        Assert.NotEqual(original, Effect());
        Assert.Equal(1, item.EquipmentLevel);
        Assert.True(EquipmentRules.Cleanse(item));
        Assert.Null(Effect());
        Assert.False(item.Bonuses.CurseInfused);
        Assert.Equal(0, item.EquipmentLevel);
    }

    [Theory]
    [InlineData(Longsword, 5, 6, 8)]
    [InlineData(ArmorScale, 10, 12, 13)]
    [InlineData(ArmorScale, 11, 13, 15)]
    [InlineData(Kunai, 11, 13, 15)]
    public void InfusedUpgradePreviewUsesOnlyKnownLevels(string id, int level, int current, int next)
    {
        var item = Give(id);
        item.Level = level;
        Assert.True(TryInfuse(item, new JavaRandomStream(123)));
        item.CursedKnown = true;
        ItemSnapshot View() => Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == item.ItemId);
        var preview = View().UpgradePreview();
        Assert.Equal((current, next), (preview.Current, preview.Next));
        item.Identified = false;
        preview = View().UpgradePreview();
        Assert.Equal((0, 1), (preview.Current, preview.Next));
    }

    [Fact]
    public async Task UpgradeUnbindsInfusedWeaponThenCleanseRestoresRawLevel()
    {
        var weapon = Hero.EquippedWeapon!;
        weapon.Level = 4;
        AllBonuses(weapon);
        var id = weapon.ItemId;
        var backup = Give(Sword);
        var time = Time;
        await Act(HeroIntent.Equip(backup.ItemId));
        Assert.Equal(time, Time);
        Assert.Equal(id, Hero.EquippedWeapon!.ItemId);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, id));
        Assert.False(weapon.Cursed);
        Assert.True(weapon.Bonuses.Hardened && weapon.Bonuses.CurseInfused);
        Assert.Equal(5, weapon.Level);
        Assert.Equal(6, weapon.EquipmentLevel);
        Assert.Equal(7, Hero.WeaponMin);
        Assert.Equal(5, Hero.WeaponStrReq);
        Assert.Equal(10, EquipmentRules.ComputeStrReq(ItemCatalog.Get(weapon.DefinitionId), 0));
        await Resume();
        var view = Dungeon.BuildViewSnapshot().Hero.EquippedWeapon!;
        Assert.Equal(weapon.Bonuses, view.Bonuses);
        Assert.Equal(6, view.Level);
        Assert.False(view.Cursed);
        await Act(HeroIntent.UseItem(Give(ScrollRemoveCurse).ItemId, id));
        Assert.Equal(new EquipmentBonuses(true, false, true), Hero.EquippedWeapon!.Bonuses);
        Assert.Equal(6, Hero.WeaponMin);
        Assert.Equal(6, Hero.WeaponStrReq);
        Assert.Null(Hero.EquippedWeapon.Modifier);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CrownCopiesAllButAbsorptionKeepsOnlyReceiversHardening(bool receiverHard)
    {
        var armor = Hero.EquippedArmor!;
        if (receiverHard) AllBonuses(armor);
        else Assert.True(TryApplyMastery(armor));
        var before = armor.Bonuses;
        await Act(HeroIntent.WearCrown(Give(KingsCrown).ItemId, armor.ItemId, ArmorAbility.Shockwave));
        Assert.Equal(before, armor.Bonuses);
        Assert.NotNull(armor.ClassArmor);
        var preview = Dungeon.BuildViewSnapshot().Hero.EquippedArmor!.UpgradePreview();
        Assert.Equal(1, preview.Definition.Tier);
        var donor = Give(ArmorPlate);
        donor.Level = 6;
        if (!receiverHard) AllBonuses(donor);
        await Act(HeroIntent.TransferArmor(armor.ItemId, donor.ItemId));
        Assert.Null(Bag.FindInBackpack(donor.ItemId));
        await Resume();
        armor = Hero.EquippedArmor!;
        Assert.Equal(new EquipmentBonuses(receiverHard, !receiverHard, !receiverHard), armor.Bonuses);
        Assert.Equal(6, armor.Level);
        Assert.Equal(receiverHard ? 15 : 13, Hero.ArmorStrReq);
        Assert.Equal(receiverHard ? 40 : 50, Hero.ArmorDrMax);
        Assert.Equal(donor.Glyph, armor.Glyph);
    }

    [Fact]
    public void SealTakesTheGlyphAndOneRawLevelButNoEquipmentBonuses()
    {
        var armor = Gear(ArmorPlate, 6);
        armor.Seal = new(2, 1);
        AllBonuses(armor);
        var glyph = armor.Glyph;
        Assert.Equal(8, armor.EquipmentLevel);
        var seal = SealRules.Detach(armor, 2)!;
        Assert.Equal(1, seal.Level);
        Assert.Equal(glyph, seal.Glyph);
        Assert.Equal(default, seal.Bonuses);
        Assert.Equal(5, armor.Level);
        Assert.Equal(5, armor.EquipmentLevel);
        Assert.Equal(new EquipmentBonuses(true, false, true), armor.Bonuses);
        Assert.Null(armor.Glyph);
    }

    [Fact]
    public async Task BowUsesHeroLevelAndLosesOnlyItsInfusionWhenReEnchanted()
    {
        await StartHero("huntress");
        Hero.Level = 30;
        var bow = Bag.Backpack.Single(i => i.DefinitionId == SpiritBow);
        Assert.True(TryInfuse(bow, new JavaRandomStream(1)));
        await Resume();
        var view = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(x => x.CanShoot);
        Assert.Equal(8, view.Level);
        Assert.Equal(9, view.EquipmentStats!.Minimum);
        Assert.Equal(22, view.EquipmentStats.Maximum);
        Assert.Equal(0, Bag.FindInBackpack(bow.ItemId)!.Level);
        await Act(HeroIntent.UseItem(Give(StoneOfEnchantment).ItemId, bow.ItemId));
        view = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(x => x.CanShoot);
        Assert.False(view.Bonuses.CurseInfused);
        Assert.Equal(6, view.Level);
        Assert.Equal(18, view.EquipmentStats!.Maximum);
    }

    [Theory]
    [InlineData(Greataxe)]
    [InlineData(ThrowingStone)]
    public async Task TransmutationKeepsRawAndEffectiveStateAndRecomputesMastery(string id)
    {
        var item = id == ThrowingStone ? Bag.Backpack.Single(i => i.DefinitionId == id) : Give(id);
        item.Level = 6;
        int oldSet = item.MissileSetId;
        AllBonuses(item);
        int offset = item.Definition.StrengthOffset;
        Assert.Equal(id == Greataxe ? 0 : -2, offset);
        await Act(HeroIntent.UseItem(Give(ScrollTransmutation).ItemId, item.ItemId));
        Assert.NotEqual(id, item.DefinitionId);
        if (id == ThrowingStone) Assert.NotEqual(oldSet, item.MissileSetId);
        await Resume();
        var restored = Bag.FindInBackpack(item.ItemId)!;
        Assert.Equal(item.Bonuses, restored.Bonuses);
        Assert.Equal(item.Modifier, restored.Modifier);
        Assert.Equal(6, restored.Level);
        Assert.Equal(8, restored.EquipmentLevel);
        Assert.Equal(-2, restored.Definition.StrengthOffset);
    }

    private ItemInstance Stones => Bag.Backpack.Single(i => i.DefinitionId == ThrowingStone);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissileMergePrefersInfusedPieceAndDoesNotDoubleCountHeat(bool looseInfused)
    {
        var stack = Stones;
        Assert.True(Bag.TrySplitOrRemoveFromBackpack(stack.ItemId, 1, () => Dungeon.AllocateItemId(Run), out var loose));
        var infused = looseInfused ? loose! : stack;
        var plain = looseInfused ? stack : loose!;
        Assert.True(TryHarden(plain));
        plain.Modifier = new(WeaponModifierRules.Chilling);
        Assert.True(TryApplyMastery(infused));
        infused.Modifier = new(WeaponModifierRules.Explosive, 72);
        Assert.True(TryInfuse(infused, new JavaRandomStream(42)));
        Assert.True(Bag.TryCollect(loose!));
        Assert.Equal(new EquipmentBonuses(true, true, true), stack.Bonuses);
        Assert.True(stack.Cursed);
        Assert.Equal(new WeaponModifier(WeaponModifierRules.Explosive, 72), stack.Modifier);
        Assert.Equal(3, stack.Quantity);
        Assert.False(TryInfuse(loose!, new JavaRandomStream(0)));
    }

    [Fact]
    public async Task ReEnchantingCleansStaleInfusionButPreservesMasteryOnTheGround()
    {
        var stack = Stones;
        stack.Modifier = new(WeaponModifierRules.Wayward);
        AllBonuses(stack);
        await Act(HeroIntent.Throw(stack.ItemId, Target().Cell));
        var ground = Assert.Single(Floor.Items, i => i.MissileSetId == stack.ItemId);
        Assert.Equal(stack.Bonuses, ground.Bonuses);
        float wear = EquipmentRules.MissileWear(stack.Definition, 1, Bag, false);
        Assert.Equal(100 - wear, stack.Durability, 3);
        await Act(HeroIntent.UseItem(Give(StoneOfEnchantment).ItemId, stack.ItemId));
        Assert.False(stack.Bonuses.CurseInfused);
        Assert.Null(ground.Modifier);
        await Resume();
        var loose = Assert.Single(Floor.Items, i => i.MissileSetId == stack.ItemId);
        Assert.Equal(new EquipmentBonuses(true, false, true), loose.Bonuses);
        Floor.Items.Remove(loose);
        Assert.True(Bag.TryCollect(loose.ToItemInstance()));
        Assert.Equal(3, Stones.Quantity);
        Assert.Equal(stack.Modifier, Stones.Modifier);
        Assert.Equal(loose.Bonuses, Stones.Bonuses);
    }

    [Fact]
    public async Task GroundMergeCarriesTheIncomingBonusesThroughSave()
    {
        int id = Stones.ItemId;
        await Act(HeroIntent.Drop(id));
        AllBonuses(Stones);
        await Act(HeroIntent.Drop(id));
        await Resume();
        var merged = Assert.Single(Floor.Items, i => i.MissileSetId == id);
        Assert.Equal(2, merged.Quantity);
        Assert.Equal(Stones.Bonuses, merged.Bonuses);
        Assert.Equal(Stones.Modifier, merged.Modifier);
        Assert.Equal(1, merged.ToItemInstance().EquipmentLevel);
    }

    [Fact]
    public async Task UpgradeInvalidatesTheOldSetByRawLevelEvenWhenInfusionWouldMakeItHigher()
    {
        var stack = Stones;
        stack.Level = 5;
        AllBonuses(stack);
        await Act(HeroIntent.Drop(stack.ItemId));
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, stack.ItemId));
        await Resume();
        Assert.True(Stones.Cursed);
        Assert.Equal(8, Stones.EquipmentLevel);
        Assert.Equal(6, Bag.MissileUpgrades[stack.ItemId]);
        Assert.Equal(3, Stones.Quantity);
        var stale = Assert.Single(Floor.Items, i => i.MissileSetId == stack.ItemId).ToItemInstance();
        Assert.Equal(6, stale.EquipmentLevel);
        Assert.True(Bag.IsObsoleteMissile(stale));
        Assert.False(Bag.TryCollect(stale));
    }

    [Fact]
    public async Task SaveRejectsCorruptEquipmentStatesButAcceptsOldMissingFields()
    {
        var armor = Hero.EquippedArmor!;
        AllBonuses(armor);
        var bow = Give(SpiritBow);
        var stone = Stones;
        AllBonuses(stone);
        await Act(HeroIntent.Drop(stone.ItemId));
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var hero = doc["dungeon"]!["hero"]!;
        Assert.Null(hero["equippedWeapon"]!["bonuses"]);
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);

        void Reject(Action<JsonNode> forge)
        {
            var copy = doc.DeepClone();
            forge(copy["dungeon"]!);
            Assert.False(RunSaveCodec.DeserializeAndValidate(copy.ToJsonString()).Success);
        }
        JsonNode Pack(JsonNode dungeon, int id) => dungeon["hero"]!["backpack"]!.AsArray().Single(n => (int)n!["itemId"]! == id)!;
        Reject(d => d["hero"]!["equippedArmor"]!["glyph"] = null);
        Reject(d => d["hero"]!["equippedWeapon"]!["bonuses"] = new JsonObject { ["curseInfused"] = true });
        Reject(d => Pack(d, bow.ItemId)["bonuses"] = new JsonObject { ["mastered"] = true });
        Reject(d => Pack(d, bow.ItemId)["bonuses"] = new JsonObject { ["hardened"] = true });
        Reject(d => Pack(d, stone.ItemId)["modifier"] = null);
        Reject(d => d["floors"]![0]!["items"]!.AsArray().Single(x =>
            (int)x!["missileSetId"]! == stone.MissileSetId)!["modifier"] = null);
        Reject(d => d["hero"]!["equippedArmor"]!["level"] = int.MaxValue);
        hero["equippedArmor"]!.AsObject().Remove("bonuses");
        var old = RunSaveCodec.DeserializeAndValidate(doc.ToJsonString());
        Assert.True(old.Success);
    }
}
