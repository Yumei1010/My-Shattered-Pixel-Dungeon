/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/wands/*.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/rings/*.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.mechanics;

namespace MyShatteredPixelDungeon.scripts.world.items;

/// <summary>
/// 原版 v4.0.3 法杖充能/伤害/弹道与 12 种戒指数值曲线纯规则函数（无 Godot 依赖）。
/// </summary>
public static class WandAndRingRules
{
    public static void AddWandCharge(ItemInstance wand, float amount)
    {
        wand.PartialCharge += amount;
        while (wand.PartialCharge >= 1f && wand.CurCharges < wand.MaxCharges)
        {
            wand.PartialCharge -= 1f;
            wand.CurCharges++;
        }
        if (wand.CurCharges >= wand.MaxCharges) wand.PartialCharge = 0f;
    }

    public const float WandZapTime = 1.0f;
    public const int MaxWandChargesCap = 10;
    public const float WandBaseChargeDelay = 10f;
    public const float WandScalingChargeAddition = 40f;
    public const float WandNormalScaleFactor = 0.875f;
    public const float RechargingBuffBonusPerTurn = 0.25f;
    public const float WandUsesToIdentify = 10f;
    public const float WandIdentificationLimit = WandUsesToIdentify / 2;

    public static void GainWandExperience(ItemInstance wand, float levelFraction)
    {
        if (!wand.Identified)
            wand.AvailableUsesToId = Math.Min(WandIdentificationLimit,
                wand.AvailableUsesToId + levelFraction * WandIdentificationLimit);
    }

    public static bool IdentifyOnZap(ItemInstance wand, bool defer = false)
    {
        if (wand.Identified) return false;
        var progress = Math.Min(wand.AvailableUsesToId, 1f);
        wand.AvailableUsesToId -= progress;
        wand.UsesLeftToId -= progress;
        if (wand.UsesLeftToId > 0) return false;
        wand.UsesLeftToId = wand.AvailableUsesToId = 0;
        if (defer)
        {
            wand.IdentificationReady = true;
            return false;
        }
        wand.Identified = wand.CurChargeKnown = wand.CursedKnown = true;
        return true;
    }

    public const float RingLevelsToIdentify = 1f;

    // --- 法杖规则（Wand.java / DamageWand.java）---

    public static int ComputeWandMaxCharges(ItemDefinition def, int level)
    {
        var initial = def.InitialCharges > 0 ? def.InitialCharges : 2;
        return Math.Clamp(initial + Math.Clamp(level, 0, MaxWandChargesCap), 1, MaxWandChargesCap);
    }

    public static int StaffCapacity(ItemDefinition wand, int level) =>
        Math.Min(MaxWandChargesCap, ComputeWandMaxCharges(wand, level) + 1);

    public static long ImbuedLevel(int staffLevel, int wandLevel) =>
        Math.Max(staffLevel, wandLevel) + (wandLevel >= staffLevel && staffLevel > 0 ? 1L : 0L);

    public static int ComputeWandChargesPerCast(string definitionId, int curCharges)
    {
        if (definitionId == ItemDefinitionId.WandRegrowth)
            return Math.Clamp((int)Math.Ceiling(curCharges * .3f), 1, 3);
        if (string.Equals(definitionId, ItemDefinitionId.WandFireblast, StringComparison.Ordinal))
            return Math.Clamp((int)Math.Ceiling(Math.Max(1, curCharges) / 3.0), 1, 3);
        return 1;
    }

    public static BallisticaFlags GetWandCollisionFlags(string definitionId, bool cursed)
    {
        if (cursed)
            return BallisticaFlags.MagicBolt;

        return definitionId switch
        {
            ItemDefinitionId.WandDisintegration or ItemDefinitionId.WandFireblast or ItemDefinitionId.WandRegrowth => BallisticaFlags.WontStop,
            ItemDefinitionId.WandBlastWave or ItemDefinitionId.WandTransfusion => BallisticaFlags.Projectile,
            ItemDefinitionId.WandWarding => BallisticaFlags.StopTarget,
            ItemDefinitionId.WandCorrosion => BallisticaFlags.StopTarget | BallisticaFlags.StopSolid,
            _ => BallisticaFlags.MagicBolt
        };
    }

    public static (int Volume, int Strength) CorrosiveCloud(int effectiveLevel) =>
        (50 + 10 * effectiveLevel, 2 + effectiveLevel);

    public static string EffectSummaryZh(string id, int level, int charges)
    {
        if (id == ItemDefinitionId.WandWarding)
            return $"提供 {2 + level} 点哨卫能量 · 攻击 {2 + level}–{8 + 4 * level}";
        if (id == ItemDefinitionId.WandLivingEarth)
            return $"伤害 4–{6 + 2 * level} · 召唤需要 {8 + 4 * level} 点岩甲";
        if (id == ItemDefinitionId.WandCorruption)
            return $"腐化强度 {3 + level / 3f:0.##} · 削弱 {6 + 3 * level} 回合";
        if (id == ItemDefinitionId.WandTransfusion)
            return $"屏障 {5 + level} · 消耗生命上限的 5% 治疗，额外回复 {3 * level}";
        if (id == ItemDefinitionId.WandCorrosion)
        {
            var cloud = CorrosiveCloud(level);
            return $"酸雾量 {cloud.Volume} · 初始腐蚀伤害 {cloud.Strength}";
        }
        var cost = ComputeWandChargesPerCast(id, charges);
        if (id == ItemDefinitionId.WandRegrowth) return $"消耗 {cost} 次充能 · 缠绕 {4 * cost} 回合";
        var (min, max) = ComputeWandDamageRange(id, level, cost);
        return cost == 1 ? $"伤害 {min}–{max}" : $"消耗 {cost} 次充能 · 伤害 {min}–{max}";
    }

    public static int ComputeDisintegrationRange(int effectiveLevel) =>
        6 + Math.Max(0, effectiveLevel) * 2;

    public static int ComputeFireblastRange(int chargesUsed) =>
        3 + Math.Clamp(chargesUsed, 1, 3) * 2;

    public static (int Min, int Max) ComputeWandDamageRange(string definitionId, int effectiveLevel, int chargesUsed = 1)
    {
        var lvl = Math.Max(0, effectiveLevel);
        var ch = Math.Clamp(chargesUsed, 1, 3);
        return definitionId switch
        {
            ItemDefinitionId.WandMagicMissile => (2 + lvl, 8 + 2 * lvl),
            ItemDefinitionId.WandFireblast => ch switch
            {
                1 => (1 + lvl, 2 + 2 * lvl),
                2 => (2 * (1 + lvl), 2 * (4 + 2 * lvl)),
                _ => (3 * (1 + lvl), 3 * (6 + 2 * lvl))
            },
            ItemDefinitionId.WandLivingEarth => (4, 6 + 2 * lvl),
            ItemDefinitionId.WandWarding => (2 + lvl, 8 + 4 * lvl),
            ItemDefinitionId.WandTransfusion => (3 + lvl, 6 + 2 * lvl),
            ItemDefinitionId.WandFrost => (2 + lvl, 8 + 5 * lvl),
            ItemDefinitionId.WandLightning => (5 + lvl, 10 + 5 * lvl),
            ItemDefinitionId.WandDisintegration => (2 + lvl, 8 + 4 * lvl),
            ItemDefinitionId.WandBlastWave => (1 + lvl, 3 + 3 * lvl),
            ItemDefinitionId.WandPrismaticLight => (1 + lvl, 5 + 3 * lvl),
            _ => throw new ArgumentException("Wand has no direct damage roll.", nameof(definitionId))
        };
    }

    /// <summary>
    /// 原版 Wand.Charger.recharge：1 / (10 + 40 * 0.875^missingCharges) * RingOfEnergy倍率 + Recharging(+0.25/turn)。
    /// </summary>
    public static float ComputeWandChargeGainPerTurn(
        int curCharges,
        int maxCharges,
        bool canNaturalRegen,
        float energyRingMultiplier,
        bool hasRechargingBuff, bool holstered = false, float remaining = 1f, bool inStaff = false)
    {
        if (curCharges >= maxCharges)
            return 0f;

        var missing = Math.Max(0, maxCharges - curCharges);
        var gain = 0f;
        if (canNaturalRegen)
        {
            var turnsToCharge = (float)(WandBaseChargeDelay + WandScalingChargeAddition * Math.Pow(inStaff ? 0.75f : holstered ? 0.85f : WandNormalScaleFactor, missing));
            gain += (1f / turnsToCharge) * MathF.Max(0.1f, energyRingMultiplier);
        }
        if (hasRechargingBuff)
        {
            gain += RechargingBuffBonusPerTurn * Math.Clamp(remaining, 0f, 1f);
        }
        return gain;
    }

    // --- 戒指规则（Ring.java 与 12 种子类）---

    /// <summary>
    /// 原版 Ring.soloBonus：未诅咒为 level + 1；诅咒为 min(0, level - 2)。
    /// </summary>
    public static int ComputeRingSoloBonus(ItemInstance ring)
    {
        ArgumentNullException.ThrowIfNull(ring);
        return ring.Cursed ? Math.Min(0, ring.Level - 2) : ring.Level + 1;
    }

    public static int ComputeCombinedRingBonus(HeroBelongingsState belongings, string ringDefinitionId)
    {
        ArgumentNullException.ThrowIfNull(belongings);
        if (belongings.MagicSuppressed?.Invoke() == true) return 0;
        var total = 0;
        if (belongings.EquippedRing1 is { } r1 && string.Equals(r1.DefinitionId, ringDefinitionId, StringComparison.Ordinal))
            total += ComputeRingSoloBonus(r1);
        if (belongings.EquippedRing2 is { } r2 && string.Equals(r2.DefinitionId, ringDefinitionId, StringComparison.Ordinal))
            total += ComputeRingSoloBonus(r2);
        return total;
    }

    public static bool HasEquippedRing(HeroBelongingsState belongings, string ringDefinitionId) =>
        belongings.MagicSuppressed?.Invoke() != true && ((belongings.EquippedRing1 is { } r1 && string.Equals(r1.DefinitionId, ringDefinitionId, StringComparison.Ordinal))
        || (belongings.EquippedRing2 is { } r2 && string.Equals(r2.DefinitionId, ringDefinitionId, StringComparison.Ordinal)));

    private static float Multiplier(string id, float bonus)
    {
        float factor = id switch
        {
            ItemDefinitionId.RingMight => 1.05f,
            ItemDefinitionId.RingAccuracy => 1.3f,
            ItemDefinitionId.RingEvasion => 1.125f,
            ItemDefinitionId.RingHaste => 1.15f,
            ItemDefinitionId.RingFuror => 1.09051f,
            ItemDefinitionId.RingEnergy => 1.175f,
            ItemDefinitionId.RingSharpshooting => 1.25f,
            ItemDefinitionId.RingElements => 0.825f,
            ItemDefinitionId.RingWealth => 1.2f,
            ItemDefinitionId.RingArcana => 1.175f,
            ItemDefinitionId.RingTenacity => 0.85f,
            _ => throw new ArgumentException("Ring has no multiplier.", nameof(id))
        };
        return (float)Math.Pow(factor, bonus);
    }

    private static float Multiplier(HeroBelongingsState belongings, string id) =>
        Multiplier(id, ComputeCombinedRingBonus(belongings, id));

    // 1. 根骨之戒：+1 STR/bonus，1.05^bonus MaxHp
    public static int ComputeMightStrengthBonus(HeroBelongingsState b) => ComputeCombinedRingBonus(b, ItemDefinitionId.RingMight);
    public static float ComputeMightHtMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingMight);

    // 2. 精准之戒：1.3^bonus
    public static float ComputeAccuracyMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingAccuracy);

    // 3. 闪避之戒：1.125^bonus
    public static float ComputeEvasionMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingEvasion);

    // 4. 疾速之戒：1.15^bonus 移动速度
    public static float ComputeHasteSpeedMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingHaste);

    // 5. 狂怒之戒：1.09051^bonus 攻击速度
    public static float ComputeFurorAttackSpeedMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingFuror);

    // 6. 能量之戒：1.175^bonus 法杖充能速度
    public static float ComputeEnergyRechargeMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingEnergy);

    // 7. 韧性之戒：0.85^(bonus * missingHpPercent) 承伤倍率
    public static float ComputeTenacityDamageMultiplier(HeroBelongingsState b, int curHp, int maxHp)
    {
        var bonus = ComputeCombinedRingBonus(b, ItemDefinitionId.RingTenacity);
        if (bonus == 0 || maxHp <= 0)
            return 1f;
        var missingRatio = Math.Clamp((maxHp - curHp) / (float)maxHp, 0f, 1f);
        return Multiplier(ItemDefinitionId.RingTenacity, bonus * missingRatio);
    }

    // 8. 神射之戒：+1 投掷等级/bonus，1.25^bonus 耐久
    public static int ComputeSharpshootingLevelBonus(HeroBelongingsState b) => ComputeCombinedRingBonus(b, ItemDefinitionId.RingSharpshooting);
    public static float ComputeSharpshootingDurabilityMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingSharpshooting);

    // 9. 元素之戒：0.825^bonus 元素伤害与持续时间倍率
    public static float ComputeElementsPowerMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingElements);

    // 10. 财富之戒：1.2^bonus 额外战利品掉落倍率
    public static float ComputeWealthDropMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingWealth);

    // 11. 奥术之戒：1.175^bonus 附魔与刻印倍率
    public static float ComputeArcanaPowerMultiplier(HeroBelongingsState b) => Multiplier(b, ItemDefinitionId.RingArcana);

    // 12. 武力之戒：徒手伤害按力量折算阶级 + 持握武器按阶附伤
    public static (int Min, int Max) ComputeForceUnarmedRange(HeroBelongingsState b, int effectiveStrength)
    {
        var bonus = ComputeCombinedRingBonus(b, ItemDefinitionId.RingForce);
        var tier = MathF.Max(1f, (effectiveStrength - 8) / 2f);
        if (tier > 6f) tier = 6f + (tier - 6f) / 2f;
        if (bonus <= 0) tier = 1f;

        var min = Math.Max(0, (int)MathF.Floor(tier + bonus + 0.5f));
        var max = Math.Max(min, (int)MathF.Floor(5f * (tier + 1f) + bonus * (tier + 1f) + 0.5f));
        return (min, max);
    }

    public static (int Min, int Max) ComputeForceArmedBonusRange(HeroBelongingsState b, int weaponTier)
    {
        var bonus = ComputeCombinedRingBonus(b, ItemDefinitionId.RingForce);
        if (bonus == 0)
            return (0, 0);
        var min = bonus;
        var max = (int)(bonus * (Math.Max(1, weaponTier) + 1) / 2f);
        return max >= min ? (min, max) : (max, min);
    }

    public static string FormatRingStatSummaryZh(ItemInstance ring, bool typeKnown, int effectiveStrength,
        HeroBelongingsState? equipped = null)
    {
        if (!typeKnown)
            return "未知宝石戒指（佩戴积累经验或用鉴定卷轴揭示）";

        var bonus = ring.Identified ? ComputeRingSoloBonus(ring) : 1;
        var prefix = ring.Identified ? string.Empty : "典型 ";
        string Summary(int bonus) => ring.DefinitionId switch
        {
            ItemDefinitionId.RingAccuracy => $"{prefix}命中 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingEvasion => $"{prefix}闪避 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingMight => $"{prefix}力量 {(bonus >= 0 ? "+" : "")}{bonus} · 生命上限 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingHaste => $"{prefix}移速 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingFuror => $"{prefix}攻速 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingEnergy => $"{prefix}法杖充能 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingTenacity => $"{prefix}最高减伤 {FormatPctReduction(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingSharpshooting => $"{prefix}投掷等效 {(bonus >= 0 ? "+" : "")}{bonus} · 耐久 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingElements => $"{prefix}元素抗性 {FormatPctReduction(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingWealth => $"{prefix}掉落率 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingArcana => $"{prefix}附魔与刻印 {FormatPctDelta(Multiplier(ring.DefinitionId, bonus))}",
            ItemDefinitionId.RingForce => $"{prefix}徒手伤害与武器附伤（力量 {effectiveStrength} · 加成 {bonus}）",
            _ => ring.Definition.DescriptionZh
        };

        var text = Summary(bonus);
        if (!ring.Identified || equipped == null) return text;
        if (equipped.MagicSuppressed?.Invoke() == true) return text + " · 魔法失效";
        var combined = ComputeCombinedRingBonus(equipped, ring.DefinitionId);
        return combined == bonus ? text : $"{text} · 合计 {Summary(combined)}";
    }

    private static string FormatPctDelta(float mult)
    {
        var pct = (mult - 1f) * 100f;
        return pct >= 0 ? $"+{pct:0.##}%" : $"{pct:0.##}%";
    }

    private static string FormatPctReduction(float mult)
    {
        var pct = (1f - mult) * 100f;
        return pct >= 0 ? $"+{pct:0.##}%" : $"{pct:0.##}%";
    }
}
