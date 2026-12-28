/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Hunger.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Regeneration.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Bleeding.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Burning.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Poison.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Healing.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Ooze.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.simulation.buffs;

public readonly record struct HungerTickResult(
    int StarvationDamage,
    bool BecameHungry,
    bool BecameStarving);

public readonly record struct BuffTickResult(
    BuffKind Kind,
    int Damage,
    int Healed,
    bool WashedOffByWater,
    bool Expired);

/// <summary>
/// 原版 v4.0.3 饥饿、自然回复与核心持续 Buff 的纯确定性规则函数（无 Godot 依赖）。
/// </summary>
public static class BuffRules
{
    public const float BurningDuration = 8f;
    public const float OozeDuration = 20f;
    public const float PotionHealingPercentPerTick = 0.25f;
    public const float HasteDuration = 20f;
    public const float InvisibilityDuration = 20f;
    public const float LevitationDuration = 20f;
    public const float MindVisionDuration = 20f;
    public const float AwarenessDuration = 2f;
    public const float BlobImmunityDuration = 20f;
    public const float RechargingDuration = 30f;
    public const float FrostDuration = 10f;
    public const float ParalysisDuration = 10f;
    public const float BlindnessDuration = 10f;
    public const float TerrorDuration = 20f;
    public const float MagicChargeDuration = 4f;
    public const float BlessDuration = 30f;

    public static int ComputePotionHealingTotal(int maxHp) =>
        (int)(0.8f * maxHp + 14);

    /// <summary>
    /// 推进 1 回合（TICK=1f）饥饿度：遵循 HUNGRY=300 / STARVING=450 与 partialDamage += maxHp/1000f (>1 扣血)。
    /// </summary>
    public static HungerTickResult TickHungerOneTurn(HeroHungerState hunger, int maxHp, float rate = 1)
    {
        ArgumentNullException.ThrowIfNull(hunger);
        var wasHungry = hunger.Level >= HeroHungerState.HungryThreshold;
        var wasStarving = hunger.IsStarving;

        if (!wasStarving)
        {
            hunger.Level += rate;
            if (hunger.Level >= HeroHungerState.StarvingThreshold)
            {
                hunger.Level = HeroHungerState.StarvingThreshold;
                return new HungerTickResult(StarvationDamage: 1, BecameHungry: false, BecameStarving: true);
            }

            var becameHungry = !wasHungry && hunger.Level >= HeroHungerState.HungryThreshold;
            return new HungerTickResult(StarvationDamage: 0, BecameHungry: becameHungry, BecameStarving: false);
        }

        hunger.PartialDamage += maxHp / 1000f * rate;
        var dmg = 0;
        if (hunger.PartialDamage > 1f)
        {
            dmg = (int)hunger.PartialDamage;
            hunger.PartialDamage -= dmg;
        }
        return new HungerTickResult(StarvationDamage: dmg, BecameHungry: false, BecameStarving: false);
    }

    /// <summary>
    /// 直接增减饱食度（正值为进食回复，负值为搜索等额外消耗，对应原版 Hunger.affectHunger）。
    /// </summary>
    public static HungerTickResult AffectHunger(HeroHungerState hunger, float energyDelta, int maxHp,
        List<ActorBuffState>? buffs = null)
    {
        if (energyDelta < 0 && buffs != null && GetBuff(buffs, BuffKind.WellFed) is { } fed)
        {
            fed.Remaining += energyDelta;
            if (fed.IsExpired) buffs.Remove(fed);
            return default;
        }
        ArgumentNullException.ThrowIfNull(hunger);
        var wasHungry = hunger.Level >= HeroHungerState.HungryThreshold;
        var wasStarving = hunger.IsStarving;

        hunger.Level -= energyDelta;
        if (hunger.Level < 0f)
        {
            hunger.Level = 0f;
            hunger.PartialDamage = 0f;
            return new HungerTickResult(0, false, false);
        }

        if (hunger.Level < HeroHungerState.StarvingThreshold)
        {
            hunger.PartialDamage = 0f;
            var becameHungry = !wasHungry && hunger.Level >= HeroHungerState.HungryThreshold;
            return new HungerTickResult(0, becameHungry, false);
        }

        var excess = hunger.Level - HeroHungerState.StarvingThreshold;
        hunger.Level = HeroHungerState.StarvingThreshold;

        var dmg = 0;
        if (!wasStarving)
            dmg += 1;

        if (excess > 0f)
        {
            hunger.PartialDamage += excess * (maxHp / 1000f);
            if (hunger.PartialDamage > 1f)
            {
                var extraDmg = (int)hunger.PartialDamage;
                hunger.PartialDamage -= extraDmg;
                dmg += extraDmg;
            }
        }

        return new HungerTickResult(dmg, false, !wasStarving);
    }

