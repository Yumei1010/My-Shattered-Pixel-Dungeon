using System.Security.Cryptography;
using System.Text;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class EquipmentGenerationTests : EquipmentCommandFixture
{
    protected override long RunSeed => 1L;

    [Fact]
    public void DeckRefillsLevelsAndEffectsMatchJavaSample()
    {
        // v4.0.3 Random.java + Generator 类别表，初始化流 123，装备流 456，区域 0。
        var generator = new EquipmentGenerator(new JavaRandomStream(123));
        var rng = new JavaRandomStream(456);
        var text = new StringBuilder();
        var effects = new HashSet<string>();
        var definitions = new HashSet<string>();
        ItemCategory[] order = [ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.MissileWeapon];
        for (int i = 0; i < 2000; i++)
        foreach (var category in order)
        {
            var roll = generator.Roll(category, 0, rng);
            var item = GroundItemSpec.FromEquipment(roll, 19).CreateInstance(i + 1);
            Assert.Equal(category, item.Definition.Category);
            Assert.InRange(item.Definition.Tier, 2, 5);
            Assert.Equal(category == ItemCategory.MissileWeapon ? 3 : 1, item.Quantity);
            Assert.False(item.Identified || item.CursedKnown);
            Assert.Equal(item.Cursed, item.Glyph?.Grade == GlyphGrade.Curse || WeaponModifierRules.IsCurse(item.Modifier));
            if (item.Cursed)
            {
                Assert.Null(item.VisibleGlyph);
                Assert.Null(item.VisibleModifier);
            }
            if (item.Glyph != null) Assert.True(ArmorGlyphRules.IsValid(item.Glyph));
            Assert.True(WeaponModifierRules.Valid(item.Definition, item.Modifier));
            var effect = item.Modifier?.Id ?? item.Glyph?.Id;
            if (effect != null) effects.Add(effect);
            definitions.Add(item.DefinitionId);
            text.Append($"{item.DefinitionId}/{item.Level}/{effect}\n");
        }
        Assert.Equal("11C2F10571F4A880ED5647EBD30ED85DCBACE0407DE00284273AAAAFF7B7128A",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))));
        Assert.Equal(48, effects.Count);
        Assert.Equal(42, definitions.Count);
    }

    [Fact]
    public void ConditionalRewardsDoNotConsumeTheOrdinaryDeck()
    {
        var a = new EquipmentGenerator(new JavaRandomStream(187));
        var b = new EquipmentGenerator(new JavaRandomStream(187));
        var x = new JavaRandomStream(71);
        var y = new JavaRandomStream(71);
        var rewards = new JavaRandomStream(302);
        var categories = new HashSet<ItemCategory>();
        bool positiveBound = false;
        for (int i = 0; i < 240; i++)
        {
            var statue = a.StatueWeapon(0, x);
            Assert.False(statue.Cursed);
            Assert.NotNull(statue.Modifier);
            Assert.False(WeaponModifierRules.IsCurse(statue.Modifier));
            Assert.Equal(b.StatueWeapon(0, y), statue);
            var plate = a.StatueArmor(0, x);
            Assert.False(plate.Cursed);
            Assert.NotNull(plate.Glyph);
            Assert.NotEqual(GlyphGrade.Curse, plate.Glyph.Grade);
            Assert.Equal(b.StatueArmor(0, y), plate);
            var armor = a.CryptArmor(0, rewards);
            Assert.True(armor.Cursed && armor.CursedKnown);
            Assert.NotNull(armor.Glyph);
            if (armor.Glyph.Grade != GlyphGrade.Curse)
            {
                Assert.True(armor.Level > 0);
                positiveBound = true;
            }
            var prize = a.GuardedPrize(0, rewards);
            Assert.False(prize.Cursed);
            Assert.True(prize.CursedKnown);
            Assert.NotEqual(GlyphGrade.Curse, prize.Glyph?.Grade);
            Assert.False(WeaponModifierRules.IsCurse(prize.Modifier));
            categories.Add(ItemCatalog.Get(prize.DefinitionId).Category);
            Assert.Equal(b.Roll(ItemCategory.MissileWeapon, 0, y), a.Roll(ItemCategory.MissileWeapon, 0, x));
        }
        Assert.True(positiveBound);
        Assert.Equal(3, categories.Count);
    }

    [Fact]
    public void DirectGenerationRestoresTheSameDeckAsGoingDownstairs()
    {
        SewerGenerationState? state = null;
        for (int depth = 1; depth <= 4; depth++)
        {
            var next = SewerFloorGenerator.GenerateNext(301004, depth, state);
            state = next.Generation;
            var replay = SewerFloorGenerator.Generate(301004, depth);
            Assert.Equal(next.GroundItems.ToArray(), replay.GroundItems.ToArray());
            Assert.Equal(next.HeapSpawns.SelectMany(h => h.Items), replay.HeapSpawns.SelectMany(h => h.Items));
            Assert.Equal(Loot(next), Loot(replay));
        }
    }

    private static IEnumerable<GroundItemSpec> Loot(SewerFloorData floor) =>
        floor.MobSpawns.Where(m => !m.CarriedLoot.IsDefaultOrEmpty).SelectMany(m => m.CarriedLoot);

    [Fact]
    public async Task FloorMaterializationAndResumeUseTheSampledEquipment()
    {
        // JVM 样本和下方无档案预览均已收齐炼金页。
        await StartHero("warrior", laboratoryKnown: true);
        for (int depth = 1; depth <= 4; depth++)
        {
            if (depth > 1)
            {
                Hero.Cell = Floor.ExitCell;
                await Act(HeroIntent.Descend());
            }
            Assert.Equal(depth, Floor.Depth);
            var data = SewerFloorGenerator.Generate(RunSeed, depth);
            Check(data);
            await Resume();
            Check(data);
        }
    }

    private void Check(SewerFloorData data)
    {
        // 取自 P3-10 的 JVM 整局样本。第 3 层没有武器、防具或投掷物。
        if (data.Depth == 1)
        {
            Assert.Contains(data.GroundItems, i => i.Cell == 591 && i.Glyph?.Id == ArmorGlyphRules.Corrosion && i.Cursed);
            Assert.Contains(data.GroundItems, i => i.Cell == 589 && i.Quantity == 3 && i.Level == 1);
        }
        if (data.Depth == 2)
            Assert.Contains(data.HeapSpawns.SelectMany(h => h.Items), i => i.Cell == 617 && i.Cursed && i.CursedKnown);
        if (data.Depth == 4)
            Assert.Contains(Loot(data), i => i.Modifier?.Id == WeaponModifierRules.Unstable);
        var expected = data.GroundItems.Concat(data.HeapSpawns.SelectMany(h => h.Items)).Concat(Loot(data))
            .Where(s => ItemCatalog.Get(s.ResolvedDefinitionId).Category is
                ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.MissileWeapon)
            .ToArray();
        Assert.Equal(new[] { 2, 1, 0, 3 }[data.Depth - 1], expected.Length);
        var items = Floor.Items.Select(i => (i.Cell, Item: i.ToItemInstance()))
            .Concat(Floor.Heaps.Values.SelectMany(h => h.Items.Select(i => (h.Cell, Item: i))))
            .Concat(Floor.Mobs.Values.SelectMany(m => m.LootItems.Select(i => (m.Cell, Item: i))));
        foreach (var spec in expected)
        {
            var (_, actual) = Assert.Single(items, x => x.Cell == spec.Cell && x.Item.DefinitionId == spec.DefinitionId);
            Assert.Equal((spec.Quantity, spec.Level, spec.Cursed, spec.CursedKnown, spec.Glyph, spec.Modifier),
                (actual.Quantity, actual.Level, actual.Cursed, actual.CursedKnown, actual.Glyph, actual.Modifier));
            Assert.False(actual.Identified);
            if (actual.Quantity > 1) Assert.Equal(actual.ItemId, actual.MissileSetId);
        }
    }
}
