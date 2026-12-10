/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonTileSheet.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonTerrainTilemap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonWallsTilemap.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.tiles;

/// <summary>
/// 无 Godot 依赖的原版 16x16 地形图集（tiles_sewers.png 等）双层视觉索引映射器（A-003）：
/// 下层地形（地面/积水拼接/立面墙/门/高草）+ 上层墙顶与遮挡垂檐（内墙拼接/墙檐/门檐/高草尖端）。
/// </summary>
public static class DungeonTileSheetRules
{
    public const int SheetColumns = 16;
    public const int TilePixelSize = 16;
    public const int NullTile = -1;

    private static int Xy(int x, int y) => (x - 1) + SheetColumns * (y - 1);

    // 地面
    public static readonly int Floor = Xy(1, 1);
    public static readonly int FloorDeco = Floor + 1;
    public static readonly int Grass = Floor + 2;
    public static readonly int Embers = Floor + 3;
    public static readonly int FloorSp = Floor + 4;
    public static readonly int FloorAlt1 = Floor + 6;
    public static readonly int FloorDecoAlt = Floor + 7;
    public static readonly int GrassAlt = Floor + 8;
    public static readonly int EmbersAlt = Floor + 9;
    public static readonly int FloorSpAlt = Floor + 10;
    public static readonly int FloorAlt2 = Floor + 12;
    public static readonly int Entrance = Floor + 16;
    public static readonly int Exit = Floor + 17;
    public static readonly int Well = Floor + 18;
    public static readonly int EmptyWell = Floor + 19;
    public static readonly int Pedestal = Floor + 20;
    public static readonly int EntranceSp = Floor + 22;

    // 深渊
    public static readonly int Chasm = Xy(9, 2);
    public static readonly int ChasmFloor = Chasm + 1;
    public static readonly int ChasmFloorSp = Chasm + 2;
    public static readonly int ChasmWall = Chasm + 3;
    public static readonly int ChasmWater = Chasm + 4;

    // 积水（16 槽位，+1 上/+2 右/+4 下/+8 左 地面拼接）
    public static readonly int Water = Xy(1, 3);

    // 立面墙（下层）
    public static readonly int RaisedWall = Xy(1, 6);
    public static readonly int RaisedWallDeco = RaisedWall + 4;
    public static readonly int RaisedWallDoor = RaisedWall + 8;
    public static readonly int RaisedWallBookshelf = RaisedWall + 12;
    public static readonly int RaisedWallAlt = RaisedWall + 16;
    public static readonly int RaisedWallDecoAlt = RaisedWall + 20;
    public static readonly int RaisedWallBookshelfAlt = RaisedWall + 28;

    // 立面门（下层）
    public static readonly int RaisedDoor = Xy(1, 8);
    public static readonly int RaisedDoorOpen = RaisedDoor + 1;
    public static readonly int RaisedDoorLocked = RaisedDoor + 2;
    public static readonly int RaisedDoorCrystal = RaisedDoor + 3;
    public static readonly int RaisedDoorSideways = RaisedDoor + 4;

    // 立面其他（下层）
    public static readonly int RaisedAlchemyPot = Xy(9, 8);
    public static readonly int RaisedBarricade = RaisedAlchemyPot + 1;
    public static readonly int RaisedHighGrass = RaisedAlchemyPot + 2;
    public static readonly int RaisedFurrowedGrass = RaisedAlchemyPot + 3;
    public static readonly int RaisedHighGrassAlt = RaisedAlchemyPot + 5;
    public static readonly int RaisedFurrowedAlt = RaisedAlchemyPot + 6;
    public static readonly int RaisedStatue = RaisedAlchemyPot + 8;
    public static readonly int RaisedStatueSp = RaisedAlchemyPot + 9;
    public static readonly int RaisedRegionDeco = RaisedAlchemyPot + 10;
    public static readonly int RaisedRegionDecoAlt = RaisedAlchemyPot + 11;

    // 墙顶拼接（上层，+1 右/+2 右下/+4 左下/+8 左 非墙）
    public static readonly int WallInternal = Xy(1, 10);
    public static readonly int WallInternalWooden = WallInternal + 32;

    // 墙檐与侧门檐（上层，+1 右下/+2 左下 非墙）
    public static readonly int WallOverhang = Xy(1, 13);
    public static readonly int WallOverhangWooden = WallOverhang + 8;
    public static readonly int DoorSidewaysOverhang = WallOverhang + 16;
    public static readonly int DoorSidewaysOverhangClosed = WallOverhang + 20;
    public static readonly int DoorSidewaysOverhangLocked = WallOverhang + 24;
    public static readonly int DoorSidewaysOverhangCrystal = WallOverhang + 28;

