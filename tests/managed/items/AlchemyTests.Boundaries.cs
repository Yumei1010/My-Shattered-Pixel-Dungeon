using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;
using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed partial class AlchemyTests : EquipmentCommandFixture
{
    [Fact]
    public async Task SameStackCancelDuplicateReload()
    {
        int pot = Pot();
        var meat = Give(MysteryMeat, 2);
        int id = meat.ItemId;
        var command = HeroIntent.Brew(0, "stewed_meat_three_meat", id, id, id, pot);
        Hero.AlchemyEnergy = 7;
        await Act(command);
        Assert.Equal(2, meat.Quantity);
        meat.Quantity = 7;
        await Act(HeroIntent.CancelAlchemy(0));
        await Act(command);
        Assert.Equal(7, meat.Quantity);
        command = command with { AlchemySequence = 1 };
        await Act(command);
        await Resume();
        await Act(command);
        Assert.Equal((4, 3, 5), (Held(MysteryMeat).Quantity, Held(StewedMeat).Quantity, Hero.AlchemyEnergy));
    }

    [Fact]
    public async Task ToolkitPaysFirstAndRetainsPendingChoice()
    {
        var kit = Give(AlchemistsToolkit);
        await Act(HeroIntent.Equip(kit.ItemId));
        Hero.AlchemyEnergy = 56;
        await Act(HeroIntent.Artifact(kit.ItemId, ArtifactAction.Energize, option: 9));
        await Act(HeroIntent.Wait());
        kit.CurCharges = 4;
        int id = Give(TrinketCatalyst).ItemId;
        await Act(HeroIntent.Artifact(kit.ItemId, ArtifactAction.Brew));
        await Act(HeroIntent.Brew(0, "trinket_catalyst", id));
        Assert.Equal(0, kit.CurCharges);
        Assert.Equal(0, Hero.AlchemyEnergy);
        var pending = Hero.Alchemy.Choice!;
        Assert.NotNull(pending);
        await Act(HeroIntent.CancelAlchemy(1));
        await Act(HeroIntent.ChooseTrinket(1, id, 4));
        await Resume();
        Assert.Equal(pending, Hero.Alchemy.Choice);
        Assert.Equal(kit.ItemId, Hero.ToolkitId);
        var choose = HeroIntent.ChooseTrinket(1, id, 0);
        await Act(choose);
        await Act(choose);
        await Act(HeroIntent.CancelAlchemy(2));
        Assert.Equal(0, Hero.ToolkitId);
        Assert.Equal(1, Bag.CountByDefinition(pending.First));
        await Resume();
    }

    [Fact]
    public async Task MalformedChoiceOrCount()
    {
        Hero.AlchemyEnergy = 6;
        await Act(HeroIntent.Brew(0, "trinket_catalyst", Give(TrinketCatalyst).ItemId, pot: Pot()));
        await Resume();
        var path = new AtomicFileRunSaveStore(_dir).GetPrimaryPath(SaveFormatConstants.DefaultSlotId);
        foreach (var key in new[] { "sequence", "healingCooked", "first", "catalyst", "trap" })
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            var state = root["dungeon"]!["hero"]!["alchemy"]!;
            var choice = state["choice"]!;
            if (key == "first") choice[key] = choice["second"]!.GetValue<string>();
            else if (key == "catalyst") choice[key] = int.MaxValue;
            else state[key] = -1;
            Assert.False(RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).Success, key);
        }
    }

    [Fact]
    public async Task InstanceFlagDoesNotDiscloseUnknownType()
    {
        var potion = Give(PotionFrost);
        Assert.True(potion.Identified);
        Assert.False(Bag.IsTypeIdentified(PotionFrost));
        Assert.Null(Assert.Single(AlchemyRecipes.Find(Bag, potion.ItemId)).Product);
        Hero.AlchemyEnergy = 8;
        int pot = Pot();
        await Act(HeroIntent.Brew(0, "blizzard_brew_recipe", potion.ItemId, pot: pot));
        Assert.Equal(8, Hero.AlchemyEnergy);
        await Act(HeroIntent.Brew(0, "potion_to_exotic", potion.ItemId, pot: pot));
        await Resume();
        Assert.False(Held(PotionSnapFreeze).Identified);
        Assert.False(Bag.IsTypeIdentified(PotionSnapFreeze));
    }

    [Fact]
    public async Task PreviewDoesNotIdentifyOrLeak()
    {
        var item = ItemInstance.Create(Dungeon.AllocateItemId(Run), ScrollRecharging, 2, 0, false, false);
        Assert.True(Bag.TryCollect(item));
        var offers = await _arch.Context.SendQueryAsync(new GetAlchemyRecipesQuery(Run, item.ItemId));
        Assert.Equal(2, offers.Recipes.Length);
        Assert.All(offers.Recipes, o => Assert.Null(o.Product));
        Assert.False(item.Identified);
        await Act(HeroIntent.Brew(offers.Sequence, "scroll_to_stone", item.ItemId, pot: Pot()));
        Assert.True(item.Identified);
        Assert.Equal(2, Held(StoneOfShock).Quantity);
        await Resume();
        Assert.True(Held(ScrollRecharging).Identified);
    }

    [Fact]
    public async Task FullPackDropsProductAndRecovers()
    {
        int pot = Pot();
        var ingredient = Give(MysteryMeat, 2);
        while (!Bag.IsBackpackFull) Give(Dagger);
        Hero.AlchemyEnergy = 1;
        await Act(HeroIntent.Brew(0, "stewed_meat_one_meat", ingredient.ItemId, pot: pot));
        Assert.Equal(1, ingredient.Quantity);
        Assert.Null(Held(StewedMeat));
        await Resume();
        Assert.Contains(Floor.Items, i => i.Cell == Hero.Cell && i.DefinitionId == StewedMeat);
        await Act(HeroIntent.UseItem(ingredient.ItemId));
        await Act(HeroIntent.Wait());
        Assert.NotNull(Held(StewedMeat));
    }

    [Theory]
    [InlineData(PotionLiquidFlame, SummonElementalFire)]
    [InlineData(PotionFrost, SummonElementalFrost)]
    [InlineData(ScrollRecharging, SummonElementalShock)]
    [InlineData(ScrollTransmutation, SummonElementalChaos)]
    public async Task InfuseAndRecall(string infusion, string result)
    {
        Hero.AlchemyEnergy = 10;
        await Act(HeroIntent.Brew(0, "summon_elemental_recipe", Give(Embers).ItemId, pot: Pot()));
        int id = Held(SummonElemental).ItemId;
        await Act(HeroIntent.UseItem(id, Material(infusion).ItemId));
        Assert.Equal(6, Held(result).Quantity);
        await Act(HeroIntent.UseItem(id));
        await Resume();
        var ally = Assert.Single(Floor.Mobs.Values, m => m.ElementalSpell != null);
        Assert.True(ally.IsHeroAlly);
        Assert.Equal(result, ally.ElementalSpell);
        await Act(HeroIntent.UseItem(id));
        Assert.Equal(5, Held(result).Quantity);
        Assert.Single(Floor.Mobs.Values, m => m.ElementalSpell != null);
    }

    [Fact]
    public async Task P508_EnergizeIdentifiesTheRemainingScrollOnce()
    {
        int pot = Pot();
        var scroll = ItemInstance.Create(Dungeon.AllocateItemId(Run), ScrollRecharging, 2, 0, false, false);
        Assert.True(Bag.TryCollect(scroll));
        int id = scroll.ItemId;
        Assert.False(Bag.IsTypeIdentified(ScrollRecharging));
        await Act(HeroIntent.Energize(0, id, 3, pot));
        Assert.False(Bag.IsTypeIdentified(ScrollRecharging));
        await Act(HeroIntent.Energize(0, id, 1, pot));
        await Act(HeroIntent.Energize(0, id, 1, pot));
        await Resume();
        Assert.True(Bag.IsTypeIdentified(ScrollRecharging));
        Assert.Equal(1, Held(ScrollRecharging).Quantity);
        Assert.Equal(6, Hero.AlchemyEnergy);
    }

    [Fact]
    public async Task P508_EnergizeAllLeavesTheSelectedIngredientForBrewing()
    {
        int pot = Pot();
        var scroll = ItemInstance.Create(Dungeon.AllocateItemId(Run), ScrollRecharging, 3, 0, false, false);
        Assert.True(Bag.TryCollect(scroll));
        int id = scroll.ItemId;
        var all = HeroIntent.Energize(0, id, 2, pot, reserved: 1);
        foreach (int invalid in new[] { -1, 0, 2, 3, 4, int.MaxValue })
            await Act(all with { ReservedIngredients = invalid });
        await Act(all with { Quantity = 3 });
        Assert.False(Bag.IsTypeIdentified(ScrollRecharging));
        Assert.Equal(3, Held(ScrollRecharging).Quantity);
        Assert.Equal(0, Hero.AlchemyEnergy);
        await Act(all);
        await Act(all);
        Assert.Equal(12, Hero.AlchemyEnergy);
        Assert.Equal(id, Held(ScrollRecharging).ItemId);
        Assert.Equal(1, Held(ScrollRecharging).Quantity);
        Assert.True(Bag.IsTypeIdentified(ScrollRecharging));
        await Act(HeroIntent.Brew(1, "scroll_to_stone", id, pot: pot));
        await Resume();
        Assert.Equal(12, Hero.AlchemyEnergy);
        Assert.Null(Held(ScrollRecharging));
        Assert.Equal(2, Held(StoneOfShock).Quantity);
        Assert.Equal(2, Hero.Alchemy.Sequence);
    }

    [Fact]
    public async Task EnergyCrystalThenEnergyConversion()
    {
        Floor.Items.Add(GroundItemState.FromItemInstance(ItemInstance.Create(Dungeon.AllocateItemId(Run), EnergyCrystal, 5, 0, true, false), Hero.Cell));
        await Act(HeroIntent.Wait());
        Assert.Equal(5, Hero.AlchemyEnergy);
        int id = Give(PotionStamina, 3).ItemId;
        int pot = Pot();
        await Act(HeroIntent.Energize(0, id, 4, pot));
        await Act(HeroIntent.Energize(0, id, 1, Hero.Cell));
        await Act(HeroIntent.Energize(0, id, 3, pot));
        await Resume();
        Assert.Equal(35, Hero.AlchemyEnergy);
        Assert.Null(Held(PotionStamina));
    }

    [Fact]
    public async Task ResinUpgradeInfusionAndDismantle()
    {
        int pot = Pot();
        int id = Give(WandFrost).ItemId;
        await Act(HeroIntent.UseItem(Give(ArcaneResin, 3).ItemId, id));
        await Act(HeroIntent.UseItem(Held(ArcaneResin).ItemId, id));
        await Act(HeroIntent.UseItem(Give(MagicalInfusion).ItemId, id));
        await Act(HeroIntent.UseItem(Give(CurseInfusion).ItemId, id));
        await Resume();
        var wand = Held(WandFrost);
        Assert.Equal((2, 1, 3), (wand.Level, wand.ResinBonus, wand.EquipmentLevel));
        Hero.AlchemyEnergy = 5;
        var brew = HeroIntent.Brew(0, "arcane_resin", id, pot: pot);
        await Act(brew);
        Assert.Equal(5, Hero.AlchemyEnergy);
        await Act(HeroIntent.ReadScroll(Give(ScrollRemoveCurse).ItemId, id));
        Assert.Equal(2, wand.EquipmentLevel);
        await Act(brew);
        await Resume();
        Assert.Equal(4, Held(ArcaneResin).Quantity);
    }

    [Fact]
    public async Task BeaconReturnsToOriginalFloorAndCell()
    {
        int beacon = Give(BeaconOfReturning).ItemId;
        int start = Hero.Cell;
        await Act(HeroIntent.UseItem(beacon));
        Hero.Cell = Floor.ExitCell;
        await Act(HeroIntent.Descend());
        await Resume();
        Assert.Equal(2, Floor.Depth);
        await Act(HeroIntent.ReturnToBeacon(beacon));
        await Resume();
        Assert.Equal((1, start), (Floor.Depth, Hero.Cell));
        Assert.Null(Hero.Alchemy.Beacon);
        Assert.Null(Held(BeaconOfReturning));
    }
}
