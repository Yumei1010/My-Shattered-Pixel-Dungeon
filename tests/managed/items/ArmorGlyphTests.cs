using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ArmorGlyphTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    [Fact]
    public async Task StylusRequiresKnownCleanArmorAndReplacesTheOldGlyph()
    {
        var inscriptions = new List<DungeonFeedbackEvent>();
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e =>
            inscriptions.AddRange(e.Snapshot.Feedback.Where(f => f.Kind == DungeonFeedbackKind.ArmorInscribed)));
        var pen = Give(ItemDefinitionId.Stylus, 2);
        var start = Time;
        var armor = Give(ItemDefinitionId.ArmorLeather);
        var use = HeroIntent.UseItem(pen.ItemId, armor.ItemId);
        await Act(HeroIntent.UseItem(pen.ItemId, Hero.EquippedWeapon!.ItemId));
        await Act(HeroIntent.UseItem(pen.ItemId, 99999));
        armor.CursedKnown = false;
        await Act(use);
        armor.CursedKnown = true;
        armor.Cursed = true;
        await Act(use);
        armor.Cursed = false;
        armor.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
        await Act(use);
        Assert.Equal(start, Time);
        Assert.Equal(2, pen.Quantity);
        Assert.Empty(inscriptions);
        armor.Glyph = null;
        armor.Identified = false;
        await Act(use);
        var first = armor.Glyph!;
        Assert.True(ArmorGlyphRules.IsValid(first));
        Assert.Equal(start + 2, Time);
        Assert.False(armor.Identified);
        Assert.Equal(Hero.Cell, Assert.Single(inscriptions).TargetCell);
        Assert.Equal(AdventureAction.Inscribe, Dungeon.BuildViewSnapshot().LogMessages.Last()?.Action);
        await Act(use);
        Assert.Equal(2, inscriptions.Count);
        Assert.NotEqual(first, armor.Glyph);
        Assert.Equal(start + 4, Time);
        Assert.Null(Bag.FindInBackpack(pen.ItemId));
        await Resume();
        Assert.Equal(armor.Glyph, Bag.FindInBackpack(armor.ItemId)!.Glyph);
    }

    [Fact]
    public void InscriptionUsesWeightedGradesAndOriginalPoolOrder()
    {
        string[][] ids = [
            ["obfuscation", "swiftness", "viscosity", "potential"],
            ["brimstone", "stone", "entanglement", "repulsion", "camouflage", "flow"],
            ["affection", "anti_magic", "thorns"]
        ];
        var rng = new JavaRandomStream(30202);
        var reference = new JavaRandomStream(30202);
        ArmorGlyph? old = null;
        var seen = new HashSet<string>();
        for (var i = 0; i < 512; i++)
        {
            var grade = (reference.NextFloat() * 100f) switch { < 50 => 0, < 90 => 1, _ => 2 };
            var pool = ids[grade].Select(id => "glyph_" + id).Where(id => id != old?.Id).ToArray();
            var expected = pool[reference.NextInt(pool.Length)];
            old = ArmorGlyphRules.RollInscription(rng, old);
            Assert.Equal(new ArmorGlyph(expected, (GlyphGrade)grade), old);
            seen.Add(old.Id);
        }
        Assert.Equal(13, seen.Count);
        foreach (var curse in "anti_entropy corrosion displacement metabolism multiplicity stench overgrowth bulk".Split(' '))
            Assert.True(ArmorGlyphRules.IsValid(new("curse_arm_" + curse, GlyphGrade.Curse)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(8)]
    public void UpgradeUsesPreUpgradeLevelAndPreservesSeal(int level)
    {
        for (int seed = 0; seed < 32; seed++)
        {
            var rng = new JavaRandomStream(seed * 10007);
            var reference = new JavaRandomStream(seed * 10007);
            Armor.Level = level;
            Armor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
            SealRules.Upgrade(Armor, rng);
            Assert.Equal(level >= 4 && reference.NextFloat(10) < (1 << (level - 4)), Armor.Glyph == null);
            Assert.Equal(level + 1, Armor.Level);
            Assert.Equal(1, Armor.Seal!.Level);
            Assert.Equal(reference.NextFloat(), rng.NextFloat());
            Armor.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
            SealRules.Upgrade(Armor, rng);
            Assert.Equal(reference.NextInt(3) == 0, Armor.Glyph == null);
            Assert.Equal(reference.NextFloat(), rng.NextFloat());
        }
    }

    [Fact]
    public async Task HiddenCurseAndBindingAreIndependent()
    {
        var target = Give(ItemDefinitionId.ArmorLeather);
        target.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
        target.Identified = target.CursedKnown = false;
        var view = Dungeon.BuildViewSnapshot().Hero.Backpack.Single(i => i.ItemId == target.ItemId);
        Assert.Null(view.Glyph);
        Assert.DoesNotContain("臃肿", target.FormatDisplayNameZh());
        target.CursedKnown = true;
        Assert.Contains("臃肿", target.FormatDisplayNameZh());
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollRemoveCurse).ItemId, target.ItemId));
        Assert.Null(target.Glyph);
        Assert.False(target.Cursed);
    }

    private async Task<float> Walk(TerrainType tile)
    {
        var start = Time;
        var cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, tile);
        await Act(HeroIntent.Step(1, 0));
        Assert.Equal(cell, Hero.Cell);
        return Time - start;
    }

    [Theory]
    [InlineData(BuffKind.MagicImmune, ArmorGlyphRules.Swiftness, GlyphGrade.Common, TerrainType.Empty, 1.2f)]
    [InlineData(BuffKind.HolyWard, ArmorGlyphRules.Flow, GlyphGrade.Uncommon, TerrainType.Water, 1.2f)]
    [InlineData(BuffKind.MagicImmune, ArmorGlyphRules.Bulk, GlyphGrade.Curse, TerrainType.OpenDoor, 1.2f)]
    [InlineData(BuffKind.HolyWard, ArmorGlyphRules.Bulk, GlyphGrade.Curse, TerrainType.OpenDoor, 3.6f)]
    public async Task SuppressionAffectsGlyphSpeedButNeverArmorWeight(
        BuffKind buff, string id, GlyphGrade grade, TerrainType terrain, float cost)
    {
        await Act(HeroIntent.Equip(Give(ItemDefinitionId.ArmorPlate).ItemId));
        Hero.Strength = 17;
        foreach (var mob in Floor.Mobs.Values) mob.Hp = 0;
        Armor.Glyph = new(id, grade);
        BuffRules.ApplyDurationBuff(Hero.Buffs, buff, 10);
        Assert.Equal(cost, await Walk(terrain), 5);
    }

    [Fact]
    public async Task ArcanaScalesBulkAndUnequippingStopsThePenalty()
    {
        await Act(HeroIntent.Equip(Give(ItemDefinitionId.RingArcana).ItemId));
        Armor.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
        Assert.Equal(3f / 1.175f, await Walk(TerrainType.OpenDoor), 4);
        await Act(HeroIntent.Equip(Give(ItemDefinitionId.ArmorLeather).ItemId));
        Assert.Equal(1f, await Walk(TerrainType.Door), 4);
    }

    [Fact]
    public async Task BulkOnlySlowsDoorAndCleansingRestoresSpeed()
    {
        Armor.Glyph = new(ArmorGlyphRules.Bulk, GlyphGrade.Curse);
        Assert.Equal(3f, await Walk(TerrainType.Door));
        Assert.Equal(1f, await Walk(TerrainType.Empty));
        await Act(HeroIntent.UseItem(Give(ItemDefinitionId.ScrollRemoveCurse).ItemId, Armor.ItemId));
        Assert.Null(Armor.Glyph);
        Assert.Equal(1f, await Walk(TerrainType.OpenDoor));
    }

    [Theory]
    [InlineData(0, 1f)]
    [InlineData(1, 1f)]
    [InlineData(2, 0.5f)]
    public async Task FlowCarriesFractionalExpiryAcrossResume(int level, float firstDry)
    {
        Armor.Level = level;
        Armor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
        Assert.Equal(0.5f, await Walk(TerrainType.Water));
        await Resume();
        Assert.Equal(firstDry, await Walk(TerrainType.Empty));
        Assert.Equal(1f, await Walk(TerrainType.Empty));
    }

    [Theory]
    [InlineData(true, 1f)]
    [InlineData(false, 1f / 1.2f)]
    public async Task SwiftnessUsesThreePassableStepsEvenForSleepingEnemies(bool open, float cost)
    {
        var dest = Hero.Cell + 1;
        var width = Floor.Size.Width;
        foreach (var mob in Floor.Mobs.Values) mob.Hp = 0;
        var enemy = Floor.Mobs.Values.First();
        enemy.Hp = 10;
        enemy.Cell = dest + 3;
        enemy.AiState = MobAiState.Sleeping;
        for (var y = -2; y <= 2; y++)
            for (var x = 1; x <= 3; x++)
                Floor.SetTerrain(dest + x + y * width, x == 2 && !open ? TerrainType.Wall : TerrainType.Empty);
        Armor.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        Assert.Equal(cost, await Walk(TerrainType.Empty), 4);
    }

    [Theory]
    [InlineData(1, ArmorGlyphRules.Flow, GlyphGrade.Uncommon, true)]
    [InlineData(1, "glyph_thorns", GlyphGrade.Rare, false)]
    [InlineData(1, ArmorGlyphRules.Bulk, GlyphGrade.Curse, false)]
    [InlineData(2, ArmorGlyphRules.Bulk, GlyphGrade.Curse, true)]
    public async Task DetachedSealRetainsExactlyOneGlyphAcrossResume(int rank, string id, GlyphGrade grade, bool transfer)
    {
        Hero.Level = 8;
        Hero.Warrior = Hero.Warrior with { Ranks = Hero.Warrior.Ranks.Add(WarriorTalent.RunicTransference, rank) };
        var sealId = Armor.Seal!.ItemId;
        var glyph = Armor.Glyph = new(id, grade);
        await Act(HeroIntent.Detach(Armor.ItemId));
        await Resume();
        Assert.Equal(transfer ? glyph : null, Bag.FindInBackpack(sealId)!.Glyph);
        Assert.Equal(transfer ? null : glyph, Armor.Glyph);
        var other = Give(ItemDefinitionId.ArmorLeather);
        var existing = other.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        if (transfer)
        {
            await Act(HeroIntent.Affix(sealId, other.ItemId));
            Assert.Equal(glyph, Bag.FindInBackpack(sealId)!.Glyph);
            Assert.Equal(existing, other.Glyph);
        }
        await Act(HeroIntent.Affix(sealId, other.ItemId, 1));
        Assert.Null(Bag.FindInBackpack(sealId));
        Assert.Equal(transfer ? glyph : existing, other.Glyph);
        Assert.Equal(sealId, other.Seal!.ItemId);
    }

    [Fact]
    public async Task SwiftnessIgnoresHiddenMimic()
    {
        var mimic = Target();
        mimic.Cell += 1;
        mimic.IsHiddenMimic = true;
        Floor.SetTerrain(mimic.Cell, TerrainType.Empty);
        Armor.Glyph = new(ArmorGlyphRules.Swiftness, GlyphGrade.Common);
        Assert.Equal(1f / 1.2f, await Walk(TerrainType.Empty), 4);
    }

    [Fact]
    public async Task CodecChecksGradeIdAndExpiryAndMigratesLegacyFlow()
    {
        Armor.Glyph = new(ArmorGlyphRules.Flow, GlyphGrade.Uncommon);
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var hero = doc["dungeon"]!["hero"]!;
        var glyph = hero["equippedArmor"]!["glyph"]!;
        glyph["grade"] = 0;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        glyph["id"] = "unknown";
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        glyph["id"] = "flow";
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        hero["flowUntil"] = -1;
        Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
    }
}