    /// <summary>
    /// 推进 1 回合自然回血：饥饿致饿晕（IsStarving）时停止回复，非饿晕时每 10 回合回复 1 HP。
    /// </summary>
    public static int TickNaturalRegenOneTurn(HeroHungerState hunger, int currentHp, int maxHp, float delay = HeroHungerState.RegenerationDelay)
    {
        ArgumentNullException.ThrowIfNull(hunger);
        if (currentHp <= 0 || currentHp >= maxHp || hunger.IsStarving)
            return 0;

        hunger.PartialRegen += 1f / delay;
        if (hunger.PartialRegen >= 1f)
        {
            var heal = (int)hunger.PartialRegen;
            hunger.PartialRegen -= heal;
            return Math.Min(maxHp - currentHp, heal);
        }

        return 0;
    }

    public static void ApplyBleeding(List<ActorBuffState> buffs, float intensity, IRandomStream rng)
    {
        SetBleeding(buffs, rng.NormalFloat(intensity * 0.5f, intensity));
    }

    public static void SetBleeding(List<ActorBuffState> buffs, float rolled)
    {
        if (IsImmuneToElementalHazard(buffs, BuffKind.Bleeding)) return;
        if (rolled <= 0f)
            return;
        var existing = buffs.FirstOrDefault(b => b.Kind == BuffKind.Bleeding);
        if (existing is null)
            buffs.Add(new ActorBuffState { Kind = BuffKind.Bleeding, Remaining = rolled });
        else
            existing.Remaining = MathF.Max(existing.Remaining, rolled);
    }

    public static void ApplyBurning(List<ActorBuffState> buffs, float duration = BurningDuration)
    {
        if (IsImmuneToElementalHazard(buffs, BuffKind.Burning))
            return;
        var existing = buffs.FirstOrDefault(b => b.Kind == BuffKind.Burning);
        if (existing is null)
            buffs.Add(new ActorBuffState { Kind = BuffKind.Burning, Remaining = duration, Acted = false });
        else
        {
            existing.Remaining = MathF.Max(existing.Remaining, duration);
            existing.Acted = false;
        }
    }

    public static void ApplyPoison(List<ActorBuffState> buffs, float duration)
    {
        if (duration <= 0f || IsImmuneToElementalHazard(buffs, BuffKind.Poison))
            return;
        var existing = buffs.FirstOrDefault(b => b.Kind == BuffKind.Poison);
        if (existing is null)
            buffs.Add(new ActorBuffState { Kind = BuffKind.Poison, Remaining = duration });
        else
            existing.Remaining = MathF.Max(existing.Remaining, duration);
    }

    public static void ApplyHealing(
        List<ActorBuffState> buffs,
        int amount,
        float percentPerTick = PotionHealingPercentPerTick,
        int flatPerTick = 0, int vialRank = 0)
    {
        amount = (int)(amount * (1 + .125f * vialRank) + .5f);
        if (amount <= 0 || HasBuff(buffs, BuffKind.SheepLife))
            return;
        var existing = buffs.FirstOrDefault(b => b.Kind == BuffKind.Healing);
        if (existing is null)
        {
            buffs.Add(new ActorBuffState
            {
                Kind = BuffKind.Healing,
                Remaining = amount,
                PercentPerTick = percentPerTick,
                FlatPerTick = flatPerTick, VialRank = vialRank
            });
        }
        else
        {
            existing.Remaining = MathF.Max(existing.Remaining, amount);
            existing.PercentPerTick = MathF.Max(existing.PercentPerTick, percentPerTick);
            existing.FlatPerTick = Math.Max(existing.FlatPerTick, flatPerTick);
            existing.VialRank = vialRank;
        }
    }

