/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/Weapon.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/melee/MeleeWeapon.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/armor/Armor.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum EquipmentAugment
{
    None = 0, Speed = 1, Damage = 2, Evasion = 3, Defense = 4
}

/// <summary>
/// 原版武器/护甲数值曲线、力量需求降阶（+1/+3/+6/+10）与超重惩罚纯规则函数（无 Godot 依赖）。
/// </summary>
public static class EquipmentRules
{
    // 命中或受击推进鉴定，经验只补充可用次数，上限为总需求的一半。
    public static int UsesToIdentify(ItemDefinition def) => def.Category switch
    {
        ItemCategory.Weapon => 20,
        ItemCategory.Armor => 10,
        ItemCategory.MissileWeapon when def.Upgradable => 10,
        _ => 0
    };

    public static bool Cleanse(ItemInstance item)
    {
        var curseGlyph = item.Glyph?.Grade == GlyphGrade.Curse && item.Definition.Category == ItemCategory.Armor;
        var curseWeapon = WeaponModifierRules.IsCurse(item.Modifier);
        if (!item.Cursed && !curseGlyph && !curseWeapon) return false;
        if (curseWeapon) item.Modifier = null;
        if (curseGlyph) item.Glyph = null;
        item.Cursed = false;
        if (item.Definition.Category == ItemCategory.Wand && item.Bonuses.CurseInfused)
        {
            item.Bonuses = item.Bonuses with { CurseInfused = false };
            item.RefreshWandCapacity();
        }
        return true;
    }

    public static bool ValidAugment(ItemDefinition def, EquipmentAugment augment) => augment switch
    {
        EquipmentAugment.None => true,
        EquipmentAugment.Speed or EquipmentAugment.Damage =>
            WeaponModifierRules.CanEnchant(def),
        EquipmentAugment.Evasion or EquipmentAugment.Defense => def.Upgradable && def.Category == ItemCategory.Armor,
        _ => false
    };

    public static float DamageFactor(EquipmentAugment augment) => augment switch
    {
        EquipmentAugment.Speed => 0.7f,
        EquipmentAugment.Damage => 1.5f,
        _ => 1f
    };

    public static int AugmentedDamage(int damage, EquipmentAugment augment) =>
        (int)MathF.Floor(damage * DamageFactor(augment) + 0.5f);

    private static float DelayFactor(EquipmentAugment augment) => augment switch
    {
        EquipmentAugment.Speed => 2f / 3f,
        EquipmentAugment.Damage => 5f / 3f,
        _ => 1f
    };

    public static int ArmorEvasionBonus(int level, EquipmentAugment augment) => augment switch
    {
        EquipmentAugment.Evasion => 2 * (2 + level),
        EquipmentAugment.Defense => -2 * (2 + level),
        _ => 0
    };

    public const float ScrollReadTime = 1.0f;
    public const float PotionDrinkTime = 1.0f;
    public const float FoodEatTime = 3.0f;
    public const float EquipTime = 1.0f;
    public const float DropTime = 1.0f;

    /// <summary>
    /// 原版 Weapon.STRReq / Armor.STRReq：(8 + tier*2) - floor((sqrt(8*lvl + 1) - 1) / 2)。
    /// 在 +1, +3, +6, +10, +15 时逐级降低 1 点力量需求。
    /// </summary>
    public static int ComputeStrReq(int tier, int level)
    {
        var clampedLvl = Math.Max(0, level);
        var reduction = (int)(Math.Sqrt(8 * clampedLvl + 1) - 1) / 2;
        return 8 + tier * 2 - reduction;
    }

    public static int ComputeStrReq(ItemDefinition def, int level) =>
        ComputeStrReq(def.Tier, level) + def.StrengthOffset;

    public static int ComputeWeaponDefense(ItemDefinition def, int level) =>
        Math.Max(0, def.DefenseBonus + level * def.DefensePerLevel);

    public static int ComputeWeaponMin(ItemDefinition def, int level)
    {
        var lvl = Math.Max(0, level);
        return def.Tier + lvl;
    }

    public static int ComputeWeaponMax(ItemDefinition def, int level)
    {
        var lvl = Math.Max(0, level);
        if (def.CustomMaxBase is { } customBase && def.CustomMaxPerLevel is { } customStep)
            return customBase + lvl * customStep;
        return 5 * (def.Tier + 1) + lvl * (def.Tier + 1);
    }

    public static int ComputeWeaponExcessStrBonusMax(ItemDefinition? weaponDef, int level, int heroStrength)
    {
        if (weaponDef is null)
            return Math.Max(0, heroStrength - 10);
        return Math.Max(0, heroStrength - ComputeStrReq(weaponDef, level));
    }

