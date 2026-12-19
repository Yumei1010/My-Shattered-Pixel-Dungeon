using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class FloorCreationTests
{
    [Theory]
    [InlineData(0L, 0)]
    [InlineData(20260401L, 5)]
    public void CreationMatchesJvmBeforeLayout(long root, int offset)
    {
        var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "generation", "creation.txt"));
        var context = new RuleRandomContext(root);
        var before = context.CaptureStack();
        SewerGenerationState? previous = null;
        for (int depth = 1; depth <= 5; depth++)
        {
            var plan = FloorCreation.Run<SewerFloorPlan, SewerFloorPlan>(root, FloorId.Create(depth), context,
                floor => SewerFloorPlan.Prepare(root, floor, previous), (floor, selected) =>
                {
                    var state = selected.State;
                    var deck = state.Deck;
                    var sides = selected.Rooms.Where(r => r.Kind is DungeonRoomKind.Special or DungeonRoomKind.Secret).ToArray();
                    var feeling = state.Feeling == SewerFeeling.Normal ? "NONE" : state.Feeling.ToString().ToUpperInvariant();
                    string actual = string.Concat(sides.Select(r => $"{r.Style}Room ")) +
                        string.Concat(deck.Specials.Concat(deck.Secrets).Select(s => $"{s}Room,")) +
                        $"[{string.Join(", ", deck.Remaining)}] {deck.PitNeededDepth} {root} {depth} {feeling} " +
                        $"{state.Strength} {state.Upgrades} {state.Styli} {(state.Intuition ? 1 : 0)} " +
                        $"{(state.Catalyst ? 1 : 0)} {deck.Labs} {floor.Random.NextLong()}";
                    Assert.Equal(expected[offset + depth - 1], actual);
                    return selected;
                }, 1);
            var data = SewerFloorGenerator.GenerateNext(root, depth, previous, context);
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(plan.State),
                System.Text.Json.JsonSerializer.Serialize(data.Generation! with { Loot = plan.State.Loot }));
            foreach (var kind in new[] { DungeonRoomKind.Special, DungeonRoomKind.Secret })
                Assert.Equal(depth == 5 && kind == DungeonRoomKind.Secret ? 1 : plan.Rooms.Count(r => r.Kind == kind),
                    data.Rooms.Count(r => r.Kind == kind));
            var drops = data.GroundItems.AsEnumerable();
            if (!data.HeapSpawns.IsDefault) drops = drops.Concat(data.HeapSpawns.SelectMany(h => h.Items));
            drops = drops.Concat(data.MobSpawns.Where(m => !m.CarriedLoot.IsDefault).SelectMany(m => m.CarriedLoot));
            Assert.Equal(plan.SpawnStrength ? 1 : 0, drops.Count(i => i.Kind == GroundItemKind.StrengthPotion));
            Assert.Equal(plan.SpawnUpgrade ? 1 : 0, drops.Count(i => i.Kind == GroundItemKind.UpgradeScroll));
            previous = data.Generation;
            Assert.Equal(before, context.CaptureStack());
        }
    }

    [Theory]
    [InlineData("init")]
    [InlineData("retry")]
    [InlineData("cancel")]
    [InlineData("exhaust")]
    public void FailureLeavesCommittedFloorAndParentUntouched(string point)
    {
        var context = new RuleRandomContext(0);
        using var outer = context.PushSeed(99);
        var before = context.CaptureStack();
        var committed = SewerFloorGenerator.GenerateNext(0, 1, null, context);
        var original = committed;
        var snapshot = System.Text.Json.JsonSerializer.Serialize(original.Generation);
        using var stop = new CancellationTokenSource();
        int attempts = 0;
        void Create() => committed = FloorCreation.Run<SewerFloorPlan, SewerFloorData>(0, FloorId.Create(2), context,
            floor =>
            {
                var plan = SewerFloorPlan.Prepare(0, floor, original.Generation);
                if (point == "init") throw new InvalidOperationException("Initialization failure.");
                return plan;
            }, (floor, plan) =>
            {
                attempts++;
                floor.Random.NextLong();
                if (point == "retry" && attempts == 2) throw new InvalidOperationException("Retry failure.");
                if (point != "cancel") return null;
                stop.Cancel();
                return original with { Generation = plan.State };
            }, 2, stop.Token);
        if (point == "cancel") Assert.Throws<OperationCanceledException>(Create);
        else Assert.Throws<InvalidOperationException>(Create);
        Assert.Equal(point switch { "init" => 0, "cancel" => 1, _ => 2 }, attempts);
        Assert.Same(original, committed);
        Assert.Equal(snapshot, System.Text.Json.JsonSerializer.Serialize(committed.Generation));
        Assert.Equal(before, context.CaptureStack());
    }

    [Fact]
    public void AlternateRegionUsesItsOwnBranchAndInitializesOnce()
    {
        var id = FloorId.Create(17, 3);
        var context = new RuleRandomContext(42);
        var expected = new JavaRandomStream(FloorSeedRules.ForFloor(42, id));
        int attempts = 0;
        var value = FloorCreation.Run<long, string>(42, id, context,
            floor => floor.Random.NextLong(), (floor, plan) =>
            {
                if (++attempts == 1) return null;
                return $"{floor.Id}/{plan}/{floor.Random.NextLong()}";
            }, 2);
        Assert.Equal($"{id}/{expected.NextLong()}/{expected.NextLong()}", value);
    }
}
