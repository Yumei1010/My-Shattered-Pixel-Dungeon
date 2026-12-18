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

public readonly record struct AttackRoll(float Accuracy, int Min, int Max,
    float Multiplier = 1, bool Hero = false, bool Surprise = false, bool Invisible = false,
    int ExcessStrength = 0, float SurpriseFloor = 0f, float DamageFactor = 1f,
    (int Min, int Max) Force = default, float ForceFactor = 1f, int CloverRank = 0);

public readonly record struct DefenseRoll(float Evasion, int DrMax,
    float Multiplier = 1, int DrMin = 0, int ArmorPenalty = 0,
    int? WeaponDr = null, int WeaponPenalty = 0, int Guard = 0, bool HasArmor = false, int Barkskin = 0, int FlatReduction = 0);

/// <summary>
/// 原版命中/闪避/突袭/额外力量加成/护甲减伤与超重惩罚/升级经验曲线纯规则函数（无 Godot 依赖）。
/// </summary>
public static class CombatRules
{
    public const int DefaultHeroViewDistance = 8;

    public const int InfiniteSkill = 1_000_000;

    public static bool Hits(IRandomStream rng, float accuracy, float evasion,
        float attackMultiplier = 1, float defenseMultiplier = 1)
    {
        if (evasion >= InfiniteSkill) return false;
        if (accuracy >= InfiniteSkill) return true;
        return rng.NextFloat(accuracy) * attackMultiplier >= rng.NextFloat(evasion) * defenseMultiplier;
    }

    public static int ResolveDamage(int raw, int dr, Func<int, int>? defenseProc = null,
        Func<int, int>? attackProc = null, bool vulnerable = false)
    {
        var defended = defenseProc?.Invoke(raw) ?? raw;
        if (defended < 0) return 0;
        var damage = Math.Max(0, defended - dr);
        if (vulnerable) damage = (int)(damage * 1.33f);
        return Math.Max(0, attackProc?.Invoke(damage) ?? damage);
    }

    public static int RollDefense(IRandomStream rng, DefenseRoll defense)
    {
        // 即使没有树肤，Char.drRoll 仍会抽取 N(0,0)。
        var dr = rng.NormalIntRange(0, defense.Barkskin);
        // 闪避强化的布甲可能为 0–0，仍须保留 Hero.drRoll 的护甲抽样。
        if (defense.HasArmor || defense.DrMax > 0)
            dr += Math.Max(0, rng.NormalIntRange(defense.DrMin, defense.DrMax) - defense.ArmorPenalty);
        if (defense.WeaponDr is { } weaponDr)
            dr += Math.Max(0, rng.NormalIntRange(0, weaponDr) - defense.WeaponPenalty);

        if (defense.Guard > 0) dr += rng.NormalIntRange(defense.Guard, 2 * defense.Guard);

        return dr + defense.FlatReduction;
    }

    public static CombatAttackOutcome RollAttack(IRandomStream rng, AttackRoll attack, DefenseRoll defense,
        Func<int, int>? defenseProc = null, Func<int, int>? attackProc = null, bool vulnerable = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var evasion = attack.Surprise && defense.Evasion < InfiniteSkill ? 0 : defense.Evasion;
        var accuracy = attack.Invisible && attack.Surprise ? InfiniteSkill : attack.Accuracy;
        if (!Hits(rng, accuracy, evasion, attack.Multiplier, defense.Multiplier))
            return new CombatAttackOutcome(false, false, 0);

        int dr = RollDefense(rng, defense);

        int DamageRoll(int min, int max)
        {
            // Hero.heroDamageIntRange 在无四叶草时仍进行概率检查。
            if (attack.Hero && rng.NextFloat() < .25f * attack.CloverRank)
                return rng.NextFloat() < .6f ? max : min;
            return rng.NormalIntRange(min, max);
        }

        var minDamage = attack.Min;
        if (attack.Surprise && attack.SurpriseFloor > 0f)
            minDamage += (int)MathF.Floor((attack.Max - minDamage) * attack.SurpriseFloor + 0.5f);
        var raw = DamageRoll(minDamage, Math.Max(minDamage, attack.Max));
        if (attack.DamageFactor != 1f)
            raw = (int)MathF.Floor(raw * attack.DamageFactor + 0.5f);
        if (attack.ExcessStrength > 0) raw += DamageRoll(0, attack.ExcessStrength);
        // Hero.damageRoll 在护甲结算前加入武力之戒，近战强化单独对附伤取整。
        if (attack.Force != default)
        {
            var bonus = rng.NormalIntRange(attack.Force.Min, attack.Force.Max);
            raw = Math.Max(0, raw + (int)MathF.Floor(bonus * attack.ForceFactor + 0.5f));
        }
        var effective = ResolveDamage(raw, dr, defenseProc, attackProc, vulnerable);
        return new CombatAttackOutcome(Hit: true, Surprise: attack.Surprise, Damage: effective);
    }

    public static int MaxExpForLevel(int level) => 5 + Math.Max(1, level) * 5;
}
