using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.generation;

public class SewerPlacementTests
{
    private static PrizeResponse Respond(PrizeRequest request) => new(request, "fixture/" + request.Source);

    [Fact]
    public void A_RegionalPlansReplayAndResourcesPrecedeLocks()
    {
        var resources = new HashSet<FloorBonusSpawnKind>();
        for (int seed = 0; seed < 64; seed++)
        {
            var run = new SewerPlacementRun(seed);
            bool seen = false;
            for (int depth = 1; depth <= 5; depth++)
            {
                var result = run.Visit(depth, Respond);
                var replay = SewerPlacement.Replay(seed, depth, seen, result.Prizes);
                Assert.Equal<EnemyPlacement>(result.Enemies, replay.Enemies);
                Assert.Equal<GroundItemSpec>(result.Resources, replay.Resources);
                Assert.Equal(result.Ghost?.Cell, replay.Ghost?.Cell);
                Assert.Equal(result.ActorCells.Count(), result.ActorCells.Distinct().Count());
                var floor = result.Floor;
                var size = floor.Base.Frame.Size;
                var distance = new GridPathfinder().BuildDistanceMap(size, floor.Base.EntranceCell,
                    TerrainRules.BuildPassableMask(TerrainRules.BuildFlagMap(size, floor.Terrain.AsSpan())));
                var cells = floor.Traps.Select(t => t.Cell).ToHashSet();
                if (result.Ghost is { } ghost)
                {
                    Assert.False(seen);
                    Assert.InRange(depth, 2, 4);
                    cells.Add(ghost.Cell);
                    seen = true;
                }
                if (depth >= 4) Assert.True(seen);
                if (depth == 5)
                {
                    Assert.Empty(result.Enemies);
                    Assert.Single(floor.Content, c => c.Kind == RoomContentKind.GooBoss);
                    Assert.Single(floor.Content, c => c.Kind == RoomContentKind.RatKing);
                    continue;
                }
                if (depth == 1) Assert.Equal(8, result.Enemies.Length);
                foreach (var enemy in result.Enemies)
                {
                    Assert.True(cells.Add(enemy.Cell));
                    Assert.NotEqual(floor.Base.ExitCell, enemy.Cell);
                    Assert.DoesNotContain(floor.Terrain[enemy.Cell], new[] { TerrainType.HighGrass, TerrainType.FurrowedGrass });
                }
                resources.UnionWith(floor.FloorSpawns);
                Assert.Equal(floor.FloorSpawns.Length, result.Resources.Length);
                foreach (var item in result.Resources)
                {
                    Assert.True(cells.Add(item.Cell));
                    Assert.NotEqual(GridPathfinder.UnreachableDistance, distance[item.Cell]);
                    Assert.DoesNotContain(floor.Content, s => s.Cell == item.Cell);
                    Assert.Equal(1, item.Quantity);
                }
            }
        }
        Assert.Contains(FloorBonusSpawnKind.IronKey, resources);
        Assert.Contains(FloorBonusSpawnKind.CrystalKey, resources);
        Assert.Contains(FloorBonusSpawnKind.PotionLevitation, resources);
    }

