/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record TrinketChoice(int Catalyst, string First, string Second, string Third, string Fourth)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string[] Options => [First, Second, Third, Fourth];

    internal static TrinketChoice Draw(int id, IRandomStream rng)
    {
        var pool = TrinketRules.Definitions.Where(d => d.Category == ItemCategory.Trinket).Select(d => d.Id).ToList();
        string Pick()
        {
            int i = (int)rng.NextFloat(pool.Count);
            var choice = pool[i];
            pool.RemoveAt(i);
            return choice;
        }
        return new(id, Pick(), Pick(), Pick(), Pick());
    }
}

public sealed record BeaconLocation(int Depth, int Branch, int Cell);

public readonly record struct AlchemyState(long Sequence, int HealingCooked, TrinketChoice? Choice = null,
    BeaconLocation? Beacon = null, TrapKind? Trap = null, int MightLevels = 0)
{
    public bool Valid(HeroBelongingsState bag) =>
        Sequence is >= 0 and < long.MaxValue - 1 && HealingCooked is >= 0 and <= 10 && HealingCooked <= Sequence && MightLevels is >= 0 and <= 5 &&
        (Trap == null || Enum.IsDefined(Trap.Value)) &&
        (Choice == null || Sequence > 0 && bag.FindInBackpack(Choice.Catalyst) is { DefinitionId: TrinketCatalyst, Cursed: false } &&
            Choice.Options.Distinct().Count() == 4 && Choice.Options.All(id => id != null &&
                ItemCatalog.TryGet(id, out var def) && def.Category == ItemCategory.Trinket));
}

public static class AlchemyEnergy
{
    public static int Value(ItemInstance item, int count) => Value(item.Definition, item.Quantity, count);

    public static int Value(ItemDefinition item, int quantity, int count)
    {
        if (count > int.MaxValue / 12 || count <= 0 || count > quantity || count != 1 && count != quantity) return 0;
        var id = item.Id;
        return id switch
        {
            GooBlob or MetalShard or SeedRotberry or SeedStarflower => 3 * count,
            StoneOfAugmentation or StoneOfEnchantment => 5 * count,
            Alchemize => count / 2,
            AquaBrew => count * 12 / 8,
            Recycle => count,
            TelekineticGrab => count * 10 / 8,
            WildEnergy or ReclaimTrap or BeaconOfReturning => count * 12 / 5,
            CurseInfusion => 3 * count,
            PhaseShift => 2 * count,
            MagicalInfusion => 12 * count,
            UnstableSpell or UnstableBrew or ElixirHoneyedHealing => 8 * count,
            _ => item.Category switch
            {
                ItemCategory.Potion => (PotionRules.KnowledgeKey(id) == id ? 6 : 10) * count,
                ItemCategory.Scroll => (ScrollRules.Exotic(id) ? 12 : 6) * count,
                ItemCategory.Seed => 2 * count,
                ItemCategory.Runestone => 3 * count,
                ItemCategory.Trinket => 5,
                ItemCategory.Brew or ItemCategory.Elixir => 12 * count,
                _ => 0
            }
        };
    }
}
