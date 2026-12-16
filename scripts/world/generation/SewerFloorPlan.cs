// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Dungeon.init, LimitedDrops, Level.create, RegularLevel.build.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed record RoomDeckSnapshot(ImmutableArray<SewerRoomStyle> Specials, ImmutableArray<SewerRoomStyle> Secrets,
    ImmutableArray<int> Remaining, int PitNeededDepth, int Labs)
{
    public bool IsValid(int depth) =>
        !Specials.IsDefault && Specials.Length == 19 &&
        Specials.ToHashSet().SetEquals(RunSpecialRoomDeckState.EquipSpecials.Concat(RunSpecialRoomDeckState.ConsumableSpecials)) &&
        !Secrets.IsDefault && Secrets.Length == 12 && Secrets.ToHashSet().SetEquals(RunSpecialRoomDeckState.AllSecrets) &&
        !Remaining.IsDefault && Remaining.Length == 5 && Remaining[0] >= 0 && Remaining[0] <= (depth >= 4 ? 0 : 2) && (depth != 1 || Remaining[0] == 2) &&
        Remaining[1..4].All(n => n is 2 or 3) && Remaining[4] == 3 &&
        (PitNeededDepth == -1 || depth < 4 && PitNeededDepth == depth + 1) &&
        Labs >= (depth >= 4 ? 1 : 0) && Labs <= (depth >= 3 ? 1 : 0);
}

public sealed record SewerGenerationState(int Depth, SewerFeeling Feeling, int Strength, int Upgrades,
    int Styli, bool Intuition, bool Catalyst, RoomDeckSnapshot Deck)
{
    public bool IsValid(int depth) => Depth == depth && depth is >= 1 and <= 5 &&
        Enum.IsDefined(Feeling) && (depth is not (1 or 5) || Feeling == SewerFeeling.Normal) &&
        Strength >= Math.Min(depth / 2, 2) && Strength <= Math.Min((depth + 1) / 2, 2) &&
        Upgrades >= Math.Min(depth - 1, 3) && Upgrades <= Math.Min(depth, 3) &&
        Styli >= (depth >= 4 ? 1 : 0) && Styli <= 1 && (depth < 3 || Intuition && Catalyst) &&
        Deck is not null && Deck.IsValid(depth);
}

public sealed class SewerFloorPlan
{
    public SewerGenerationState State { get; }
    public ImmutableArray<SewerRoomSpec> Rooms { get; }
    public bool SpawnStrength { get; private init; }
    public bool SpawnUpgrade { get; private init; }
    internal SewerLayoutBuilder.Shape Shape { get; }

    private SewerFloorPlan(SewerGenerationState state, ImmutableArray<SewerRoomSpec> rooms,
        SewerLayoutBuilder.Shape shape) => (State, Rooms, Shape) = (state, rooms, shape);

    private static RunSpecialRoomDeckState InitialDeck(long rootSeed)
    {
        var rng = new JavaRandomStream(unchecked(rootSeed + 1));
        // ItemStatusHandler 的三个标签池各 12 项，最后一项仍消耗一次 Int(1)。
        for (int table = 0; table < 3; table++)
            for (int left = 12; left > 0; left--) rng.NextInt(left);
        return RunSpecialRoomDeckState.CreateInitialized(rng);
    }

    public static SewerFloorPlan Prepare(long rootSeed, FloorCreation floor, SewerGenerationState? previous)
    {
        int depth = floor.Id.Depth;
        if (floor.Id.Branch != 0 || depth is < 1 or > 5 ||
            !(depth == 1 ? previous is null : previous?.IsValid(depth - 1) == true))
            throw new ArgumentException($"Invalid sewer predecessor for {floor.Id}.");
        if (depth == 5)
            return new(previous! with { Depth = depth, Feeling = SewerFeeling.Normal }, [], default);

        var rng = floor.Random;
        var deck = previous is null ? InitialDeck(rootSeed) : RunSpecialRoomDeckState.Restore(previous.Deck);
        int strength = previous?.Strength ?? 0, upgrades = previous?.Upgrades ?? 0, styli = previous?.Styli ?? 0;
        bool intuition = previous?.Intuition ?? false, catalyst = previous?.Catalyst ?? false;
        // FOOD 走 Generator 类别流。一区无附魔石，两个分支均不推进楼层流。
        int target = depth / 2;
        if (depth % 2 == 1 && rng.NextInt(2) == 0) target++;
        if (strength < target) strength++;
        if (upgrades < 3 && rng.NextInt(5 - depth) < 3 - upgrades) upgrades++;
        if (styli == 0 && rng.NextInt(5 - depth) == 0) styli++;
        intuition = intuition || rng.NextInt(4 - depth) == 0;
        catalyst = catalyst || rng.NextInt(4 - depth) == 0;
        var feeling = depth == 1 ? SewerFeeling.Normal : RollFeeling(rng);
        var shape = SewerLayoutBuilder.Shape.Roll(rng);
        bool large = feeling == SewerFeeling.Large;
        var rooms = new SewerRoomFactory(depth, large).Create(rng)
            .AddRange(deck.RollSpecialsForFloor(depth, large, rng))
            .AddRange(deck.RollSecretsForFloor(depth, feeling == SewerFeeling.Secrets, rng));
        return new(new(depth, feeling, strength, upgrades, styli, intuition, catalyst, deck.Capture()), rooms, shape)
        {
            SpawnStrength = strength > (previous?.Strength ?? 0),
            SpawnUpgrade = upgrades > (previous?.Upgrades ?? 0)
        };
    }

    private static SewerFeeling RollFeeling(IRandomStream rng)
    {
        var feeling = rng.NextInt(14) switch
        {
            0 => SewerFeeling.Chasm, 1 => SewerFeeling.Water, 2 => SewerFeeling.Grass,
            3 => SewerFeeling.Dark, 4 => SewerFeeling.Large, 5 => SewerFeeling.Traps,
            6 => SewerFeeling.Secrets, _ => SewerFeeling.Normal
        };
        if (feeling == SewerFeeling.Normal)
        {
            rng.NextFloat(); // MossyClump
            rng.NextFloat(); // TrapMechanism
        }
        return feeling;
    }
}
