using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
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
                Assert.Equal(depth == 5 ? TerrainType.LockedExit : TerrainType.Exit, floor.Terrain[floor.ExitCell]);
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
                if (floor.Generation?.Feeling == SewerFeeling.Secrets)
                    for (int i = 0; i < passable.Length; i++) passable[i] |= floor.Terrain[i] == TerrainType.SecretDoor;
                var goalCell = depth == 5 ? floor.ExitCell + floor.Size.Width : floor.ExitCell;
                var path = pathfinder.FindPath(floor.Size, floor.EntranceCell, goalCell, passable);
                Assert.Equal(PathStatus.Found, path.Status);

                foreach (var mob in floor.MobSpawns)
                {
                    Assert.NotEqual(floor.EntranceCell, mob.Cell);
                    Assert.True((flags[mob.Cell] & TerrainFlags.Passable) != 0 ||
                        mob.Kind == MobKind.Statue && floor.Terrain[mob.Cell] == TerrainType.Trap,
                        $"{seed}/{depth} {mob.Kind} on {floor.Terrain[mob.Cell]} at {mob.Cell}");
                }
            }
        }
    }

    [Fact]
    public void RegularFloors_KeepSpawnsReachableAndRespectOccupancyLayers()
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
            if (floor.Generation?.Feeling == SewerFeeling.Secrets)
                for (int i = 0; i < mask.Length; i++) mask[i] |= floor.Terrain[i] == TerrainType.SecretDoor;
            var distance = finder.BuildDistanceMap(floor.Size, floor.EntranceCell, mask);
            Assert.NotEqual(GridPathfinder.UnreachableDistance, distance[floor.ExitCell]);
            var used = new HashSet<int> { floor.EntranceCell, floor.ExitCell };
            foreach (var trap in floor.Traps)
            {
                Assert.True(used.Add(trap.Cell));
                Assert.Equal(!trap.Active ? TerrainType.InactiveTrap : trap.Visible ? TerrainType.Trap : TerrainType.SecretTrap, floor.Terrain[trap.Cell]);
            }
            Assert.Equal(floor.Traps.Count(t => t.Active), floor.Terrain.Count(t => t is TerrainType.Trap or TerrainType.SecretTrap));
            var unlocked = floor.Terrain.Select((tile, i) => mask[i] || tile is TerrainType.LockedDoor
                or TerrainType.SecretDoor or TerrainType.CrystalDoor or TerrainType.Barricade or TerrainType.Trap
                or TerrainType.Well).ToArray();
            var rewards = floor.GroundItems.Concat(floor.HeapSpawns.SelectMany(h => h.Items))
                .Concat(floor.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot)).ToArray();
            var accessible = finder.BuildDistanceMap(floor.Size, floor.EntranceCell, unlocked);
            bool CanPickUp(string id) => rewards.Any(i => i.DefinitionId == id &&
                accessible[i.Cell] != GridPathfinder.UnreachableDistance);
            bool levitation = CanPickUp(ItemDefinitionId.PotionLevitation);
            bool flame = CanPickUp(ItemDefinitionId.PotionLiquidFlame);
            if (floor.Terrain.Contains(TerrainType.Barricade)) Assert.True(flame,
                $"Missing fire at {seed}/{depth}: {string.Join(",", floor.GroundItems.Select(i => i.DefinitionId))}");
            Assert.Equal(floor.HeapSpawns.Count(h => h.Kind == GroundHeapKind.LockedChest),
                rewards.Count(i => i.DefinitionId == ItemDefinitionId.GoldenKey));
            foreach (var room in floor.Rooms.Where(r => r.Kind is DungeonRoomKind.Secret or DungeonRoomKind.Special))
            {
                for (int x = room.InnerLeft; x <= room.InnerRight; x++)
                for (int y = room.InnerTop; y <= room.InnerBottom; y++)
                {
                    int i = floor.Size.PointToCell(x, y);
                    if (floor.Terrain[i] == TerrainType.Chasm && levitation) unlocked[i] = true;
                    if (floor.Terrain[i] == TerrainType.Bookshelf && flame) unlocked[i] = true;
                }
            }
            var afterOpening = finder.BuildDistanceMap(floor.Size, floor.EntranceCell, unlocked);
            var ironKeys = rewards.Where(i => i.DefinitionId == ItemDefinitionId.IronKey).ToArray();
            Assert.Equal(floor.Terrain.Count(t => t == TerrainType.LockedDoor), ironKeys.Length);
            foreach (var key in rewards.Where(i => i.DefinitionId is ItemDefinitionId.IronKey or ItemDefinitionId.CrystalKey))
                Assert.NotEqual(GridPathfinder.UnreachableDistance, afterOpening[key.Cell]);
            // 秘密财宝房的金币先落地，再在同一格布置显形陷阱。
            foreach (var trap in floor.Traps.Where(t => t.Kind is TrapKind.PoisonDart or TrapKind.Rockfall))
            {
                var p = floor.Size.CellToPoint(trap.Cell);
                Assert.Contains(floor.Rooms, room => room.Kind == DungeonRoomKind.Secret && room.ContainsInterior(p.X, p.Y));
                if (floor.GroundItems.Any(item => item.Cell == trap.Cell && item.Kind == GroundItemKind.Gold))
                    used.Remove(trap.Cell);
            }
            foreach (var trap in floor.Traps)
            {
                // 绘制房间时已有奖励，随后布置环境陷阱。普通散落物仍须避开毁物陷阱。
                if (floor.Trace!.RoomRewards.Contains(trap.Cell) || !trap.Active ||
                    !trap.Visible && trap.Kind is not (TrapKind.Chilling or TrapKind.Explosive or TrapKind.Burning) ||
                    floor.MobSpawns.Any(m => m.Cell == trap.Cell && m.Kind == MobKind.Statue) ||
                    trap.Kind == TrapKind.Summoning && floor.HeapSpawns.Any(h =>
                        h.Cell == trap.Cell && h.Kind == GroundHeapKind.Skeleton)) used.Remove(trap.Cell);
            }
            foreach (var bee in floor.MobSpawns.Where(m => m.Kind == MobKind.Bee))
                Assert.Single(floor.GroundItems, i => i.Cell == bee.Cell && i.DefinitionId == ItemDefinitionId.ShatteredPot);
            // 生怪检查其他角色、植物和陷阱，允许站在地面物品或既有箱子上。
            var actors = new HashSet<int>();
            foreach (int cell in floor.MobSpawns.Select(m => m.Cell))
            {
                Assert.True(actors.Add(cell) && !used.Contains(cell), $"Invalid actor {seed}/{depth}/{cell}");
                Assert.True(afterOpening[cell] != GridPathfinder.UnreachableDistance);
            }
            foreach (var pile in floor.GroundItems.GroupBy(i => i.Cell))
            {
                int cell = pile.Key;
                if (pile.Count() > 1)
                {
                    // 宝库追加金币时只排除已有金币，同一堆可含触媒。
                    Assert.Equal(new[] { ItemDefinitionId.Gold, ItemDefinitionId.TrinketCatalyst },
                        pile.Select(i => i.DefinitionId).Order().ToArray());
                    var p = floor.Size.CellToPoint(cell);
                    Assert.Contains(floor.Trace!.Rooms, r => r.Spec.Style == SewerRoomStyle.Treasury &&
                        r.Bounds.ContainsInterior(p.X, p.Y));
                }
                Assert.True(used.Add(cell), $"Duplicate cell {cell} at seed {seed}, depth {depth}");
                var point = floor.Size.CellToPoint(cell);
                bool gated = floor.Rooms.Any(r => r.Kind is DungeonRoomKind.Special or DungeonRoomKind.Secret
                    && r.ContainsInterior(point.X, point.Y));
                Assert.True((gated ? afterOpening : distance)[cell] != GridPathfinder.UnreachableDistance,
                    $"Unreachable spawn {cell} at seed {seed}, depth {depth}");
            }
            Assert.DoesNotContain(floor.PlantSpawns, plant => actors.Contains(plant.Cell));
            foreach (var mob in floor.MobSpawns.Where(m => m.Kind != MobKind.Statue))
                foreach (var trap in floor.Traps.Where(t => t.Cell == mob.Cell))
                    Assert.True(mob.HiddenMimic && !trap.Visible &&
                        trap.Kind is not (TrapKind.Chilling or TrapKind.Burning or TrapKind.Explosive),
                        $"Unexpected {mob.Kind} on {trap.Kind} at {seed}/{depth}/{mob.Cell}");
            foreach (var cell in floor.HeapSpawns.Select(h => h.Cell).Concat(floor.PlantSpawns.Select(p => p.Cell))
                         .Concat(floor.WellSpawns.Select(w => w.Cell)))
            {
                Assert.True(used.Add(cell), $"Duplicate entity {cell} at seed {seed}, depth {depth}");
                Assert.True(afterOpening[cell] != GridPathfinder.UnreachableDistance,
                    $"Unreachable entity {cell} at seed {seed}, depth {depth}");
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

    [Fact]
    public void GEN02And04_AttemptExhaustion_Cancellation_AndInvalidDepth_UnwindRandomStackWithoutPartialFloor()
    {
        var ctx = new RuleRandomContext(55555L);
        var beforeStack = ctx.CaptureStack();

        // 非法深度不推进外层随机流也不留栈。
        Assert.Throws<ArgumentOutOfRangeException>(() => SewerFloorGenerator.Generate(55555L, depth: 0, ctx));
        Assert.Throws<ArgumentOutOfRangeException>(() => SewerFloorGenerator.Generate(55555L, depth: 31, ctx));
        Assert.Equal(beforeStack, ctx.CaptureStack());

        // 寻找一个确定需要 >1 次布局尝试的区域种子，以 maxAttempts=1 注入超限失败。
        long retrySeed = -1;
        for (long s = 0; s < 200; s++)
        {
            var probe = SewerLayoutBuilder.Build(new JavaRandomStream(s), new SewerRoomFactory(3, true).Create, maxAttempts: 64);
            if (probe.Succeeded && probe.Attempts > 1)
            {
                retrySeed = s;
                break;
            }
        }
        Assert.True(retrySeed >= 0, "Expected at least one regional large floor seed with layout retries.");

        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            using (ctx.PushSeed(retrySeed))
            {
                SewerFloorGenerator.GenerateTerrain(ctx, new SewerPaintOptions(3, SewerFeeling.Large), maxAttempts: 1);
            }
        });
        Assert.Contains("after 1 attempts", ex.Message);
        Assert.Equal(beforeStack, ctx.CaptureStack());
        Assert.Equal(1, ctx.Depth);

        // 中途取消：随机流在若干次抽样后触发 CancellationTokenSource，确保抛出 OperationCanceledException 并弹出随机作用域。
        using var cts = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() =>
        {
            using (ctx.PushSeed(retrySeed))
            {
                var cancellingStream = new CancellingRandomStream(ctx, cancelAfterCalls: 3, cts);
                SewerFloorGenerator.GenerateTerrain(cancellingStream, new SewerPaintOptions(3, SewerFeeling.Large),
                    maxAttempts: 64, cancellationToken: cts.Token);
            }
        });
        Assert.Equal(beforeStack, ctx.CaptureStack());
        Assert.Equal(1, ctx.Depth);

        // 多次正常生成（含重试）后，父随机流状态与栈深度仍完全未受污染。
        for (int depth = 1; depth <= 5; depth++)
        {
            var floor = SewerFloorGenerator.Generate(55555L, depth, ctx);
            Assert.NotEmpty(floor.Terrain);
            Assert.Equal(beforeStack, ctx.CaptureStack());
            Assert.Equal(1, ctx.Depth);
        }
    }

    [Fact]
    public void BossGeneration_RejectsWrongDepthAndInterruptedCandidate()
    {
        var context = new RuleRandomContext(0);
        var before = context.CaptureStack();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SewerFloorGenerator.GenerateBossTerrain(context, new SewerPaintOptions(4)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SewerFloorGenerator.GenerateTerrain(context, new SewerPaintOptions(5)));
        using var stop = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() =>
        {
            using var scope = context.PushSeed(42);
            SewerFloorGenerator.GenerateBossTerrain(new CancellingRandomStream(context, 30, stop),
                cancellationToken: stop.Token);
        });
        Assert.Equal(before, context.CaptureStack());
    }

    private sealed class CancellingRandomStream(IRandomStream inner, int cancelAfterCalls, CancellationTokenSource cts) : IRandomStream
    {
        private int _calls;

        private void Tick()
        {
            if (++_calls >= cancelAfterCalls)
                cts.Cancel();
        }

        public int NextInt() { Tick(); return inner.NextInt(); }
        public int NextInt(int exclusiveMax) { Tick(); return inner.NextInt(exclusiveMax); }
        public int NextInt(int min, int exclusiveMax) { Tick(); return inner.NextInt(min, exclusiveMax); }
        public int IntRange(int min, int inclusiveMax) { Tick(); return inner.IntRange(min, inclusiveMax); }
        public int NormalIntRange(int min, int inclusiveMax) { Tick(); return inner.NormalIntRange(min, inclusiveMax); }
        public long NextLong() { Tick(); return inner.NextLong(); }
        public float NextFloat() { Tick(); return inner.NextFloat(); }
        public float NextFloat(float max) { Tick(); return inner.NextFloat(max); }
        public float NextFloat(float min, float max) { Tick(); return inner.NextFloat(min, max); }
        public float NormalFloat(float min, float max) { Tick(); return inner.NormalFloat(min, max); }
    }
}
