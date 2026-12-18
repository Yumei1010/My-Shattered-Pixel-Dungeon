/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/hero/spells and actors/mobs/npcs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
namespace MyShatteredPixelDungeon.scripts.world.items;

public static class GhostEquipmentRules
{
    public static int Strength(int level) => 13 + level / 2;

    public static bool CanWear(ItemInstance gear, int roseLevel)
    {
        var def = gear.Definition;
        return def.Category is ItemCategory.Weapon or ItemCategory.Armor && !def.IsUniqueWeapon &&
            gear.ClassArmor == null && gear.Seal == null && gear.CursedKnown && !gear.Cursed &&
            (gear.Identified || EquipmentRules.ComputeStrReq(def, 0) <= Strength(roseLevel)) &&
            EquipmentRules.ComputeStrReq(def, gear.EquipmentLevel) <= Strength(roseLevel);
    }
}