    // 门与物体上层遮挡
    public static readonly int DoorOverhang = Xy(1, 15);
    public static readonly int DoorOverhangOpen = DoorOverhang + 1;
    public static readonly int DoorOverhangCrystal = DoorOverhang + 2;
    public static readonly int DoorSideways = DoorOverhang + 3;
    public static readonly int DoorSidewaysLocked = DoorOverhang + 4;
    public static readonly int DoorSidewaysCrystal = DoorOverhang + 5;
    public static readonly int ExitUnderhang = DoorOverhang + 6;

    public static readonly int AlchemyPotOverhang = Xy(9, 15);
    public static readonly int BarricadeOverhang = AlchemyPotOverhang + 1;
    public static readonly int HighGrassOverhang = AlchemyPotOverhang + 2;
    public static readonly int FurrowedOverhang = AlchemyPotOverhang + 3;
    public static readonly int HighGrassOverhangAlt = AlchemyPotOverhang + 5;
    public static readonly int FurrowedOverhangAlt = AlchemyPotOverhang + 6;
    public static readonly int StatueOverhang = AlchemyPotOverhang + 8;
    public static readonly int StatueSpOverhang = AlchemyPotOverhang + 9;
    public static readonly int RegionDecoOverhang = AlchemyPotOverhang + 10;
    public static readonly int RegionDecoAltOverhang = AlchemyPotOverhang + 11;

    public static (int Col, int Row) IndexToAtlasCoords(int tileIndex) =>
        (tileIndex % SheetColumns, tileIndex / SheetColumns);

    public static bool IsWallStitchable(TerrainType? tile) => tile switch
    {
        null => true,
        TerrainType.Wall => true,
        TerrainType.WallDeco => true,
        TerrainType.SecretDoor => true,
        TerrainType.LockedExit => true,
        TerrainType.UnlockedExit => true,
        TerrainType.Bookshelf => true,
        _ => false
    };

    public static bool IsDoorTile(TerrainType? tile) => tile is
        TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor or TerrainType.HeroLockedDoor or TerrainType.CrystalDoor;

    public static bool IsWaterStitchable(TerrainType? tile) => tile is
        TerrainType.Empty or TerrainType.Grass or TerrainType.EmptyWell or
        TerrainType.Entrance or TerrainType.Exit or TerrainType.Embers or
        TerrainType.Barricade or TerrainType.HighGrass or TerrainType.FurrowedGrass or
        TerrainType.SecretTrap or TerrainType.Trap or TerrainType.InactiveTrap or
        TerrainType.EmptyDeco or TerrainType.CustomDeco or TerrainType.Well or
        TerrainType.Statue or TerrainType.RegionDeco or TerrainType.Alchemy or
        TerrainType.CustomDecoEmpty or TerrainType.MineCrystal or TerrainType.MineBoulder or
        TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor or
        TerrainType.HeroLockedDoor or TerrainType.CrystalDoor;

