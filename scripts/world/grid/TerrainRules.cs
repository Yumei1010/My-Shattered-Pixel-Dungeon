/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Terrain.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.grid;

/// <summary>
/// 原版 Terrain 静态标志映射表。
/// 注意：关闭门（Door）同时带有 Passable | LosBlocking | Flammable | Solid，
/// 角色可通行且会触发开门，但同时阻挡视线与投射物。Trap/Blob 动态叠层留待后续包接入。
/// </summary>
public static class TerrainRules
{
    public static TerrainFlags GetBaseFlags(TerrainType terrain) => terrain switch
    {
        TerrainType.Chasm => TerrainFlags.Avoid | TerrainFlags.Pit,
        TerrainType.Empty => TerrainFlags.Passable,
        TerrainType.Grass => TerrainFlags.Passable | TerrainFlags.Flammable,
        TerrainType.EmptyWell => TerrainFlags.Passable,
        TerrainType.Water => TerrainFlags.Passable | TerrainFlags.Liquid,
        TerrainType.Wall => TerrainFlags.LosBlocking | TerrainFlags.Solid,
        TerrainType.Door => TerrainFlags.Passable | TerrainFlags.LosBlocking | TerrainFlags.Flammable | TerrainFlags.Solid,
        TerrainType.OpenDoor => TerrainFlags.Passable | TerrainFlags.Flammable,
        TerrainType.Entrance => TerrainFlags.Passable,
        TerrainType.EntranceSp => TerrainFlags.Passable,
        TerrainType.Exit => TerrainFlags.Passable,
        TerrainType.Embers => TerrainFlags.Passable,
        TerrainType.LockedDoor => TerrainFlags.LosBlocking | TerrainFlags.Solid,
        TerrainType.HeroLockedDoor => TerrainFlags.LosBlocking | TerrainFlags.Solid,
        TerrainType.CrystalDoor => TerrainFlags.Solid,
        TerrainType.Pedestal => TerrainFlags.Passable,
        TerrainType.WallDeco => TerrainFlags.LosBlocking | TerrainFlags.Solid,
        TerrainType.Barricade => TerrainFlags.Flammable | TerrainFlags.Solid | TerrainFlags.LosBlocking,
        TerrainType.EmptySp => TerrainFlags.Passable,
        TerrainType.HighGrass => TerrainFlags.Passable | TerrainFlags.LosBlocking | TerrainFlags.Flammable,
        TerrainType.FurrowedGrass => TerrainFlags.Passable | TerrainFlags.LosBlocking | TerrainFlags.Flammable,
        TerrainType.SecretDoor => TerrainFlags.LosBlocking | TerrainFlags.Solid | TerrainFlags.Secret,
        TerrainType.SecretTrap => TerrainFlags.Passable | TerrainFlags.Secret,
        TerrainType.Trap => TerrainFlags.Avoid,
        TerrainType.InactiveTrap => TerrainFlags.Passable,
        TerrainType.EmptyDeco => TerrainFlags.Passable,
        TerrainType.LockedExit => TerrainFlags.Solid,
        TerrainType.UnlockedExit => TerrainFlags.Passable,
        TerrainType.Well => TerrainFlags.Avoid,
        TerrainType.Bookshelf => TerrainFlags.Flammable | TerrainFlags.Solid | TerrainFlags.LosBlocking,
        TerrainType.Alchemy => TerrainFlags.Solid,
        TerrainType.CustomDecoEmpty => TerrainFlags.Passable,
        TerrainType.CustomDeco => TerrainFlags.Solid,
        TerrainType.CustomDecoWater => TerrainFlags.Solid,
        TerrainType.Statue => TerrainFlags.Solid,
        TerrainType.StatueSp => TerrainFlags.Solid,
        TerrainType.RegionDeco => TerrainFlags.Solid,
        TerrainType.RegionDecoAlt => TerrainFlags.Solid,
        TerrainType.MineCrystal => TerrainFlags.Solid,
        TerrainType.MineBoulder => TerrainFlags.Solid,
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "Unknown TerrainType.")
    };

    public static TerrainFlags[] BuildFlagMap(ReadOnlySpan<TerrainType> terrainMap)
    {
        var flags = new TerrainFlags[terrainMap.Length];
        for (var i = 0; i < terrainMap.Length; i++)
            flags[i] = GetBaseFlags(terrainMap[i]);
        return flags;
    }

    public static bool[] BuildPassableMask(ReadOnlySpan<TerrainFlags> flagMap, bool allowAvoid = false)
    {
        var mask = new bool[flagMap.Length];
        for (var i = 0; i < flagMap.Length; i++)
        {
            var f = flagMap[i];
            mask[i] = (f & TerrainFlags.Passable) != 0 || (allowAvoid && (f & TerrainFlags.Avoid) != 0);
        }
        return mask;
    }

    public static bool[] BuildLosBlockingMask(ReadOnlySpan<TerrainFlags> flagMap)
    {
        var mask = new bool[flagMap.Length];
        for (var i = 0; i < flagMap.Length; i++)
            mask[i] = (flagMap[i] & TerrainFlags.LosBlocking) != 0;
        return mask;
    }
}
