using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerSideRoomTests
{
    public static TheoryData<SewerRoomStyle> Styles => new(RunSpecialRoomDeckState.EquipSpecials
        .Concat(RunSpecialRoomDeckState.ConsumableSpecials).Concat([Laboratory, Pit])
        .Concat(RunSpecialRoomDeckState.AllSecrets));

    [Theory]
    [MemberData(nameof(Styles))]
    public void EveryDeckStyle_PaintsOneTerminalRoomWithItsOwnAccess(SewerRoomStyle style)
    {
        bool secret = RunSpecialRoomDeckState.AllSecrets.Contains(style);
        var kind = secret ? DungeonRoomKind.Secret : DungeonRoomKind.Special;
        for (int seed = 0; seed < 4; seed++)
        {
            var floor = SewerFloorGenerator.GenerateTerrain(new JavaRandomStream(seed), new(3),
                sideRooms: [new(kind, Style: style)]);
            var room = Assert.Single(floor.Rooms.Where(r => r.Spec.Style == style)).Bounds;
            var edge = Assert.Single(floor.Base.Passages.Where(p => p.A == room.Id || p.B == room.Id));
            Assert.True(new SewerRoomSpec(kind, Style: style).AllowsDoorAt(room, edge.Position));
            if (secret) Assert.Equal(PassageKind.SecretDoor, edge.Kind);
            foreach (var tunnel in floor.Rooms.Where(r => r.Bounds.Kind == DungeonRoomKind.MazeTunnel))
            {
                var exits = floor.Base.Passages.Where(p => p.A == tunnel.Bounds.Id || p.B == tunnel.Bounds.Id).ToArray();
                Assert.Equal(2, exits.Length);
                Assert.All(exits, p => Assert.Equal(PassageKind.SecretDoor, p.Kind));
            }
            if (edge.Kind == PassageKind.LockedDoor) Assert.Contains(FloorBonusSpawnKind.IronKey, floor.FloorSpawns);
            if (edge.Kind == PassageKind.Barricade) Assert.Contains(FloorBonusSpawnKind.PotionLiquidFlame, floor.FloorSpawns);
            if (edge.Kind == PassageKind.CrystalDoor) Assert.Contains(FloorBonusSpawnKind.CrystalKey, floor.FloorSpawns);
            var slots = floor.Content.Where(c =>
            {
                var p = floor.Base.Frame.Size.CellToPoint(c.Cell);
                return room.ContainsInterior(p.X, p.Y);
            }).ToArray();
            if (style != Garden) Assert.NotEmpty(slots);
            Assert.Equal(slots.Length, slots.Select(s => s.Cell).Distinct().Count());
        }
    }

    [Fact]
    public void Deck_RespectsFloorExclusionsPitAndChapterQuotas()
    {
        bool sawPit = false;
        for (int seed = 0; seed < 256; seed++)
        {
            var random = new JavaRandomStream(seed);
            var deck = RunSpecialRoomDeckState.CreateInitialized(random);
            bool needsPit = false;
            int secrets = 0, labs = 0;
            for (int depth = 1; depth <= 4; depth++)
            {
                var special = deck.RollSpecialsForFloor(depth, seed % 2 == 0, random).Select(s => s.Style).ToArray();
                Assert.Equal(needsPit, special.Contains(Pit));
                sawPit |= needsPit;
                needsPit = special.Contains(WeakFloor);
                Assert.True(special.Count(RunSpecialRoomDeckState.CrystalKeySpecials.Contains) <= 1);
                Assert.True(special.Count(RunSpecialRoomDeckState.PotionSpawnSpecials.Contains) <= 1);
                if (depth <= 2) Assert.DoesNotContain(Laboratory, special);
                labs += special.Count(s => s == Laboratory);
                var hidden = deck.RollSecretsForFloor(depth, false, random);
                if (depth == 1) Assert.Empty(hidden);
                secrets += hidden.Count;
            }
            Assert.False(needsPit);
            Assert.Equal(1, labs);
            Assert.Equal(2, secrets);
        }
        Assert.True(sawPit);
    }

    [Fact]
    public void Sentry_ManualAndRandomDoorsUseSameCandidates()
    {
        var layout = new RoomLayout(1);
        Assert.True(layout.TryPlace(new(0, DungeonRoomKind.Standard, 0, 0, 6, 6)));
        Assert.True(layout.TryPlace(new(1, DungeonRoomKind.Special, 6, 0, 12, 6),
            new SewerRoomSpec(DungeonRoomKind.Special, Style: Sentry)));
        Assert.True(layout.TryConnect(0, 1));
        var candidates = new List<GridPoint>();
        Assert.True(layout.TryGetDoorCandidates(0, 1, candidates));
        Assert.DoesNotContain(new GridPoint(6, 3), candidates);
        Assert.False(layout.TrySetDoor(0, 1, new(6, 3)));
        Assert.True(layout.TrySetDoor(0, 1, candidates[0]));
    }

    [Fact]
    public void IsolatedDeckReplayMatchesSequentialDraws()
    {
        for (int seed = 0; seed < 16; seed++)
        {
            var rng = new JavaRandomStream(seed);
            var deck = RunSpecialRoomDeckState.CreateInitialized(rng);
            for (int depth = 1; depth <= 4; depth++)
            {
                var expected = deck.RollSpecialsForFloor(depth, false, rng);
                expected.AddRange(deck.RollSecretsForFloor(depth, false, rng));
                var plan = RunSpecialRoomDeckState.PlanForDepth(seed, depth);
                Assert.Equal<SewerRoomSpec>(expected, plan);
            }
        }
    }

    [Fact]
    public void InvalidSideRoomFailsBeforeDrawingLayoutOrCallingContentHooks()
    {
        var rng = new JavaRandomStream(0);
        var before = rng.Capture();
        Assert.Throws<ArgumentException>(() => SewerFloorGenerator.GenerateTerrain(rng,
            new(1, OnRoomContent: (_, _) => throw new InvalidOperationException()),
            sideRooms: [new(DungeonRoomKind.Special, Style: SecretMaze)]));
        Assert.Equal(before, rng.Capture());
    }

    [Fact]
    public void InvalidDepth_DoesNotInitializeOrAdvanceDeck()
    {
        var rng = new JavaRandomStream(31);
        var deck = new RunSpecialRoomDeckState();
        var before = rng.Capture();
        Assert.Throws<ArgumentOutOfRangeException>(() => deck.RollSpecialsForFloor(5, false, rng));
        Assert.Throws<ArgumentOutOfRangeException>(() => deck.RollSecretsForFloor(0, true, rng));
        Assert.False(deck.IsInitialized);
        Assert.Equal(before, rng.Capture());
    }

    [Fact]
    public void Maze_RejectsMissingStartingWallBeforeRandomSampling()
    {
        var random = new JavaRandomStream(1);
        var before = random.Capture();
        Assert.Throws<ArgumentException>(() => MazeGenerator.Generate(new bool[6, 6], random));
        Assert.Equal(before, random.Capture());
    }

    private static readonly string[][] Reference = File.ReadAllLines(
        Path.Combine(AppContext.BaseDirectory, "fixtures", "generation", "side-rooms.txt"))
        .Select(line => line.Split(' ')).ToArray();

    [Fact]
    public void FourFloorDecks_MatchJvmOrderAndContinuation()
    {
        var rows = Reference.Where(r => r[0] is "deck" or "next").ToArray();
        Assert.Equal(128 * 5, rows.Length);
        foreach (var chapter in rows.Chunk(5))
        {
            int seed = int.Parse(chapter[0][1]);
            bool large = bool.Parse(chapter[0][2]);
            var rng = new JavaRandomStream(seed);
            var deck = RunSpecialRoomDeckState.CreateInitialized(rng);
            for (int depth = 1; depth <= 4; depth++)
            {
                var specs = deck.RollSpecialsForFloor(depth, large, rng);
                specs.AddRange(deck.RollSecretsForFloor(depth, false, rng));
                string actual = string.Join(",", specs.Select(r => r.Style));
                var expected = chapter[depth - 1];
                Assert.Equal($"deck {seed} {large.ToString().ToLowerInvariant()} {depth} {actual}",
                    string.Join(" ", expected));
            }
            Assert.Equal(long.Parse(chapter[4][1]), rng.NextLong());
        }
    }

    [Fact]
    public void RoomDimensions_MatchJvm()
    {
        var sizes = Reference.Where(r => r[0] == "size").ToArray();
        Assert.Equal(33, sizes.Select(row => row[1]).Distinct().Count());
        foreach (var row in sizes)
        {
            var style = Enum.Parse<SewerRoomStyle>(row[1]);
            var kind = RunSpecialRoomDeckState.AllSecrets.Contains(style) ? DungeonRoomKind.Secret : DungeonRoomKind.Special;
            var (min, max) = new SewerRoomSpec(kind, Style: style).Dimensions;
            Assert.Equal(row.Skip(2).Select(int.Parse), new[] { min, max, min, max });
        }
    }

    [Fact]
    public void Mazes_MatchJvmWallsChestAndConnectionContinuation()
    {
        var cases = Reference.Where(r => r[0] == "maze").ToArray();
        Assert.Equal(32, cases.Length);
        foreach (var row in cases)
        {
            var rng = new JavaRandomStream(int.Parse(row[1]));
            int w = int.Parse(row[2]), h = int.Parse(row[3]);
            bool secret = bool.Parse(row[4]);
            var room = new DungeonRoom(0, secret ? DungeonRoomKind.Secret : DungeonRoomKind.MazeTunnel, 1, 1, w, h);
            var maze = secret ? MazeGenerator.Generate(room, [new(1, 2)], rng)
                : MazeGenerator.GenerateConnection(room, [new(1, 2), new(w, h - 1)], rng);
            var cells = new char[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                cells[x + y * w] = x == 0 || y == 0 || x == w - 1 || y == h - 1 || maze[x, y] ? '#' : '.';
            Assert.Equal(row[5], new string(cells));
            if (secret)
            {
                var prize = MazeGenerator.FarthestCell(maze, new(0, 1));
                Assert.Equal(int.Parse(row[6]), prize.X + w * prize.Y);
            }
            else Assert.Equal(long.Parse(row[6]), rng.NextLong());
        }
    }

    private static RoomLayout SideRoomLayout(SewerRoomStyle style, int direction, int w, int h)
    {
        var kind = RunSpecialRoomDeckState.AllSecrets.Contains(style) ? DungeonRoomKind.Secret : DungeonRoomKind.Special;
        var graph = new RoomLayout(1);
        var side = DungeonRoom.FromSize(0, kind, 0, 0, w, h);
        Assert.True(graph.TryPlace(side, new SewerRoomSpec(kind, Style: style)));
        int x = direction switch { 0 => -8, 1 => w - 1, _ => 0 };
        int y = direction switch { 2 => -8, 3 => h - 1, _ => 0 };
        Assert.True(graph.TryPlace(DungeonRoom.FromSize(1, DungeonRoomKind.Standard, x, y, 9, 9)));
        Assert.True(graph.TryConnect(0, 1));
        int offset = style == CrystalPath ? (direction < 2 ? h : w) / 2 : 2;
        Assert.True(graph.TrySetDoor(0, 1, new(direction < 2 ? Math.Max(0, x) : offset,
            direction < 2 ? offset : Math.Max(0, y))));
        for (int i = 2; i <= 3; i++)
        {
            int shift = i == 2 ? -5 : 8;
            var role = i == 2 ? DungeonRoomKind.Entrance : DungeonRoomKind.Exit;
            Assert.True(graph.TryPlace(DungeonRoom.FromSize(i, role,
                x + (direction < 2 ? 1 : shift), y + (direction < 2 ? shift : 1), 6, 6)));
            Assert.True(graph.TryConnect(1, i));
        }
        return graph;
    }

    [Fact]
    public void Sentry_RightEntranceLeavesAGapBetweenStatuesAndChest()
    {
        var graph = SideRoomLayout(Sentry, 1, 7, 7);
        var floor = SewerPainter.PaintFloor(graph, new JavaRandomStream(1), new(3));
        var r = floor.Base.Frame.ToGrid(graph[0]);
        int Cell(int x, int y) => floor.Base.Frame.Size.PointToCell(r.Left + x, r.Top + y);
        Assert.Equal(TerrainType.Statue, floor.Terrain[Cell(5, 3)]);
        Assert.Equal(TerrainType.Empty, floor.Base.Terrain[Cell(5, 4)]);
        Assert.Equal(TerrainType.Pedestal, floor.Terrain[Cell(5, 5)]);
        Assert.Contains(floor.Content, c => c.Kind == RoomContentKind.Chest && c.Cell == Cell(5, 5));
    }

    [Fact]
    public void SecretSummoning_RevealsTrapsDownEachColumn()
    {
        var graph = SideRoomLayout(SecretSummoning, 0, 6, 7);
        var floor = SewerPainter.PaintFloor(graph, new JavaRandomStream(1), new(3, TrapRevealChance: .2f));
        var r = floor.Base.Frame.ToGrid(graph[0]);
        for (int x = r.InnerLeft; x <= r.InnerRight; x++)
        for (int y = r.InnerTop; y <= r.InnerBottom; y++)
        {
            var cell = floor.Base.Frame.Size.PointToCell(x, y);
            Assert.Equal(y == r.InnerBottom ? TerrainType.Trap : TerrainType.SecretTrap, floor.Terrain[cell]);
        }
    }

    [Fact]
    public void SideRoomInteriorsAndGates_MatchJvmBeforeEnvironment()
    {
        var cases = Reference.Where(r => r[0] == "paint").ToArray();
        Assert.Equal(132, cases.Length);
        var differences = new List<string>();
        foreach (var row in cases)
        {
            var style = Enum.Parse<SewerRoomStyle>(row[1]);
            int direction = int.Parse(row[2]), seed = int.Parse(row[3]);
            int w = int.Parse(row[4]), h = int.Parse(row[5]);
            var graph = SideRoomLayout(style, direction, w, h);
            var side = graph[0];
            var painted = SewerPainter.PaintBase(graph, new JavaRandomStream(seed), 3);
            Assert.Equal(0, painted.PaintOrder[0]);
            if (style == CrystalVault)
            {
                var floor = SewerPainter.PaintFloor(graph, new JavaRandomStream(seed), new(3));
                var chests = floor.Content.Where(c => c.Kind == RoomContentKind.CrystalChest).ToArray();
                Assert.Equal(2, chests.Length);
                Assert.All(chests, c => Assert.NotNull(c.Vault));
                Assert.NotEqual(chests[0].Vault!.Value.Category, chests[1].Vault!.Value.Category);
                Assert.Equal(new[] { FloorBonusSpawnKind.CrystalKey, FloorBonusSpawnKind.IronKey }, floor.FloorSpawns.ToArray());
            }
            var gate = painted.Passages.Single(p => p.A == 0).Kind;
            var expected = row[6] switch
            {
                "LOCKED" => PassageKind.LockedDoor, "HIDDEN" => PassageKind.SecretDoor,
                "CRYSTAL" => PassageKind.CrystalDoor, "REGULAR" => PassageKind.Door,
                "EMPTY" => PassageKind.Empty, "BARRICADE" => PassageKind.Barricade,
                _ => throw new InvalidDataException(row[6])
            };
            Assert.Equal(expected, gate);
            const string digits = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var bounds = painted.Frame.ToGrid(side);
            var cells = new List<char>();
            for (int v = bounds.InnerTop; v <= bounds.InnerBottom; v++)
            for (int u = bounds.InnerLeft; u <= bounds.InnerRight; u++)
                cells.Add(digits[(int)painted.Terrain[painted.Frame.Size.PointToCell(u, v)]]);
            string actual = new(cells.ToArray());
            if (actual != row[7]) differences.Add($"{style}/{direction}: {actual} != {row[7]}");
        }
        Assert.True(differences.Count == 0, string.Join(", ", differences));
    }
}