    public static int ComputeWeaponEncumbrance(ItemDefinition? weaponDef, int level, int heroStrength)
    {
        if (weaponDef is null)
            return 0;
        return Math.Max(0, ComputeStrReq(weaponDef, level) - heroStrength);
    }

    public static float ComputeWeaponAccuracyFactor(ItemDefinition? weaponDef, int level, int heroStrength)
    {
        if (weaponDef is null)
            return 1f;
        var enc = ComputeWeaponEncumbrance(weaponDef, level, heroStrength);
        return enc > 0 ? (float)(weaponDef.AccuracyFactor / Math.Pow(1.5, enc)) : weaponDef.AccuracyFactor;
    }

    // Weapon.baseDelay 只对英雄追加力量惩罚。
    internal static float WeaponBaseDelay(ItemDefinition weaponDef, EquipmentAugment augment) =>
        weaponDef.DelayFactor * DelayFactor(augment);

    public static float ComputeWeaponDelayFactor(ItemDefinition? weaponDef, int level, int heroStrength, EquipmentAugment augment = EquipmentAugment.None)
    {
        if (weaponDef is null)
            return 1f;
        var enc = ComputeWeaponEncumbrance(weaponDef, level, heroStrength);
        var delay = WeaponBaseDelay(weaponDef, augment);
        return enc > 0 ? (float)(delay * Math.Pow(1.2, enc)) : delay;
    }

    public static bool CanWeaponSurpriseAttack(ItemDefinition? weaponDef, int level, int heroStrength) =>
        weaponDef?.PreventsSurprise != true && ComputeWeaponEncumbrance(weaponDef, level, heroStrength) == 0;

    public static int ComputeArmorDrMax(ItemDefinition? armorDef, int level, EquipmentAugment augment = EquipmentAugment.None)
    {
        if (armorDef is null)
            return 0;
        var lvl = Math.Max(0, level);
        var max = armorDef.Tier * (2 + lvl) - ArmorEvasionBonus(lvl, augment) / 2;
        if (lvl > max)
            return (lvl - max + 1) / 2;
        return max;
    }

    public static int ComputeArmorDrMin(ItemDefinition? armorDef, int level, EquipmentAugment augment = EquipmentAugment.None)
    {
        if (armorDef is null)
            return 0;
        var lvl = Math.Max(0, level);
        var max = ComputeArmorDrMax(armorDef, lvl, augment);
        return lvl >= max ? lvl - max : lvl;
    }

    public static int ComputeArmorEncumbrance(ItemDefinition? armorDef, int level, int heroStrength)
    {
        if (armorDef is null)
            return 0;
        return Math.Max(0, ComputeStrReq(armorDef, level) - heroStrength);
    }

    public static float ComputeArmorEvasionMultiplier(ItemDefinition? armorDef, int level, int heroStrength) =>
        ApplyArmorEvasionPenalty(armorDef, level, heroStrength, 1f);

    // Hero.defenseSkill 先乘戒指再交给 Armor.evasionFactor。提前取倒数会让 1.5 被舍入为 1。
    public static float ApplyArmorEvasionPenalty(ItemDefinition? armorDef, int level, int heroStrength, float evasion)
    {
        var enc = ComputeArmorEncumbrance(armorDef, level, heroStrength);
        return enc > 0 ? (float)(evasion / Math.Pow(1.5, enc)) : evasion;
    }

    public static float ComputeArmorMoveDelayMultiplier(ItemDefinition? armorDef, int level, int heroStrength) =>
        1f / ApplyArmorSpeedPenalty(armorDef, level, heroStrength, 1f);

    // Armor.speedFactor 先将速度存为 float，Hero.getCloser 再取倒数。缺 5 点力量时可差一个 ULP。
    public static float ApplyArmorSpeedPenalty(ItemDefinition? armorDef, int level, int heroStrength, float speed)
    {
        var enc = ComputeArmorEncumbrance(armorDef, level, heroStrength);
        return enc > 0 ? (float)(speed / Math.Pow(1.2, enc)) : speed;
    }

    public static int ComputeArmorDrPenalty(ItemDefinition? armorDef, int level, int heroStrength) =>
        2 * ComputeArmorEncumbrance(armorDef, level, heroStrength);

    // --- 投掷 / 远程武器公式（原版 MissileWeapon.java）---

    public const float ThrowTime = 1.0f;
    public const float MaxMissileDurability = 100f;

    /// <summary>
    /// 投掷武器力量需求比同阶近战武器低 1（T1=9, T2=11），同样按 +1/+3/+6/+10 降阶。
    /// </summary>
    public static int ComputeMissileStrReq(ItemDefinition def, int level) =>
        ComputeStrReq(def, level) - (def.Category == ItemCategory.SpiritBow ? 0 : 1);

