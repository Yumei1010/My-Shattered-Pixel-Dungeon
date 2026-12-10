/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Char.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.simulation.combat;

public readonly record struct CombatAttackOutcome(bool Hit, bool Surprise, int Damage);

/// <summary>
/// 原版命中/闪避/突袭必中/护甲减伤/升级经验曲线纯规则函数（无 Godot 依赖）。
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
        bool surpriseAttack = false)
    {
        ArgumentNullException.ThrowIfNull(rng);

        var hit = surpriseAttack || rng.NextFloat(MathF.Max(1f, attackSkill)) >= rng.NextFloat(MathF.Max(1f, defenseSkill));
        if (!hit)
            return new CombatAttackOutcome(Hit: false, Surprise: false, Damage: 0);

        // 原版近战伤害采用 NormalIntRange（三角分布均值集中），护甲减伤同样为 NormalIntRange(0, drMax)。
        var raw = surpriseAttack && maxDamage > minDamage
            ? rng.NextInt((minDamage + maxDamage) / 2, maxDamage + 1)
            : rng.NormalIntRange(minDamage, maxDamage);
        var dr = defenseDrMax > 0 ? rng.NormalIntRange(0, defenseDrMax) : 0;
        var effective = Math.Max(0, raw - dr);
        return new CombatAttackOutcome(Hit: true, Surprise: surpriseAttack, Damage: effective);
    }

    public static int MaxExpForLevel(int level) => 5 + Math.Max(1, level) * 5;
}
