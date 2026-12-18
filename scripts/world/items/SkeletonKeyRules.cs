/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/hero/spells and actors/mobs/npcs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class SkeletonKeyRules
{
    public static bool CanCover(TerrainType terrain) => Enum.IsDefined(terrain)
        && !TerrainRules.IsTrapTerrain(terrain)
        && terrain is not (TerrainType.Well or TerrainType.Entrance or TerrainType.EntranceSp
            or TerrainType.Exit or TerrainType.UnlockedExit)
        && (TerrainRules.GetBaseFlags(terrain) & TerrainFlags.Solid) == 0;
}