    public static int ComputeMissileMin(ItemDefinition def, int level)
    {
        var lvl = Math.Max(0, level);
        return def.Id switch
        {
            _ when DartRules.IsDart(def.Id) => 1 + lvl,
            ItemDefinitionId.Bolas => 4,
            ItemDefinitionId.Tomahawk => 6 + lvl,
            _ => 2 * def.Tier + lvl
        };
    }

    public static int ComputeMissileMax(ItemDefinition def, int level)
    {
        var lvl = Math.Max(0, level);
        if (def.CustomMaxBase is { } customBase && def.CustomMaxPerLevel is { } customStep)
            return customBase + lvl * customStep;
        return 5 * def.Tier + def.Tier * lvl;
    }

    public static (int Min, int Max) MissileDamage(ItemDefinition def, int level, ItemInstance? weapon)
    {
        if (DartRules.IsDart(def.Id) && weapon is { DefinitionId: ItemDefinitionId.Crossbow })
            return (Math.Max(0, 4 + weapon.EquipmentLevel + level), Math.Max(0, 12 + 3 * weapon.EquipmentLevel + 2 * level));
        return (ComputeMissileMin(def, level), ComputeMissileMax(def, level));
    }

    public static int ComputeMissileEncumbrance(ItemDefinition def, int level, int heroStrength) =>
        Math.Max(0, ComputeMissileStrReq(def, level) - heroStrength);

    public static int ComputeMissileExcessStrBonusMax(ItemDefinition def, int level, int heroStrength) =>
        Math.Max(0, heroStrength - ComputeMissileStrReq(def, level));

    /// <summary>
    /// 投掷命中倍率：贴脸（距离 1）为 0.5x，中远程（距离 >= 2）为 1.5x；若超重再按 1.5^enc 惩罚。
    /// </summary>
    public static float ComputeMissileAccuracyFactor(ItemDefinition def, int level, int heroStrength, bool isAdjacent)
    {
        var distMult = isAdjacent ? 0.5f : 1.5f;
        var enc = ComputeMissileEncumbrance(def, level, heroStrength);
        var baseAcc = enc > 0 ? (float)(def.AccuracyFactor / Math.Pow(1.5, enc)) : def.AccuracyFactor;
        return baseAcc * distMult;
    }

    public static float ComputeMissileDelayFactor(ItemDefinition def, int level, int heroStrength, EquipmentAugment augment = EquipmentAugment.None)
    {
        var enc = ComputeMissileEncumbrance(def, level, heroStrength);
        var delay = def.DelayFactor * DelayFactor(augment);
        return enc > 0 ? (float)(delay * Math.Pow(1.2, enc)) : delay;
    }

    public static bool CanMissileSurpriseAttack(ItemDefinition def, int level, int heroStrength) =>
        ComputeMissileEncumbrance(def, level, heroStrength) == 0;

    public static float MissileWear(ItemDefinition def, int level, HeroBelongingsState belongings, bool holstered = false,
        EquipmentAugment augment = EquipmentAugment.None, WeaponModifier? modifier = null, float lotusPreservation = 0f) =>
        ComputeMissileDurabilityPerUse(def, level, holstered,
            WandAndRingRules.ComputeSharpshootingDurabilityMultiplier(belongings), augment, modifier, lotusPreservation);

    /// <summary>
    /// 原版 MissileWeapon.durabilityPerUse：baseUses * 1.5^lvl，>= 100 时为无限耐久（0），否则 100/round(usages) + 0.001f。
    /// </summary>
    public static float ComputeMissileDurabilityPerUse(ItemDefinition def, int level, bool holstered = false,
        float ringMultiplier = 1f, EquipmentAugment augment = EquipmentAugment.None, WeaponModifier? modifier = null,
        float lotusPreservation = 0f)
    {
        if (def.Id == ItemDefinitionId.RotDart) return MaxMissileDurability / 5f;
        if (def.BaseUses <= 0)
            return 0f;
        var usages = def.BaseUses * (float)Math.Pow(1.5, level) * (holstered ? 1.2f : 1f);
        usages /= DelayFactor(augment);
        usages *= ringMultiplier;
        if (modifier?.Id == WeaponModifierRules.Crystal) usages = Math.Min(usages / 2, 30);
        if (usages >= MaxMissileDurability)
            return 0f;
        // TippedDart 按未取整的每次消耗计算黄金莲保护，最后只舍入一次。
        bool tipped = DartRules.IsTipped(def.Id);
        if (tipped)
        {
            if (lotusPreservation >= 1f) return 0f;
            float cost = MaxMissileDurability / usages * (1f - lotusPreservation);
            usages = MaxMissileDurability / cost;
        }
        var rounded = MathF.Max(1f, MathF.Floor(usages + 0.5f));
        if (tipped && rounded >= MaxMissileDurability) return 0f;
        return (MaxMissileDurability / rounded) + 0.001f;
    }
}