    public static void ApplyOoze(List<ActorBuffState> buffs, float duration = OozeDuration)
    {
        if (IsImmuneToElementalHazard(buffs, BuffKind.Ooze))
            return;
        var existing = buffs.FirstOrDefault(b => b.Kind == BuffKind.Ooze);
        if (existing is null)
            buffs.Add(new ActorBuffState { Kind = BuffKind.Ooze, Remaining = duration, Acted = false });
        else
        {
            existing.Remaining = MathF.Max(existing.Remaining, duration);
            existing.Acted = false;
        }
    }

    /// <summary>
    /// 治疗药水净化：按原版 PotionOfHealing.cure 清除中毒、残废、流血、致盲、眩晕和迟缓（不清除苛性淤泥 Ooze，淤泥需踩水洗去）。
    /// </summary>
    public static int CureByHealingPotion(List<ActorBuffState> buffs) =>
        buffs.RemoveAll(b => b.Kind is BuffKind.Poison or BuffKind.Bleeding or BuffKind.Cripple
            or BuffKind.Blindness or BuffKind.Slow or BuffKind.Vertigo);

    public static bool IsParalyzed(IReadOnlyList<ActorBuffState> buffs) =>
        HasBuff(buffs, BuffKind.Paralysis) || HasBuff(buffs, BuffKind.Frost) || HasBuff(buffs, BuffKind.MagicalSleep) || HasBuff(buffs, BuffKind.TimeStasis);

    public static bool HasBuff(IReadOnlyList<ActorBuffState> buffs, BuffKind kind) =>
        buffs.Any(b => b.Kind == kind && !b.IsExpired);

    public static ActorBuffState? GetBuff(IReadOnlyList<ActorBuffState> buffs, BuffKind kind) =>
        buffs.FirstOrDefault(b => b.Kind == kind && !b.IsExpired);

    public static bool RemoveBuff(List<ActorBuffState> buffs, BuffKind kind) =>
        buffs.RemoveAll(b => b.Kind == kind) > 0;

    internal static bool Negative(BuffKind kind) => kind is BuffKind.Vulnerable or BuffKind.Hex or BuffKind.Doom or BuffKind.Bleeding or BuffKind.Burning or BuffKind.Poison
        or BuffKind.Ooze or BuffKind.Chill or BuffKind.Frost or BuffKind.Paralysis or BuffKind.Blindness or BuffKind.Terror
        or BuffKind.Charm or BuffKind.Cripple or BuffKind.Corrosion or BuffKind.Wayward or BuffKind.Roots or BuffKind.Slow
        or BuffKind.Vertigo or BuffKind.Dread or BuffKind.Amok or BuffKind.Weakness or BuffKind.Aggression;

    public static void Cleanse(List<ActorBuffState> buffs)
    {
        buffs.RemoveAll(b => Negative(b.Kind));
        ApplyDurationBuff(buffs, BuffKind.Cleanse, 5);
    }

    public static bool IsImmuneToElementalHazard(IReadOnlyList<ActorBuffState> buffs, BuffKind kind) =>
        HasBuff(buffs, BuffKind.SheepLife)
        || kind == BuffKind.Burning && HasBuff(buffs, BuffKind.FireImbue)
        || kind is BuffKind.Frost or BuffKind.Chill && HasBuff(buffs, BuffKind.FrostImbue)
        || kind == BuffKind.Poison && HasBuff(buffs, BuffKind.ToxicImbue)
        || kind == BuffKind.Blindness && HasBuff(buffs, BuffKind.MagicalSight)
        || Negative(kind) && (HasBuff(buffs, BuffKind.Cleanse) || HasBuff(buffs, BuffKind.TimeStasis))
        || HasBuff(buffs, BuffKind.BlobImmunity)
        && kind is BuffKind.Poison or BuffKind.Burning or BuffKind.Ooze or BuffKind.Paralysis or BuffKind.Chill or BuffKind.Frost;

    public static ActorBuffState? AppendDuration(List<ActorBuffState> buffs, BuffKind kind,
        float duration, int flatPayload = 0)
    {
        if (!float.IsFinite(duration) || duration <= 0 || IsImmuneToElementalHazard(buffs, kind))
            return null;
        var buff = new ActorBuffState { Kind = kind, Remaining = duration, FlatPerTick = flatPayload };
        buffs.Add(buff);
        return buff;
    }

