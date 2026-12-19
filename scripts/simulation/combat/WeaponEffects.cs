/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon, actors/Char.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.WeaponModifierRules;

namespace MyShatteredPixelDungeon.scripts.simulation.combat;

// 一次命中的临时结果。随机附魔与过量伤害只属于这次攻击，不挂到下一次攻击或存档上。
public readonly record struct WeaponHit(int Damage, string? Effect = null, float Power = 1, int Spent = 0);

public static class WeaponEffects
{
    public static int Round(float value) => (int)MathF.Floor(value + 0.5f);

    public static ItemInstance? Source(HeroState hero, ItemInstance? weapon) =>
        hero.MagicImmune ? null : weapon != null && DartRules.IsDart(weapon.DefinitionId)
        && hero.EquippedWeapon is { DefinitionId: ItemDefinitionId.Crossbow } bow ? bow : weapon;

    public static float Accuracy(HeroState hero, ItemInstance? weapon) =>
        weapon?.Modifier?.Id == Wayward && BuffRules.HasBuff(hero.Buffs, BuffKind.Wayward) ? 0.2f : 1f;

    public static float Chance(string id, int level, float healthFraction) => id switch
    {
        Blazing or Blooming => (level + 1f) / (level + 3f),
        Chilling or Eldritch => (level + 1f) / (level + 4f),
        Elastic => (level + 1f) / (level + 5f),
        Blocking or Lucky => (level + 4f) / (level + 40f),
        Corrupting => (level + 5f) / (level + 20f),
        Shocking => 1f / 3,
        Venomous or Vorpal or Wayward => 1f / 4,
        Vampiric => 0.05f + 0.25f * (1 - healthFraction),
        Annoying => 1f / 20,
        Dazzling or Friendly or Sacrificial => 1f / 10,
        Displacing => 1f / 12,
        Polarized => 0.5f,
        Pressurized or Wondrous => 1f / 8,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unsupported weapon proc.")
    };

