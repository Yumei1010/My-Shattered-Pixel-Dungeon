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
        AttackRoll attack, DefenseRoll defense, Func<int, int>? attackProc = null,
        int depth = 1, float now = 0f, Action<int>? repel = null, Action<string>? curse = null)
    {
        if (hero.ActiveGlyphArmor?.Glyph == null && hero.RootArmor == 0 && !BuffRules.HasBuff(hero.Buffs, BuffKind.RockArmor)
            && !BuffRules.HasBuff(hero.Buffs, BuffKind.HolyWard))
            return CombatRules.RollAttack(rng, attack, defense, attackProc: attackProc);

        // 磐岩仅在命中判定中令闪避为零。减伤仍使用装备、力量和状态修正后的闪避。
        var hitDefense = hero.ActiveGlyphArmor?.Glyph?.Id == ArmorGlyphRules.Stone
            ? defense with { Evasion = 0f } : defense;
        return CombatRules.RollAttack(rng, attack, hitDefense,
            raw => OnHit(rng, hero, attacker, attack, defense, raw, depth, repel, curse),
            damage =>
            {
                var immediate = Defer(hero, damage, now);
                return attackProc?.Invoke(immediate) ?? immediate;
            });
    }

    public static int OnHit(IRandomStream rng, HeroState hero, MobState? attacker,
        AttackRoll attack, DefenseRoll defense, int raw, int depth = 1, Action<int>? repel = null, Action<string>? curse = null)
    {
        if (hero.ActiveGlyphArmor?.Glyph is { Grade: GlyphGrade.Curse } glyph
            && ArmorGlyphRules.TriggersCurse(glyph.Id, Power(hero), rng))
        {
            curse?.Invoke(glyph.Id);
            // 定相即使未找到传送目标也抵消本次伤害。
            if (glyph.Id == ArmorGlyphRules.Displacement) return 0;
        }
        var damage = ApplyGlyph(rng, hero, attacker, attack, defense, raw, repel);
        if (!hero.MagicImmune && BuffRules.HasBuff(hero.Buffs, BuffKind.HolyWard))
            damage = Math.Max(0, damage - Round(Power(hero)));
        return AbsorbArmor(hero, damage, depth);
    }

    public static int AbsorbArmor(HeroState hero, int damage, int depth)
    {
        var block = RootBlock(hero.RootArmor, damage, depth);
        hero.RootArmor = Math.Max(0, hero.RootArmor - block);
        damage -= block;
        if (damage > 0 && BuffRules.GetBuff(hero.Buffs, BuffKind.RockArmor) is { } rocks)
        {
            int absorb = Math.Min((int)rocks.Remaining, (damage + 1) / 2);
            damage -= absorb;
            rocks.Remaining -= absorb;
            if (rocks.IsExpired) hero.Buffs.Remove(rocks);
        }
        return damage;
    }

    // 最后一次仍按楼层上限抵挡，随后移除剩余根甲。
    private static int RootBlock(int armor, int damage, int depth) =>
        armor <= 0 ? 0 : Math.Min(damage, (depth + 5) / 2);

    public static int ApplyRootArmor(MobState mob, int damage, int depth)
    {
        int block = RootBlock(mob.RootArmor, damage, depth);
        mob.RootArmor = Math.Max(0, mob.RootArmor - block);
        return damage - block;
    }

    private static int ApplyGlyph(IRandomStream rng, HeroState hero, MobState? attacker,
        AttackRoll attack, DefenseRoll defense, int raw, Action<int>? repel)
    {
        var armor = hero.ActiveGlyphArmor;
        if (armor?.Glyph is not { } glyph) return raw;
        int level = Math.Max(0, armor.EquipmentLevel);
        float chance;
        switch (glyph.Id)
        {
            case ArmorGlyphRules.Entanglement:
                chance = Power(hero) / 4f;
                if (rng.NextFloat() < chance)
                    hero.RootArmor = Math.Max(hero.RootArmor, Round((5f + 2f * level) * Math.Max(1f, chance)));
                break;
            case ArmorGlyphRules.Repulsion when repel != null:
                chance = (level + 1f) / (level + 5f) * Power(hero);
                if (rng.NextFloat() < chance) repel(Round(2f * Math.Max(1f, chance)));
                break;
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
                    foreach (var wand in hero.Belongings.EnumerateAllOwned())
                        if (wand.CastWandId != null)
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

    public static int Defer(HeroState hero, int damage, float now)
    {
        if (damage <= 0 || hero.Warrior.Protection > 0
            || hero.ActiveGlyphArmor is not { Glyph.Id: ArmorGlyphRules.Viscosity } armor) return damage;
        float fraction = (armor.EquipmentLevel + 1f) / (armor.EquipmentLevel + 4f) * Power(hero);
        if (fraction > 1f) damage = Round(damage / fraction);
        var amount = fraction > 1f ? damage : (int)MathF.Ceiling(damage * fraction);
        if (amount > 0)
        {
            if (hero.DeferredDamage == 0) hero.DeferredAt = now + 1f;
            hero.DeferredDamage = checked(hero.DeferredDamage + amount);
        }
        return damage - amount;
    }

    public static int TickDeferred(HeroState hero)
    {
        if (hero.DeferredDamage <= 0) return 0;
        int amount = Math.Max(1, (int)(hero.DeferredDamage * 0.1f));
        hero.DeferredDamage -= amount;
        hero.DeferredAt = hero.DeferredDamage > 0 ? hero.DeferredAt + 1f : 0f;
        return WarriorRules.Absorb(hero, amount);
    }

    public static int ResistMagic(HeroState hero, int damage, IRandomStream rng)
    {
        if (hero.MagicImmune) return 0;
        if (BuffRules.GetBuff(hero.Buffs, BuffKind.ArcaneArmor) is { } arcane)
            damage = Math.Max(0, damage - rng.IntRange(0, (int)MathF.Ceiling(arcane.Remaining / 80)));
        if (hero.ActiveGlyphArmor is not { Glyph.Id: ArmorGlyphRules.AntiMagic } armor) return damage;
        var power = Power(hero);
        int block = rng.NormalIntRange(Round(armor.EquipmentLevel * power), Round((3f + armor.EquipmentLevel * 1.5f) * power));
        return Math.Max(0, damage - block);
    }

    public static float DetectionChance(HeroState hero, int distance, bool sleeping)
    {
        var stealth = hero.ActiveGlyphArmor is { Glyph.Id: ArmorGlyphRules.Obfuscation } armor
            ? (1f + armor.EquipmentLevel / 3f) * Power(hero) : 0f;
        return 1f / ((sleeping ? distance : distance / 2f) + stealth);
    }

    public static void Trample(HeroState hero)
    {
        if (hero.ActiveGlyphArmor is { Glyph.Id: ArmorGlyphRules.Camouflage } armor)
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Invisibility,
                Round((3f + armor.EquipmentLevel / 2f) * Power(hero)));
    }

    public static bool TryIgnite(HeroState hero, IRandomStream rng, float duration = BuffRules.BurningDuration)
    {
        if (hero.ActiveGlyphArmor?.Glyph?.Id != ArmorGlyphRules.Brimstone)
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
                ExternalBarrier = true,
                Decay = 0f
            };
        return false;
    }

    private static int Round(float amount) => (int)MathF.Floor(amount + 0.5f);
    private static float Power(HeroState hero) => WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
}
