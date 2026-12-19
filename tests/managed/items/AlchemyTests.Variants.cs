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
    [Theory]
    [InlineData(GooBlob, ArcaneBomb, 6)]
    [InlineData(PotionLiquidFlame, Firebomb, 1)]
    [InlineData(ScrollRecharging, FlashBangBomb, 2)]
    [InlineData(PotionFrost, FrostBomb, 0)]
    [InlineData(ScrollRemoveCurse, HolyBomb, 3)]
    [InlineData(ScrollRage, Noisemaker, 1)]
    [InlineData(PotionHealing, RegrowthBomb, 3)]
    [InlineData(MetalShard, ShrapnelBomb, 6)]
    [InlineData(PotionInvisibility, SmokeBombItem, 2)]
    [InlineData(ScrollMirrorImage, WoollyBomb, 0)]
    public async Task BombVariants(string input, string bomb, int cost)
    {
        int pot = Pot();
        int id = Material(input).ItemId;
        int source = Give(Bomb).ItemId;
        Hero.AlchemyEnergy = cost;
        await Act(HeroIntent.Brew(0, "enhance_bomb", source, id, pot: pot));
        Assert.Equal(0, Hero.AlchemyEnergy);
        Assert.Equal(1, Held(bomb).Quantity);
        Assert.Null(Held(input));
        Assert.Null(Held(Bomb));
    }

    [Fact]
    public async Task RefuseUnidentifiedOrCursedAndSplitMetal()
    {
        int pot = Pot();
        var unknown = ItemInstance.Create(Dungeon.AllocateItemId(Run), ScrollMagicMapping, 1, 0, false, false);
        Assert.True(Bag.TryCollect(unknown));
        Assert.DoesNotContain(AlchemyRecipes.Find(Bag, unknown.ItemId), o => o.Product == ReclaimTrap);
        Assert.Empty(AlchemyRecipes.Find(Bag, unknown.ItemId, Give(MetalShard).ItemId));
        var wand = Give(WandFrost);
        wand.Cursed = true;
        Assert.Empty(AlchemyRecipes.Find(Bag, wand.ItemId));
        wand.Cursed = wand.CursedKnown = false;
        Assert.Empty(AlchemyRecipes.Find(Bag, wand.ItemId));
        Hero.AlchemyEnergy = 10;
        int id = Give(LiquidMetal, 9).ItemId;
        var command = HeroIntent.Brew(0, "telekinetic_grab_recipe", id, pot: pot);
        await Act(command);
        Assert.Equal(10, Hero.AlchemyEnergy);
        Give(LiquidMetal, 2);
        await Act(command);
        Assert.Equal(1, Held(LiquidMetal).Quantity);
        Assert.Equal(8, Held(TelekineticGrab).Quantity);
    }

    [Fact]
    public async Task RecyclePreservesFamilyAndRarity()
    {
        int source = Give(Recycle, 8).ItemId;
        foreach (var id in new[] { PotionStrength, PotionStamina, ScrollUpgrade, ScrollForesight, StoneOfFlock, SeedIcecap, ChillingDart })
        {
            var def = ItemCatalog.Get(id);
            int next = Dungeon.NextItemId;
            await Act(HeroIntent.UseItem(source, Give(id).ItemId));
            Assert.Null(Held(id));
            Assert.Equal(next + 2, Dungeon.NextItemId);
            var result = Bag.FindInBackpack(next + 1);
            if (result == null) continue; // 与早先的产物合堆。
            Assert.Equal(def.Category, result.Definition.Category);
            if (def.Category == ItemCategory.Scroll) Assert.Equal(ScrollRules.Exotic(id), ScrollRules.Exotic(result.DefinitionId));
            if (def.Category == ItemCategory.Potion) Assert.Equal(PotionRules.KnowledgeKey(id) == id,
                PotionRules.KnowledgeKey(result.DefinitionId) == result.DefinitionId);
            if (id == ChillingDart) Assert.True(DartRules.IsTipped(result.DefinitionId));
        }
        await Act(HeroIntent.UseItem(source, Give(BlizzardBrew).ItemId));
        Assert.Equal(1, Held(Recycle).Quantity);
        await Resume();
    }

    [Fact]
    public async Task SaleAndEnergyAreExclusive()
    {
        int spell = Give(Alchemize, 2).ItemId;
        int id = Give(AquaBrew, 8).ItemId;
        Assert.Equal(12, AlchemyEnergy.Value(Held(AquaBrew), 8));
        await Act(HeroIntent.AlchemizeItem(spell, id, 8, sell: true));
        Assert.Equal((60, 0), (Hero.Gold, Hero.AlchemyEnergy));
        await Act(HeroIntent.AlchemizeItem(spell, Give(PotionHaste).ItemId));
        Assert.Null(Held(Alchemize));
        Assert.Equal((60, 6), (Hero.Gold, Hero.AlchemyEnergy));
    }

    [Fact]
    public async Task WaterConductsAndFieldsResume()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        for (int i = 1; i <= 5; i++) Floor.SetTerrain(cell + i, TerrainType.Water);
        await Act(HeroIntent.Throw(Give(ShockingBrew).ItemId, cell));
        Assert.Equal(19, Floor.Electricity[cell + 5]);
        await Resume();
        Assert.Equal(19, Floor.Electricity[cell + 5]);
        Assert.True(BuffRules.IsParalyzed(Hero.Buffs));
        // 强制等待会自动走完剩余麻痹回合。
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Electricity);
        Assert.False(BuffRules.IsParalyzed(Hero.Buffs));
    }

    [Fact]
    public async Task FireAndIceCancelAfterReload()
    {
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        Floor.Blizzard[cell] = Floor.Inferno[cell] = 120;
        await Resume();
        await Act(HeroIntent.Wait());
        Assert.Empty(Floor.Blizzard);
        Assert.Empty(Floor.Inferno);
        Assert.Empty(Floor.Freezing);
        Assert.Empty(Floor.LiquidFire);
    }

    [Theory]
    [InlineData("potion_to_exotic", PotionExperience, PotionDivineInspiration)]
    [InlineData("potion_to_exotic", PotionFrost, PotionSnapFreeze)]
    [InlineData("potion_to_exotic", PotionHaste, PotionStamina)]
    [InlineData("potion_to_exotic", PotionHealing, PotionShielding)]
    [InlineData("potion_to_exotic", PotionInvisibility, PotionShroudingFog)]
    [InlineData("potion_to_exotic", PotionLevitation, PotionStormClouds)]
    [InlineData("potion_to_exotic", PotionLiquidFlame, PotionDragonsBreath)]
    [InlineData("potion_to_exotic", PotionMindVision, PotionMagicalSight)]
    [InlineData("potion_to_exotic", PotionParalyticGas, PotionEarthenArmor)]
    [InlineData("potion_to_exotic", PotionPurity, PotionCleansing)]
    [InlineData("potion_to_exotic", PotionStrength, PotionMastery)]
    [InlineData("potion_to_exotic", PotionToxicGas, PotionCorrosiveGas)]
    [InlineData("scroll_to_exotic", ScrollIdentify, ScrollDivination)]
    [InlineData("scroll_to_exotic", ScrollLullaby, ScrollSirensSong)]
    [InlineData("scroll_to_exotic", ScrollMagicMapping, ScrollForesight)]
    [InlineData("scroll_to_exotic", ScrollMirrorImage, ScrollPrismaticImage)]
    [InlineData("scroll_to_exotic", ScrollRage, ScrollChallenge)]
    [InlineData("scroll_to_exotic", ScrollRecharging, ScrollMysticalEnergy)]
    [InlineData("scroll_to_exotic", ScrollRemoveCurse, ScrollAntiMagic)]
    [InlineData("scroll_to_exotic", ScrollRetribution, ScrollPsionicBlast)]
    [InlineData("scroll_to_exotic", ScrollTeleportation, ScrollPassage)]
    [InlineData("scroll_to_exotic", ScrollTerror, ScrollDread)]
    [InlineData("scroll_to_exotic", ScrollTransmutation, ScrollMetamorphosis)]
    [InlineData("scroll_to_exotic", ScrollUpgrade, ScrollEnchantment)]
    [InlineData("scroll_to_stone", ScrollIdentify, StoneOfIntuition)]
    [InlineData("scroll_to_stone", ScrollLullaby, StoneOfDeepSleep)]
    [InlineData("scroll_to_stone", ScrollMagicMapping, StoneOfClairvoyance)]
    [InlineData("scroll_to_stone", ScrollMirrorImage, StoneOfFlock)]
    [InlineData("scroll_to_stone", ScrollRage, StoneOfAggression)]
    [InlineData("scroll_to_stone", ScrollRecharging, StoneOfShock)]
    [InlineData("scroll_to_stone", ScrollRemoveCurse, StoneOfDetectMagic)]
    [InlineData("scroll_to_stone", ScrollRetribution, StoneOfBlast)]
    [InlineData("scroll_to_stone", ScrollTeleportation, StoneOfBlink)]
    [InlineData("scroll_to_stone", ScrollTerror, StoneOfFear)]
    [InlineData("scroll_to_stone", ScrollTransmutation, StoneOfAugmentation)]
    [InlineData("scroll_to_stone", ScrollUpgrade, StoneOfEnchantment)]
    [InlineData("seed_to_potion", SeedBlindweed, PotionInvisibility)]
    [InlineData("seed_to_potion", SeedEarthroot, PotionParalyticGas)]
    [InlineData("seed_to_potion", SeedFadeleaf, PotionMindVision)]
    [InlineData("seed_to_potion", SeedFirebloom, PotionLiquidFlame)]
    [InlineData("seed_to_potion", SeedIcecap, PotionFrost)]
    [InlineData("seed_to_potion", SeedMageroyal, PotionPurity)]
    [InlineData("seed_to_potion", SeedRotberry, PotionStrength)]
    [InlineData("seed_to_potion", SeedSorrowmoss, PotionToxicGas)]
    [InlineData("seed_to_potion", SeedStarflower, PotionExperience)]
    [InlineData("seed_to_potion", SeedStormvine, PotionLevitation)]
    [InlineData("seed_to_potion", SeedSungrass, PotionHealing)]
    [InlineData("seed_to_potion", SeedSwiftthistle, PotionHaste)]
    [InlineData("cook_fruit", SeedBlindweed, Blindfruit)]
    [InlineData("cook_fruit", SeedEarthroot, Earthfruit)]
    [InlineData("cook_fruit", SeedFadeleaf, Fadefruit)]
    [InlineData("cook_fruit", SeedFirebloom, Firefruit)]
    [InlineData("cook_fruit", SeedIcecap, Icefruit)]
    [InlineData("cook_fruit", SeedMageroyal, Dreamfruit)]
    [InlineData("cook_fruit", SeedRotberry, Rotfruit)]
    [InlineData("cook_fruit", SeedSorrowmoss, Sorrowfruit)]
    [InlineData("cook_fruit", SeedStarflower, Starfruit)]
    [InlineData("cook_fruit", SeedStormvine, Stormfruit)]
    [InlineData("cook_fruit", SeedSungrass, Sunfruit)]
    [InlineData("cook_fruit", SeedSwiftthistle, Swiftfruit)]
    public async Task MappedOutputs(string recipe, string input, string output)
    {
        int pot = Pot();
        Hero.AlchemyEnergy = 20;
        int id = Material(input, recipe == "seed_to_potion" ? 3 : 1).ItemId;
        int second = recipe switch { "cook_fruit" => Give(Blandfruit).ItemId, "seed_to_potion" => id, _ => 0 };
        await Act(HeroIntent.Brew(0, recipe, id, second, recipe == "seed_to_potion" ? id : 0, pot));
        Assert.Null(Held(input));
        Assert.Equal(recipe == "scroll_to_stone" ? 2 : 1, Held(output).Quantity);
        Assert.True(Held(output).Identified);
    }

    [Fact]
    public async Task EveryTrinketAndMaximum()
    {
        int pot = Pot();
        Hero.AlchemyEnergy = 2000;
        foreach (var def in ItemCatalog.All.Where(d => d.Category == ItemCategory.Trinket))
        {
            var item = Give(def.Id);
            for (int level = 0; level <= 3; level++)
            {
                var prior = Hero.AlchemyEnergy;
                var cost = def.Id is MossyClump or ParchmentScrap or WondrousResin ? 10 + 5 * level : 6 + 2 * level;
                await Act(HeroIntent.Brew(Hero.Alchemy.Sequence, "upgrade_trinket", item.ItemId, pot: pot));
                Assert.Equal(prior - (level == 3 ? 0 : cost), Hero.AlchemyEnergy);
                Assert.Equal(Math.Min(3, level + 1), item.Level);
            }
        }
        await Resume();
        Assert.Equal(17, Bag.Backpack.Count(i => i.Definition.Category == ItemCategory.Trinket && i.Level == 3));
    }

    [Fact]
    public async Task MixedSeedsReplayFromSave()
    {
        int pot = Pot();
        var action = HeroIntent.Brew(0, "seed_to_potion", Give(SeedSungrass).ItemId,
            Give(SeedIcecap).ItemId, Give(SeedFadeleaf).ItemId, pot);
        await Resume();
        await Act(action);
        var result = Assert.Single(Bag.Backpack, x => x.Definition.Category == ItemCategory.Potion);
        Assert.NotEqual(PotionStrength, result.DefinitionId);
        Assert.InRange(Hero.Alchemy.HealingCooked, 0, 1);
        await Resume();
        Assert.Equal(result.DefinitionId, Bag.FindInBackpack(result.ItemId)!.DefinitionId);
    }
}
