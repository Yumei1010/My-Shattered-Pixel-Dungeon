using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class BagShortcutTests : EquipmentCommandFixture
{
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
