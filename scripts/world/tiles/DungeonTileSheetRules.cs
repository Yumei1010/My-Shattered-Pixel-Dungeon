/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonTileSheet.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonTerrainTilemap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/DungeonWallsTilemap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/GridTileMap.java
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

    // 平面图块（flat=true，用于详情图标及 Locked/UnlockedExit 直映）
    public static readonly int FlatWalls = Xy(1, 4);
    public static readonly int FlatWall = FlatWalls + 0;
    public static readonly int FlatWallDeco = FlatWalls + 1;
    public static readonly int FlatBookshelf = FlatWalls + 2;
    public static readonly int FlatWallAlt = FlatWalls + 4;
    public static readonly int FlatWallDecoAlt = FlatWalls + 5;
    public static readonly int FlatBookshelfAlt = FlatWalls + 6;
    public static readonly int FlatDoor = FlatWalls + 8;
    public static readonly int FlatDoorOpen = FlatWalls + 9;
    public static readonly int FlatDoorLocked = FlatWalls + 10;
    public static readonly int FlatDoorCrystal = FlatWalls + 11;
    public static readonly int UnlockedExit = FlatWalls + 12;
    public static readonly int LockedExit = FlatWalls + 13;

    public static readonly int FlatOther = Xy(1, 5);
    public static readonly int FlatAlchemyPot = FlatOther + 0;
    public static readonly int FlatBarricade = FlatOther + 1;
    public static readonly int FlatHighGrass = FlatOther + 2;
    public static readonly int FlatFurrowedGrass = FlatOther + 3;
    public static readonly int FlatHighGrassAlt = FlatOther + 5;
    public static readonly int FlatFurrowedAlt = FlatOther + 6;
    public static readonly int FlatStatue = FlatOther + 8;
    public static readonly int FlatStatueSp = FlatOther + 9;
    public static readonly int FlatRegionDeco = FlatOther + 10;
    public static readonly int FlatRegionDecoAlt = FlatOther + 11;
    public static readonly int FlatMineCrystal = FlatOther + 12;
    public static readonly int FlatMineBoulder = FlatOther + 12;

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
    public static readonly int RaisedMineCrystalBlue1 = RaisedAlchemyPot + 12;
    public static readonly int RaisedMineBoulder = RaisedAlchemyPot + 12;

    // 墙顶拼接（上层，+1 右/+2 右下/+4 左下/+8 左 非墙）
    public static readonly int WallInternal = Xy(1, 10);
    public static readonly int WallInternalDeco = WallInternal + 16;
    public static readonly int WallInternalWooden = WallInternal + 32;

    // 墙檐与侧门檐（上层，+1 右下/+2 左下 非墙）
    public static readonly int WallOverhang = Xy(1, 13);
    public static readonly int WallOverhangDeco = WallOverhang + 4;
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
    public static readonly int MineCrystalOverhangBlue = AlchemyPotOverhang + 12;
    public static readonly int MineBoulderOverhang = AlchemyPotOverhang + 12;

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

    public static int ResolveGridTile(int width, ReadOnlySpan<TerrainType> terrain, int cell, int level)
    {
        // 桌面滑块 0..3 对应原版 -1（关闭）..2。
        if (level <= 0 || (cell % width & 1) != (cell / width & 1)) return NullTile;
        var tile = terrain[cell];
        int direct = GetDirectVisual(tile);
        if (tile is TerrainType.Water or TerrainType.HighGrass or TerrainType.FurrowedGrass ||
            direct >= 0 && direct < Chasm) return level - 1;
        if (!IsDoorTile(tile)) return NullTile;
        int row = cell >= width && IsWallStitchable(terrain[cell - width]) ? 3 : tile == TerrainType.OpenDoor ? 2 : 1;
        return row * 4 + level - 1;
    }

    public static bool IsWaterStitchable(TerrainType? tile, int depth = 1)
    {
        if (tile == TerrainType.RegionDecoAlt)
            return depth > 20;

        return tile is
            TerrainType.Empty or TerrainType.Grass or TerrainType.EmptyWell or
            TerrainType.Entrance or TerrainType.Exit or TerrainType.Embers or
            TerrainType.Barricade or TerrainType.HighGrass or TerrainType.FurrowedGrass or
            TerrainType.SecretTrap or TerrainType.Trap or TerrainType.InactiveTrap or
            TerrainType.EmptyDeco or TerrainType.CustomDeco or TerrainType.Well or
            TerrainType.Statue or TerrainType.RegionDeco or TerrainType.Alchemy or
            TerrainType.CustomDecoEmpty or TerrainType.MineCrystal or TerrainType.MineBoulder or
            TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor or
            TerrainType.HeroLockedDoor or TerrainType.CrystalDoor;
    }

    /// <summary>
    /// 下层地形图块解析（对应 DungeonTerrainTilemap.getTileVisual(pos, tile, flat=false)）。
    /// 注意：纯 Water 中心（返回 Water=32）在原版仅画底层 water0.png，调用方可跳过 32 号透明占位图块。
    /// </summary>
    public static int ResolveTerrainTile(GridSize size, ReadOnlySpan<TerrainType> map, ReadOnlySpan<byte> variance, int pos, int depth = 1)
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
            if (IsWaterStitchable(top, depth)) result += 1;
            if (IsWaterStitchable(right, depth)) result += 2;
            if (IsWaterStitchable(bottom, depth)) result += 4;
            if (IsWaterStitchable(left, depth)) result += 8;
            return result;
        }

        if (tile == TerrainType.Chasm)
        {
            // 与原版 DungeonTerrainTilemap.java:66 一致使用 pos > mapWidth（(0,1) 视为无上方格）。
            var above = pos > size.Width ? map[pos - size.Width] : (TerrainType?)null;
            return StitchChasmTile(above, depth);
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
            TerrainType.MineCrystal => RaisedMineCrystalBlue1,
            TerrainType.MineBoulder => RaisedMineBoulder,
            TerrainType.Alchemy => RaisedAlchemyPot,
            TerrainType.Barricade => RaisedBarricade,
            TerrainType.HighGrass => ApplyVariant(RaisedHighGrass, variance[pos]),
            TerrainType.FurrowedGrass => ApplyVariant(RaisedFurrowedGrass, variance[pos]),
            _ => NullTile
        };
    }

    /// <summary>
    /// 平面地形图块解析（对应 DungeonTerrainTilemap.getTileVisual(pos, tile, flat=true)）。
    /// </summary>
    public static int ResolveFlatTile(GridSize size, ReadOnlySpan<TerrainType> map, ReadOnlySpan<byte> variance, int pos, int depth = 1)
    {
        var tile = map[pos];
        var direct = GetDirectVisual(tile);
        if (direct != NullTile)
            return ApplyVariant(direct, variance[pos]);

        if (tile == TerrainType.Water || tile == TerrainType.Chasm)
            return ResolveTerrainTile(size, map, variance, pos, depth);

        var flat = GetDirectFlatVisual(tile);
        return flat != NullTile ? ApplyVariant(flat, variance[pos]) : NullTile;
    }

    /// <summary>
    /// 上层墙顶与前景垂檐图块解析（对应 DungeonWallsTilemap.getTileVisual(pos, tile, flat=false)）。
    /// </summary>
    public static int ResolveWallOverhangTile(
        GridSize size,
        ReadOnlySpan<TerrainType> map,
        ReadOnlySpan<byte> variance,
        int pos,
        bool skipCell = false)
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
                switch (below)
                {
                    case TerrainType.Door:
                        return DoorSideways;
                    case TerrainType.LockedDoor:
                    case TerrainType.HeroLockedDoor:
                        return DoorSidewaysLocked;
                    case TerrainType.CrystalDoor:
                        return DoorSidewaysCrystal;
                    case TerrainType.OpenDoor:
                        return NullTile;
                    // 其余非墙邻接须继续落入下方出口与垂檐分支，与原版 DungeonWallsTilemap.java:45-119 保持一致。
                }
            }
            else
            {
                var internalBase = tile == TerrainType.Bookshelf || below == TerrainType.Bookshelf
                    ? WallInternalWooden
                    : WallInternal;
                if (!IsWallStitchable(right)) internalBase += 1;
                if (!IsWallStitchable(rightBelow)) internalBase += 2;
                if (!IsWallStitchable(leftBelow)) internalBase += 4;
                if (!IsWallStitchable(left)) internalBase += 8;
                return internalBase;
            }
        }

        if (skipCell)
            return NullTile;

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

        var insideMap = size.IsInteriorCell(pos);
        var belowPos = pos + size.Width;
        return below switch
        {
            TerrainType.Door or TerrainType.LockedDoor or TerrainType.HeroLockedDoor when insideMap => DoorOverhang,
            TerrainType.OpenDoor when insideMap => DoorOverhangOpen,
            TerrainType.CrystalDoor when insideMap => DoorOverhangCrystal,
            TerrainType.Statue => StatueOverhang,
            TerrainType.StatueSp => StatueSpOverhang,
            TerrainType.RegionDeco => RegionDecoOverhang,
            TerrainType.RegionDecoAlt => RegionDecoAltOverhang,
            TerrainType.MineCrystal => MineCrystalOverhangBlue,
            TerrainType.MineBoulder => MineBoulderOverhang,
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
        TerrainType.LockedExit => LockedExit,
        TerrainType.UnlockedExit => UnlockedExit,
        TerrainType.Well => Well,
        _ => NullTile
    };

    private static int GetDirectFlatVisual(TerrainType tile) => tile switch
    {
        TerrainType.Wall or TerrainType.SecretDoor => FlatWall,
        TerrainType.Door => FlatDoor,
        TerrainType.OpenDoor => FlatDoorOpen,
        TerrainType.LockedDoor or TerrainType.HeroLockedDoor => FlatDoorLocked,
        TerrainType.CrystalDoor => FlatDoorCrystal,
        TerrainType.WallDeco => FlatWallDeco,
        TerrainType.Bookshelf => FlatBookshelf,
        TerrainType.Alchemy => FlatAlchemyPot,
        TerrainType.Barricade => FlatBarricade,
        TerrainType.HighGrass => FlatHighGrass,
        TerrainType.FurrowedGrass => FlatFurrowedGrass,
        TerrainType.Statue => FlatStatue,
        TerrainType.StatueSp => FlatStatueSp,
        TerrainType.RegionDeco => FlatRegionDeco,
        TerrainType.RegionDecoAlt => FlatRegionDecoAlt,
        TerrainType.MineCrystal => FlatMineCrystal,
        TerrainType.MineBoulder => FlatMineBoulder,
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

    private static int StitchChasmTile(TerrainType? above, int depth)
    {
        if (above == TerrainType.RegionDecoAlt)
        {
            if (depth <= 5) return ChasmFloorSp;
            if (depth <= 10) return Chasm;
            if (depth <= 20) return ChasmFloorSp;
            return ChasmFloor;
        }

        return above switch
        {
            TerrainType.Water => ChasmWater,
            TerrainType.EmptySp or TerrainType.StatueSp => ChasmFloorSp,
            TerrainType.Wall or TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor or
                TerrainType.HeroLockedDoor or TerrainType.SecretDoor or TerrainType.WallDeco => ChasmWall,
            TerrainType.Empty or TerrainType.Grass or TerrainType.Embers or TerrainType.EmptyWell or
                TerrainType.HighGrass or TerrainType.FurrowedGrass or TerrainType.EmptyDeco or
                TerrainType.CustomDeco or TerrainType.Well or TerrainType.Statue or TerrainType.RegionDeco or
                TerrainType.SecretTrap or TerrainType.InactiveTrap or TerrainType.Trap or
                TerrainType.Bookshelf or TerrainType.Barricade or TerrainType.Pedestal or
                TerrainType.CustomDecoEmpty or TerrainType.MineBoulder or TerrainType.MineCrystal => ChasmFloor,
            _ => Chasm
        };
    }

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
        if (visual == FlatWall) return FlatWallAlt;
        if (visual == FlatWallDeco) return FlatWallDecoAlt;
        if (visual == FlatBookshelf) return FlatBookshelfAlt;
        if (visual == FlatHighGrass) return FlatHighGrassAlt;
        if (visual == FlatFurrowedGrass) return FlatFurrowedAlt;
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
