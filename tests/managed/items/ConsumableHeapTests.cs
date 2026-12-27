using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ConsumableHeapTests : EquipmentCommandFixture
{
    private ItemInstance Ground(int cell, string id, int count = 1)
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, count, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(item, cell));
        return item;
    }

    [Theory]
    [InlineData(PotionFrost, FrozenCarpaccio)]
    [InlineData(Icefruit, FrozenCarpaccio)]
    [InlineData(WandFrost, FrozenCarpaccio)]
    [InlineData(Firefruit, ChargrilledMeat)]
    [InlineData(PotionLiquidFlame, ChargrilledMeat)]
    public async Task P303_HeatAndColdMergeOnlyLooseFood(string source, string result)
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var meat = Ground(cell, MysteryMeat, 3);
        var cooked = Ground(cell, result, 2);
        var chest = new GroundHeapState { Cell = cell, Kind = GroundHeapKind.Chest };
        chest.Items.Add(ItemInstance.Create(Dungeon.AllocateItemId(Run), MysteryMeat, 4, 0, true, false));
        Floor.Heaps[cell] = chest;
        var item = Give(source);
        if (source == WandFrost)
        {
            // MagicBolt 穿过空的瞄准格，在首个角色处碰撞。
            Assert.Equal(cell, Target().Cell);
            item.CurCharges = item.MaxCharges;
        }
        await Act(source == WandFrost ? HeroIntent.Zap(item.ItemId, cell) : HeroIntent.Throw(item.ItemId, cell));
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == meat.ItemId);
        var stack = Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == result);
        Assert.Equal((5, cooked.ItemId), (stack.Quantity, stack.ItemId));
        await Resume();
        var stored = Assert.Single(Floor.Heaps[cell].Items);
        Assert.Equal((4, MysteryMeat), (stored.Quantity, stored.DefinitionId));
        Assert.Equal(5, Assert.Single(Floor.Items, i => i.ItemId == cooked.ItemId).Quantity);
    }

    [Fact]
    public async Task P303_FrozenStacksChainOnceAndDoNotBreakStrength()
    {
        int cell = Hero.Cell + 1;
        for (int i = 0; i < 4; i++) Floor.SetTerrain(cell + i, TerrainType.Empty);
        var keep = Ground(cell, PotionStrength);
        Ground(cell, PotionFrost, 3);
        Ground(cell + 1, PotionFrost);
        Ground(cell + 2, PotionToxicGas, 2);
        var outside = Ground(cell + 3, PotionHealing);
        DungeonViewSnapshot? snapshot = null;
        _arch.Context.RegisterEvent<DungeonStateUpdatedEvent>(e => snapshot = e.Snapshot);
        var start = Time;
        await Act(HeroIntent.Throw(Give(Icefruit).ItemId, cell));
        var breaks = snapshot!.Feedback.Where(e => e.Kind == DungeonFeedbackKind.PotionShattered).Select(e => e.Label);
        Assert.Equal(new[] { Icefruit, PotionFrost, PotionFrost, PotionToxicGas }, breaks);
        Assert.Equal(start + 1, Time);
        Assert.Contains(Floor.Items, i => i.ItemId == keep.ItemId);
        Assert.Contains(Floor.Items, i => i.ItemId == outside.ItemId);
        Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == BlandfruitChunks);
        Assert.DoesNotContain(Floor.Items, i => i.Cell >= cell && i.Cell <= cell + 2 &&
            i.DefinitionId is PotionFrost or PotionToxicGas);
        Assert.True(Floor.ToxicGas.ContainsKey(cell + 2));
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.True(Floor.ToxicGas.ContainsKey(cell + 2));
        Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == BlandfruitChunks);
    }

    [Fact]
    public async Task P303_FlameBurnsScrollAndDewAndCooksInWaterButProtectsUpgrade()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.SetTerrain(cell + 1, TerrainType.Water);
        Ground(cell, Dewdrop);
        Ground(cell, ScrollIdentify, 2);
        Ground(cell, ScrollUpgrade);
        Ground(cell, FrozenCarpaccio, 3);
        Ground(cell + 1, MysteryMeat);
        await Act(HeroIntent.Throw(Give(PotionLiquidFlame).ItemId, cell));
        Assert.DoesNotContain(Floor.Items, i => i.Cell == cell && i.DefinitionId is Dewdrop or ScrollIdentify);
        Assert.Equal(3, Assert.Single(Floor.Items, i => i.Cell == cell && i.DefinitionId == ChargrilledMeat).Quantity);
        Assert.Contains(Floor.Items, i => i.Cell == cell && i.DefinitionId == ScrollUpgrade);
        Assert.Contains(Floor.Items, i => i.Cell == cell + 1 && i.DefinitionId == ChargrilledMeat);
    }

    [Theory]
    [InlineData(Firefruit, TerrainType.Well)]
    [InlineData(Firefruit, TerrainType.Chasm)]
    [InlineData(PotionLiquidFlame, TerrainType.Well)]
    [InlineData(PotionLiquidFlame, TerrainType.Chasm)]
    public async Task P303_WellAndPitPreserveWholeItems(string id, TerrainType terrain)
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, terrain);
        var item = Give(id);
        await Act(HeroIntent.Throw(item.ItemId, cell));
        Assert.Null(Bag.FindInBackpack(item.ItemId));
        var pile = terrain == TerrainType.Well ? Floor.Items : Floor.FallingItems;
        Assert.Contains(pile, i => i.ItemId == item.ItemId && i.DefinitionId == id);
        Assert.DoesNotContain(Floor.Items, i => i.DefinitionId == BlandfruitChunks);
        Assert.False(Bag.IsTypeIdentified(PotionLiquidFlame));
    }
}
