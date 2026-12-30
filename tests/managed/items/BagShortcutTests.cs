using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class BagShortcutTests : EquipmentCommandFixture
{
    [Theory]
    [InlineData(MagicalHolster, ThrowingStone, true)]
    [InlineData(VelvetPouch, SeedSungrass, false)]
    [InlineData(ScrollHolder, ScrollLullaby, true)]
    [InlineData(PotionBandolier, PotionHaste, false)]
    [InlineData(PotionBandolier, PotionHaste, true)]
    public async Task GroundBagKeepsItsContentsAcrossReloadAndPickup(string bagId, string contentId, bool throwing)
    {
        int next = Hero.Cell + 1;
        Floor.SetTerrain(next, TerrainType.Empty);
        Floor.Plants.Remove(next);
        Floor.Traps.Remove(next);
        var content = Bag.FindFirstInBackpackByDefinition(contentId) ?? Give(contentId, 3);
        int item = content.ItemId, amount = content.Quantity;
        int container = (Bag.FindFirstInBackpackByDefinition(bagId) ?? Give(bagId)).ItemId;
        Assert.Equal(container, content.ContainerId);
        Hero.DewCharges = 7;
        Bag.QuickSlots.BindWaterskin(2);
        Bag.QuickSlots.BindItem(3, Bag.FindInBackpack(container)!);
        Bag.QuickSlots.BindItem(4, content);
        bool carriesWater = bagId == PotionBandolier;

        await Act(throwing ? HeroIntent.Throw(container, next) : HeroIntent.Drop(container));
        await Resume();
        Assert.Null(Bag.FindInBackpack(container));
        Assert.Null(Bag.FindInBackpack(item));
        Assert.Equal(throwing ? next : Hero.Cell, Assert.Single(Floor.Items, i => i.ItemId == container).Cell);
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == item);
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(3).Kind);
        Assert.Equal(QuickSlotBindingKind.Empty, Bag.QuickSlots.GetSlot(4).Kind);
        Assert.Equal(carriesWater, Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        Assert.Equal(carriesWater ? QuickSlotBindingKind.Empty : QuickSlotBindingKind.Waterskin, Bag.QuickSlots.GetSlot(2).Kind);

        if (!throwing) await Act(HeroIntent.Step(1, 0));
        await Act(HeroIntent.Step(throwing ? 1 : -1, 0));
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == container);
        Assert.Equal(bagId, Bag.FindInBackpack(container)!.DefinitionId);
        var restored = Assert.Single(Bag.Backpack, i => i.ItemId == item);
        Assert.Equal(container, restored.ContainerId);
        Assert.Equal(amount, restored.Quantity);
        Assert.False(Dungeon.BuildViewSnapshot().Hero.WaterskinLost);
        Assert.Equal(7, Hero.DewCharges);
    }

    [Theory]
    [InlineData(VelvetPouch, GooBlob, DarkGold)]
    [InlineData(VelvetPouch, MetalShard, DarkGold)]
    [InlineData(PotionBandolier, LiquidMetal, ArcaneResin)]
    [InlineData(ScrollHolder, Stylus, LiquidMetal)]
    [InlineData(ScrollHolder, ArcaneResin, LiquidMetal)]
    [InlineData(MagicalHolster, Bomb, Torch)]
    [InlineData(MagicalHolster, DoubleBomb, Torch)]
    [InlineData(MagicalHolster, ShrapnelBomb, Torch)]
    public async Task P301_PickupAndReloadCarriedAndDroppedBag(string bag, string kind, string invalid)
    {
        int container = (Bag.FindFirstInBackpackByDefinition(bag) ?? Give(bag)).ItemId;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.Plants.Remove(cell);
        Floor.Traps.Remove(cell);
        var ground = ItemInstance.Create(Dungeon.AllocateItemId(Run), kind, 1, 0, true, false);
        Floor.Items.Add(GroundItemState.FromItemInstance(ground, cell));
        await Act(HeroIntent.Step(1, 0));
        string collected = kind == DoubleBomb ? Bomb : kind;
        int quantity = kind == DoubleBomb ? 2 : 1;
        var item = Assert.Single(Bag.Backpack, i => i.DefinitionId == collected);
        Assert.Equal(container, item.ContainerId);
        Assert.Equal(quantity, item.Quantity);
        Assert.DoesNotContain(Floor.Items, i => i.ItemId == ground.ItemId);

        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        await Resume();
        Assert.Equal(container, Bag.FindInBackpack(item.ItemId)!.ContainerId);
        var carried = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        carried["dungeon"]!["hero"]!["backpack"]!.AsArray().Single(i => (int)i!["itemId"]! == item.ItemId)!
            ["definitionId"] = invalid;
        Assert.False(RunSaveCodec.DeserializeAndValidate(carried.ToJsonString()).Success);

        await Act(HeroIntent.Drop(container));
        await Resume();
        Assert.Null(Bag.FindInBackpack(item.ItemId));
        var dropped = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var contents = dropped["dungeon"]!["floors"]![0]!["items"]!.AsArray()
            .Single(i => (int)i!["itemId"]! == container)!["bagContents"]!.AsArray();
        contents.Single(i => (int)i!["itemId"]! == item.ItemId)!["definitionId"] = invalid;
        Assert.False(RunSaveCodec.DeserializeAndValidate(dropped.ToJsonString()).Success);

        await Act(HeroIntent.Step(-1, 0));
        await Act(HeroIntent.Step(1, 0));
        var restored = Assert.Single(Bag.Backpack, i => i.DefinitionId == collected);
        Assert.Equal((item.ItemId, container, quantity), (restored.ItemId, restored.ContainerId, restored.Quantity));
    }

    [Fact]
    public async Task P508_HolsterAndMissilesKeepIndependentSlotsAcrossThrowAndResume()
    {
        int stone = Bag.Backpack.Single(i => i.DefinitionId == ThrowingStone).ItemId;
        int holster = Give(MagicalHolster).ItemId;
        Assert.Equal(holster, Bag.FindInBackpack(stone)!.ContainerId);
        float before = Time;
        await Act(HeroIntent.BindQuickSlot(3, holster));
        Assert.Equal(before, Time);
        await Act(HeroIntent.Throw(stone, Target().Cell));
        await Resume();
        var view = Dungeon.BuildViewSnapshot().Hero;
        Assert.Equal(stone, view.QuickSlots[0].ItemId);
        Assert.True(view.QuickSlots[0].RequiresAim);
        Assert.Equal(holster, view.QuickSlots[3].ItemId);
        Assert.False(view.QuickSlots[3].RequiresAim);
        var remaining = view.Backpack.Single(i => i.ItemId == stone);
        Assert.Equal(holster, remaining.ContainerId);
        Assert.Equal(2, remaining.Quantity);
    }
}