    public static ActorBuffState? AffectDuration(List<ActorBuffState> buffs, BuffKind kind, float duration)
    {
        if (!float.IsFinite(duration) || duration <= 0 || IsImmuneToElementalHazard(buffs, kind))
            return null;
        var existing = GetBuff(buffs, kind);
        if (existing is null) return AppendDuration(buffs, kind, duration);
        existing.Remaining += duration;
        return existing;
    }

    // prolong 从当前时刻计算下限，affect 在已有截止时间上追加。
    public static void ApplyDurationBuff(List<ActorBuffState> buffs, BuffKind kind,
        float duration, int flatPayload = 0)
    {
        if (!float.IsFinite(duration) || duration <= 0 || IsImmuneToElementalHazard(buffs, kind))
            return;
        var existing = GetBuff(buffs, kind);
        if (existing is null)
            AppendDuration(buffs, kind, duration, flatPayload);
        else
        {
            existing.Remaining = MathF.Max(existing.Remaining, duration);
            if (flatPayload > 0)
                existing.FlatPerTick = kind == BuffKind.Charm ? flatPayload : Math.Max(existing.FlatPerTick, flatPayload);
        }
    }

    public static void ResetTimeBubble(List<ActorBuffState> buffs)
    {
        var bubble = GetBuff(buffs, BuffKind.TimeBubble);
        if (bubble == null) AppendDuration(buffs, BuffKind.TimeBubble, 7);
        else bubble.Remaining = 7; // 包括触发动作本身，重置时保留延迟压格。
    }

    // 余额为零时气泡仍在。只有下一笔耗时超过容差才释放延迟踩踏。
    public static bool SpendTimeBubble(ActorBuffState bubble, float cost)
    {
        if (bubble.Remaining - cost < -0.001f) return false;
        bubble.Remaining = Math.Max(0, bubble.Remaining - cost);
        return true;
    }

    public static void RecoverCharm(List<ActorBuffState> buffs, int hits = 1)
    {
        if (GetBuff(buffs, BuffKind.Charm) is not { } charm) return;
        charm.Remaining -= 5f * hits;
        if (charm.IsExpired) buffs.Remove(charm);
    }

    public static bool IsCharmedBy(IReadOnlyList<ActorBuffState> buffs, int actorId) =>
        buffs.Any(b => b.Kind == BuffKind.Charm && !b.IsExpired && b.FlatPerTick == actorId);

    /// <summary>
    /// SPD 4.0.3 Chill.speedFactor 每剩余 1 回合降低 10%，最低为原速的一半。
    /// </summary>
    public static float ComputeChillSpeedMultiplier(IReadOnlyList<ActorBuffState> buffs, float sinceTick = 0f)
    {
        // Slow 在统一行动扣时处处理，与 Chill 互斥。
        if (HasBuff(buffs, BuffKind.Slow)) return 1f;
        var chill = GetBuff(buffs, BuffKind.Chill);
        if (chill is null)
            return 1f;
        // 状态按整拍递减。跟着小数耗时动作再移动时，用下一次结算前的实际剩余时间。
        var remaining = MathF.Max(0f, chill.Remaining - Math.Clamp(sinceTick, 0f, 1f));
        return MathF.Max(0.5f, 1f - 0.1f * remaining);
    }

    internal static int NextHealingAmount(ActorBuffState buff, int maxHp)
    {
        int left = (int)MathF.Round(buff.Remaining);
        if (left <= 0) return 0;
        int raw = (int)MathF.Round(left * buff.PercentPerTick, MidpointRounding.AwayFromZero) + buff.FlatPerTick;
        int heal = Math.Clamp(raw, 1, left);
        return buff.VialRank > 0 ? Math.Min(heal, TrinketRules.HealCap(buff.VialRank, maxHp)) : heal;
    }

    // SPD Bleeding.act / iconTextDisplay 采用 Java Math.round，半点强度也会造成最后 1 点伤害。
    internal static int BleedDamage(float level) => (int)MathF.Round(level, MidpointRounding.AwayFromZero);

    internal static int PoisonDamage(float remaining) => Math.Max(1, (int)((remaining - 1f) / 3f) + 1);

