/*
 * Shattered Pixel Dungeon 4.0.3, items/{weapon/Weapon,armor/Armor,spells/CurseInfusion,
 * potions/exotic/PotionOfMastery} and windows/WndBlacksmith,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

// 只存来源状态。升级、贴章、拆章和转化都保留真等级，注能按当前真等级动态计算。
public readonly record struct EquipmentBonuses(bool Hardened = false, bool CurseInfused = false, bool Mastered = false)
{
    public int ApplyLevel(int level) => CurseInfused ? checked(level + 1 + level / 6) : level;

    public bool IsValid(ItemDefinition def, int level, WeaponModifier? modifier, ArmorGlyph? glyph)
    {
        if (Hardened && !SupportsHardening(def)) return false;
        if (Mastered && !SupportsMastery(def)) return false;
        if (!CurseInfused) return true;
        if (def.Category == ItemCategory.Wand) return level <= int.MaxValue - 1 - level / 6;
        if (!SupportsInfusion(def) || (long)level + 1 + level / 6 > int.MaxValue) return false;
        return def.Category == ItemCategory.Armor
            ? glyph?.Grade == GlyphGrade.Curse : WeaponModifierRules.IsCurse(modifier);
    }

    private static bool SupportsMastery(ItemDefinition def) => SupportsMastery(def.Category);
    public static bool SupportsMastery(ItemCategory category) =>
        category is ItemCategory.Weapon or ItemCategory.MissileWeapon or ItemCategory.Armor;
    private static bool SupportsHardening(ItemDefinition def) => def.Upgradable && SupportsMastery(def);
    private static bool SupportsInfusion(ItemDefinition def) =>
        SupportsHardening(def) || def.Category == ItemCategory.SpiritBow;

    public static bool TryHarden(ItemInstance item)
    {
        if (item.Retired || !item.Identified || item.Cursed || item.Bonuses.Hardened || !SupportsHardening(item.Definition))
            return false;
        item.Bonuses = item.Bonuses with { Hardened = true };
        return true;
    }

    public static bool CanApplyMastery(ItemInstance item) =>
        !item.Retired && !item.Bonuses.Mastered && SupportsMastery(item.Definition);

    public static bool TryApplyMastery(ItemInstance item)
    {
        if (!CanApplyMastery(item)) return false;
        item.Bonuses = item.Bonuses with { Mastered = true };
        return true;
    }

    public static bool TryInfuse(ItemInstance item, IRandomStream rng)
    {
        if (item.Retired || !SupportsInfusion(item.Definition)) return false;
        bool replace = item.Bonuses.CurseInfused;
        if (item.Definition.Category == ItemCategory.Armor)
        {
            if (replace || item.Glyph?.Grade != GlyphGrade.Curse)
                item.Glyph = ArmorGlyphRules.RollCurse(rng, item.Glyph);
        }
        else if (replace || !WeaponModifierRules.IsCurse(item.Modifier))
            item.Modifier = WeaponModifierRules.Roll(rng, item.Modifier, curse: true);
        item.Cursed = true;
        item.Bonuses = item.Bonuses with { CurseInfused = true };
        return true;
    }

    // 仅在已有附魔或刻印时调用。击穿硬化的这一级不再判定丢失附魔。
    internal static bool LosesModifier(ItemInstance item, bool curse, IRandomStream rng)
    {
        int level = item.EquipmentLevel;
        if (item.Bonuses.Hardened)
        {
            if (level >= 6 && rng.NextFloat(10f) < Math.Pow(2, level - 6))
                item.Bonuses = item.Bonuses with { Hardened = false };
            return false;
        }
        return curse ? rng.NextInt(3) == 0 : level >= 4 && rng.NextFloat(10f) < Math.Pow(2, level - 4);
    }
}
