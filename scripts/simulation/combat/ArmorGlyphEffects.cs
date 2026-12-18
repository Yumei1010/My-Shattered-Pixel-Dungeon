/*
 * Shattered Pixel Dungeon 4.0.3, items/armor/glyphs and actors/buffs/Burning,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.simulation.combat;

public static class ArmorGlyphEffects
{
    public static CombatAttackOutcome RollAgainstHero(IRandomStream rng, HeroState hero, MobState? attacker,
        AttackRoll attack, DefenseRoll defense, Func<int, int>? attackProc = null)
    {
        if (hero.EquippedArmor?.Glyph == null)
            return CombatRules.RollAttack(rng, attack, defense, attackProc: attackProc);

        // 磐岩仅在命中判定中令闪避为零。减伤仍使用装备、力量和状态修正后的闪避。
        var hitDefense = hero.EquippedArmor?.Glyph?.Id == ArmorGlyphRules.Stone
            ? defense with { Evasion = 0f } : defense;
        return CombatRules.RollAttack(rng, attack, hitDefense,
            raw => OnHit(rng, hero, attacker, attack, defense, raw), attackProc);
    }

    public static int OnHit(IRandomStream rng, HeroState hero, MobState? attacker,
        AttackRoll attack, DefenseRoll defense, int raw)
    {
        var armor = hero.EquippedArmor;
        if (armor?.Glyph is not { } glyph) return raw;
        int level = Math.Max(0, armor.Level);
        float chance;
        switch (glyph.Id)
        {
            case ArmorGlyphRules.Stone:
                var accuracy = attack.Accuracy * attack.Multiplier;
                var evasion = defense.Evasion * defense.Multiplier * Power(hero);
                var hitChance = evasion >= accuracy
                    ? (evasion == 0f ? 1f : accuracy / evasion / 2f)
                    : 1f - evasion / accuracy / 2f;
                return (int)MathF.Ceiling(raw * Math.Clamp((1f + 3f * hitChance) / 4f, 0.25f, 1f));
            case ArmorGlyphRules.Potential:
                chance = (level + 1f) / (level + 6f) * Power(hero);
                if (rng.NextFloat() < chance)
                    foreach (var wand in hero.Belongings.Backpack)
                        if (wand.Definition.Category == ItemCategory.Wand)
                            WandAndRingRules.AddWandCharge(wand, Math.Max(1f, chance));
                break;
            case ArmorGlyphRules.Affection when attacker != null:
                chance = (level + 2f) / (level + 10f) * Power(hero);
                if (rng.NextFloat() < chance)
                {
                    BuffRules.ApplyDurationBuff(attacker.Buffs, BuffKind.Charm,
                        Round(10f * Math.Max(1f, chance)), hero.ActorId.Value);
                }
                break;
            case ArmorGlyphRules.Thorns when attacker != null:
                chance = (level + 2f) / (level + 12f) * Power(hero);
                if (rng.NextFloat() < chance)
                    BuffRules.SetBleeding(attacker.Buffs, Round((4f + level) * Math.Max(1f, chance)));
                break;
        }
        return raw;
    }

    public static void Trample(HeroState hero)
    {
        if (hero.EquippedArmor is { Glyph.Id: ArmorGlyphRules.Camouflage } armor)
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Invisibility,
                Round((3f + armor.Level / 2f) * Power(hero)));
    }

    public static bool TryIgnite(HeroState hero, IRandomStream rng, float duration = BuffRules.BurningDuration)
    {
        if (hero.EquippedArmor?.Glyph?.Id != ArmorGlyphRules.Brimstone)
        {
            BuffRules.ApplyBurning(hero.Buffs, duration);
            return BuffRules.HasBuff(hero.Buffs, BuffKind.Burning);
        }

        var chance = 2f * (Power(hero) - 1f);
        var cap = Round(chance * 4f);
        var gain = (int)chance + (rng.NextFloat() < chance % 1f ? 1 : 0);
        var state = hero.Warrior;
        if (gain > 0 && state.Barrier < cap)
            hero.Warrior = state with
            {
                Barrier = Math.Min(cap, state.Barrier + gain),
                BarrierFromGlyph = true,
                Decay = 0f
            };
        return false;
    }

    private static int Round(float amount) => (int)MathF.Floor(amount + 0.5f);
    private static float Power(HeroState hero) => WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
}
