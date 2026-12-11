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
                Assert.Equal(TerrainType.Entrance, floor.Terrain[floor.EntranceCell]);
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
    public void DistinctDepths_ProduceDistinctLayouts()
    {
        var depth1 = SewerFloorGenerator.Generate(424242L, 1);
        var depth2 = SewerFloorGenerator.Generate(424242L, 2);

        Assert.NotEqual(depth1.FloorSeed, depth2.FloorSeed);
        Assert.False(depth1.Terrain.SequenceEqual(depth2.Terrain));
    }
}
