/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon/SpiritBow.java and actors/mobs/npcs/VaultMirror.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
namespace MyShatteredPixelDungeon.scripts.world.items;

public static class SpiritBowRules
{
    public const string Arrow = "spirit_arrow";

    // 等级只由当前持有者决定，不写入物品等级。神射只影响伤害。
    public static int Level(int heroLevel) => heroLevel / 5;

    public static (int Min, int Max) Damage(int heroLevel, int sharpshooting, bool infused = false) =>
        (Math.Max(0, 1 + Level(heroLevel) + sharpshooting + (infused ? 1 + heroLevel / 30 : 0)),
         Math.Max(0, 6 + heroLevel * 2 / 5 + 2 * sharpshooting + (infused ? 2 + heroLevel / 15 : 0)));
}
