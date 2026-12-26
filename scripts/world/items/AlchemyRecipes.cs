/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record RecipeOffer(string Recipe, int Energy, string? Product, int Quantity = 1, int Units = 1);

public static class AlchemyRecipes
{
    public static RecipeOffer Catalyst { get; } = new("trinket_catalyst", 6, null);

    internal sealed record Formula(string Recipe, int Cost, string Product, int Count, string First,
        string? Second = null, int Units = 1);

    private static readonly Formula[] Fixed =
    [
        new("blizzard_brew_recipe", 8, BlizzardBrew, 1, PotionFrost),
        new("infernal_brew_recipe", 12, InfernalBrew, 1, PotionLiquidFlame),
        new("aqua_brew_recipe", 8, AquaBrew, 8, PotionStormClouds),
        new("shocking_brew_recipe", 10, ShockingBrew, 1, PotionParalyticGas),
        new("elixir_of_dragons_blood_recipe", 10, ElixirDragonsBlood, 1, PotionDragonsBreath),
        new("elixir_of_icy_touch_recipe", 6, ElixirIcyTouch, 1, PotionSnapFreeze),
        new("elixir_of_toxic_essence_recipe", 8, ElixirToxicEssence, 1, PotionCorrosiveGas),
        new("elixir_of_might_recipe", 16, ElixirMight, 1, PotionStrength),
        new("elixir_of_feather_fall_recipe", 10, ElixirFeatherFall, 1, PotionLevitation),
        new("magical_infusion_recipe", 12, MagicalInfusion, 1, ScrollUpgrade),
        new("beacon_of_returning_recipe", 12, BeaconOfReturning, 5, ScrollPassage),
        new("phase_shift_recipe", 10, PhaseShift, 6, ScrollTeleportation),
        new("recycle_recipe", 12, Recycle, 12, ScrollTransmutation),
        new("telekinetic_grab_recipe", 10, TelekineticGrab, 8, LiquidMetal, Units: 10),
        new("summon_elemental_recipe", 10, SummonElemental, 6, Embers),
        new("caustic_brew_recipe", 1, CausticBrew, 1, PotionToxicGas, GooBlob),
        new("elixir_of_arcane_armor_recipe", 8, ElixirArcaneArmor, 1, PotionEarthenArmor, GooBlob),
        new("elixir_of_aquatic_rejuvenation_recipe", 6, ElixirAquaticRejuvenation, 1, PotionHealing, GooBlob),
        new("elixir_of_honeyed_healing_recipe", 2, ElixirHoneyedHealing, 1, PotionHealing, ShatteredPot),
        new("curse_infusion_recipe", 6, CurseInfusion, 4, ScrollRemoveCurse, MetalShard),
        new("reclaim_trap_recipe", 8, ReclaimTrap, 5, ScrollMagicMapping, MetalShard),
        new("wild_energy_recipe", 4, WildEnergy, 5, ScrollRecharging, MetalShard),
        new("enhance_bomb", 6, ArcaneBomb, 1, Bomb, GooBlob),
        new("enhance_bomb", 1, Firebomb, 1, Bomb, PotionLiquidFlame),
        new("enhance_bomb", 2, FlashBangBomb, 1, Bomb, ScrollRecharging),
        new("enhance_bomb", 0, FrostBomb, 1, Bomb, PotionFrost),
        new("enhance_bomb", 3, HolyBomb, 1, Bomb, ScrollRemoveCurse),
        new("enhance_bomb", 1, Noisemaker, 1, Bomb, ScrollRage),
        new("enhance_bomb", 3, RegrowthBomb, 1, Bomb, PotionHealing),
        new("enhance_bomb", 6, ShrapnelBomb, 1, Bomb, MetalShard),
        new("enhance_bomb", 2, SmokeBombItem, 1, Bomb, PotionInvisibility),
        new("enhance_bomb", 0, WoollyBomb, 1, Bomb, ScrollMirrorImage)
    ];

    private static readonly Dictionary<string, string> Stones = new()
    {
        [ScrollIdentify] = StoneOfIntuition, [ScrollLullaby] = StoneOfDeepSleep,
        [ScrollMagicMapping] = StoneOfClairvoyance, [ScrollMirrorImage] = StoneOfFlock,
        [ScrollRage] = StoneOfAggression, [ScrollRecharging] = StoneOfShock,
        [ScrollRemoveCurse] = StoneOfDetectMagic, [ScrollRetribution] = StoneOfBlast,
        [ScrollTeleportation] = StoneOfBlink, [ScrollTerror] = StoneOfFear,
        [ScrollTransmutation] = StoneOfAugmentation, [ScrollUpgrade] = StoneOfEnchantment
    };

    // 每个槽位引用一个背包实例。相同 ID 可以占多个槽，但不能透支数量。
    // 手册复用固定配方，玩家加料后仍由 Find 核对实际堆数、鉴定状态和能量。
    internal static IEnumerable<Formula> GuideFormulas(int page) => Fixed.Where(f => page == (f.Recipe == "enhance_bomb"
        ? 5 : ItemCatalog.Get(f.Product).Category == ItemCategory.Spell ? 8 : 7));

    internal static string? StoneFor(string scroll) => Stones.GetValueOrDefault(scroll);

