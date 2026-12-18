using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ArmorGlyphRules;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SealTransferTests : EquipmentCommandFixture
{
    private ItemInstance Armor => Hero.EquippedArmor!;

    private void Train(int rank)
    {
        Hero.Level = 8;
        var ranks = Hero.Warrior.Ranks.SetItem(WarriorTalent.RunicTransference, rank);
        Hero.Warrior = Hero.Warrior with { Ranks = ranks };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EachGlyphHasExactlyOneOwnerAfterDetachAndReaffix(int rank)
    {
        var groups = new (GlyphGrade Grade, string[] Glyphs, int Rank)[]
        {
            (GlyphGrade.Common, [Obfuscation, Swiftness, Viscosity, Potential], 1),
            (GlyphGrade.Uncommon, [Brimstone, Stone, Entanglement, Repulsion, Camouflage, Flow], 1),
            (GlyphGrade.Rare, [Affection, AntiMagic, Thorns], 2),
            (GlyphGrade.Curse, [AntiEntropy, Corrosion, Displacement, Metabolism, Multiplicity,
                Stench, Overgrowth, Bulk], 2)
        };
        var sealId = Armor.Seal!.ItemId;
        foreach (var (grade, ids, required) in groups)
        foreach (var id in ids)
        {
            var glyph = Armor.Glyph = new ArmorGlyph(id, grade);
            Assert.True(IsValid(glyph));
            var loose = SealRules.Detach(Armor, rank)!;
            Assert.Equal(rank >= required ? null : glyph, Armor.Glyph);
            Assert.Equal(rank >= required ? glyph : null, loose.Glyph);
            Assert.True(Bag.TryCollect(loose));
            // 独立纹章保留已转出的刻印，即使再贴附时没有天赋。
            Assert.True(SealRules.Affix(Bag, loose, Armor, 0, -1));
            Assert.Equal(glyph, Armor.Glyph);
            Assert.Equal(sealId, Armor.Seal!.ItemId);
            Assert.Null(Bag.FindInBackpack(sealId));
            Assert.False(Bag.TryCollect(loose));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ConflictRequiresChoiceBeforeDetachingEvenWithFullBag(int choice)
    {
        Train(2);
        await Act(HeroIntent.UseItem(Give(ScrollUpgrade).ItemId, Armor.ItemId));
        var seal = Armor.Seal!;
        Assert.Equal(1, seal.Level);
        var incoming = Armor.Glyph = new(Thorns, GlyphGrade.Rare);
        var target = Give(ArmorMail);
        var present = target.Glyph = new(Stone, GlyphGrade.Uncommon);
        while (!Bag.IsBackpackFull) Give(Dagger);
        var time = Time;
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId));
        Assert.Equal((incoming, seal, 1), (Armor.Glyph, Armor.Seal, Armor.Level));
        Assert.Null(target.Seal);
        Assert.Equal(present, target.Glyph);
        Assert.Equal(time, Time);
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId, choice));
        Assert.Null(Armor.Seal);
        Assert.Null(Armor.Glyph);
        Assert.Equal(0, Armor.Level);
        Assert.Equal(time, Time);
        await Resume();
        target = Bag.FindInBackpack(target.ItemId)!;
        Assert.Equal(seal, target.Seal);
        Assert.Equal(1, target.Level);
        Assert.Equal(choice == 0 ? present : incoming, target.Glyph);
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == seal.ItemId);
        await Act(HeroIntent.Detach(target.ItemId));
        var ground = Assert.Single(Floor.Items, i => i.ItemId == seal.ItemId);
        Assert.Equal((Hero.Cell, 1, choice == 0 ? present : incoming), (ground.Cell, ground.Level, ground.Glyph));
        Assert.Equal(0, target.Level);
        Assert.Null(target.Glyph);
        await Resume();
        Assert.Single(Floor.Items, i => i.ItemId == seal.ItemId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BoundArmorChecksSourceBeforeApplyingTransferRank(int rank)
    {
        if (rank > 0) Train(rank);
        var target = Give(ArmorLeather);
        var seal = Armor.Seal;
        target.Identified = target.CursedKnown = false;
        target.Cursed = true;
        var curse = Armor.Glyph = new(Bulk, GlyphGrade.Curse);
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId));
        Assert.Equal(seal, Armor.Seal);
        target.CursedKnown = true;
        Armor.Glyph = new(Flow, GlyphGrade.Uncommon);
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId));
        Assert.Equal(seal, Armor.Seal);
        Armor.Glyph = curse;
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId));
        Assert.Null(Armor.Seal);
        Assert.Equal(rank == 2 ? null : curse, Armor.Glyph);
        Assert.Equal(rank == 2 ? curse : null, target.Glyph);
        Assert.Equal(seal, target.Seal);
        Assert.True(target.Cursed);
        Assert.True(EquipmentRules.Cleanse(target));
        Assert.Null(target.Glyph);
        await Resume();
        target = Bag.FindInBackpack(target.ItemId)!;
        Assert.False(target.Cursed);
        Assert.Equal(seal, target.Seal);
        await Act(HeroIntent.Detach(target.ItemId));
        Assert.Null(Bag.FindInBackpack(seal!.ItemId)!.Glyph);
    }

    [Fact]
    public async Task EqualGlyphNeedsNoChoiceAndRemovalLeavesBindingOnArmor()
    {
        Train(2);
        var target = Give(ArmorLeather);
        var glyph = Armor.Glyph = target.Glyph = new(Bulk, GlyphGrade.Curse);
        var seal = Armor.Seal!;
        target.Cursed = true;
        await Act(HeroIntent.Affix(Armor.ItemId, target.ItemId));
        Assert.Equal(seal, target.Seal);
        await Act(HeroIntent.Detach(target.ItemId));
        Assert.True(target.Cursed);
        Assert.Null(target.Glyph);
        var loose = Bag.FindInBackpack(seal.ItemId)!;
        Assert.False(EquipmentRules.Cleanse(loose));
        Assert.Equal(glyph, loose.Glyph);
        await Act(HeroIntent.Affix(seal.ItemId, target.ItemId));
        Assert.Equal(glyph, target.Glyph);
        Assert.True(target.Cursed);
    }
}