    public static WeaponHit OnHit(HeroState hero, MobState target, ItemInstance? source,
        int damage, int depth, IRandomStream rng, MobState? ghost = null)
    {
        if (source?.Modifier is not { } modifier || modifier.Id == Projecting) return new(damage);
        source.CursedKnown = true;
        var missile = source.Definition.Category == ItemCategory.MissileWeapon;
        var level = Math.Max(0, source.EffectiveLevel(hero.Level) + (missile ? WandAndRingRules.ComputeSharpshootingLevelBonus(hero.Belongings) : 0));
        var arcana = ghost == null ? WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings) : 1f;
        var buffs = ghost?.Buffs ?? hero.Buffs;
        var id = modifier.Id;
        int spent = 0;
        if (id is Kinetic or Unstable && BuffRules.GetBuff(buffs, BuffKind.ConservedDamage) is { } stored)
        {
            spent = (int)MathF.Ceiling(stored.Remaining);
            buffs.Remove(stored);
        }
        if (id == Unstable) id = RollUnstable(rng);
        if (id == Kinetic) return new(damage + spent, id, arcana, modifier.Id == Unstable ? 0 : spent);
        if (id == Grim) return new(damage + spent, id, (0.5f + 0.05f * level) * arcana);
        if (id == Crystal)
        {
            if (!missile)
            {
                var delay = EquipmentRules.ComputeWeaponDelayFactor(source.Definition, level,
                    ghost == null ? hero.EffectiveStrength : int.MaxValue, source.Augment);
                if (ghost == null) delay /= WandAndRingRules.ComputeFurorAttackSpeedMultiplier(hero.Belongings);
                var dur = modifier.Durability - rng.NormalFloat(0.5f, 1.5f) * (100 / (50 - Math.Min(20, 20 * level / 6f))) * delay;
                var visual = Math.Clamp(modifier.Visual, dur - 10, dur);
                if (modifier.Visual > 10 && visual <= 10)
                {
                    dur = Math.Max(1, dur);
                    visual = Math.Max(1, visual);
                }
                if (modifier.Id == Crystal) source.Modifier = visual <= 0 ? null : new(Crystal, dur, visual);
            }
            return new(damage + spent + (int)MathF.Ceiling(damage * 0.33f * arcana), id);
        }
        if (id == Explosive)
        {
            float dur = modifier.Durability - Round(rng.NextInt(11) * arcana);
            bool warning = modifier.Durability > 50 && dur <= 50 || modifier.Durability > 10 && dur <= 10;
            bool explode = !warning && dur <= 0;
            source.Modifier = new(Explosive, explode ? dur + 100 : dur);
            return new(damage, explode ? Explosive : null);
        }
        if (id == Wayward && BuffRules.RemoveBuff(buffs, BuffKind.Wayward)) return new(damage);
        if (id == Friendly && BuffRules.IsCharmedBy(buffs, target.ActorId.Value)) damage = 0;
        if (id == Vorpal && target.Kind is MobKind.Statue or MobKind.Wraith) return new(damage + spent);
        var fraction = (ghost?.Hp ?? hero.Hp) / (float)(ghost?.MaxHp ?? hero.MaxHp);
        var chance = Chance(id, level, fraction) * arcana;
        if (rng.NextFloat() >= chance) return new(id == Polarized ? 0 : damage + spent);
        var power = Math.Max(1, chance);
        switch (id)
        {
            case Blazing:
                if (!BuffRules.HasBuff(target.Buffs, BuffKind.Burning))
                {
                    BuffRules.ApplyBurning(target.Buffs, 8);
                    power--;
                }
                if (power > 0) damage += Round(rng.NormalIntRange(1, 3 + depth / 4) * 0.67f * power);
                break;
            case Blocking:
                var previous = BuffRules.GetBuff(buffs, BuffKind.Blocking)?.FlatPerTick ?? 0;
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Blocking, 5, Math.Max(previous, Round(power * (2 + level))));
                break;
            case Chilling:
                var left = BuffRules.GetBuff(target.Buffs, BuffKind.Chill)?.Remaining ?? 0;
                BuffRules.AffectDuration(target.Buffs, BuffKind.Chill, Math.Min(3 * power, 6 * power - left));
                break;
            case Venomous when target.Kind is not (MobKind.Statue or MobKind.Wraith):
                bool first = !BuffRules.HasBuff(target.Buffs, BuffKind.Poison);
                var poison = BuffRules.AffectDuration(target.Buffs, BuffKind.Poison, power * (level / 2f + 3));
                if (first && poison != null) poison.FlatPerTick = 3;
                break;
            case Vampiric when !target.IsHeroAlly && !target.IsPassiveNpc && hero.IsAlive:
                int heal = Round(damage * 0.5f * power);
                if (ghost == null) hero.Hp = Math.Min(hero.MaxHp, hero.Hp + heal);
                else ghost.Hp = Math.Min(ghost.MaxHp, ghost.Hp + heal);
                break;
            case Polarized:
                damage = Round(1.5f * damage);
                break;
            case Sacrificial:
                var bleed = fraction * fraction * hero.MaxHp / 8;
                if (rng.NextFloat() < bleed) BuffRules.ApplyBleeding(buffs, Math.Max(1, bleed), rng);
                break;
            case Wayward:
                BuffRules.ApplyDurationBuff(buffs, BuffKind.Wayward, 10);
                break;
            case Blooming:
                float plants = (1.5f + 0.1f * level) * power;
                power = (int)plants + (rng.NextFloat() < plants % 1 ? 1 : 0);
                break;
        }
        return new(damage + spent, id, power);
    }

    public static int DealDamage(HeroState hero, MobState mob, WeaponHit hit, IRandomStream rng, MobState? ghost = null,
        Func<int, int>? applyAttack = null)
    {
        int before = mob.Hp;
        // Char.damage 的锋锐分支提前返回。只有严格超过剩余生命时才保留直接斩杀。
        if (hit.Effect == Vorpal && hit.Damage <= before)
        {
            BuffRules.ApplyBleeding(mob.Buffs, hit.Power * (2 + hit.Damage / 2f), rng);
            return 0;
        }
        int applied = applyAttack?.Invoke(hit.Damage) ?? mob.TakeDamage(hit.Damage, attack: true);
        if (hit.Effect == Grim && mob.IsAlive)
        {
            float missing = 1f - mob.Hp / (float)mob.MaxHp;
            if (rng.NextFloat() < hit.Power * missing * missing)
            {
                int extra = mob.IsBoss ? Round(mob.Hp * 0.5f) : mob.Hp;
                mob.Hp -= extra;
                return applied + extra;
            }
        }
        if (hit.Effect == Kinetic && !mob.IsHeroAlly)
        {
            int bonus = Round((applied - before - hit.Spent) * hit.Power);
            if (bonus > 0) BuffRules.ApplyDurationBuff(ghost?.Buffs ?? hero.Buffs, BuffKind.ConservedDamage, bonus);
        }
        return applied;
    }
}
