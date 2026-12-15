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

    [Fact]
    public void WallNorthOfTallFeature_FallsThroughToOverhangInsteadOfNull()
    {
        var size = new GridSize(3, 3);
        var map = new TerrainType[9];
        Array.Fill(map, TerrainType.Wall);
        map[7] = TerrainType.HighGrass;
        var variance = new byte[9];
        Array.Fill(variance, (byte)80);

        Assert.Equal(DungeonTileSheetRules.HighGrassOverhang, DungeonTileSheetRules.ResolveWallOverhangTile(size, map, variance, 4));
    }

    [Fact]
    public void LockedAndUnlockedExit_RenderDirectVisualAndExitUnderhang()
    {
        var size = new GridSize(4, 3);
        var map = new TerrainType[12];
        Array.Fill(map, TerrainType.Wall);
        map[5] = TerrainType.LockedExit;
        map[6] = TerrainType.UnlockedExit;
        map[9] = TerrainType.Empty;
        map[10] = TerrainType.Empty;
        var variance = new byte[12];
        Array.Fill(variance, (byte)80);

        Assert.Equal(DungeonTileSheetRules.LockedExit, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 5));
        Assert.Equal(DungeonTileSheetRules.UnlockedExit, DungeonTileSheetRules.ResolveTerrainTile(size, map, variance, 6));
        Assert.Equal(DungeonTileSheetRules.ExitUnderhang, DungeonTileSheetRules.ResolveWallOverhangTile(size, map, variance, 5));
        Assert.Equal(DungeonTileSheetRules.ExitUnderhang, DungeonTileSheetRules.ResolveWallOverhangTile(size, map, variance, 6));
    }

    public sealed record TileSheetCase(
        string Name,
        int Depth,
        int Width,
        int Height,
        TerrainType[] Map,
        byte[] Variance,
        int[] ExpectedTerrain,
        int[] ExpectedFlat,
        int[] ExpectedWalls)
    {
        public override string ToString() => $"{Name} (d{Depth} {Width}x{Height})";
    }

    public static IEnumerable<object[]> JvmTileSheetCases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "tile-sheet.txt");
        Assert.True(File.Exists(path), $"Missing JVM tile-sheet fixture at {path}");

        var lines = File.ReadAllLines(path);
        var i = 0;
        while (i < lines.Length)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                i++;
                continue;
            }

            var header = lines[i++].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("case", header[0]);
            var name = header[1];
            var depth = int.Parse(header[2]);
            var width = int.Parse(header[3]);
            var height = int.Parse(header[4]);

            var mapLine = lines[i++];
            var varLine = lines[i++];
            var terrainLine = lines[i++];
            var flatLine = lines[i++];
            var wallsLine = lines[i++];

            Assert.StartsWith("map ", mapLine);
            Assert.StartsWith("var ", varLine);
            Assert.StartsWith("terrain ", terrainLine);
            Assert.StartsWith("flat ", flatLine);
            Assert.StartsWith("walls ", wallsLine);

            var map = mapLine[4..].Split(',').Select(s => (TerrainType)int.Parse(s)).ToArray();
            var variance = varLine[4..].Split(',').Select(byte.Parse).ToArray();
            var terrain = terrainLine[8..].Split(',').Select(int.Parse).ToArray();
            var flat = flatLine[5..].Split(',').Select(int.Parse).ToArray();
            var walls = wallsLine[6..].Split(',').Select(int.Parse).ToArray();

            yield return [new TileSheetCase(name, depth, width, height, map, variance, terrain, flat, walls)];
        }
    }

    [Theory]
    [MemberData(nameof(JvmTileSheetCases))]
    public void ResolveTiles_MatchesUpstreamJvmCellByCell(TileSheetCase tc)
    {
        var size = new GridSize(tc.Width, tc.Height);
        Assert.Equal(size.Length, tc.Map.Length);
        Assert.Equal(size.Length, tc.Variance.Length);

        for (var pos = 0; pos < size.Length; pos++)
        {
            var x = pos % tc.Width;
            var y = pos / tc.Width;

            var actualTerrain = DungeonTileSheetRules.ResolveTerrainTile(size, tc.Map, tc.Variance, pos, tc.Depth);
            Assert.True(
                tc.ExpectedTerrain[pos] == actualTerrain,
                $"{tc.Name} terrain mismatch at ({x},{y}) pos={pos} tile={tc.Map[pos]} var={tc.Variance[pos]}: expected {tc.ExpectedTerrain[pos]}, got {actualTerrain}");

            var actualFlat = DungeonTileSheetRules.ResolveFlatTile(size, tc.Map, tc.Variance, pos, tc.Depth);
            Assert.True(
                tc.ExpectedFlat[pos] == actualFlat,
                $"{tc.Name} flat mismatch at ({x},{y}) pos={pos} tile={tc.Map[pos]} var={tc.Variance[pos]}: expected {tc.ExpectedFlat[pos]}, got {actualFlat}");

            var actualWall = DungeonTileSheetRules.ResolveWallOverhangTile(size, tc.Map, tc.Variance, pos);
            Assert.True(
                tc.ExpectedWalls[pos] == actualWall,
                $"{tc.Name} walls mismatch at ({x},{y}) pos={pos} tile={tc.Map[pos]} var={tc.Variance[pos]}: expected {tc.ExpectedWalls[pos]}, got {actualWall}");
        }
    }
}
