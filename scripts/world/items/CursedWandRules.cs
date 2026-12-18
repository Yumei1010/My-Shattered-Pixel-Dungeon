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
    ForestFire, GoldenMimic, AbortRetryFail, Transmogrify, ShapeShift, SuperNova, SinkHole, GravityChaos
}

public enum CurseOrigin { Wand, Staff, WeaponProc }

public static class CursedWandRules
{
    public static CursedEffect Roll(IRandomStream rng, bool hasTarget, bool canPlant, bool canPolymorph, CurseOrigin origin, bool canFall, bool positive = false)
    {
        float roll = rng.NextFloat(100);
        if (roll < 60)
        {
            CursedEffect result;
            do result = (CursedEffect)rng.NextInt(8);
            while (result == CursedEffect.RandomWand && origin == CurseOrigin.WeaponProc ||
                positive && result == CursedEffect.Teleport && !hasTarget);
            return result;
        }
        if (roll < 90)
        {
            // 无角色或不能种植时只重抽组内效果。
            while (true)
            {
                var result = CursedEffect.Plant + rng.NextInt(8);
                if (result == CursedEffect.Plant && !canPlant) continue;
                if (!hasTarget && (result == CursedEffect.Transfer || !positive && result == CursedEffect.Levitate)) continue;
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
        while (true)
        {
            var result = CursedEffect.ForestFire + rng.NextInt(8);
            // 正向嬗变需要单独的免费天赋选择，不能走销毁法杖的普通分支。
            if (positive && result == CursedEffect.Transmogrify) continue;
            if (result == CursedEffect.Transmogrify && origin != CurseOrigin.Wand || result == CursedEffect.SinkHole && !canFall) continue;
            return result;
        }
    }

    // 存档中的伪装索引固定。只影响精灵，不能改变职业能力。
    private static readonly string[] Disguises = ["warrior", "mage", "rogue", "huntress", "duelist", "cleric"];
    public static string Disguise(int index) => Disguises[index];

    public static int PickDisguise(string heroClass, IRandomStream rng)
    {
        int index;
        do index = rng.NextInt(Disguises.Length);
        while (Disguises[index] == heroClass);
        return index;
    }

    private static readonly EquipmentGenerator Defaults = new(new JavaRandomStream(0));

    public static ItemInstance Prize(int itemId, int depth, bool transmogrify, IRandomStream rng)
    {
        // 神器尚未接入，耗尽神器池时改抽戒指。
        int category = rng.NextInt(4);
        if (category >= 2)
        {
            var pool = !transmogrify && category == 3 ? ItemCatalog.TransmutableWandIds : ItemCatalog.AllRingIds;
            string id = pool[rng.NextInt(pool.Count)];
            int level = transmogrify ? 1 + (rng.NextInt(3) == 0 ? 1 : 0) : rng.NextInt(5) == 0 ? 2 : 1;
            var magic = ItemInstance.Create(itemId, id, 1, level, false, transmogrify || rng.NextInt(10) < 3);
            magic.CursedKnown = transmogrify;
            return magic;
        }
        EquipmentRoll roll;
        do roll = Defaults.Roll(category == 0 ? ItemCategory.Weapon : ItemCategory.Armor, depth / 5, rng, useDefaults: true);
        while (transmogrify ? roll.Cursed : roll.Level < 1);
        var item = ItemInstance.Create(itemId, roll.DefinitionId, 1, roll.Level + (transmogrify ? 1 : 0), false, transmogrify || roll.Cursed);
        item.Modifier = roll.Modifier;
        item.Glyph = roll.Glyph;
        item.CursedKnown = transmogrify;
        return item;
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
