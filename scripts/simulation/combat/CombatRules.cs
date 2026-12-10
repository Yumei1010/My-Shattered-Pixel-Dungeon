/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Char.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/melee/MeleeWeapon.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.simulation.combat;

public readonly record struct CombatAttackOutcome(bool Hit, bool Surprise, int Damage);

/// <summary>
/// 原版命中/闪避/突袭必中/额外力量加成/护甲减伤与超重惩罚/升级经验曲线纯规则函数（无 Godot 依赖）。
/// </summary>
public static class CombatRules
{
    public const int DefaultHeroViewDistance = 8;

    public static CombatAttackOutcome RollAttack(
        IRandomStream rng,
        float attackSkill,
        float defenseSkill,
        int minDamage,
        int maxDamage,
        int defenseDrMax,
        bool surpriseAttack = false,
        int excessStrBonusMax = 0,
        float surpriseFloorRatio = 0.5f,
        int defenseDrMin = 0,
        int defenseDrPenalty = 0,
        int weaponDefenseBonus = 0)
    {
        ArgumentNullException.ThrowIfNull(rng);

        var hit = surpriseAttack || rng.NextFloat(MathF.Max(1f, attackSkill)) >= rng.NextFloat(MathF.Max(1f, defenseSkill));
        if (!hit)
            return new CombatAttackOutcome(Hit: false, Surprise: false, Damage: 0);

        int raw;
        if (surpriseAttack && maxDamage > minDamage)
        {
            var ratio = Math.Clamp(surpriseFloorRatio, 0f, 1f);
            var surpriseMin = minDamage + (int)MathF.Round(ratio * (maxDamage - minDamage));
            raw = rng.IntRange(Math.Clamp(surpriseMin, minDamage, maxDamage), maxDamage);
        }
        else
        {
            raw = rng.NormalIntRange(minDamage, Math.Max(minDamage, maxDamage));
        }

        // 原版 MeleeWeapon.damageRoll：额外力量加成在基础掷骰后叠加 Hero.heroDamageIntRange(0, exStr)（NormalIntRange）。
        if (excessStrBonusMax > 0)
            raw += rng.NormalIntRange(0, excessStrBonusMax);

        var dr = 0;
        if (defenseDrMax > 0)
        {
            var clampedMin = Math.Clamp(defenseDrMin, 0, defenseDrMax);
            dr = rng.NormalIntRange(clampedMin, defenseDrMax);
            if (defenseDrPenalty > 0)
                dr = Math.Max(0, dr - defenseDrPenalty);
        }

        if (weaponDefenseBonus > 0)
            dr += rng.NormalIntRange(0, weaponDefenseBonus);

        var effective = Math.Max(0, raw - dr);
        return new CombatAttackOutcome(Hit: true, Surprise: surpriseAttack, Damage: effective);
    }

    public static int MaxExpForLevel(int level) => 5 + Math.Max(1, level) * 5;
}
