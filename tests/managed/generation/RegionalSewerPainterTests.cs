using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class RegionalSewerPainterTests
{
    private const string Radix62 = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private static readonly Dictionary<string, string[][]> FloorCases = LoadCases("regional-paint.txt");
    private static readonly Dictionary<string, string[][]> RoomCases = LoadCases("regional-rooms.txt");

    private static Dictionary<string, string[][]> LoadCases(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", fileName);
        var result = new Dictionary<string, string[][]>(StringComparer.Ordinal);
        foreach (var block in File.ReadAllText(path).Split("case ", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Split(' ')).ToArray();
            var key = string.Join(' ', lines[0]);
            result[key] = lines;
        }
        return result;
    }

    public static TheoryData<string> RegionalFloorKeys => new(FloorCases.Keys);
    public static TheoryData<string> RegionalRoomKeys => new(RoomCases.Keys);

    [Theory]
    [MemberData(nameof(RegionalFloorKeys))]
    public void RegionalFloor_MatchesJvmTerrainTrapsPassagesAndContinuation(string caseKey)
    {
        var rows = FloorCases[caseKey];
        var header = rows[0];
        long seed = long.Parse(header[0]);
        int depth = int.Parse(header[1]);
        var feeling = ParseFeeling(header[2]);

        var rng = new JavaRandomStream(seed);
        var floor = SewerFloorGenerator.GenerateTerrain(rng, new SewerPaintOptions(depth, feeling));

        AssertFloorMatches(caseKey, rows, floor, rng, checkNext: true);
    }

    [Theory]
    [MemberData(nameof(RegionalRoomKeys))]
    public void RegionalRoomCase_MatchesJvmPaintingAndMergeRules(string caseKey)
    {
        var rows = RoomCases[caseKey];
        var header = rows[0];
        string label = header[0];
        int depth = int.Parse(header[1]);
        var feeling = ParseFeeling(header[2]);
        bool hideEntrance = bool.Parse(header[3]);
        bool withEnvironment = bool.Parse(header[4]);
        long seed = long.Parse(header[5]);
        float trapRevealChance = header.Length > 6 ? float.Parse(header[6], System.Globalization.CultureInfo.InvariantCulture) : 0f;

        var roomRows = rows.Where(r => r[0] == "room").ToArray();
        var edgeRows = rows.Where(r => r[0] == "edge").ToArray();
        bool hasNext = rows.Any(r => r[0] == "next");

        // Build identical room graph in pre-shift coordinates (shift doesn't change relative geometry).
        var standardCost = roomRows.Select(r => ParseSpec(r[2], r[3]).StandardCost).Sum();
        var layout = new RoomLayout(Math.Max(1, standardCost));
        foreach (var rr in roomRows)
        {
            int id = int.Parse(rr[1]);
            var spec = ParseSpec(rr[2], rr[3]);
            var room = new DungeonRoom(id, spec.Kind,
                int.Parse(rr[4]), int.Parse(rr[5]), int.Parse(rr[6]), int.Parse(rr[7]));
            Assert.True(layout.TryPlace(room, spec), $"{label}: failed to place room {id} ({rr[2]})");
        }
        foreach (var er in edgeRows)
        {
            int a = int.Parse(er[1]), b = int.Parse(er[2]);
            Assert.True(layout.TryConnect(a, b), $"{label}: failed to connect {a}-{b}");
        }

        var rng = new JavaRandomStream(seed);
        if (!withEnvironment)
        {
            var baseMap = SewerPainter.PaintBase(layout, rng, depth, hideEntrance);
            AssertBaseMapMatches(label, rows, baseMap, rng, hasNext);
            return;
        }

        var floor = SewerPainter.PaintFloor(layout, rng, new SewerPaintOptions(depth, feeling, hideEntrance, trapRevealChance));
        if (hasNext)
        {
            AssertFloorMatches(label, rows, floor, rng, checkNext: true);
            AssertContentPositions(label, rows, floor);
            return;
        }

        // Content-RNG rooms (Plants / Aquarium / GrassyGrave) consume external Generator/Piranha RNG in JVM,
        // which shifts subsequent room door placement and environment rolls. Verify the room's own terrain,
        // merge behavior, and content slot structure directly.
        AssertContentRoomStructure(label, rows, floor);
    }

    private static void AssertFloorMatches(string label, string[][] rows, PaintedSewerFloor floor,
        JavaRandomStream rng, bool checkNext)
    {
        var mapRow = rows.Single(r => r[0] == "map");
        Assert.Equal(
            new[] { int.Parse(mapRow[1]), int.Parse(mapRow[2]), int.Parse(mapRow[3]), int.Parse(mapRow[4]) },
            new[] { floor.Base.Frame.Size.Width, floor.Base.Frame.Size.Height, floor.Base.EntranceCell, floor.Base.ExitCell });

        var expectedEdges = rows.Where(r => r[0] == "edge").ToArray();
        Assert.Equal(expectedEdges.Length, floor.Base.Passages.Length);
        foreach (var edge in expectedEdges)
        {
            int a = int.Parse(edge[1]), b = int.Parse(edge[2]);
            var passage = floor.Base.Passages.Single(p => p.A == a && p.B == b);
            Assert.Equal(new GridPoint(int.Parse(edge[3]), int.Parse(edge[4])), passage.Position);
            Assert.Equal(ParsePassageKind(edge[5]), passage.Kind);
        }

        var expectedTraps = rows.Where(r => r[0] == "trap")
            .Select(r => $"{r[1]} {r[2]} {r[3]} {r[4]}").ToArray();
        var actualTraps = floor.Traps
            .Select(t => $"{t.Cell} {t.Kind}Trap {t.Visible.ToString().ToLowerInvariant()} {t.Active.ToString().ToLowerInvariant()}")
            .ToArray();
        Assert.Equal(expectedTraps, actualTraps);

        var expectedTerrain = rows.Where(r => r[0] == "row").Select(r => r[1]).ToArray();
        Assert.Equal(floor.Base.Frame.Size.Height, expectedTerrain.Length);
        for (int y = 0; y < expectedTerrain.Length; y++)
        {
            var actual = EncodeRow(floor.Terrain, floor.Base.Frame.Size.Width, y);
            Assert.True(expectedTerrain[y] == actual,
                $"{label}, row {y}: expected {expectedTerrain[y]}, got {actual}");
        }

        if (checkNext)
        {
            var expectedNext = long.Parse(rows.Single(r => r[0] == "next")[1]);
            Assert.Equal(expectedNext, rng.NextLong());
        }
    }

    private static void AssertBaseMapMatches(string label, string[][] rows, SewerBaseMap baseMap,
        JavaRandomStream rng, bool checkNext)
    {
        var mapRow = rows.Single(r => r[0] == "map");
        Assert.Equal(
            new[] { int.Parse(mapRow[1]), int.Parse(mapRow[2]), int.Parse(mapRow[3]), int.Parse(mapRow[4]) },
            new[] { baseMap.Frame.Size.Width, baseMap.Frame.Size.Height, baseMap.EntranceCell, baseMap.ExitCell });

        var expectedEdges = rows.Where(r => r[0] == "edge").ToArray();
        Assert.Equal(expectedEdges.Length, baseMap.Passages.Length);
        foreach (var edge in expectedEdges)
        {
            int a = int.Parse(edge[1]), b = int.Parse(edge[2]);
            var passage = baseMap.Passages.Single(p => p.A == a && p.B == b);
            Assert.Equal(new GridPoint(int.Parse(edge[3]), int.Parse(edge[4])), passage.Position);
            Assert.Equal(ParsePassageKind(edge[5]), passage.Kind);
        }

        var expectedTerrain = rows.Where(r => r[0] == "row").Select(r => r[1]).ToArray();
        Assert.Equal(baseMap.Frame.Size.Height, expectedTerrain.Length);
        for (int y = 0; y < expectedTerrain.Length; y++)
        {
            var actual = EncodeRow(baseMap.Terrain, baseMap.Frame.Size.Width, y);
            Assert.True(expectedTerrain[y] == actual,
                $"{label}, row {y}: expected {expectedTerrain[y]}, got {actual}");
        }

        if (checkNext)
        {
            var expectedNext = long.Parse(rows.Single(r => r[0] == "next")[1]);
            Assert.Equal(expectedNext, rng.NextLong());
        }
    }

    private static void AssertContentPositions(string label, string[][] rows, PaintedSewerFloor floor)
    {
        var expectedPlants = rows.Where(r => r[0] == "plant").Select(r => int.Parse(r[1])).ToArray();
        var actualPlants = floor.Content.Where(c => c.Kind == RoomContentKind.Plant).Select(c => c.Cell).Order().ToArray();
        Assert.Equal(expectedPlants, actualPlants);

        var expectedHeaps = rows.Where(r => r[0] == "heap").Select(r => int.Parse(r[1])).Order().ToArray();
        var expectedMobs = rows.Where(r => r[0] == "mob").Select(r => int.Parse(r[1])).Order().ToArray();
        var expectedEntities = expectedHeaps.Concat(expectedMobs).Order().ToArray();
        var actualEntities = floor.Content.Where(c => c.Kind != RoomContentKind.Plant).Select(c => c.Cell).Order().ToArray();
        Assert.Equal(expectedEntities, actualEntities);
    }

    private static void AssertContentRoomStructure(string label, string[][] rows, PaintedSewerFloor floor)
    {
        var mapRow = rows.Single(r => r[0] == "map");
        int width = int.Parse(mapRow[1]), height = int.Parse(mapRow[2]);
        Assert.Equal(width, floor.Base.Frame.Size.Width);
        Assert.Equal(height, floor.Base.Frame.Size.Height);

        var expectedTerrain = rows.Where(r => r[0] == "row").Select(r => r[1]).ToArray();
        foreach (var paintedRoom in floor.Rooms)
        {
            if (paintedRoom.Spec.Style is SewerRoomStyle.Plants or SewerRoomStyle.Aquarium or SewerRoomStyle.GrassyGrave)
            {
                var r = paintedRoom.Bounds;
                for (int y = r.InnerTop; y <= r.InnerBottom; y++)
                for (int x = r.InnerLeft; x <= r.InnerRight; x++)
                {
                    char expected = expectedTerrain[y][x];
                    char actual = Radix62[(int)floor.Terrain[y * width + x]];
                    // Aquarium outer ring is Empty (can receive env water/grass/traps/deco), inner rings are EmptySp/Water.
                    if (paintedRoom.Spec.Style == SewerRoomStyle.Aquarium
                        && (x == r.InnerLeft || x == r.InnerRight || y == r.InnerTop || y == r.InnerBottom))
                        continue;
                    Assert.True(expected == actual,
                        $"{label}: interior ({x},{y}) in {paintedRoom.Spec.Style} expected '{expected}', got '{actual}'");
                }
            }
        }

        if (label is "merge_plants_plants" or "merge_plants_grave" or "merge_grave_grave")
        {
            var mergeEdge = floor.Base.Passages.Single(p => p.A == 2 && p.B == 3);
            Assert.Equal(PassageKind.Merged, mergeEdge.Kind);
            var r2 = floor.Rooms.Single(r => r.Bounds.Id == 2).Bounds;
            for (int y = r2.InnerTop; y <= r2.InnerBottom; y++)
                Assert.Equal(TerrainType.Grass, floor.Terrain[y * width + r2.Right]);
        }

        if (label == "suspicious_mimic")
        {
            var chestRoom = floor.Rooms.Single(r => r.Spec.Style == SewerRoomStyle.SuspiciousChest).Bounds;
            var mimic = Assert.Single(floor.Content);
            Assert.Equal(RoomContentKind.Mimic, mimic.Kind);
            Assert.Equal(TerrainType.Pedestal, floor.Terrain[mimic.Cell]);
            Assert.Equal(int.Parse(rows.Single(r => r[0] == "mob")[1]), mimic.Cell);
            return;
        }

        var expectedPlants = rows.Where(r => r[0] == "plant").Select(r => int.Parse(r[1])).Order().ToArray();
        var actualPlants = floor.Content.Where(c => c.Kind == RoomContentKind.Plant).Select(c => c.Cell).Order().ToArray();
        Assert.Equal(expectedPlants, actualPlants);

        var expectedMobs = rows.Count(r => r[0] == "mob");
        var actualPiranhas = floor.Content.Count(c => c.Kind == RoomContentKind.Piranha);
        Assert.Equal(expectedMobs, actualPiranhas);

        var expectedGraves = rows.Count(r => r[0] == "heap" && r[2] == "TOMB");
        var actualGraves = floor.Content.Count(c => c.Kind is RoomContentKind.TombGold or RoomContentKind.TombPrize);
        Assert.Equal(expectedGraves, actualGraves);
    }

    private static string EncodeRow(IReadOnlyList<TerrainType> terrain, int width, int y)
    {
        var chars = new char[width];
        for (int x = 0; x < width; x++)
            chars[x] = Radix62[(int)terrain[y * width + x]];
        return new string(chars);
    }

    private static SewerFeeling ParseFeeling(string raw) => raw switch
    {
        "NONE" => SewerFeeling.Normal,
        "LARGE" => SewerFeeling.Large,
        "WATER" => SewerFeeling.Water,
        "GRASS" => SewerFeeling.Grass,
        "CHASM" => SewerFeeling.Chasm,
        "TRAPS" => SewerFeeling.Traps,
        "SECRETS" => SewerFeeling.Secrets,
        "DARK" => SewerFeeling.Dark,
        _ => throw new InvalidDataException($"Unknown feeling {raw}")
    };

    private static PassageKind ParsePassageKind(string raw) => raw switch
    {
        "REGULAR" => PassageKind.Merged,
        "TUNNEL" => PassageKind.Tunnel,
        "WATER" => PassageKind.Water,
        "UNLOCKED" => PassageKind.Door,
        "HIDDEN" => PassageKind.SecretDoor,
        _ => throw new InvalidDataException($"Unknown passage kind {raw}")
    };

    private static SewerRoomSpec ParseSpec(string javaClass, string catName)
    {
        var cat = catName switch
        {
            "NORMAL" or "NONE" => RoomSizeCategory.Normal,
            "LARGE" => RoomSizeCategory.Large,
            "GIANT" => RoomSizeCategory.Giant,
            _ => throw new InvalidDataException($"Unknown category {catName}")
        };
        return javaClass switch
        {
            "EntranceRoom" => new(DungeonRoomKind.Entrance, cat, SewerRoomStyle.Plain),
            "WaterBridgeEntranceRoom" => new(DungeonRoomKind.Entrance, cat, SewerRoomStyle.WaterBridge),
            "RegionDecoPatchEntranceRoom" => new(DungeonRoomKind.Entrance, cat, SewerRoomStyle.RegionDecoPatch),
            "RingEntranceRoom" => new(DungeonRoomKind.Entrance, cat, SewerRoomStyle.Ring),
            "CircleBasinEntranceRoom" => new(DungeonRoomKind.Entrance, cat, SewerRoomStyle.CircleBasin),
            "ExitRoom" => new(DungeonRoomKind.Exit, cat, SewerRoomStyle.Plain),
            "WaterBridgeExitRoom" => new(DungeonRoomKind.Exit, cat, SewerRoomStyle.WaterBridge),
            "RegionDecoPatchExitRoom" => new(DungeonRoomKind.Exit, cat, SewerRoomStyle.RegionDecoPatch),
            "RingExitRoom" => new(DungeonRoomKind.Exit, cat, SewerRoomStyle.Ring),
            "CircleBasinExitRoom" => new(DungeonRoomKind.Exit, cat, SewerRoomStyle.CircleBasin),
            "EmptyRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Plain),
            "SewerPipeRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.SewerPipe),
            "RingRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Ring),
            "WaterBridgeRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.WaterBridge),
            "RegionDecoPatchRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.RegionDecoPatch),
            "CircleBasinRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.CircleBasin),
            "PlantsRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Plants),
            "AquariumRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Aquarium),
            "PlatformRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Platform),
            "BurnedRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Burned),
            "FissureRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Fissure),
            "GrassyGraveRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.GrassyGrave),
            "StripedRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Striped),
            "StudyRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Study),
            "SuspiciousChestRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.SuspiciousChest),
            "MinefieldRoom" => new(DungeonRoomKind.Standard, cat, SewerRoomStyle.Minefield),
            "TunnelRoom" => new(DungeonRoomKind.Tunnel),
            "BridgeRoom" => new(DungeonRoomKind.Bridge),
            "WalkwayRoom" => new(DungeonRoomKind.Walkway),
            "RingTunnelRoom" => new(DungeonRoomKind.RingTunnel),
            "RingBridgeRoom" => new(DungeonRoomKind.RingBridge),
            _ => throw new InvalidDataException($"Unknown Java room class {javaClass}")
        };
    }
}
