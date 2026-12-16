using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerBossLevelTests
{
    private const string Radix62 = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public sealed record BossFixtureCase(
        long Seed,
        string GooRoomName,
        int Width,
        int Height,
        int EntranceCell,
        int ExitCell,
        int GooPos,
        int RatKingPos,
        Dictionary<int, int> RatKingGold,
        TerrainType[] Terrain,
        string[] Rooms,
        string[] Edges,
        long NextRng)
    {
        public override string ToString() => $"seed={Seed} ({GooRoomName} {Width}x{Height})";
    }

    public static IEnumerable<object[]> JvmBossCases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "sewer-boss.txt");
        Assert.True(File.Exists(path), $"Missing JVM sewer-boss fixture at {path}");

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
            Assert.Equal("seed", header[0]);
            var seed = long.Parse(header[1]);
            var gooName = header[2];

            var mapHeader = lines[i++].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("map", mapHeader[0]);
            var width = int.Parse(mapHeader[1]);
            var height = int.Parse(mapHeader[2]);
            var entrance = int.Parse(mapHeader[3]);
            var exit = int.Parse(mapHeader[4]);

            var bossHeader = lines[i++].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("boss", bossHeader[0]);
            var gooPos = int.Parse(bossHeader[1]);
            var ratKingPos = int.Parse(bossHeader[2]);

            var rooms = new List<string>();
            var edges = new List<string>();
            var gold = new Dictionary<int, int>();
            var rows = new List<string>(height);
            long nextRng = 0;
            while (i < lines.Length)
            {
                var line = lines[i++];
                if (line.StartsWith("room ", StringComparison.Ordinal) || line.StartsWith("edge ", StringComparison.Ordinal))
                {
                    if (line.StartsWith("room ", StringComparison.Ordinal)) rooms.Add(line);
                    else edges.Add(line[..line.LastIndexOf(' ')]);
                    continue;
                }
                if (line.StartsWith("gold ", StringComparison.Ordinal))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    gold[int.Parse(parts[1])] = int.Parse(parts[2]);
                    continue;
                }
                if (line.StartsWith("row ", StringComparison.Ordinal))
                {
                    rows.Add(line[4..]);
                    continue;
                }
                if (line.StartsWith("next ", StringComparison.Ordinal))
                {
                    nextRng = long.Parse(line[5..]);
                    break;
                }
            }

            Assert.Equal(height, rows.Count);
            var terrain = new TerrainType[width * height];
            for (var y = 0; y < height; y++)
            {
                Assert.Equal(width, rows[y].Length);
                for (var x = 0; x < width; x++)
                {
                    var code = Radix62.IndexOf(rows[y][x]);
                    Assert.True(code >= 0);
                    terrain[y * width + x] = (TerrainType)code;
                }
            }

            yield return [new BossFixtureCase(seed, gooName, width, height, entrance, exit, gooPos, ratKingPos, gold, terrain, rooms.ToArray(), edges.ToArray(), nextRng)];
        }
    }

    [Theory]
    [MemberData(nameof(JvmBossCases))]
    public void GenerateBossTerrain_MatchesUpstreamSewerBossLevelCellByCell(BossFixtureCase tc)
    {
        var rng = new JavaRandomStream(tc.Seed);
        var actual = SewerFloorGenerator.GenerateBossTerrain(rng);
        var next = rng.NextLong();
        // JVM roomList is shuffled in place by RegularPainter.
        var order = actual.Base.PaintOrder;
        Assert.Equal(tc.Rooms, order.Select((id, index) =>
        {
            var room = actual.Rooms[id];
            var r = room.Bounds;
            var name = room.Spec.Style == SewerRoomStyle.Plain ? r.Kind.ToString() : room.Spec.Style.ToString();
            var category = r.Kind is DungeonRoomKind.Tunnel or DungeonRoomKind.Secret
                ? "NONE" : room.Spec.Category.ToString().ToUpperInvariant();
            return $"room {index} {name}Room {category} {r.Left} {r.Top} {r.Right} {r.Bottom}";
        }));
        Assert.Equal(tc.Edges.Order(), actual.Base.Passages.Select(p =>
        {
            int a = order.IndexOf(p.A), b = order.IndexOf(p.B);
            return $"edge {Math.Min(a, b)} {Math.Max(a, b)} {p.Position.X} {p.Position.Y}";
        }).Order());

        if (tc.Width != actual.Base.Frame.Size.Width || tc.Height != actual.Base.Frame.Size.Height)
        {
            var roomsStr = string.Join(" | ", actual.Rooms.Select(r => $"{r.Spec.Style}({r.Bounds.Left},{r.Bounds.Top},{r.Bounds.Right},{r.Bounds.Bottom})"));
            Assert.Fail($"seed={tc.Seed} ({tc.GooRoomName}) size mismatch: expected {tc.Width}x{tc.Height}, got {actual.Base.Frame.Size.Width}x{actual.Base.Frame.Size.Height}. Rooms: {roomsStr}");
        }
        Assert.Equal(tc.EntranceCell, actual.Base.EntranceCell);
        Assert.Equal(tc.ExitCell, actual.Base.ExitCell);

        var goo = Assert.Single(actual.Content, c => c.Kind == RoomContentKind.GooBoss);
        Assert.Equal(tc.GooPos, goo.Cell);

        var ratKing = Assert.Single(actual.Content, c => c.Kind == RoomContentKind.RatKing);
        Assert.Equal(tc.RatKingPos, ratKing.Cell);

        var actualGold = actual.Content
            .Where(c => c.Kind == RoomContentKind.RatKingGold)
            .ToDictionary(c => c.Cell, c => c.Amount);
        Assert.Equal(tc.RatKingGold.Count, actualGold.Count);
        foreach (var (cell, amount) in tc.RatKingGold)
        {
            Assert.True(actualGold.TryGetValue(cell, out var actualAmount), $"seed={tc.Seed} missing RatKingGold at {cell}");
            Assert.Equal(amount, actualAmount);
        }

        Assert.Empty(actual.Traps);

        var diffs = new List<string>();
        for (var pos = 0; pos < tc.Terrain.Length; pos++)
        {
            if (tc.Terrain[pos] != actual.Terrain[pos])
                diffs.Add($"({pos % tc.Width},{pos / tc.Width}):exp={tc.Terrain[pos]}/got={actual.Terrain[pos]}");
        }
        if (diffs.Count > 0)
        {
            Assert.Fail($"seed={tc.Seed} ({tc.GooRoomName}) {diffs.Count} cell diffs (nextEq={tc.NextRng == next}): {string.Join(", ", diffs.Take(20))}");
        }

        Assert.Equal(tc.NextRng, next);

        var size = actual.Base.Frame.Size;
        var walk = TerrainRules.BuildPassableMask(TerrainRules.BuildFlagMap(size, actual.Terrain.AsSpan()));
        var finder = new GridPathfinder();
        var closed = finder.BuildDistanceMap(size, tc.EntranceCell, walk);
        Assert.NotEqual(GridPathfinder.UnreachableDistance, closed[tc.GooPos]);
        Assert.NotEqual(GridPathfinder.UnreachableDistance, closed[tc.ExitCell + tc.Width]);
        Assert.Equal(GridPathfinder.UnreachableDistance, closed[tc.ExitCell]);
        Assert.Equal(GridPathfinder.UnreachableDistance, closed[tc.RatKingPos]);
        var roomId = Assert.Single(actual.Rooms, r => r.Bounds.Kind == DungeonRoomKind.Secret).Bounds.Id;
        var door = Assert.Single(actual.Base.Passages, p => p.A == roomId || p.B == roomId).Position;
        int secret = door.X + door.Y * tc.Width;
        Assert.Equal(TerrainType.SecretDoor, tc.Terrain[secret]);
        walk[secret] = true;
        var opened = finder.BuildDistanceMap(size, tc.EntranceCell, walk);
        Assert.NotEqual(GridPathfinder.UnreachableDistance, opened[tc.RatKingPos]);
        Assert.All(tc.RatKingGold.Keys, cell => Assert.NotEqual(GridPathfinder.UnreachableDistance, opened[cell]));
        Assert.Equal(GridPathfinder.UnreachableDistance, opened[tc.ExitCell]);
    }

    [Fact]
    public void GenerateDepth5_ProducesValidTraversableBossFloorWithAllCoreEntities()
    {
        var floor = SewerFloorGenerator.Generate(303005L, 5);
        Assert.True(floor.IsBossFloor);
        Assert.Equal(5, floor.Depth);
        Assert.Equal(TerrainType.Entrance, floor.Terrain[floor.EntranceCell]);
        Assert.Equal(TerrainType.LockedExit, floor.Terrain[floor.ExitCell]);
        Assert.Single(floor.MobSpawns, m => m.Kind == MobKind.Goo);
        Assert.Contains(floor.Rooms, r => r.Kind == DungeonRoomKind.BossArena);
        Assert.Contains(floor.Rooms, r => r.Kind == DungeonRoomKind.Secret);
        Assert.Contains(floor.GroundItems, it => it.Kind == GroundItemKind.Gold);
    }
}
