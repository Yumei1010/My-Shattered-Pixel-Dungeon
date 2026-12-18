/*
 * Shattered Pixel Dungeon 4.0.3, items/wands/CursedWand.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum CursedEffect
{
    BurnAndFreeze, Regrow, Teleport, Gas, Area, Bubbles, RandomWand, Ooze,
    Plant, Transfer, Explosion, Lightning, Geyser, Flock, Levitate, Alarm,
    FireBall, Colors, Invulnerability, ForestFire
}

public static class CursedWandRules
{
    public static CursedEffect Roll(IRandomStream rng, bool hasTarget, bool canPlant)
    {
        float roll = rng.NextFloat(100);
        if (roll < 60) return (CursedEffect)rng.NextInt(8);
        if (roll < 90)
        {
            // 无角色或不能种植时只重抽组内效果。
            while (true)
            {
                var result = CursedEffect.Plant + rng.NextInt(8);
                if (result == CursedEffect.Plant && !canPlant) continue;
                if (result is CursedEffect.Transfer or CursedEffect.Levitate && !hasTarget) continue;
                return result;
            }
        }
        // 稀有组目前只抽取已接入的结果。
        return roll < 99 ? CursedEffect.FireBall + rng.NextInt(3) : CursedEffect.ForestFire;
    }
}
