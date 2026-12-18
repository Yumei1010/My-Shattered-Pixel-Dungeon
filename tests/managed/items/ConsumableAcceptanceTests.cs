using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class ConsumableAcceptanceTests : EquipmentCommandFixture
{
    private int NextCell()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.Traps.Remove(cell);
        Floor.Plants.Remove(cell);
        return cell;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P303_LastSlotPicksTopOfHeapEvenWhenOlder(bool resume)
    {
        var torch = Give(Torch);
        var pot = Give(Honeypot);
        await Act(HeroIntent.Drop(pot.ItemId));
        await Act(HeroIntent.Drop(torch.ItemId));
        int free = HeroBelongingsState.BackpackCapacity - Bag.UsedSlots;
        for (int i = 1; i < free; i++) Give(Ankh);
        Assert.Equal(HeroBelongingsState.BackpackCapacity - 1, Bag.UsedSlots);
        if (resume) await Resume();
        float before = Time;
        await Act(HeroIntent.Wait());
        Assert.Equal(before + 1, Time);
        Assert.NotNull(Bag.FindInBackpack(torch.ItemId));
        Assert.Equal(pot.ItemId, Assert.Single(Floor.Items, i => i.Cell == Hero.Cell).ItemId);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, false, PotionFrost)]
    [InlineData(false, true, false, PotionFrost)]
    [InlineData(true, false, false, PotionFrost)]
    [InlineData(true, true, true, PotionFrost)]
    public async Task P303_ShatterTopBottleFirst(bool purityLast, bool resume, bool merge, string trigger = StoneOfBlast)
    {
        int n = NextCell();
        var purity = Give(PotionPurity, merge ? 2 : 1);
        var gas = Give(PotionToxicGas);
        if (merge) await Act(HeroIntent.Drop(purity.ItemId));
        await Act(HeroIntent.Drop(purityLast ? gas.ItemId : purity.ItemId));
        await Act(HeroIntent.Drop(purityLast ? purity.ItemId : gas.ItemId));
        var source = Give(trigger);
        Assert.Equal(2, Floor.Items.Count(i => i.Cell == Hero.Cell));
        if (resume) await Resume();
        float before = Time;
        await Act(HeroIntent.Throw(source.ItemId, n));
        Assert.Equal(before + 1, Time);
        Assert.Null(Bag.FindInBackpack(source.ItemId));
        Assert.DoesNotContain(Floor.Items, i => i.Cell == Hero.Cell);
        // Heap.drop puts the last dropped stack on top. Purity clears only gas already present.
        Assert.Equal(purityLast, Floor.ToxicGas.Count > 0);
    }

    [Fact]
    public async Task P303_RejectedLightDoesNotTickAnotherFuseOrRevealPotion()
    {
        var potion = Give(PotionToxicGas);
        bool known = Bag.IsTypeIdentified(PotionToxicGas);
        int n = NextCell();
        await Act(HeroIntent.LightThrow(Give(SmokeBombItem).ItemId, n));
        await Resume();
        float before = Time;
        await Act(HeroIntent.LightThrow(potion.ItemId, n));
        Assert.Equal(before, Time);
        Assert.Equal(known, Bag.IsTypeIdentified(PotionToxicGas));
        Assert.NotNull(Bag.FindInBackpack(potion.ItemId));
        Assert.Equal(1, Assert.Single(Floor.Items, i => i.IsLit).FuseTurns);
        Assert.Empty(Floor.SmokeScreen);
        await Act(HeroIntent.Wait());
        Assert.NotEmpty(Floor.SmokeScreen);
    }

    [Fact]
    public async Task P303_ResurrectionCannotReplayAfterSecondLoad()
    {
        Give(Ankh);
        Give(Ankh);
        int torch = Give(Torch).ItemId;
        int death = Hero.Cell;
        Hero.Hp = 1;
        await Act(HeroIntent.LightThrow(Give(ArcaneBomb).ItemId, NextCell()));
        await Act(HeroIntent.Wait());
        await Resume();
        Assert.True(Hero.PendingResurrection);
        float before = Time;
        await Act(HeroIntent.Resurrect(torch));
        await Resume();
        int cell = Hero.Cell;
        await Act(HeroIntent.Resurrect(torch));
        Assert.False(Hero.PendingResurrection);
        Assert.Equal(before, Time);
        Assert.Equal(cell, Hero.Cell);
        Assert.NotNull(Bag.FindInBackpack(torch));
        Assert.Equal(0, Bag.CountByDefinition(Ankh));
        Assert.Single(Floor.Heaps[death].Items, i => i.DefinitionId == Ankh);
    }
}