    public static bool Usable(ItemInstance item) => !item.Cursed && item.Definition.Category switch
    {
        ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Artifact or ItemCategory.SpiritBow
            or ItemCategory.Ring or ItemCategory.Bag or ItemCategory.Waterskin => false,
        ItemCategory.MissileWeapon => item.CursedKnown && item.CanUpgrade,
        ItemCategory.Wand => item.CursedKnown,
        _ => true
    };

    public static IEnumerable<RecipeOffer> Find(HeroBelongingsState bag, params int[] slots)
    {
        if (slots.Length is < 1 or > 3) yield break;
        var items = new ItemInstance[slots.Length];
        for (int n = 0; n < slots.Length; n++)
        {
            if (bag.FindInBackpack(slots[n]) is not { Cursed: false } item ||
                item.Quantity < slots.Count(id => id == item.ItemId)) yield break;
            items[n] = item;
        }
        bool Known(ItemInstance item) => item.Definition.UsesAppearanceTable
            ? bag.IsTypeIdentified(item.DefinitionId) : item.Identified;
        var first = items[0];
        var id = first.DefinitionId;
        if (items.Length == 1)
        {
            if (Stones.TryGetValue(id, out string? stone))
            {
                yield return new("scroll_to_stone", 0, Known(first) ? stone : null, 2);
                yield return new("scroll_to_exotic", 6, Known(first) ? ScrollRules.Counterpart(id) : null);
            }
            if (ItemCatalog.AllPotionIds.Contains(id))
                yield return new("potion_to_exotic", 4, Known(first) ? PotionRules.Counterpart(id) : null);
            if (first.Definition.Category == ItemCategory.Wand && first.CursedKnown)
                yield return new("arcane_resin", 5, ArcaneResin, first.Identified ? Resin(first) : 0);
            if (first.Definition is { Category: ItemCategory.MissileWeapon, Upgradable: true } && first.CursedKnown)
                yield return new("liquid_metal", 3, LiquidMetal, first.Identified ? Metal(first) : 0, first.Quantity);
            if (id == TrinketCatalyst) yield return Catalyst;
            if (TrinketRules.UpgradeCost(first) is int cost) yield return new("upgrade_trinket", cost, id);
        }
        if (items.All(Known))
        {
            foreach (var f in Fixed)
            {
                if (items.Length == 1 ? f.Second == null && id == f.First && first.Quantity >= f.Units :
                    items.Length == 2 && (id == f.First && items[1].DefinitionId == f.Second ||
                                          id == f.Second && items[1].DefinitionId == f.First))
                    yield return new(f.Recipe, f.Cost, f.Product, f.Count, f.Units);
            }
        }
        if (items.All(i => i.DefinitionId == MysteryMeat))
        {
            string number = items.Length switch { 1 => "one", 2 => "two", _ => "three" };
            yield return new($"stewed_meat_{number}_meat", Math.Min(items.Length, 2), StewedMeat, items.Length);
        }
        if (items.Length == 2)
        {
            var seed = items.FirstOrDefault(i => i.Definition.Category == ItemCategory.Seed);
            bool Has(ItemCategory c) => items.Any(i => i.Definition.Category == c);
            if (seed != null && items.Any(i => i.DefinitionId == Blandfruit) && SeedRules.CookedFruit(seed.DefinitionId) is { } fruit)
                yield return new("cook_fruit", 2, fruit);
            if (seed != null && Has(ItemCategory.Potion)) yield return new("unstable_brew", 1, UnstableBrew);
            if (Has(ItemCategory.Runestone) && Has(ItemCategory.Scroll)) yield return new("unstable_spell", 1, UnstableSpell);
            if (Has(ItemCategory.Runestone) && seed != null) yield return new("alchemize", 2, Alchemize, 8);
        }
        if (items.Length == 3)
        {
            if (items.All(i => SeedRules.PotionFor(i.DefinitionId) != null)) yield return new("seed_to_potion", 0, null);
            if (items.Any(i => i.DefinitionId == Ration) &&
                items.Any(i => i.DefinitionId is Pasty or PhantomMeat || i.DefinitionId.StartsWith("pasty__", StringComparison.Ordinal)) &&
                items.Any(i => i.DefinitionId is MysteryMeat or StewedMeat or ChargrilledMeat or FrozenCarpaccio))
                yield return new("meat_pie", 6, MeatPie);
        }
    }

    internal static int Resin(ItemInstance wand) => 2 * (wand.PermanentLevel + 1);
    internal static int Metal(ItemInstance missile) => (int)((missile.Quantity - .75f + .0075f * missile.Durability)
        * (5 * (missile.Definition.Tier + 1) * MathF.Pow(1.35f, Math.Min(5, missile.EquipmentLevel))) + .5f);

    internal static RecipeOffer Resolve(RecipeOffer offer, ItemInstance input) => offer.Recipe switch
    {
        "scroll_to_stone" => offer with { Product = Stones[input.DefinitionId] },
        "scroll_to_exotic" => offer with { Product = ScrollRules.Counterpart(input.DefinitionId) },
        "potion_to_exotic" => offer with { Product = PotionRules.Counterpart(input.DefinitionId) },
        "liquid_metal" => offer with { Quantity = Metal(input) },
        "arcane_resin" => offer with { Quantity = Resin(input) },
        _ => offer
    };
}
