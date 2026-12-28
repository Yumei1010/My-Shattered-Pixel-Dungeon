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
    public async Task PhaseShiftAimedAtBorderHitsTheFirstMobInsideTheMap()
    {
        await StartHero("mage");
        var mob = Target();
        int start = mob.Cell;
        int edge = Floor.Size.PointToCell(Floor.Size.Width - 1, Floor.Size.CellToPoint(Hero.Cell).Y);
        await Act(HeroIntent.CastAt(Give(PhaseShift).ItemId, edge));
        Assert.NotEqual(start, mob.Cell);
        Assert.Null(Held(PhaseShift));
    }

    private int Pot()
    {
        int cell = Hero.Cell - 1;
        Floor.SetTerrain(cell, TerrainType.Alchemy);
        return cell;
    }

    private ItemInstance Material(string id, int quantity = 1)
    {
        if (ItemCatalog.Get(id).UsesAppearanceTable) Bag.MarkTypeIdentified(id);
        return Give(id, quantity);
    }

    private ItemInstance Held(string id) => Bag.FindFirstInBackpackByDefinition(id)!;

    public static TheoryData<string, int, string, int, string> Recipes => new()
    {
        { "alchemize", 2, Alchemize, 8, "stone_of_shock seed_sungrass" },
        { "aqua_brew_recipe", 8, AquaBrew, 8, PotionStormClouds },
        { "arcane_resin", 5, ArcaneResin, 2, WandFrost },
        { "beacon_of_returning_recipe", 12, BeaconOfReturning, 5, ScrollPassage },
        { "blizzard_brew_recipe", 8, BlizzardBrew, 1, PotionFrost },
        { "caustic_brew_recipe", 1, CausticBrew, 1, "goo_blob potion_toxic_gas" },
        { "cook_fruit", 2, Sunfruit, 1, "seed_sungrass blandfruit" },
        { "curse_infusion_recipe", 6, CurseInfusion, 4, "metal_shard scroll_remove_curse" },
        { "elixir_of_aquatic_rejuvenation_recipe", 6, ElixirAquaticRejuvenation, 1, "goo_blob potion_healing" },
        { "elixir_of_arcane_armor_recipe", 8, ElixirArcaneArmor, 1, "goo_blob potion_of_earthen_armor" },
        { "elixir_of_dragons_blood_recipe", 10, ElixirDragonsBlood, 1, PotionDragonsBreath },
        { "elixir_of_feather_fall_recipe", 10, ElixirFeatherFall, 1, PotionLevitation },
        { "elixir_of_honeyed_healing_recipe", 2, ElixirHoneyedHealing, 1, "shattered_pot potion_healing" },
        { "elixir_of_icy_touch_recipe", 6, ElixirIcyTouch, 1, PotionSnapFreeze },
        { "elixir_of_might_recipe", 16, ElixirMight, 1, PotionStrength },
        { "elixir_of_toxic_essence_recipe", 8, ElixirToxicEssence, 1, PotionCorrosiveGas },
        { "enhance_bomb", 1, Firebomb, 1, "potion_liquid_flame bomb" },
        { "infernal_brew_recipe", 12, InfernalBrew, 1, PotionLiquidFlame },
        { "liquid_metal", 3, LiquidMetal, 10, ThrowingKnife },
        { "magical_infusion_recipe", 12, MagicalInfusion, 1, ScrollUpgrade },
        { "meat_pie", 6, MeatPie, 1, "ration phantom_meat frozen_carpaccio" },
        { "phase_shift_recipe", 10, PhaseShift, 6, ScrollTeleportation },
        { "potion_to_exotic", 4, PotionStamina, 1, PotionHaste },
        { "reclaim_trap_recipe", 8, ReclaimTrap, 5, "metal_shard scroll_magic_mapping" },
        { "recycle_recipe", 12, Recycle, 12, ScrollTransmutation },
        { "scroll_to_exotic", 6, ScrollForesight, 1, ScrollMagicMapping },
        { "scroll_to_stone", 0, StoneOfBlast, 2, ScrollRetribution },
        { "seed_to_potion", 0, PotionHealing, 1, "seed_sungrass seed_sungrass seed_sungrass" },
        { "shocking_brew_recipe", 10, ShockingBrew, 1, PotionParalyticGas },
        { "stewed_meat_one_meat", 1, StewedMeat, 1, MysteryMeat },
        { "stewed_meat_three_meat", 2, StewedMeat, 3, "mystery_meat mystery_meat mystery_meat" },
        { "stewed_meat_two_meat", 2, StewedMeat, 2, "mystery_meat mystery_meat" },
        { "summon_elemental_recipe", 10, SummonElemental, 6, Embers },
        { "telekinetic_grab_recipe", 10, TelekineticGrab, 8, LiquidMetal },
        { "trinket_catalyst", 6, TrinketCatalyst, 1, TrinketCatalyst },
        { "unstable_brew", 1, UnstableBrew, 1, "seed_icecap potion_haste" },
        { "unstable_spell", 1, UnstableSpell, 1, "stone_of_shock scroll_rage" },
        { "upgrade_trinket", 6, SaltCube, 1, SaltCube },
        { "wild_energy_recipe", 4, WildEnergy, 5, "metal_shard scroll_recharging" }
    };

