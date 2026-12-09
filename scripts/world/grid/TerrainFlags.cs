/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Terrain.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.grid;

[Flags]
public enum TerrainFlags
{
    None = 0x00,
    Passable = 0x01,
    LosBlocking = 0x02,
    Flammable = 0x04,
    Secret = 0x08,
    Solid = 0x10,
    Avoid = 0x20,
    Liquid = 0x40,
    Pit = 0x80
}
