/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon/SpiritBow.java and actors/mobs/npcs/VaultMirror.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class VaultMirrorRules
{
    public static string? WeaponReward(string heroClass) => heroClass switch
    {
        "mage" => ItemDefinitionId.MagesStaff,
        "huntress" => ItemDefinitionId.SpiritBow,
        "duelist" => ItemDefinitionId.MirrorSword,
        _ => null
    };

    public static ItemInstance CreateWeapon(string heroClass, int itemId, IRandomStream rng)
    {
        var id = WeaponReward(heroClass) ?? throw new ArgumentException("No mirror weapon for this class.", nameof(heroClass));
        var weapon = ItemInstance.Create(itemId, id, 1, id == ItemDefinitionId.SpiritBow ? 0 : 3, true, false);
        weapon.CursedKnown = true;
        weapon.Modifier = WeaponModifierRules.Roll(new JavaRandomStream(rng.NextLong()), null);
        return weapon;
    }
}
