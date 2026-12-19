/*
 * Shattered Pixel Dungeon 4.0.3, items/food, items/Generator and items/potions/Potion, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class SeedRules
{
    // Generator.SEED 默认抽样顺序与图集顺序不同。任务种子可以加工，但不参与随机掉落。
    private static readonly (string Seed, string Potion, string Fruit, int Weight)[] Entries =
    [
        (SeedRotberry, PotionStrength, Rotfruit, 0),
        (SeedSungrass, PotionHealing, Sunfruit, 2),
        (SeedFadeleaf, PotionMindVision, Fadefruit, 2),
        (SeedIcecap, PotionFrost, Icefruit, 2),
        (SeedFirebloom, PotionLiquidFlame, Firefruit, 2),
        (SeedSorrowmoss, PotionToxicGas, Sorrowfruit, 2),
        (SeedSwiftthistle, PotionHaste, Swiftfruit, 2),
        (SeedBlindweed, PotionInvisibility, Blindfruit, 2),
        (SeedStormvine, PotionLevitation, Stormfruit, 2),
        (SeedEarthroot, PotionParalyticGas, Earthfruit, 2),
        (SeedMageroyal, PotionPurity, Dreamfruit, 2),
        (SeedStarflower, PotionExperience, Starfruit, 1)
    ];

    private static readonly string[] WeightedSeeds = Entries.SelectMany(e => Enumerable.Repeat(e.Seed, e.Weight)).ToArray();

    // 楼层生成已使用整数抽样，保留其随机流消费方式。
    internal static string RollStandard(IRandomStream rng) => WeightedSeeds[rng.NextInt(WeightedSeeds.Length)];
    public static string RollDefault(IRandomStream rng) => WeightedSeeds[(int)rng.NextFloat(WeightedSeeds.Length)];
    public static string? PotionFor(string seed) => Entries.FirstOrDefault(e => e.Seed == seed).Potion;
    public static string? CookedFruit(string seed) => Entries.FirstOrDefault(e => e.Seed == seed).Fruit;
    public static string? PotionInFruit(string fruit) => Entries.FirstOrDefault(e => e.Fruit == fruit).Potion;
}
