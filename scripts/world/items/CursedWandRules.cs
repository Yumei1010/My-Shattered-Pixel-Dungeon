/*
 * Shattered Pixel Dungeon 4.0.3, items/wands/CursedWand.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum CursedEffect
{
    BurnAndFreeze, Regrow, Teleport, Gas, Area, Bubbles, RandomWand, Ooze,
    Plant, Transfer, Explosion, Lightning, Geyser, Flock, Levitate, Alarm,
    SheepPolymorph, CurseEquipment, InterFloorTeleport, SummonMonsters, FireBall, Colors, Invulnerability, Petrify,
    ForestFire
}

public static class CursedWandRules
{
    public static CursedEffect Roll(IRandomStream rng, bool hasTarget, bool canPlant, bool canPolymorph)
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
        if (roll < 99)
        {
            CursedEffect result;
            do result = CursedEffect.SheepPolymorph + rng.NextInt(8);
            while (result == CursedEffect.SheepPolymorph && !canPolymorph);
            return result;
        }
        return CursedEffect.ForestFire;
    }

    public static void CurseGear(HeroBelongingsState bag, IRandomStream rng)
    {
        var candidates = new[] { bag.EquippedWeapon, bag.EquippedArmor }.OfType<ItemInstance>()
            .Where(item => item.DefinitionId != ItemDefinitionId.MagesStaff).ToArray();
        if (candidates.Length == 0) return;
        var plain = candidates.Where(item => item.Glyph == null && item.Modifier == null).ToArray();
        var pool = plain.Length > 0 ? plain : candidates;
        var item = pool[rng.NextInt(pool.Length)];
        item.Cursed = item.CursedKnown = true;
        if (item.Definition.Category == ItemCategory.Armor)
            item.Glyph ??= ArmorGlyphRules.RollCurse(rng);
        else if (WeaponModifierRules.CanEnchant(item.Definition))
            item.Modifier ??= WeaponModifierRules.Roll(rng, null, curse: true);
    }

    public static int ReturnDepth(int depth, IRandomStream rng)
    {
        int start = Math.Max(1, depth - 10);
        int count = depth - start;
        int ticket = rng.NextInt(count * (count + 1) / 2);
        for (int i = 1; i <= count; i++)
            if ((ticket -= i) < 0) return start + i - 1;
        throw new InvalidOperationException("Invalid return destination.");
    }

    // 只在施法时从已接入的下水道常规怪物中抽取，不推进生成器的牌堆。
    public static MobKind SummonedMonster(int depth, IRandomStream rng)
    {
        ReadOnlySpan<MobKind> pool = depth switch
        {
            1 => [MobKind.Rat, MobKind.Rat, MobKind.Rat, MobKind.Snake],
            2 => [MobKind.Rat, MobKind.Rat, MobKind.Snake, MobKind.Gnoll, MobKind.Gnoll],
            3 => [MobKind.Rat, MobKind.Snake, MobKind.Gnoll, MobKind.Gnoll, MobKind.Gnoll, MobKind.Swarm, MobKind.Crab],
            _ => [MobKind.Gnoll, MobKind.Swarm, MobKind.Crab, MobKind.Crab]
        };
        return pool[rng.NextInt(pool.Length)];
    }
}