    internal static int OozeDamage(int depth, float remaining) =>
        depth > 5 ? 1 + depth / 5 : depth == 5 || (int)remaining % 2 == 0 ? 1 : 0;

    // 腐蚀强度以半点为单位。预测和结算使用相同的阈值和取整顺序。
    internal static (int Damage, int NextPower) CorrosionTick(int power, int depth)
    {
        int damage = power / 2;
        return (damage, power + (damage < depth / 2 + 2 ? 2 : 1));
    }

    /// <summary>
    /// 执行单个 Buff 的 1 回合结算（TICK=1f），严格复现原版公式与水格熄灭/清洗顺序。
    /// </summary>
    public static BuffTickResult TickBuffOneTurn(
        ActorBuffState buff,
        int depth,
        bool onWater,
        IRandomStream rng, int maxHp = 0)
    {
        ArgumentNullException.ThrowIfNull(buff);
        switch (buff.Kind)
        {
            case BuffKind.Healing:
            {
                var left = (int)MathF.Round(buff.Remaining);
                if (left <= 0)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Healing, 0, 0, false, true);
                }

                int heal = NextHealingAmount(buff, maxHp);
                buff.Remaining = left - heal;
                return new BuffTickResult(BuffKind.Healing, 0, heal, false, buff.Remaining <= 0f);
            }

