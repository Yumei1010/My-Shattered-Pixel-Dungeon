using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class RegionalLootTests
{
    [Theory]
    [InlineData("warrior", SealShard)]
    [InlineData("mage", BrokenStaff)]
    [InlineData("rogue", CloakScrap)]
    [InlineData("huntress", BowFragment)]
    [InlineData("duelist", BrokenHilt)]
    [InlineData("cleric", TornPage)]
    public void Bones(string holder, string id)
    {
        Assert.Equal(new LootDrop(id), RegionalLoot.Remains(holder, false, 3, 3));
        Assert.Null(RegionalLoot.Remains(holder, true, 3, 3));
        Assert.Null(RegionalLoot.Remains(holder, false, 2, 3));
    }

    [Theory]
    [InlineData(1, RegionLorePageSewers)]
    [InlineData(6, RegionLorePagePrison)]
    [InlineData(11, RegionLorePageCaves)]
    [InlineData(16, RegionLorePageCity)]
    [InlineData(21, RegionLorePageHalls)]
    public void Lore(int depth, string id)
    {
        ulong pages = 16383;
        Assert.Null(RegionalLoot.History(depth, pages - 1, false));
        Assert.Null(RegionalLoot.History(depth, pages, true));
        Assert.Null(RegionalLoot.History(depth + 4, pages, false));
        for (int i = 0; i < 6; i++)
        {
            int target = depth + new[] { 0, 1, 1, 2, 2, 3 }[i];
            if (target > depth) Assert.Null(RegionalLoot.History(target - 1, pages, false));
            Assert.Equal(new LootDrop(id, Page: i), RegionalLoot.History(target, pages, false));
            pages |= JournalPages.Unlock(id, i);
        }
        Assert.Null(RegionalLoot.History(depth + 3, pages, false));
    }

    [Fact]
    public void GuideDrops()
    {
        Assert.Equal(new LootDrop(Guidebook), RegionalLoot.Entrance(1, 0, false));
        Assert.Null(RegionalLoot.Entrance(1, 127, false));
        Assert.Equal(new LootDrop(Guidebook), RegionalLoot.Entrance(1, 127, true));
        Assert.Equal(new LootDrop(GuidePage), RegionalLoot.Entrance(2, 127, false));
        Assert.Null(RegionalLoot.Entrance(2, 255, false));
        var rng = new JavaRandomStream(101);
        Assert.Null(RegionalLoot.Guide(1, 0, rng));
        ulong pages = 255;
        for (int i = 1; i <= 6; i++)
        {
            Assert.Equal(new LootDrop(GuidePage, Page: i), RegionalLoot.Guide(6, pages, rng));
            pages |= JournalPages.Unlock(GuidePage, i);
        }
        Assert.Null(RegionalLoot.Guide(6, pages, rng));
    }

    [Fact]
    public void LabPagesAndEnergy()
    {
        ulong pages = 0;
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal([new LootDrop(EnergyCrystal, 5), new LootDrop(AlchemyPage, Page: i)],
                RegionalLoot.Laboratory(3, pages));
            pages |= JournalPages.Unlock(AlchemyPage, i);
        }
        Assert.Equal(new LootDrop(EnergyCrystal, 5), Assert.Single(RegionalLoot.Laboratory(4, pages)));
        Assert.Equal([4,5,6,7], RegionalLoot.Laboratory(21, pages).Skip(1).Select(x => x.Page));
        Assert.Empty(RegionalLoot.Laboratory(5, 0));
    }

    [Fact]
    public void ChallengeTorches()
    {
        Assert.Null(RegionalLoot.Torches(2, false, true));
        Assert.Equal(new LootDrop(Torch), RegionalLoot.Torches(2, true, false));
        Assert.Equal(new LootDrop(Torch, 2), RegionalLoot.Torches(2, true, true));
        Assert.Null(RegionalLoot.Torches(5, true, true));
    }

    [Fact]
    public void HallsTorches()
    {
        Assert.Null(RegionalLoot.Torches(19, false, false));
        Assert.Equal(new LootDrop(Torch, 2), RegionalLoot.Torches(21, false, false));
        Assert.Equal(new LootDrop(Torch, 4), RegionalLoot.Torches(24, true, true));
        Assert.Null(RegionalLoot.Torches(25, false, false));
    }

    [Fact]
    public void RoseProgress()
    {
        var bag = new HeroBelongingsState();
        Assert.Null(RegionalLoot.Petals(8, bag, true, 0));
        var rose = ItemInstance.Create(1, DriedRose, 1, 0, true, false);
        Assert.True(bag.TryCollect(rose));
        Assert.Null(RegionalLoot.Petals(8, bag, false, 0));
        Assert.Equal(new LootDrop(RosePetal, 2), RegionalLoot.Petals(8, bag, true, 0));
        Assert.Equal(new LootDrop(RosePetal, 1), RegionalLoot.Petals(24, bag, true, 10));
        Assert.Null(RegionalLoot.Petals(24, bag, true, 11));
        rose.Cursed = true;
        Assert.Null(RegionalLoot.Petals(8, bag, true, 0));
    }

    [Fact]
    public void GuaranteedStone()
    {
        var rng = new JavaRandomStream(5);
        var depths = new HashSet<int>();
        for (int run = 0; run < 300; run++)
        {
            bool found = false;
            for (int depth = 1; depth <= 24; depth++)
                if (RegionalLoot.Enchantment(depth, found, rng) is { } drop)
                {
                    Assert.False(found);
                    Assert.Equal(new LootDrop(StoneOfEnchantment), drop);
                    found = true;
                    depths.Add(depth);
                }
            Assert.True(found);
        }
        Assert.True(depths.SetEquals([6,7,8,9,11,12,13,14]));
    }

    [Fact]
    public void Bounty()
    {
        var rng = new JavaRandomStream(19);
        var control = new JavaRandomStream(19);
        Assert.Null(RegionalLoot.Grass(3, 0, 0, rng));
        Assert.Null(RegionalLoot.Grass(3, 1, 4, rng));
        int found = 0;
        foreach (var (depth, denominator) in new[] { (7,90), (8,30), (9,10) })
        for (int i = 0; i < 200; i++)
        {
            var drop = RegionalLoot.Grass(depth, 2, 5, rng);
            Assert.Equal(control.NextInt(denominator) == 0, drop.HasValue);
            if (drop.HasValue) { Assert.Equal(new LootDrop(Berry), drop.Value); found++; }
        }
        Assert.True(found > 0);
        Assert.Null(RegionalLoot.Grass(9, 2, 6, rng));
    }

    [Fact]
    public void CachedRations()
    {
        Assert.Null(RegionalLoot.Cache(2, 0, 0, true));
        Assert.Null(RegionalLoot.Cache(2, 1, 0, false));
        Assert.Null(RegionalLoot.Cache(3, 1, 1, true));
        Assert.Null(RegionalLoot.Cache(6, 1, 2, true));
        Assert.Equal(new LootDrop(SupplyRation), RegionalLoot.Cache(2, 1, 0, true));
        Assert.Equal(new LootDrop(SupplyRation), RegionalLoot.Cache(4, 1, 1, true));
        Assert.Equal(new LootDrop(SupplyRation), RegionalLoot.Cache(6, 2, 2, true));
        Assert.Null(RegionalLoot.Cache(9, 2, 3, true));
    }

    [Theory]
    [InlineData(10, TengusMask)]
    [InlineData(15, MetalShard)]
    [InlineData(20, KingsCrown)]
    [InlineData(26, Amulet)]
    public void LaterBoss(int depth, string id)
    {
        var rng = new JavaRandomStream(102);
        var control = new JavaRandomStream(102);
        Assert.Null(QuestLoot.Boss(depth, false, rng));
        Assert.Null(QuestLoot.Boss(depth - 1, true, rng));
        for (int i = 0; i < 80; i++)
        {
            float roll = control.NextFloat();
            int count = depth != 15 ? 1 : roll < .6f ? 2 : roll < .9f ? 3 : 4;
            Assert.Equal(new LootDrop(id, count), QuestLoot.Boss(depth, true, rng));
        }
    }

    [Theory]
    [InlineData(8, QuestTrigger.MassGrave, CorpseDust, 1)]
    [InlineData(8, QuestTrigger.RitualSite, CeremonialCandle, 4)]
    [InlineData(8, QuestTrigger.RotberryPlant, SeedRotberry, 1)]
    [InlineData(12, QuestTrigger.SmithOffer, Pickaxe, 1)]
    [InlineData(17, QuestTrigger.EnterVault, EscapeCrystal, 1)]
    [InlineData(17, QuestTrigger.VaultEntrance, VaultBeacon, 2)]
    [InlineData(17, QuestTrigger.VaultEntrance, Dart, 2)]
    [InlineData(17, QuestTrigger.VaultGuard, DwarfToken, 1)]
    [InlineData(17, QuestTrigger.VaultFinalRoom, ImpStatue, 1)]
    public void QuestSource(int depth, QuestTrigger trigger, string id, int count)
    {
        Assert.Empty(QuestLoot.Rewards(4, trigger, new()));
        Assert.Empty(QuestLoot.Rewards(depth, trigger, new() { WandDelivered = true, SmithFavor = 0, VaultScore = 50 }));
        var drops = QuestLoot.Rewards(depth, trigger, new()).Where(x => x.Id == id).ToArray();
        Assert.Equal(count, drops.Sum(d => d.Quantity));
        Assert.All(drops, d => Assert.True(d.Quantity == 1 || ItemCatalog.Get(d.Id).Stackable));
    }

    [Theory]
    [InlineData(MeatSource.Crab, MysteryMeat, .167f)]
    [InlineData(MeatSource.Albino, MysteryMeat, 1f)]
    [InlineData(MeatSource.Spinner, MysteryMeat, .125f)]
    [InlineData(MeatSource.GreatCrab, MysteryMeat, 1f)]
    [InlineData(MeatSource.Piranha, MysteryMeat, 1f)]
    [InlineData(MeatSource.PhantomPiranha, PhantomMeat, 1f)]
    public void MeatDrop(MeatSource source, string id, float chance)
    {
        var control = new JavaRandomStream(40);
        var rng = new JavaRandomStream(40);
        for (int i = 0; i < 100; i++)
        {
            var drop = ItemLoot.Meat(source, 1, rng);
            Assert.Equal(control.NextFloat() < chance, drop.HasValue);
            if (drop.HasValue) Assert.Equal(new LootDrop(id, source == MeatSource.GreatCrab ? 2 : 1), drop.Value);
        }
    }
}