    /// <summary>
    /// 下层地形图块解析（对应 DungeonTerrainTilemap.getTileVisual(pos, tile, flat=false)）。
    /// 注意：纯 Water 中心（返回 Water=32）在原版仅画底层 water0.png，调用方可跳过 32 号透明占位图块。
    /// </summary>
    public static int ResolveTerrainTile(GridSize size, ReadOnlySpan<TerrainType> map, ReadOnlySpan<byte> variance, int pos)
    {
        var tile = map[pos];
        var direct = GetDirectVisual(tile);
        if (direct != NullTile)
            return ApplyVariant(direct, variance[pos]);

        var x = pos % size.Width;
        var y = pos / size.Width;

        if (tile == TerrainType.Water)
        {
            var top = y > 0 ? map[pos - size.Width] : (TerrainType?)null;
            var right = x + 1 < size.Width ? map[pos + 1] : (TerrainType?)null;
            var bottom = y + 1 < size.Height ? map[pos + size.Width] : (TerrainType?)null;
            var left = x > 0 ? map[pos - 1] : (TerrainType?)null;

            var result = Water;
            if (IsWaterStitchable(top)) result += 1;
            if (IsWaterStitchable(right)) result += 2;
            if (IsWaterStitchable(bottom)) result += 4;
            if (IsWaterStitchable(left)) result += 8;
            return result;
        }

        if (tile == TerrainType.Chasm)
        {
            var above = y > 0 ? map[pos - size.Width] : (TerrainType?)null;
            return StitchChasmTile(above);
        }

        if (IsDoorTile(tile))
        {
            var above = y > 0 ? map[pos - size.Width] : (TerrainType?)null;
            return GetRaisedDoorTile(tile, above);
        }

        if (IsWallStitchable(tile))
        {
            var right = x + 1 < size.Width ? map[pos + 1] : (TerrainType?)null;
            var below = y + 1 < size.Height ? map[pos + size.Width] : (TerrainType?)null;
            var left = x > 0 ? map[pos - 1] : (TerrainType?)null;
            return GetRaisedWallTile(tile, variance[pos], right, below, left);
        }

        return tile switch
        {
            TerrainType.Statue => RaisedStatue,
            TerrainType.StatueSp => RaisedStatueSp,
            TerrainType.RegionDeco => RaisedRegionDeco,
            TerrainType.RegionDecoAlt => RaisedRegionDecoAlt,
            TerrainType.Alchemy => RaisedAlchemyPot,
            TerrainType.Barricade => RaisedBarricade,
            TerrainType.HighGrass => ApplyVariant(RaisedHighGrass, variance[pos]),
            TerrainType.FurrowedGrass => ApplyVariant(RaisedFurrowedGrass, variance[pos]),
            _ => NullTile
        };
    }

    /// <summary>
    /// 上层墙顶与前景垂檐图块解析（对应 DungeonWallsTilemap.getTileVisual(pos, tile, flat=false)）。
    /// </summary>
    public static int ResolveWallOverhangTile(GridSize size, ReadOnlySpan<TerrainType> map, ReadOnlySpan<byte> variance, int pos)
    {
        var tile = map[pos];
        var x = pos % size.Width;
        var y = pos / size.Width;
        var hasBelow = y + 1 < size.Height;
        var below = hasBelow ? map[pos + size.Width] : (TerrainType?)null;
        var right = x + 1 < size.Width ? map[pos + 1] : (TerrainType?)null;
        var left = x > 0 ? map[pos - 1] : (TerrainType?)null;
        var rightBelow = hasBelow && x + 1 < size.Width ? map[pos + 1 + size.Width] : (TerrainType?)null;
        var leftBelow = hasBelow && x > 0 ? map[pos - 1 + size.Width] : (TerrainType?)null;

        if (IsWallStitchable(tile))
        {
            if (hasBelow && !IsWallStitchable(below))
            {
                return below switch
                {
                    TerrainType.Door => DoorSideways,
                    TerrainType.LockedDoor => DoorSidewaysLocked,
                    TerrainType.HeroLockedDoor => DoorSidewaysLocked,
                    TerrainType.CrystalDoor => DoorSidewaysCrystal,
                    _ => NullTile
                };
            }

            var internalBase = tile == TerrainType.Bookshelf || below == TerrainType.Bookshelf
                ? WallInternalWooden
                : WallInternal;
            if (!IsWallStitchable(right)) internalBase += 1;
            if (!IsWallStitchable(rightBelow)) internalBase += 2;
            if (!IsWallStitchable(leftBelow)) internalBase += 4;
            if (!IsWallStitchable(left)) internalBase += 8;
            return internalBase;
        }

        if (tile is TerrainType.LockedExit or TerrainType.UnlockedExit)
            return ExitUnderhang;

        if (hasBelow && IsWallStitchable(below))
        {
            var overhang = tile switch
            {
                TerrainType.OpenDoor => DoorSidewaysOverhang,
                TerrainType.Door => DoorSidewaysOverhangClosed,
                TerrainType.LockedDoor or TerrainType.HeroLockedDoor => DoorSidewaysOverhangLocked,
                TerrainType.CrystalDoor => DoorSidewaysOverhangCrystal,
                _ => below == TerrainType.Bookshelf ? WallOverhangWooden : WallOverhang
            };
            if (!IsWallStitchable(rightBelow)) overhang += 1;
            if (!IsWallStitchable(leftBelow)) overhang += 2;
            return overhang;
        }

        if (!hasBelow)
            return NullTile;

        var belowPos = pos + size.Width;
        return below switch
        {
            TerrainType.Door or TerrainType.LockedDoor or TerrainType.HeroLockedDoor => DoorOverhang,
            TerrainType.OpenDoor => DoorOverhangOpen,
            TerrainType.CrystalDoor => DoorOverhangCrystal,
            TerrainType.Statue => StatueOverhang,
            TerrainType.StatueSp => StatueSpOverhang,
            TerrainType.RegionDeco => RegionDecoOverhang,
            TerrainType.RegionDecoAlt => RegionDecoAltOverhang,
            TerrainType.Alchemy => AlchemyPotOverhang,
            TerrainType.Barricade => BarricadeOverhang,
            TerrainType.HighGrass => ApplyVariant(HighGrassOverhang, variance[belowPos]),
            TerrainType.FurrowedGrass => ApplyVariant(FurrowedOverhang, variance[belowPos]),
            _ => NullTile
        };
    }