    [Fact]
    public void B_RejectResponseRetryAndReturnAcrossFloors()
    {
        var depths = new HashSet<int>();
        for (int seed = 0; seed < 64; seed++)
        {
            var run = new SewerPlacementRun(seed);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.Visit(2, Respond));
            for (int depth = 1; depth <= 4; depth++)
            {
                var expected = SewerFloorGenerator.GeneratePlacement(seed, depth, run.Quest is not null, Respond);
                if (expected.Ghost is not null)
                {
                    Assert.Throws<InvalidDataException>(() =>
                        run.Visit(depth, r => r.Source == "GhostWeapon" ? new(r, "", 0) : Respond(r)));
                    Assert.Equal(depth - 1, run.Deepest);
                    Assert.Null(run.Quest);
                    depths.Add(depth);
                }
                var actual = run.Visit(depth, Respond);
                Assert.Equal<PrizeResponse>(expected.Prizes, actual.Prizes);
                Assert.Equal(expected.Ghost?.Cell, actual.Ghost?.Cell);
            }
            var ghost = run.Quest!;
            var floor = run.Visit(ghost.Depth, _ => throw new InvalidOperationException());
            Assert.Same(ghost, floor.Ghost);
            Assert.True(ghost.TryStart(ghost.Depth, floor.Floor, floor.ActorCells.ToHashSet(),
                new bool[floor.Floor.Terrain.Length], new JavaRandomStream(seed)));
            Assert.True(ghost.Process(ghost.Depth, ghost.Target));
            Assert.NotNull(ghost.Claim(false));
            run.Visit(5, Respond);
            Assert.Null(run.Visit(ghost.Depth, _ => throw new InvalidOperationException()).Ghost!.Claim(true));
        }
        Assert.True(depths.SetEquals([2, 3, 4]));
    }

    [Fact]
    public void A_KeysAndPuzzleSuppliesKeepOrderOutsideObstacle()
    {
        var floor = Sample();
        floor = floor with
        {
            Terrain = floor.Terrain.SetItem(658, TerrainType.Barricade).SetItem(657, TerrainType.LockedDoor),
            FloorSpawns = [FloorBonusSpawnKind.IronKey, FloorBonusSpawnKind.CrystalKey,
                FloorBonusSpawnKind.PotionLevitation, FloorBonusSpawnKind.PotionLiquidFlame]
        };
        var result = SewerFloorGenerator.Place(floor, new(2), new JavaRandomStream(42), true, Respond)!;
        Assert.Equal(new[] {657, 658}, result.Obstacles.Select(o => o.Cell));
        Assert.Equal(new[] {"iron_key", "crystal_key", "potion_levitation", "potion_liquid_flame"},
            result.Resources.Select(r => r.DefinitionId));
        Assert.All(result.Resources, r => Assert.DoesNotContain(r.Cell, result.Obstacles.Select(o => o.Cell)));
    }

    [Fact]
    public void B_ResponseCannotCommitSameDepthTwice()
    {
        var run = new SewerPlacementRun(0);
        bool attempted = false;
        for (int depth = 1; depth <= 4 && !attempted; depth++)
        {
            var floor = run.Visit(depth, request =>
            {
                if (!attempted)
                {
                    attempted = true;
                    Assert.Throws<InvalidOperationException>(() => run.Visit(depth, Respond));
                }
                return Respond(request);
            });
            Assert.Equal(depth, run.Deepest);
            Assert.Same(floor, run.Visit(depth, Respond));
        }
        Assert.True(attempted);
    }

    [Fact]
    public void B_CancelledCandidateLeavesRunReusable()
    {
        var run = new SewerPlacementRun(0);
        using var stop = new CancellationTokenSource();
        for (int depth = 1; depth <= 4; depth++)
        {
            int before = run.Deepest;
            var error = Record.Exception(() => run.Visit(depth, request =>
            {
                stop.Cancel();
                return Respond(request);
            }, stop.Token));
            if (!stop.IsCancellationRequested)
            {
                Assert.Null(error);
                continue;
            }
            Assert.IsType<OperationCanceledException>(error);
            Assert.Equal(before, run.Deepest);
            Assert.Null(run.Quest);
            Assert.Equal(depth, run.Visit(depth, Respond).Generation!.Depth);
            return;
        }
        Assert.Fail("No prize callback was issued.");
    }

    private static PaintedSewerFloor Sample()
    {
        var size = new GridSize(32, 32);
        var terrain = Enumerable.Repeat(TerrainType.Empty, size.Length).ToArray();
        terrain[660] = TerrainType.HighGrass;
        var map = new SewerBaseMap(new(size, default), [.. terrain], 66, 790, [], [], 0, 0);
        return new(map, [
            new(new(0, DungeonRoomKind.Standard, 18, 18, 23, 22), new(DungeonRoomKind.Standard)),
            new(new(1, DungeonRoomKind.Exit, 20, 22, 26, 27), new(DungeonRoomKind.Exit)),
            new(new(2, DungeonRoomKind.Entrance, 0, 0, 5, 5), new(DungeonRoomKind.Entrance))
        ], map.Terrain, [new(659, SewerTrapType.Alarm, false, true)],
            [new(660, RoomContentKind.Chest), new(662, RoomContentKind.PhantomPiranha)], []);
    }

    [Fact]
    public void A_P5_TrapHeapPairAndNextRoom()
    {
        var random = new Scripted(1, [659, 660, 661, 791, 792, 693]);
        var result = SewerFloorGenerator.Place(Sample(), new(2), random, false, Respond)!;
        Assert.Null(result.Ghost);
        Assert.Equal(new[] {660, 661, 791, 792, 693}, result.Enemies.Select(m => m.Cell));
        Assert.Equal(TerrainType.Grass, result.Floor.Terrain[660]);
        Assert.Equal(RoomContentKind.PhantomPiranha, Assert.Single(result.RoomActors).Kind);
        Assert.Equal(660, Assert.Single(result.Prizes).Request.Cell);
        Assert.Equal(5, random.ChampionsAtFirstPoint);
    }

    [Theory]
    [InlineData(1, SewerFeeling.Normal, 8)]
    [InlineData(2, SewerFeeling.Normal, 5)]
    [InlineData(3, SewerFeeling.Large, 10)]
    [InlineData(4, SewerFeeling.Normal, 9)]
    public void A_P1To4_QuotaAndRotation(int depth, SewerFeeling feeling, int quota)
    {
        var rng = new Scripted(0, [], depth - 2);
        var result = SewerFloorGenerator.Place(Sample(), new(depth, feeling), rng, true, Respond)!;
        Assert.Equal(quota, result.Enemies.Length);
        Assert.Equal(quota, rng.ChampionsAtFirstPoint);
        if (depth == 1)
        {
            Assert.Equal(6, result.Enemies.Count(m => m.Kind == SewerEnemy.Rat));
            Assert.Equal(2, result.Enemies.Count(m => m.Kind == SewerEnemy.Snake));
        }
        if (depth == 4) Assert.Equal(SewerEnemy.Bandit, result.Enemies[6].Kind);
    }

    [Fact]
    public void B_P1_DiscardPoint31AndKeepHead()
    {
        var random = new Scripted(1, [.. Enumerable.Repeat(659, 30), 660, 791, 792, 660, 661, 793]);
        var result = SewerFloorGenerator.Place(Sample(), new(2), random, false, Respond)!;
        Assert.Equal(new EnemyPlacement(SewerEnemy.Rat, 791), result.Enemies[0]);
        Assert.Equal(5, random.Champions);
    }

    [Fact]
    public void B_NoSpaceDoesNotIssueRewards()
    {
        var floor = Sample();
        Assert.Null(SewerFloorGenerator.Place(floor with { FloorSpawns = [.. Enumerable.Repeat(
            FloorBonusSpawnKind.IronKey, 500)] }, new(2), new JavaRandomStream(1), true,
            _ => throw new InvalidOperationException()));
        Assert.Null(SewerFloorGenerator.Place(floor with { Rooms = [floor.Rooms[2]] },
            new(2), new JavaRandomStream(1), true, _ => throw new InvalidOperationException()));
        Assert.Equal(TerrainType.HighGrass, floor.Terrain[660]);
    }

    [Fact]
    public void AB_Q1_Q3_Q7_QuestRetryAndRevisit()
    {
        var floor = Sample();
        var result = SewerFloorGenerator.Place(floor, new(2), new Scripted(0,
            [790, 791, 660, 661, 792, 793, 693]), false, Respond)!;
        var ghost = result.Ghost!;
        Assert.Equal(791, ghost.Cell);
        Assert.Equal(new[] {"Chest", "GhostArmor", "GhostWeapon"}, result.Prizes.Select(p => p.Request.Source));
        var visible = Enumerable.Repeat(true, 1024).ToArray();
        var occupied = result.Enemies.Select(e => e.Cell).ToHashSet();
        Assert.False(ghost.TryStart(2, floor, occupied, visible, new JavaRandomStream(1)));
        Assert.Null(ghost.TargetCell);
        Array.Clear(visible);
        Assert.True(ghost.TryStart(2, floor, occupied, visible, new Scripted(0, [660, 692])));
        Assert.Equal(692, ghost.TargetCell);
        Assert.False(ghost.TryStart(2, floor, occupied, visible, new JavaRandomStream(2)));
        Assert.Null(ghost.Claim(false));
        Assert.False(ghost.Process(3, ghost.Target));
        Assert.True(ghost.Process(2, GhostTarget.FetidRat));
        Assert.False(ghost.Process(2, ghost.Target));
        Assert.Null(ghost.TargetCell);
        Assert.Equal("fixture/GhostArmor", ghost.Claim(true)!.DefinitionId);
        Assert.Null(ghost.Claim(false));
        Assert.True(ghost.Completed);
        Assert.DoesNotContain(791, result.ActorCells);
    }

    [Theory]
    [InlineData(3, 2, 100, 162, SewerRoomStyle.Plants)]
    [InlineData(4, 2, 70, 301, SewerRoomStyle.WaterBridge)]
    [InlineData(5, 3, 3, 932, SewerRoomStyle.WaterBridge)]
    public void A_Q3_QuarryRespectsPlantsAndOriginalBridgeSpace(int seed, int depth, int roll,
        int cell, SewerRoomStyle style)
    {
        var placement = SewerFloorGenerator.GeneratePlacement(seed, depth, false, Respond);
        var floor = placement.Floor;
        var ghost = Assert.IsType<GhostPlacement>(placement.Ghost);
        var occupied = placement.ActorCells.ToHashSet();
        Assert.DoesNotContain(cell, occupied);
        int width = floor.Base.Frame.Size.Width;
        var room = Assert.Single(floor.Rooms, r => r.Bounds.ContainsInterior(cell % width, cell / width));
        Assert.Equal(style, room.Spec.Style);
        if (style == SewerRoomStyle.Plants)
            Assert.Contains(floor.Content, c => c.Cell == cell && c.Kind == RoomContentKind.Plant);
        else
            Assert.True(room.BridgeSpace?.ContainsInterior(cell % width, cell / width));

        // 仅让原先误选的格子处于视野外，耗尽取点不能启动任务。
        var visible = Enumerable.Repeat(true, floor.Terrain.Length).ToArray();
        visible[cell] = false;
        Assert.False(ghost.TryStart(depth, floor, occupied, visible, new JavaRandomStream(roll)));
        Assert.Null(ghost.TargetCell);
        Array.Clear(visible);
        Assert.True(ghost.TryStart(depth, floor, occupied, visible, new JavaRandomStream(roll)));
        Assert.NotEqual(cell, ghost.TargetCell);
    }

    [Theory]
    [InlineData(TerrainType.Water)]
    [InlineData(TerrainType.EmptySp)]
    public void A_Q3_WaterBridgeUsesRoomBoundsInsteadOfTerrainOutsideChannel(TerrainType terrain)
    {
        var floor = Sample();
        var ghost = SewerFloorGenerator.Place(floor, new(2), new Scripted(0,
            [790, 791, 660, 661, 792, 793, 693]), false, Respond)!.Ghost!;
        var room = floor.Rooms[0];
        // 水道内只有 x=20。先抽已变空地的 660，再抽水道外的 661。
        var bridge = room with { Spec = room.Spec with { Style = SewerRoomStyle.WaterBridge },
            BridgeSpace = room.Bounds with { Left = 19, Right = 21 } };
        floor = floor with { Rooms = [bridge], Terrain = floor.Terrain.SetItem(660, TerrainType.Empty).SetItem(661, terrain) };
        Assert.True(ghost.TryStart(2, floor, new HashSet<int>(), new bool[floor.Terrain.Length],
            new Scripted(0, [660, 661, 693])));
        Assert.Equal(661, ghost.TargetCell);
    }

    [Fact]
    public void B_FirstDivergenceAndUnusedResponses()
    {
        var result = SewerFloorGenerator.GeneratePlacement(0, 4, false, Respond);
        Assert.Throws<InvalidDataException>(() => SewerPlacement.Replay(0, 4, false, result.Prizes.RemoveAt(0)));
        Assert.Throws<InvalidDataException>(() => SewerPlacement.Replay(0, 4, false, result.Prizes.Add(result.Prizes[0])));
    }

    private sealed class Scripted(int ghostRoll, int[] cells, int? quotaRoll = null) : IRandomStream
    {
        private int _point, _three, _float, _shuffle;
        private bool _afterFloat;
        private readonly JavaRandomStream _fallback = new(42);
        public int Champions { get; private set; }
        public int ChampionsAtFirstPoint { get; private set; }
        public int NextInt(int max)
        {
            if (quotaRoll.HasValue)
            {
                // 深 3、4 的六或七张牌洗牌也要取 I(6)，单列洗牌调用。
                if (_afterFloat) _shuffle = max;
                _afterFloat = false;
                if (_shuffle >= 2)
                {
                    Assert.Equal(_shuffle--, max);
                    return max - 1;
                }
                if (max == 6) Champions++;
                if (max == 3 && ++_three == 1 && quotaRoll >= 0) return quotaRoll.Value;
                return max - 1;
            }
            if (max == 6) Champions++;
            if (max == 3 && ++_three <= 2) return _three == 1 ? ghostRoll : 0;
            return max == 4 && Champions > 0 ? 0 : max - 1;
        }

        public int IntRange(int min, int max)
        {
            if (quotaRoll.HasValue)
            {
                if (_point++ == 0) ChampionsAtFirstPoint = Champions;
                return _fallback.IntRange(min, max);
            }
            if (max <= 4) return min;
            if (_point == 0) ChampionsAtFirstPoint = Champions;
            int cell = cells[_point / 2];
            int value = _point++ % 2 == 0 ? cell % 32 : cell / 32;
            Assert.InRange(value, min, max);
            return value;
        }

        public float NextFloat()
        {
            _afterFloat = true;
            return quotaRoll == 2 && ++_float is 1 or 8 ? .01f : .5f;
        }
        public int NextInt() => throw new NotSupportedException();
        public int NextInt(int min, int max) => throw new NotSupportedException();
        public int NormalIntRange(int min, int max) => throw new NotSupportedException();
        public long NextLong() => throw new NotSupportedException();
        public float NextFloat(float max) => throw new NotSupportedException();
        public float NextFloat(float min, float max) => throw new NotSupportedException();
        public float NormalFloat(float min, float max) => throw new NotSupportedException();
    }
}
