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

    public static bool IsTrapTerrain(TerrainType terrain) =>
        terrain is TerrainType.Trap or TerrainType.SecretTrap or TerrainType.InactiveTrap;

    public static TerrainFlags[] BuildFlagMap(ReadOnlySpan<TerrainType> terrainMap)
    {
        var flags = new TerrainFlags[terrainMap.Length];
        for (var i = 0; i < terrainMap.Length; i++)
            flags[i] = GetBaseFlags(terrainMap[i]);
        return flags;
    }

    /// <summary>
    /// 构建带地图外框约束的完整标志图（对应原版 Level.buildFlagMaps 边界逻辑）：
    /// 最外圈一格强制关闭 Passable / Avoid，开启 Solid / LosBlocking。
    /// </summary>
    public static TerrainFlags[] BuildFlagMap(GridSize size, ReadOnlySpan<TerrainType> terrainMap)
    {
        if (!size.IsValid || terrainMap.Length != size.Length)
            throw new ArgumentException($"Terrain length {terrainMap.Length} does not match grid {size}.", nameof(terrainMap));

        var flags = new TerrainFlags[size.Length];
        for (var i = 0; i < size.Length; i++)
            flags[i] = GetCellFlags(size, terrainMap[i], i);
        return flags;
    }

    public static TerrainFlags GetCellFlags(GridSize size, TerrainType terrain, int cell)
    {
        if (!size.ContainsCell(cell))
            throw new ArgumentOutOfRangeException(nameof(cell), cell, $"Cell index must be in [0, {size.Length - 1}].");

        var flags = GetBaseFlags(terrain);
        // 一区的区域装饰是可燃木桶。基础 Terrain 表仍保留原始值。
        if (terrain is TerrainType.RegionDeco or TerrainType.RegionDecoAlt)
            flags |= TerrainFlags.Flammable;
        if (!size.IsInteriorCell(cell))
        {
            flags &= ~(TerrainFlags.Passable | TerrainFlags.Avoid);
            flags |= TerrainFlags.LosBlocking | TerrainFlags.Solid;
        }
        return flags;
    }

    // Level.cleanWalls 检查线性 NEIGHBOURS9，仅按数组上下界裁剪。
    public static bool[] BuildDiscoverableMask(GridSize size, ReadOnlySpan<TerrainType> terrain)
    {
        if (!size.IsValid || terrain.Length != size.Length)
            throw new ArgumentException("Terrain length must match grid size.", nameof(terrain));
        var result = new bool[size.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = IsDiscoverable(size.Width, terrain, i);
        return result;
    }

    public static void UpdateDiscoverable(GridSize size, ReadOnlySpan<TerrainType> terrain, Span<bool> mask, int cell)
    {
        if (!size.IsValid || terrain.Length != size.Length || mask.Length != size.Length)
            throw new ArgumentException("Array lengths must match grid size.");
        if (!size.ContainsCell(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            int index = cell + y * size.Width + x;
            if (size.ContainsCell(index)) mask[index] = IsDiscoverable(size.Width, terrain, index);
        }
    }

    private static bool IsDiscoverable(int width, ReadOnlySpan<TerrainType> terrain, int cell)
    {
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            int index = cell + y * width + x;
            if ((uint)index < (uint)terrain.Length && terrain[index] is not (TerrainType.Wall or TerrainType.WallDeco))
                return true;
        }
        return false;
    }

    public static void UpdateCellFlags(GridSize size, ReadOnlySpan<TerrainType> terrainMap, Span<TerrainFlags> flags, int cell)
    {
        if (!size.IsValid || terrainMap.Length != size.Length || flags.Length != size.Length)
            throw new ArgumentException($"Array lengths must match grid {size}.");

        flags[cell] = GetCellFlags(size, terrainMap[cell], cell);
    }

    /// <summary>
    /// 按原版 Level.buildFlagMaps 规则计算 openSpace（至少属于一个 2x2 非阻挡/可通行方块）。
    /// </summary>
    public static bool[] BuildOpenSpaceMask(GridSize size, ReadOnlySpan<TerrainFlags> flagMap)
    {
        if (!size.IsValid || flagMap.Length != size.Length)
            throw new ArgumentException($"Flag map length {flagMap.Length} does not match grid {size}.", nameof(flagMap));

        var openSpace = new bool[size.Length];
        for (var i = 0; i < size.Length; i++)
            openSpace[i] = ComputeOpenSpaceAt(size, flagMap, i);
        return openSpace;
    }

    /// <summary>
    /// 局部地形变更后同步刷新目标格及其 8 邻格（NEIGHBOURS9）的 openSpace 缓存（GRID-03）。
    /// </summary>
    public static void UpdateOpenSpace(GridSize size, ReadOnlySpan<TerrainFlags> flagMap, Span<bool> openSpace, int cell)
    {
        if (!size.IsValid || flagMap.Length != size.Length || openSpace.Length != size.Length)
            throw new ArgumentException($"Array lengths must match grid {size}.");
        if (!size.ContainsCell(cell))
            throw new ArgumentOutOfRangeException(nameof(cell), cell, $"Cell index must be in [0, {size.Length - 1}].");

        var pt = size.CellToPoint(cell);
        for (var dy = -1; dy <= 1; dy++)
        {
            var ny = pt.Y + dy;
            if (ny < 0 || ny >= size.Height)
                continue;
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = pt.X + dx;
                if (nx < 0 || nx >= size.Width)
                    continue;
                var idx = size.PointToCell(nx, ny);
                openSpace[idx] = ComputeOpenSpaceAt(size, flagMap, idx);
            }
        }
    }

    private static bool ComputeOpenSpaceAt(GridSize size, ReadOnlySpan<TerrainFlags> flagMap, int cell)
    {
        if (!size.IsInteriorCell(cell) || !IsOpenCandidate(flagMap[cell]))
            return false;

        var w = size.Width;
        // 四个 2x2 象限：北+东北+东、东+东南+南、南+西南+西、西+西北+北
        return (IsOpenCandidate(flagMap[cell - w]) && IsOpenCandidate(flagMap[cell - w + 1]) && IsOpenCandidate(flagMap[cell + 1]))
            || (IsOpenCandidate(flagMap[cell + 1]) && IsOpenCandidate(flagMap[cell + w + 1]) && IsOpenCandidate(flagMap[cell + w]))
            || (IsOpenCandidate(flagMap[cell + w]) && IsOpenCandidate(flagMap[cell + w - 1]) && IsOpenCandidate(flagMap[cell - 1]))
            || (IsOpenCandidate(flagMap[cell - 1]) && IsOpenCandidate(flagMap[cell - w - 1]) && IsOpenCandidate(flagMap[cell - w]));
    }

    private static bool IsOpenCandidate(TerrainFlags flags) =>
        (flags & TerrainFlags.Solid) == 0 || (flags & TerrainFlags.Passable) != 0;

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