            case BuffKind.Bleeding:
            {
                var dmg = BleedDamage(buff.Remaining);
                if (dmg <= 0)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Bleeding, 0, 0, false, true);
                }

                buff.Remaining = rng.NormalFloat(buff.Remaining * 0.5f, buff.Remaining);
                var expired = buff.IsExpired;
                if (expired)
                    buff.Remaining = 0f;
                return new BuffTickResult(BuffKind.Bleeding, dmg, 0, false, expired);
            }

            case BuffKind.Burning:
            {
                if (buff.Acted && onWater)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Burning, 0, 0, WashedOffByWater: true, Expired: true);
                }

                var dmg = rng.NormalIntRange(1, 3 + depth / 4);
                buff.Acted = true;
                buff.Remaining -= 1f;
                if (onWater)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Burning, dmg, 0, WashedOffByWater: true, Expired: true);
                }

                return new BuffTickResult(BuffKind.Burning, dmg, 0, false, buff.Remaining <= 0f);
            }

            case BuffKind.Corrosion:
            {
                var (damage, nextPower) = CorrosionTick(buff.FlatPerTick, depth);
                buff.FlatPerTick = nextPower;
                buff.Remaining -= 1f;
                return new BuffTickResult(buff.Kind, damage, 0, false, buff.Remaining <= 0);
            }
            case BuffKind.ConservedDamage:
                buff.Remaining -= Math.Max(0.1f, buff.Remaining * 0.025f);
                return new BuffTickResult(buff.Kind, 0, 0, false, buff.IsExpired);
            case BuffKind.Barrier:
                buff.PercentPerTick += Math.Min(1, buff.Remaining / 20f);
                if (buff.PercentPerTick >= 1) { buff.Remaining--; buff.PercentPerTick = 0; }
                return new BuffTickResult(buff.Kind, 0, 0, false, buff.IsExpired);
            case BuffKind.Corruption:
            {
                // 百回合损失一条生命，整数差分避免小生命值随从的累计误差。
                int elapsed = 100 - (int)buff.Remaining--;
                int loss = (elapsed + 1) * maxHp / 100 - elapsed * maxHp / 100;
                if (buff.Remaining <= 0) buff.Remaining = 100;
                return new BuffTickResult(buff.Kind, loss, 0, false, false);
            }
            case BuffKind.Poison:
            {
                if (buff.FlatPerTick > 0)
                {
                    buff.FlatPerTick--;
                    return new BuffTickResult(buff.Kind, 0, 0, false, false);
                }
                var dmg = PoisonDamage(buff.Remaining);
                buff.Remaining -= 1f;
                return new BuffTickResult(BuffKind.Poison, dmg, 0, false, buff.Remaining <= 0f);
            }

            case BuffKind.Ooze:
            {
                if (buff.Acted && onWater)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Ooze, 0, 0, WashedOffByWater: true, Expired: true);
                }

                int dmg = OozeDamage(depth, buff.Remaining);

                buff.Acted = true;
                buff.Remaining -= 1f;
                if (onWater)
                {
                    buff.Remaining = 0f;
                    return new BuffTickResult(BuffKind.Ooze, dmg, 0, WashedOffByWater: true, Expired: true);
                }

                return new BuffTickResult(BuffKind.Ooze, dmg, 0, false, buff.Remaining <= 0f);
            }

            case BuffKind.Sungrass:
            {
                buff.PartialHeal += (40f + maxHp) / 150f;
                int heal = buff.PartialHeal > 1 ? (int)buff.PartialHeal : 0;
                buff.PartialHeal -= heal;
                buff.Remaining -= heal;
                return new BuffTickResult(buff.Kind, 0, heal, false, buff.IsExpired);
            }
            case BuffKind.MagicalSleep:
            case BuffKind.RockArmor:
            case BuffKind.Doom:
            case BuffKind.Enthralled:
            case BuffKind.PrismaticGuard:
            case BuffKind.TimeBubble:
                // 气泡余额由行动者自己的耗时递减，不依赖世界时钟。
                return new BuffTickResult(buff.Kind, 0, 0, false, false);
            case BuffKind.WellFed:
                buff.Remaining--;
                return new BuffTickResult(buff.Kind, 0, buff.Remaining % 18 == 0 ? 1 : 0, false, buff.IsExpired);
            case BuffKind.Cleanse:
            case BuffKind.MagicalSight:
            case BuffKind.Stamina:
            case BuffKind.EarthenArmor:
            case BuffKind.MagicImmune:
            case BuffKind.Foresight:
            case BuffKind.HolyWeapon:
            case BuffKind.HolyWard:
            case BuffKind.Illuminated:
            case BuffKind.FeatherFall:
            case BuffKind.ArcaneArmor:
            case BuffKind.AquaHealing:
            case BuffKind.FireImbue:
            case BuffKind.FrostImbue:
            case BuffKind.ToxicImbue:
            case BuffKind.ArtifactRecharge:
            case BuffKind.ChallengeArena:
            case BuffKind.Vulnerable:
            case BuffKind.Hex:
            case BuffKind.Weakness:
            case BuffKind.Dread:
            case BuffKind.Light:
            case BuffKind.HeroDisguise:
            case BuffKind.GravityChaos:
            case BuffKind.TimeStasis:
            case BuffKind.Invulnerability:
            case BuffKind.SheepLife:
            case BuffKind.Aggression:
            case BuffKind.Drowsy:
            case BuffKind.Amok:
            case BuffKind.Barkskin:
            case BuffKind.Vertigo:
            case BuffKind.Slow:
            case BuffKind.Roots:
            case BuffKind.Haste:
            case BuffKind.Shadows:
            case BuffKind.Invisibility:
            case BuffKind.Wayward:
            case BuffKind.Blocking:
            case BuffKind.Adrenaline:
            case BuffKind.DartAwareness:
            case BuffKind.ShurikenCooldown:
            case BuffKind.Cripple:
            case BuffKind.Levitation:
            case BuffKind.MindVision:
            case BuffKind.Awareness:
            case BuffKind.BlobImmunity:
            case BuffKind.Recharging:
            case BuffKind.Chill:
            case BuffKind.Frost:
            case BuffKind.Paralysis:
            case BuffKind.Blindness:
            case BuffKind.Terror:
            case BuffKind.MagicCharge:
            case BuffKind.Charm:
            case BuffKind.Bless:
            {
                buff.Remaining -= 1f;
                return new BuffTickResult(buff.Kind, 0, 0, false, buff.Remaining <= 0f);
            }

            default:
                return new BuffTickResult(buff.Kind, 0, 0, false, true);
        }
    }

    public static string ToBuffKindId(BuffKind kind) => kind switch
    {
        BuffKind.WellFed => "well_fed",
        BuffKind.Barkskin => "barkskin",
        BuffKind.Sungrass => "sungrass",
        BuffKind.Cleanse => "cleanse",
        BuffKind.MagicalSight => "magical_sight",
        BuffKind.Stamina => "stamina",
        BuffKind.EarthenArmor => "earthen_armor",
        BuffKind.MagicImmune => "magic_immune",
        BuffKind.Foresight => "foresight",
        BuffKind.HolyWeapon => "holy_weapon",
        BuffKind.HolyWard => "holy_ward",
        BuffKind.Illuminated => "illuminated",
        BuffKind.FeatherFall => "feather_fall",
        BuffKind.ArcaneArmor => "arcane_armor",
        BuffKind.AquaHealing => "aqua_healing",
        BuffKind.FireImbue => "fire_imbue",
        BuffKind.FrostImbue => "frost_imbue",
        BuffKind.ToxicImbue => "toxic_imbue",
        BuffKind.ArtifactRecharge => "artifact_recharge",
        BuffKind.ChallengeArena => "challenge_arena",
        BuffKind.Vulnerable => "vulnerable",
        BuffKind.Hex => "hex",
        BuffKind.RockArmor => "rock_armor",
        BuffKind.Doom => "doom",
        BuffKind.Barrier => "barrier",
        BuffKind.Weakness => "weakness",
        BuffKind.Dread => "dread",
        BuffKind.Enthralled => "enthralled",
        BuffKind.PrismaticGuard => "prismatic_guard",
        BuffKind.Aggression => "aggression",
        BuffKind.Light => "light",
        BuffKind.HeroDisguise => "hero_disguise",
        BuffKind.GravityChaos => "gravity_chaos",
        BuffKind.TimeStasis => "time_stasis",
        BuffKind.Invulnerability => "invulnerability",
        BuffKind.SheepLife => "sheep_life",
        BuffKind.Amok => "amok",
        BuffKind.Drowsy => "drowsy",
        BuffKind.MagicalSleep => "magical_sleep",
        BuffKind.TimeBubble => "time_bubble",
        BuffKind.Vertigo => "vertigo",
        BuffKind.Slow => "slow",
        BuffKind.Roots => "roots",
        BuffKind.Wayward => "wayward",
        BuffKind.Blocking => "blocking",
        BuffKind.ConservedDamage => "conserved_damage",
        BuffKind.Corruption => "corruption",
        BuffKind.Adrenaline => "adrenaline",
        BuffKind.Bleeding => "bleeding",
        BuffKind.Burning => "burning",
        BuffKind.Poison => "poison",
        BuffKind.Healing => "healing",
        BuffKind.Ooze => "ooze",
        BuffKind.Haste => "haste",
        BuffKind.Invisibility => "invisibility",
        BuffKind.Shadows => "shadows",
        BuffKind.Cripple => "cripple",
        BuffKind.Corrosion => "corrosion",
        BuffKind.DartAwareness => "dart_awareness",
        BuffKind.ShurikenCooldown => "shuriken_cooldown",
        BuffKind.Levitation => "levitation",
        BuffKind.MindVision => "mind_vision",
        BuffKind.Awareness => "awareness",
        BuffKind.BlobImmunity => "blob_immunity",
        BuffKind.Recharging => "recharging",
        BuffKind.Chill => "chill",
        BuffKind.Frost => "frost",
        BuffKind.Paralysis => "paralysis",
        BuffKind.Blindness => "blindness",
        BuffKind.Terror => "terror",
        BuffKind.MagicCharge => "magic_charge",
        BuffKind.Bless => "bless",
        BuffKind.Charm => "charm",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported BuffKind.")
    };

    public static bool TryParseBuffKind(string? id, out BuffKind kind)
    {
        switch (id)
        {
            case "well_fed": kind = BuffKind.WellFed; return true;
            case "barkskin": kind = BuffKind.Barkskin; return true;
            case "sungrass": kind = BuffKind.Sungrass; return true;
            case "cleanse": kind = BuffKind.Cleanse; return true;
            case "magical_sight": kind = BuffKind.MagicalSight; return true;
            case "stamina": kind = BuffKind.Stamina; return true;
            case "earthen_armor": kind = BuffKind.EarthenArmor; return true;
            case "magic_immune": kind = BuffKind.MagicImmune; return true;
            case "foresight": kind = BuffKind.Foresight; return true;
            case "holy_weapon": kind = BuffKind.HolyWeapon; return true;
            case "holy_ward": kind = BuffKind.HolyWard; return true;
            case "illuminated": kind = BuffKind.Illuminated; return true;
            case "feather_fall": kind = BuffKind.FeatherFall; return true;
            case "arcane_armor": kind = BuffKind.ArcaneArmor; return true;
            case "aqua_healing": kind = BuffKind.AquaHealing; return true;
            case "fire_imbue": kind = BuffKind.FireImbue; return true;
            case "frost_imbue": kind = BuffKind.FrostImbue; return true;
            case "toxic_imbue": kind = BuffKind.ToxicImbue; return true;
            case "artifact_recharge": kind = BuffKind.ArtifactRecharge; return true;
            case "challenge_arena": kind = BuffKind.ChallengeArena; return true;
            case "vulnerable": kind = BuffKind.Vulnerable; return true;
            case "hex": kind = BuffKind.Hex; return true;
            case "rock_armor": kind = BuffKind.RockArmor; return true;
            case "doom": kind = BuffKind.Doom; return true;
            case "barrier": kind = BuffKind.Barrier; return true;
            case "weakness": kind = BuffKind.Weakness; return true;
            case "dread": kind = BuffKind.Dread; return true;
            case "enthralled": kind = BuffKind.Enthralled; return true;
            case "prismatic_guard": kind = BuffKind.PrismaticGuard; return true;
            case "drowsy": kind = BuffKind.Drowsy; return true;
            case "magical_sleep": kind = BuffKind.MagicalSleep; return true;
            case "aggression": kind = BuffKind.Aggression; return true;
            case "light": kind = BuffKind.Light; return true;
            case "hero_disguise": kind = BuffKind.HeroDisguise; return true;
            case "gravity_chaos": kind = BuffKind.GravityChaos; return true;
            case "time_stasis": kind = BuffKind.TimeStasis; return true;
            case "invulnerability": kind = BuffKind.Invulnerability; return true;
            case "sheep_life": kind = BuffKind.SheepLife; return true;
            case "amok": kind = BuffKind.Amok; return true;
            case "time_bubble": kind = BuffKind.TimeBubble; return true;
            case "vertigo": kind = BuffKind.Vertigo; return true;
            case "slow": kind = BuffKind.Slow; return true;
            case "roots": kind = BuffKind.Roots; return true;
            case "wayward": kind = BuffKind.Wayward; return true;
            case "blocking": kind = BuffKind.Blocking; return true;
            case "conserved_damage": kind = BuffKind.ConservedDamage; return true;
            case "corruption": kind = BuffKind.Corruption; return true;
            case "adrenaline": kind = BuffKind.Adrenaline; return true;
            case "bleeding": kind = BuffKind.Bleeding; return true;
            case "burning": kind = BuffKind.Burning; return true;
            case "poison": kind = BuffKind.Poison; return true;
            case "healing": kind = BuffKind.Healing; return true;
            case "ooze": kind = BuffKind.Ooze; return true;
            case "haste": kind = BuffKind.Haste; return true;
            case "invisibility": kind = BuffKind.Invisibility; return true;
            case "shadows": kind = BuffKind.Shadows; return true;
            case "corrosion": kind = BuffKind.Corrosion; return true;
            case "dart_awareness": kind = BuffKind.DartAwareness; return true;
            case "shuriken_cooldown": kind = BuffKind.ShurikenCooldown; return true;
            case "cripple": kind = BuffKind.Cripple; return true;
            case "levitation": kind = BuffKind.Levitation; return true;
            case "mind_vision": kind = BuffKind.MindVision; return true;
            case "awareness": kind = BuffKind.Awareness; return true;
            case "blob_immunity": kind = BuffKind.BlobImmunity; return true;
            case "recharging": kind = BuffKind.Recharging; return true;
            case "chill": kind = BuffKind.Chill; return true;
            case "frost": kind = BuffKind.Frost; return true;
            case "paralysis": kind = BuffKind.Paralysis; return true;
            case "blindness": kind = BuffKind.Blindness; return true;
            case "terror": kind = BuffKind.Terror; return true;
            case "magic_charge": kind = BuffKind.MagicCharge; return true;
            case "charm": kind = BuffKind.Charm; return true;
            case "bless": kind = BuffKind.Bless; return true;
            default: kind = default; return false;
        }
    }
}