    private static int GetDirectVisual(TerrainType tile) => tile switch
    {
        TerrainType.Empty => Floor,
        TerrainType.Grass => Grass,
        TerrainType.EmptyWell => EmptyWell,
        TerrainType.Entrance => Entrance,
        TerrainType.Exit => Exit,
        TerrainType.Embers => Embers,
        TerrainType.Pedestal => Pedestal,
        TerrainType.EmptySp => FloorSp,
        TerrainType.EntranceSp => EntranceSp,
        TerrainType.SecretTrap or TerrainType.Trap or TerrainType.InactiveTrap => Floor,
        TerrainType.CustomDeco or TerrainType.CustomDecoEmpty => Floor,
        TerrainType.CustomDecoWater => Water,
        TerrainType.EmptyDeco => FloorDeco,
        TerrainType.Well => Well,
        _ => NullTile
    };

    private static int GetRaisedDoorTile(TerrainType tile, TerrainType? above)
    {
        if (IsWallStitchable(above))
            return RaisedDoorSideways;

        return tile switch
        {
            TerrainType.Door => RaisedDoor,
            TerrainType.OpenDoor => RaisedDoorOpen,
            TerrainType.LockedDoor or TerrainType.HeroLockedDoor => RaisedDoorLocked,
            TerrainType.CrystalDoor => RaisedDoorCrystal,
            _ => NullTile
        };
    }

    private static int GetRaisedWallTile(TerrainType tile, byte variance, TerrainType? right, TerrainType? below, TerrainType? left)
    {
        if (below is null || IsWallStitchable(below))
            return NullTile;

        int result;
        if (IsDoorTile(below))
            result = RaisedWallDoor;
        else if (tile is TerrainType.Wall or TerrainType.SecretDoor)
            result = RaisedWall;
        else if (tile == TerrainType.WallDeco)
            result = RaisedWallDeco;
        else if (tile == TerrainType.Bookshelf)
            result = RaisedWallBookshelf;
        else
            return NullTile;

        result = ApplyVariant(result, variance);
        if (!IsWallStitchable(right)) result += 1;
        if (!IsWallStitchable(left)) result += 2;
        return result;
    }

    private static int StitchChasmTile(TerrainType? above) => above switch
    {
        TerrainType.Water => ChasmWater,
        TerrainType.EmptySp or TerrainType.StatueSp => ChasmFloorSp,
        TerrainType.Wall or TerrainType.WallDeco or TerrainType.SecretDoor or TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor => ChasmWall,
        null or TerrainType.Chasm => Chasm,
        _ => ChasmFloor
    };

    private static int ApplyVariant(int visual, byte v)
    {
        if (visual == Floor)
        {
            if (v < 5) return FloorAlt2;
            if (v < 53) return FloorAlt1;
            return Floor;
        }

        if (v >= 50)
            return visual;

        if (visual == Grass) return GrassAlt;
        if (visual == Embers) return EmbersAlt;
        if (visual == FloorSp) return FloorSpAlt;
        if (visual == FloorDeco) return FloorDecoAlt;
        if (visual == RaisedWall) return RaisedWallAlt;
        if (visual == RaisedWallDeco) return RaisedWallDecoAlt;
        if (visual == RaisedWallBookshelf) return RaisedWallBookshelfAlt;
        if (visual == RaisedHighGrass) return RaisedHighGrassAlt;
        if (visual == RaisedFurrowedGrass) return RaisedFurrowedAlt;
        if (visual == HighGrassOverhang) return HighGrassOverhangAlt;
        if (visual == FurrowedOverhang) return FurrowedOverhangAlt;
        return visual;
    }
}
