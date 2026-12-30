using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class BagEligibilityTests
{
    private static readonly string[] Bags = [VelvetPouch, PotionBandolier, ScrollHolder, MagicalHolster];

    private static ItemInstance New(int id, string kind) => ItemInstance.Create(id, kind, 1, 0, true, false);

    [Theory]
    [InlineData(VelvetPouch, GooBlob)]
    [InlineData(VelvetPouch, MetalShard)]
    [InlineData(PotionBandolier, LiquidMetal)]
    [InlineData(ScrollHolder, Stylus)]
    [InlineData(ScrollHolder, ArcaneResin)]
    [InlineData(MagicalHolster, Bomb)]
    public void P301_NewBagOrganizesExistingItemAndAcceptsMergesWithFullBackpack(string bag, string kind)
    {
        var pack = new HeroBelongingsState();
        var item = New(1, kind);
        Assert.True(pack.TryCollect(item));
        for (int i = 0; i < Bags.Length; i++)
            Assert.True(pack.TryCollect(New(i + 2, Bags[i])));
        int container = pack.FindFirstInBackpackByDefinition(bag)!.ItemId;
        Assert.Equal(container, item.ContainerId);
        Assert.True(pack.TryTransfer(item.ItemId, 0));
        foreach (var wrong in Bags.Where(id => id != bag))
            Assert.False(pack.TryTransfer(item.ItemId, pack.FindFirstInBackpackByDefinition(wrong)!.ItemId));
        Assert.Equal(0, item.ContainerId);
        Assert.True(pack.TryTransfer(item.ItemId, container));

        for (int i = 0; i < HeroBelongingsState.BackpackCapacity; i++)
            Assert.True(pack.TryCollect(New(10 + i, Shortsword)));
        Assert.True(pack.IsBackpackFull);
        Assert.False(pack.TryTransfer(item.ItemId, 0));
        var more = New(100, kind);
        Assert.True(pack.CanCollect(more));
        Assert.True(pack.TryCollect(more));
        Assert.Equal(2, item.Quantity);
        Assert.Equal(container, item.ContainerId);
        Assert.Same(item, Assert.Single(pack.Backpack, i => i.DefinitionId == kind));
    }

    [Fact]
    public void P301_UnrelatedQuestItemsAndMaterialsStayOutsideAllBags()
    {
        foreach (var def in ItemCatalog.All.Where(d =>
                     d.Category is ItemCategory.Quest or ItemCategory.AlchemyMaterial or ItemCategory.Utility &&
                     d.Id is not (GooBlob or MetalShard or LiquidMetal or ArcaneResin)))
        {
            var pack = new HeroBelongingsState();
            for (int i = 0; i < Bags.Length; i++)
                Assert.True(pack.TryCollect(New(i + 1, Bags[i])));
            var item = New(5, def.Id);
            Assert.True(pack.TryCollect(item), def.Id);
            Assert.Equal(0, item.ContainerId);
            for (int i = 0; i < Bags.Length; i++)
                Assert.False(pack.TryTransfer(item.ItemId, i + 1), def.Id);
        }
    }

    [Fact]
    public void P301_EveryBombDefinitionFitsHolsterAndFullHolsterFallsBackToBackpack()
    {
        var pack = new HeroBelongingsState();
        Assert.True(pack.TryCollect(New(1, MagicalHolster)));
        int next = 2;
        foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Bomb))
        {
            var bomb = New(next++, def.Id);
            Assert.True(pack.TryCollect(bomb));
            Assert.Equal(1, bomb.ContainerId);
        }
        Assert.Equal(12, pack.Backpack.Count(i => i.ContainerId == 1));
        while (next <= HeroBelongingsState.BagCapacity + 1)
            Assert.True(pack.TryCollect(New(next++, WandMagicMissile)));
        Assert.True(pack.TryCollect(New(next++, Bomb)));
        Assert.Equal(2, pack.CountByDefinition(Bomb));
        var extra = New(next, Firebomb);
        Assert.True(pack.TryTransfer(pack.FindFirstInBackpackByDefinition(Firebomb)!.ItemId, 0));
        Assert.True(pack.TryCollect(New(next + 1, WandMagicMissile)));
        Assert.True(pack.TryCollect(extra));
        var root = Assert.Single(pack.Backpack, i => i.DefinitionId == Firebomb);
        Assert.Equal(0, root.ContainerId);
        Assert.Equal(2, root.Quantity);
        Assert.False(pack.TryTransfer(root.ItemId, 1));
    }
}
