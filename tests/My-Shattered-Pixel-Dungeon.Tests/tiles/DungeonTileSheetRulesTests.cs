using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.tiles;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.tiles;

public sealed class DungeonTileSheetRulesTests
{
    [Fact]
    public void WaterStitching_EncodesFourCardinalGroundNeighborsCorrectly()
    {
        var size = new GridSize(3, 3);
        var map = new TerrainType[9];
        Array.Fill(map, TerrainType.Water);
        var variance = new byte[9];

        // 四周全是水：返回基础 Water 索引 32。
        Assert.Equal(DungeonTileSheetRules.Water, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));

        // 上(+1) 与 左(+8) 为地板 -> Water + 9。
        map[1] = TerrainType.Empty;
        map[3] = TerrainType.Empty;
        Assert.Equal(DungeonTileSheetRules.Water + 9, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));

        // 四周全是地板 -> Water + 15。
        map[5] = TerrainType.Grass;
        map[7] = TerrainType.HighGrass;
        Assert.Equal(DungeonTileSheetRules.Water + 15, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));
    }

    [Fact]
    public void RaisedWallAndOverhang_MatchUpstreamTwoLayerPerspective()
    {
        // 3x3:
        // [Empty, Empty, Empty]
        // [Empty, Wall,  Empty]
        // [Empty, Empty, Empty]
        var size = new GridSize(3, 3);
        var map = new TerrainType[9];
        Array.Fill(map, TerrainType.Empty);
        map[4] = TerrainType.Wall;
        var variance = new byte[9];
        Array.Fill(variance, (byte)80);

        // 中心独立墙块左右均开放(+1+2=+3)，下层显示立面墙 RaisedWall + 3。
        Assert.Equal(DungeonTileSheetRules.RaisedWall + 3, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));
        // 上方地板(1) 的上层显示墙檐 WallOverhang + 3（右下+1、左下+2 非墙）。
        Assert.Equal(DungeonTileSheetRules.WallOverhang + 3, DungeonTileSheetRules.ResolveWallOverhangTile(size, map, variance, 1));
    }

    [Fact]
    public void SecretDoor_DisguisesVisuallyAsWall()
    {
        var size = new GridSize(3, 3);
        var map = new TerrainType[9];
        Array.Fill(map, TerrainType.Wall);
        map[4] = TerrainType.SecretDoor;
        map[7] = TerrainType.Empty;
        var variance = new byte[9];
        Array.Fill(variance, (byte)80);

        Assert.Equal(DungeonTileSheetRules.RaisedWall, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));
    }

    [Fact]
    public void HighGrass_ProducesBothLowerBladeAndUpperOverhang()
    {
        var size = new GridSize(3, 3);
        var map = new TerrainType[9];
        Array.Fill(map, TerrainType.Empty);
        map[4] = TerrainType.HighGrass;
        var variance = new byte[9];
        Array.Fill(variance, (byte)80);

        Assert.Equal(DungeonTileSheetRules.RaisedHighGrass, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 4));
        Assert.Equal(DungeonTileSheetRules.HighGrassOverhang, DungeonTileSheetRules.ResolveWallOverhangTile(size, map, variance, 1));
    }
}
