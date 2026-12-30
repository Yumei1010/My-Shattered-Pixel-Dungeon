using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit.Abstractions;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class SourceRuleTests(ITestOutputHelper output)
{
    private void Record(string route, string id, string sample) =>
        output.WriteLine($"P309 {route} {id} {sample}");

    [Fact]
    public void ExplicitTier()
    {
        var rng = new JavaRandomStream(509);
        var generator = new EquipmentGenerator(rng);
        HashSet<string> seen = [];
        foreach (var category in new[] { ItemCategory.Armor, ItemCategory.MissileWeapon, ItemCategory.Weapon })
        for (int i = 0; i < 30; i++)
        {
            var roll = generator.RollTier(category, 1, rng);
            var def = ItemCatalog.Get(roll.DefinitionId);
            Assert.Equal(1, def.Tier);
            Assert.Equal(category, def.Category);
            if (seen.Add(def.Id)) Record("tier", def.Id, $"{category}/{i}");
            Assert.NotEqual(1, ItemCatalog.Get(generator.Roll(category, 0, rng).DefinitionId).Tier);
        }
        Assert.Equal(9, seen.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => generator.RollTier(ItemCategory.Weapon, 0, rng));
    }

    [Fact]
    public void ArtifactDeck()
    {
        var rng = new JavaRandomStream(901);
        HashSet<string> reserved = [];
        for (int i = 0; i < 11; i++)
        {
            var id = ItemLoot.DrawArtifact(reserved, rng);
            Assert.NotNull(id);
            Assert.DoesNotContain(id, new[] { HolyTome, CloakOfShadows });
            Assert.Equal(i + 1, reserved.Count);
            Assert.NotNull(ItemInstance.Create(i + 1, id, 1, 0, false, false, rng).Artifact);
            Record("deck", id, i.ToString());
        }
        Assert.Null(ItemLoot.DrawArtifact(reserved, rng));
    }

    [Theory]
    [InlineData(FoodHoliday.None, Pasty)]
    [InlineData(FoodHoliday.LunarNewYear, LunarFish)]
    [InlineData(FoodHoliday.AprilFools, ChocolateAmulet)]
    [InlineData(FoodHoliday.Easter, EasterEgg)]
    [InlineData(FoodHoliday.Pride, RainbowPotion)]
    [InlineData(FoodHoliday.ShatteredBirthday, ShatteredCake)]
    [InlineData(FoodHoliday.Halloween, PumpkinPie)]
    [InlineData(FoodHoliday.PixelBirthday, VanillaCake)]
    [InlineData(FoodHoliday.Winter, CandyCane)]
    [InlineData(FoodHoliday.NewYear, SparklingPotion)]
    public void FoodPool(FoodHoliday holiday, string id)
    {
        var rng = new JavaRandomStream(37);
        var control = new JavaRandomStream(37);
        HashSet<string> seen = [];
        for (int i = 0; i < 64; i++)
        {
            string actual = ItemLoot.Food(rng, holiday);
            Assert.Equal(control.NextInt(5) == 4 ? id : Ration, actual);
            if (seen.Add(actual)) Record("food", actual, $"{holiday}/{i}");
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void BombPool()
    {
        var rng = new JavaRandomStream(103);
        var reference = new JavaRandomStream(103);
        var results = new HashSet<string>();
        for (int i = 0; i < 40; i++)
        {
            string id = ItemLoot.RandomBomb(rng);
            Assert.Equal(reference.NextInt(4) == 0 ? DoubleBomb : Bomb, id);
            results.Add(id);
        }
        Assert.True(results.SetEquals([Bomb, DoubleBomb]));
    }

    private int _itemId;
    private ShopOffers Stock(int depth, HeroBelongingsState bag, int seed, int sand = 0, params string[] offered) =>
        ShopRules.Stock(depth, bag, offered.ToHashSet(), sand, [], new(new JavaRandomStream(44)),
            new JavaRandomStream(seed), () => ++_itemId);

    [Theory]
    [InlineData(6, 2)]
    [InlineData(11, 3)]
    [InlineData(16, 4)]
    [InlineData(20, 5)]
    [InlineData(21, 5)]
    public void ShopInventory(int depth, int tier)
    {
        HashSet<string> seen = [];
        for (int seed = 0; seed < 200; seed++)
        {
            var stock = Stock(depth, new(), seed).Items;
            Assert.Equal(stock.Count, stock.Select(i => i.ItemId).Distinct().Count());
            Assert.All(stock, item => Assert.False(item.Cursed));
            Assert.DoesNotContain(stock, i => i.DefinitionId is BlessedAnkh or RotDart or HourglassSandBag);
            Assert.Equal(2, stock.Count(i => i.DefinitionId == SmallRation));
            Assert.Equal(tier == 5 ? 3 : 0, stock.Count(i => i.DefinitionId == Torch));
            Assert.Equal(2, Assert.Single(stock, i => DartRules.IsTipped(i.DefinitionId)).Quantity);
            Assert.InRange(Assert.Single(stock, i => i.DefinitionId == Alchemize).Quantity, 2, 3);
            foreach (string fixedId in new[] { Ankh, VelvetPouch, StoneOfAugmentation, PotionHealing,
                         ScrollIdentify, ScrollRemoveCurse, ScrollMagicMapping })
                Assert.Contains(stock, i => i.DefinitionId == fixedId);
            foreach (var category in new[] { ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.MissileWeapon })
            {
                var item = Assert.Single(stock, i => i.Definition.Category == category && !DartRules.IsTipped(i.DefinitionId));
                Assert.Equal(tier, item.Definition.Tier);
                Assert.True(item.Identified);
                Assert.Equal(0, item.Level);
                Assert.Null(item.Modifier);
                Assert.Null(item.Glyph);
            }
            foreach (var item in stock.Where(i => DartRules.IsTipped(i.DefinitionId) ||
                         i.DefinitionId is Ankh or Alchemize or SmallRation or Honeypot or VelvetPouch or
                             Stylus or Torch or StoneOfAugmentation))
                if (seen.Add(item.DefinitionId)) Record("stock", item.DefinitionId, $"{depth}/{seed}");
        }
        Assert.Equal(11, seen.Count(DartRules.IsTipped));
        Assert.Contains(Honeypot, seen);
        Assert.Contains(Stylus, seen);
    }

    [Theory]
    [InlineData(ScrollIdentify, ScrollHolder)]
    [InlineData(PotionHealing, PotionBandolier)]
    [InlineData(WandLightning, MagicalHolster)]
    public void ShopBag(string input, string id)
    {
        var pack = new HeroBelongingsState();
        Assert.True(pack.TryCollect(ItemInstance.Create(++_itemId, input, 1, 0, true, false)));
        var stock = Stock(6, pack, 100, 0, VelvetPouch).Items;
        Assert.Equal(id, Assert.Single(stock, item => item.Definition.Category == ItemCategory.Bag).DefinitionId);
        Assert.DoesNotContain(Stock(6, pack, 100, 0, VelvetPouch, ScrollHolder, MagicalHolster, PotionBandolier).Items,
            i => i.Definition.Category == ItemCategory.Bag);
    }

    [Theory]
    [InlineData(VelvetPouch, GooBlob, MetalShard)]
    [InlineData(PotionBandolier, PotionHealing, PotionStrength, LiquidMetal)]
    [InlineData(ScrollHolder, ScrollIdentify, Stylus, ArcaneResin)]
    [InlineData(MagicalHolster, WandLightning, Bomb, ShrapnelBomb)]
    public void P301_ShopScoresEligibleStacksAtBackpackRoot(string expected, params string[] items)
    {
        var pack = new HeroBelongingsState();
        foreach (var id in items)
            Assert.True(pack.TryCollect(ItemInstance.Create(++_itemId, id, 1, 0, true, false)));
        // 竞争者占两格或两分，背包直系的一整堆只计一格。
        string[] competing = expected == VelvetPouch ? [PotionHealing, PotionStrength] : [SeedSungrass];
        foreach (var id in competing)
            Assert.True(pack.TryCollect(ItemInstance.Create(++_itemId, id, 5, 0, true, false)));
        var stock = Stock(6, pack, 100).Items;
        Assert.Equal(expected, Assert.Single(stock, i => i.Definition.Category == ItemCategory.Bag).DefinitionId);
    }

    [Fact]
    public void ShopSand()
    {
        var bag = new HeroBelongingsState();
        var glass = ItemInstance.Create(++_itemId, TimekeepersHourglass, 1, 0, false, false);
        Assert.True(bag.TryCollect(glass));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stock(5, bag, 1));
        Assert.Equal(0, Stock(6, bag, 1).SandBagsOffered);
        glass.Identified = true;
        glass.Cursed = true;
        Assert.Equal(0, Stock(6, bag, 1).SandBagsOffered);
        glass.Cursed = false;
        int offered = 0;
        foreach (var (depth, count) in new[] { (6,1), (11,1), (16,2), (20,1), (21,0) })
        {
            var shop = Stock(depth, bag, 1, offered);
            offered += count;
            Assert.Equal(offered, shop.SandBagsOffered);
            Assert.Equal(count, shop.Items.Count(i => i.DefinitionId == HourglassSandBag));
        }
    }

    [Fact]
    public void SaleConservesGoldAndItems()
    {
        var bag = new HeroBelongingsState();
        Assert.True(bag.TryCollect(ItemInstance.Create(1, Ration, 3, 0, true, false)));
        int gold = int.MaxValue;
        Assert.False(ShopRules.TrySell(bag, 1, 1, () => 2, ref gold));
        Assert.Equal(3, bag.CountByDefinition(Ration));
        gold = 0;
        Assert.True(ShopRules.TrySell(bag, 1, 1, () => 2, ref gold));
        Assert.Equal(10, gold);
        Assert.Equal(2, bag.CountByDefinition(Ration));
        Assert.True(ShopRules.TrySell(bag, 1, 2, () => 3, ref gold));
        Assert.False(ShopRules.TrySell(bag, 1, 2, () => 4, ref gold));
        Assert.Equal(30, gold);
        Assert.Empty(bag.Backpack);
    }
}