#if DEBUG
    [Fact]
    public void FrozenCatalog()
    {
        var rows = EquipmentCatalogTests.Entries("recipes", package: "P3-07");
        var keys = rows.Where(r => !r.GetProperty("abstract").GetBoolean()).Select(r => r.GetProperty("id").GetString());
        Assert.Equal(keys.Order(), Recipes.Select(r => "recipe__" + r[0]).Order());
        var items = EquipmentCatalogTests.Entries("playable_entries", package: "P3-07");
        Assert.Equal(34, items.Length);
        foreach (var r in items)
        {
            string id = r.GetProperty("id").GetString()!;
            if (id is BeaconOfReturningSet or ReclaimTrapStored) id = r.GetProperty("base_entry_id").GetString()!;
            var instance = ItemInstance.Create(1, id, 1, 0, true, false);
            Assert.True(instance.Definition.Stackable);
            Assert.Equal(r.GetProperty("lifecycle").GetProperty("energy_val").GetInt32(), AlchemyEnergy.Value(instance, 1));
        }
    }
#endif

    [Theory, MemberData(nameof(Recipes))]
    public async Task P307_FromIngredientsThroughUse(string recipe, int energy, string output, int quantity, string inputs)
    {
        string[] ids = inputs.Split(' ');
        int pot = Pot();
        foreach (var group in ids.GroupBy(s => s))
            if (Held(group.Key) == null) Material(group.Key, group.Key == LiquidMetal ? 10 : group.Count());
        int[] slots = ids.Select(id => Held(id).ItemId).ToArray();
        var command = HeroIntent.Brew(0, recipe, slots[0], slots.ElementAtOrDefault(1), slots.ElementAtOrDefault(2), pot);
        int nextId = Dungeon.NextItemId;
        var offered = Assert.Single(AlchemyRecipes.Find(Bag, slots), x => x.Recipe == recipe);
        Assert.Equal(energy, offered.Energy);
        Hero.AlchemyEnergy = energy;
        await Act(command with { ItemId = int.MaxValue });
        Assert.Equal(energy, Hero.AlchemyEnergy);
        if (energy > 0)
        {
            Hero.AlchemyEnergy--;
            await Act(command);
            Assert.Equal(energy - 1, Hero.AlchemyEnergy);
            Hero.AlchemyEnergy++;
        }
        Assert.Equal(0, Hero.Alchemy.Sequence);
        Assert.Equal(nextId, Dungeon.NextItemId);
        await Act(command);
        Assert.Equal(1, Hero.Alchemy.Sequence);
        Assert.Equal(0, Hero.AlchemyEnergy);
        Assert.Equal(0, Time);
        await Act(command);
        Assert.Equal(1, Hero.Alchemy.Sequence);
        await Resume();
        if (output == TrinketCatalyst)
        {
            var options = Hero.Alchemy.Choice!.Options;
            Assert.Equal(4, options.Distinct().Count());
            await Act(HeroIntent.ChooseTrinket(1, slots[0], 2));
            Assert.Equal(1, Bag.Rank(options[2]));
            Assert.Null(Held(TrinketCatalyst));
            return;
        }
        var product = Held(output);
        Assert.NotNull(product);
        Assert.Equal(quantity, product.Quantity);
        if (output == SaltCube)
        {
            Assert.Equal(slots[0], product.ItemId);
            Assert.Equal(2, Bag.Rank(SaltCube));
            return;
        }
        Assert.Equal(nextId, product.ItemId);
        Assert.Equal(0, product.Level);
        Assert.All(ids, id => Assert.Null(Held(id)));
        int item = product.ItemId;
        int cell = Hero.Cell + 1;
        Floor.SetTerrain(cell, TerrainType.Empty);
        var action = HeroIntent.UseItem(item);
        if (product.Definition.Category == ItemCategory.Brew || output == StoneOfBlast) action = HeroIntent.Throw(item, cell);
        switch (output)
        {
            case Firebomb: action = HeroIntent.LightThrow(item, cell); break;
            case Alchemize: action = HeroIntent.UseItem(item, Give(SeedIcecap).ItemId); break;
            case ArcaneResin: action = HeroIntent.UseItem(item, Give(WandFrost).ItemId); break;
            case MagicalInfusion:
            case CurseInfusion: action = HeroIntent.UseItem(item, Hero.EquippedWeapon!.ItemId); break;
            case LiquidMetal:
                Held(ThrowingStone).Durability = 50;
                action = HeroIntent.UseItem(item, Held(ThrowingStone).ItemId);
                break;
            case Recycle: action = HeroIntent.UseItem(item, Give(PotionStamina).ItemId); break;
            case TelekineticGrab:
                Floor.Items.Add(GroundItemState.FromItemInstance(ItemInstance.Create(Dungeon.AllocateItemId(Run), Gold, 1, 0, true, false), cell));
                action = HeroIntent.CastAt(item, cell);
                break;
            case PhaseShift: action = HeroIntent.CastAt(item, Target().Cell); break;
            case WildEnergy: action = HeroIntent.CastAt(item, cell); break;
            case BeaconOfReturning:
                await Act(action);
                Assert.Equal(Hero.Cell, Hero.Alchemy.Beacon!.Cell);
                action = HeroIntent.ReturnToBeacon(item);
                break;
            case ReclaimTrap:
                Floor.Traps[cell] = new() { Kind = TrapKind.Alarm, Cell = cell, Visible = true };
                Floor.SetTerrain(cell, TerrainType.Trap);
                action = HeroIntent.CastAt(item, cell);
                await Act(action);
                Assert.Equal(TrapKind.Alarm, Hero.Alchemy.Trap);
                await Resume();
                break;
        }
        await Act(action);
        Assert.True(Bag.CountByDefinition(output) < quantity, output);
        await Resume();
    }
}
