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

/// <summary>
/// 原版武器/护甲数值曲线、力量需求降阶（+1/+3/+6/+10）与超重惩罚纯规则函数（无 Godot 依赖）。
/// </summary>
public static class EquipmentRules
{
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
        ComputeStrReq(def.Tier, level);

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

    public static float ComputeWeaponDelayFactor(ItemDefinition? weaponDef, int level, int heroStrength)
    {
        if (weaponDef is null)
            return 1f;
        var enc = ComputeWeaponEncumbrance(weaponDef, level, heroStrength);
        return enc > 0 ? (float)(weaponDef.DelayFactor * Math.Pow(1.2, enc)) : weaponDef.DelayFactor;
    }

    public static bool CanWeaponSurpriseAttack(ItemDefinition? weaponDef, int level, int heroStrength) =>
        ComputeWeaponEncumbrance(weaponDef, level, heroStrength) == 0;

    public static int ComputeArmorDrMax(ItemDefinition? armorDef, int level)
    {
        if (armorDef is null)
            return 0;
        var lvl = Math.Max(0, level);
        var max = armorDef.Tier * (2 + lvl);
        if (lvl > max)
            return (lvl - max + 1) / 2;
        return max;
    }

    public static int ComputeArmorDrMin(ItemDefinition? armorDef, int level)
    {
        if (armorDef is null)
            return 0;
        var lvl = Math.Max(0, level);
        var max = ComputeArmorDrMax(armorDef, lvl);
        return lvl >= max ? lvl - max : lvl;
    }

    public static int ComputeArmorEncumbrance(ItemDefinition? armorDef, int level, int heroStrength)
    {
        if (armorDef is null)
            return 0;
        return Math.Max(0, ComputeStrReq(armorDef, level) - heroStrength);
    }

    public static float ComputeArmorEvasionMultiplier(ItemDefinition? armorDef, int level, int heroStrength)
    {
        var enc = ComputeArmorEncumbrance(armorDef, level, heroStrength);
        return enc > 0 ? (float)(1.0 / Math.Pow(1.5, enc)) : 1f;
    }

    public static float ComputeArmorMoveDelayMultiplier(ItemDefinition? armorDef, int level, int heroStrength)
    {
        var enc = ComputeArmorEncumbrance(armorDef, level, heroStrength);
        return enc > 0 ? (float)Math.Pow(1.2, enc) : 1f;
    }

    public static int ComputeArmorDrPenalty(ItemDefinition? armorDef, int level, int heroStrength) =>
        2 * ComputeArmorEncumbrance(armorDef, level, heroStrength);
}
