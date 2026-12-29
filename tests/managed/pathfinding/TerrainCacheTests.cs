using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.visibility;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.Tests.pathfinding;

public sealed class TerrainCacheTests
{
    // SPD 4.0.3 (0fbf411d), Terrain.flags + SewerLevel.buildFlagMaps 的可燃木桶。
    private static readonly Dictionary<TerrainType, int> Masks = new()
    {
        [Wall] = 0x12, [WallDeco] = 0x12, [Chasm] = 0xA0, [Water] = 0x41,
        [Door] = 0x17, [OpenDoor] = 0x05, [SecretDoor] = 0x1A,
        [SecretTrap] = 0x09, [Trap] = 0x20, [InactiveTrap] = 0x01,
        [RegionDeco] = 0x14, [RegionDecoAlt] = 0x14
    };

    [Theory]
    [InlineData(5, 6)]
    [InlineData(12, 7)]
    [InlineData(9, 11)]
    [InlineData(22, 20)]
    public void GRID03_ContinuousEditsMatchIndependentFullMap(int width, int height)
    {
        const int seed = 120516;
        var random = new System.Random(seed);
        var tiles = Masks.Keys.Order().ToArray();
        var size = new GridSize(width, height);
        var map = Enumerable.Repeat(Wall, size.Length).ToArray();
        var floor = new FloorRuntimeState
        {
            FloorId = FloorId.Create(3), Depth = 3, FloorSeed = seed, Size = size,
            Terrain = map.ToArray(), TileVariance = new byte[size.Length],
            EntranceCell = width + 1, ExitCell = size.Length - width - 2,
            Visibility = new FloorVisibilityState(size)
        };
        _ = floor.GetCachedOpenSpace();
        _ = floor.GetCachedDiscoverable();

        // 先走四角、跨行墙体和含关门的 2×2 区域，再持续改变单格。
        (int Cell, TerrainType Tile)[] prefix =
        [
            (0, Water), (width - 1, SecretTrap), (width - 1, WallDeco),
            (size.Length - width, RegionDeco), (size.Length - 1, Chasm),
            (width + 1, OpenDoor), (width + 2, Water), (2 * width + 1, Trap),
            (2 * width + 2, Door), (2 * width + 2, SecretDoor),
            (2 * width + 1, InactiveTrap), (width + 1, RegionDecoAlt)
        ];
        var flags = new TerrainFlags[size.Length];
        var open = new bool[size.Length];
        var discoverable = new bool[size.Length];
        int[] offsets = [-width - 1, -width, -width + 1, -1, 0, 1, width - 1, width, width + 1];
        bool Fits(int i) => (flags[i] & (TerrainFlags.Solid | TerrainFlags.Passable)) != TerrainFlags.Solid;

        for (int step = 0; step < 1000; step++)
        {
            var (cell, tile) = step < prefix.Length ? prefix[step] : (random.Next(map.Length), tiles[random.Next(tiles.Length)]);
            while (tile == map[cell]) tile = tiles[random.Next(tiles.Length)];
            map[cell] = tile;
            floor.SetTerrain(cell, tile);

            Array.Clear(open);
            Array.Clear(discoverable);
            for (int i = 0; i < map.Length; i++)
            {
                flags[i] = (TerrainFlags)Masks[map[i]];
                if (i < width || i >= map.Length - width || i % width == 0 || i % width == width - 1)
                    flags[i] = (flags[i] & ~(TerrainFlags.Passable | TerrainFlags.Avoid)) | TerrainFlags.Solid | TerrainFlags.LosBlocking;

                // Level.cleanWalls 的线性九邻域只裁剪数组上下界。
                if (map[i] is Wall or WallDeco) continue;
                foreach (int delta in offsets)
                    if ((uint)(i + delta) < map.Length) discoverable[i + delta] = true;
            }

            // 按 Level.buildFlagMaps 的全图规则，关门虽为 Solid 但可通行。
            for (int y = 1; y < height - 2; y++)
            for (int x = 1; x < width - 2; x++)
            {
                int i = y * width + x;
                if (Fits(i) && Fits(i + 1) && Fits(i + width) && Fits(i + width + 1))
                    open[i] = open[i + 1] = open[i + width] = open[i + width + 1] = true;
            }

            var actualFlags = floor.GetCachedFlags();
            var actualOpen = floor.GetCachedOpenSpace();
            var actualDiscoverable = floor.GetCachedDiscoverable();
            for (int i = 0; i < map.Length; i++)
                if (floor.Terrain[i] != map[i] || actualFlags[i] != flags[i] || actualOpen[i] != open[i] || actualDiscoverable[i] != discoverable[i])
                    Assert.Fail($"{width}x{height} seed={seed} step={step + 1} edit={cell}->{tile} cell={i}: " +
                        $"expected {map[i]}, {flags[i]}, open={open[i]}, discoverable={discoverable[i]}. " +
                        $"got {floor.Terrain[i]}, {actualFlags[i]}, open={actualOpen[i]}, discoverable={actualDiscoverable[i]}.");
        }
    }
}
