using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerFloorGeneratorTests
{
    [Fact]
    public void SameSeedAndDepth_ProducesBitIdenticalFloorLayout()
    {
        var ctxA = new RuleRandomContext(20260401L);
        var ctxB = new RuleRandomContext(20260401L);

        var beforeA = ctxA.CaptureStack();
        var floorA = SewerFloorGenerator.Generate(20260401L, depth: 1, ctxA);
        var floorB = SewerFloorGenerator.Generate(20260401L, depth: 1, ctxB);

        // 临时流必须弹栈，外层规则流不被污染。
        Assert.Equal(beforeA, ctxA.CaptureStack());
        Assert.Equal(floorA.FloorSeed, floorB.FloorSeed);
        Assert.Equal(floorA.EntranceCell, floorB.EntranceCell);
        Assert.Equal(floorA.ExitCell, floorB.ExitCell);
        Assert.Equal<TerrainType>(floorA.Terrain, floorB.Terrain);
        Assert.Equal<byte>(floorA.TileVariance, floorB.TileVariance);
        Assert.Equal<MobSpawnSpec>(floorA.MobSpawns, floorB.MobSpawns);
        Assert.Equal<GroundItemSpec>(floorA.GroundItems, floorB.GroundItems);
    }

    [Fact]
    public void MultipleSeedsAndDepths_AllGuaranteePassableEntranceToExitAndValidSpawns()
    {
        var pathfinder = new GridPathfinder();

        for (var seed = 1000L; seed < 1030L; seed++)
        {
            for (var depth = 1; depth <= 5; depth++)
            {
                var floor = SewerFloorGenerator.Generate(seed, depth);
                Assert.True(floor.Terrain[floor.EntranceCell] is TerrainType.Entrance or TerrainType.EntranceSp);
                Assert.Equal(TerrainType.Exit, floor.Terrain[floor.ExitCell]);
                Assert.NotEqual(floor.EntranceCell, floor.ExitCell);
                Assert.True(floor.Rooms.Length >= 4);
                if (depth == 5)
                {
                    Assert.True(floor.IsBossFloor);
                    Assert.Contains(floor.MobSpawns, m => m.Kind == MobKind.Goo);
                }
                else
                {
                    Assert.False(floor.IsBossFloor);
                    Assert.True(floor.MobSpawns.Length >= 4);
                }

                var flags = TerrainRules.BuildFlagMap(floor.Terrain.AsSpan());
                var passable = TerrainRules.BuildPassableMask(flags);
                var path = pathfinder.FindPath(floor.Size, floor.EntranceCell, floor.ExitCell, passable);
                Assert.Equal(PathStatus.Found, path.Status);

                foreach (var mob in floor.MobSpawns)
                {
                    Assert.NotEqual(floor.EntranceCell, mob.Cell);
                    Assert.True((flags[mob.Cell] & TerrainFlags.Passable) != 0);
                }
            }
        }
    }

    [Fact]
    public void RegularFloors_UsePaintedRoomsAndReachableDistinctSpawns()
    {
        var sizes = new HashSet<GridSize>();
        var finder = new GridPathfinder();
        for (int seed = 0; seed < 250; seed++)
        for (int depth = 1; depth <= 4; depth++)
        {
            var floor = SewerFloorGenerator.Generate(seed, depth);
            sizes.Add(floor.Size);
            Assert.Equal(floor.Size.Length, floor.TileVariance.Length);
            Assert.Equal(floor.Size.Length, floor.Terrain.Length);
            Assert.True(floor.Terrain[floor.EntranceCell] is TerrainType.Entrance or TerrainType.EntranceSp);
            Assert.Equal(TerrainType.Exit, floor.Terrain[floor.ExitCell]);
            var mask = TerrainRules.BuildPassableMask(TerrainRules.BuildFlagMap(floor.Terrain.AsSpan()));
            var distance = finder.BuildDistanceMap(floor.Size, floor.EntranceCell, mask);
            Assert.NotEqual(GridPathfinder.UnreachableDistance, distance[floor.ExitCell]);
            var used = new HashSet<int> { floor.EntranceCell, floor.ExitCell };
            foreach (var trap in floor.Traps)
            {
                Assert.True(used.Add(trap.Cell));
                Assert.Equal(trap.Visible ? TerrainType.Trap : TerrainType.SecretTrap, floor.Terrain[trap.Cell]);
            }
            Assert.Equal(floor.Traps.Length, floor.Terrain.Count(t => t is TerrainType.Trap or TerrainType.SecretTrap));
            foreach (int cell in floor.MobSpawns.Select(m => m.Cell).Concat(floor.GroundItems.Select(i => i.Cell)))
            {
                Assert.True(used.Add(cell), $"Duplicate cell {cell} at seed {seed}, depth {depth}");
                Assert.NotEqual(GridPathfinder.UnreachableDistance, distance[cell]);
            }
        }
        Assert.True(sizes.Count > 1);
    }

    [Fact]
    public void DistinctDepths_ProduceDistinctLayouts()
    {
        var depth1 = SewerFloorGenerator.Generate(424242L, 1);
        var depth2 = SewerFloorGenerator.Generate(424242L, 2);

        Assert.NotEqual(depth1.FloorSeed, depth2.FloorSeed);
        Assert.False(depth1.Terrain.SequenceEqual(depth2.Terrain));
    }
}
