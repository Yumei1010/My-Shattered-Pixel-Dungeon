/*
 * Shattered Pixel Dungeon 4.0.3, items/Generator, bombs/Bomb, food/Pasty and actors/mobs.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum FoodHoliday
{
    None, LunarNewYear, AprilFools, Easter, Pride, ShatteredBirthday, Halloween, PixelBirthday, Winter, NewYear
}

public enum MeatSource { Crab, Piranha, PhantomPiranha, Albino, Spinner, GreatCrab }

public readonly record struct LootDrop(string Id, int Quantity = 1, int Page = 0);

public static class ItemLoot
{
    public static string? DrawArtifact(HashSet<string> allocated, IRandomStream rng)
    {
        var pool = ArtifactRules.Available(allocated);
        if (pool.Length == 0) return null;
        string id = pool[rng.NextInt(pool.Length)];
        allocated.Add(id);
        return id;
    }

    internal static string DefaultConsumable(IReadOnlyList<string> pool, IRandomStream rng)
    {
        ReadOnlySpan<int> weights = [0, 6, 4, 3, 3, 3, 2, 2, 2, 2, 2, 1];
        float pick = rng.NextFloat(30);
        for (int i = 1; i < weights.Length; i++)
            if ((pick -= weights[i]) < 0) return pool[i];
        return pool[^1];
    }

    public static string Food(IRandomStream rng, FoodHoliday holiday = FoodHoliday.None) =>
        rng.NextInt(5) < 4 ? Ration : holiday switch
        {
            FoodHoliday.None => Pasty,
            FoodHoliday.LunarNewYear => LunarFish,
            FoodHoliday.AprilFools => ChocolateAmulet,
            FoodHoliday.Easter => EasterEgg,
            FoodHoliday.Pride => RainbowPotion,
            FoodHoliday.ShatteredBirthday => ShatteredCake,
            FoodHoliday.Halloween => PumpkinPie,
            FoodHoliday.PixelBirthday => VanillaCake,
            FoodHoliday.Winter => CandyCane,
            FoodHoliday.NewYear => SparklingPotion,
            _ => throw new ArgumentOutOfRangeException(nameof(holiday))
        };

    public static string RandomBomb(IRandomStream rng) => rng.NextInt(4) == 0 ? DoubleBomb : Bomb;
    public static int BossMaterialCount(IRandomStream rng) => rng.NextFloat(10) switch { < 6 => 2, < 9 => 3, _ => 4 };

    public static LootDrop? Meat(MeatSource source, float multiplier, IRandomStream rng) => source switch
    {
        MeatSource.Piranha => new(MysteryMeat),
        MeatSource.PhantomPiranha => new(PhantomMeat),
        MeatSource.GreatCrab => new(MysteryMeat, 2),
        MeatSource.Albino when rng.NextFloat() < multiplier => new(MysteryMeat),
        MeatSource.Crab when rng.NextFloat() < .167f * multiplier => new(MysteryMeat),
        MeatSource.Spinner when rng.NextFloat() < .125f * multiplier => new(MysteryMeat),
        _ => null
    };
}
