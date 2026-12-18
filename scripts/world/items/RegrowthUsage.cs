/*
 * Shattered Pixel Dungeon 4.0.3, items/wands/WandOfRegrowth.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record RegrowthUsage(int Used = 0, int Excess = 0)
{
    public static int Limit(int heroLevel, int level) => level >= 10 ? int.MaxValue :
        20 + heroLevel * (2 + level) * (1 + level / (50 - 5 * level));

    public float FurrowedChance(int limit) => Used < limit ? 0 : (Excess + 1f) / 5;

    public RegrowthUsage Spend(int charges, int limit)
    {
        if (Used >= limit) return new(Used, (int)Math.Min(int.MaxValue, (long)Excess + charges));
        long total = (long)Used + charges;
        return new((int)Math.Min(limit, total), (int)Math.Max(0, total - limit));
    }
}
