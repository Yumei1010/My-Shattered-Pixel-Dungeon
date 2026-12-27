// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Dungeon.init, LimitedDrops, Level.create, RegularLevel.build.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.world.items;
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
    int Styli, bool Intuition, bool Catalyst, RoomDeckSnapshot Deck, FloorTrinkets Trinkets = default,
    int MossDraws = 0, int TrapDraws = 0)
{
    public SewerLootState? Loot { get; init; }

    // 拾取后仍按建层时实际放下的残页重放。旧档缺此字段，沿用未在房间内抽取位置的序列。
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LaboratoryPage { get; init; }

    internal bool Matches(SewerGenerationState expected) =>
        (this with { Deck = expected.Deck, Loot = expected.Loot }) == expected &&
        Deck.PitNeededDepth == expected.Deck.PitNeededDepth && Deck.Labs == expected.Deck.Labs &&
        Deck.Specials.SequenceEqual(expected.Deck.Specials) && Deck.Secrets.SequenceEqual(expected.Deck.Secrets) &&
        Deck.Remaining.SequenceEqual(expected.Deck.Remaining);

    public bool IsValid(int depth) => Depth == depth && depth is >= 1 and <= 5 &&
        (LaboratoryPage == null || depth is 3 or 4 && LaboratoryPage is >= 0 and <= 3 && Loot != null) &&
        (Loot is null || Loot.IsValid(depth)) && Trinkets.Valid() && MossDraws is >= 0 and <= 3 && TrapDraws is >= 0 and <= 3 &&
        MossDraws + TrapDraws <= Math.Min(depth - 1, 3) && Enum.IsDefined(Feeling) && (depth is not (1 or 5) || Feeling == SewerFeeling.Normal) &&
        Strength >= Math.Min(depth / 2, 2) && Strength <= Math.Min((depth + 1) / 2, 2) &&
        Upgrades >= Math.Min(depth - 1, 3) && Upgrades <= Math.Min(depth, 3) &&
        Styli >= (depth >= 4 ? 1 : 0) && Styli <= 1 && (depth < 3 || Intuition && Catalyst) &&
        Deck is not null && Deck.IsValid(depth);
}

public sealed class SewerFloorPlan
{
    public SewerGenerationState State { get; }
    public ImmutableArray<SewerRoomSpec> Rooms { get; }
    internal SewerLootState? PreviousLoot { get; private init; }
    internal bool SpawnIntuition { get; private init; }
    public bool SpawnStylus { get; private init; }
    public bool SpawnCatalyst { get; private init; }
    public bool SpawnStrength { get; private init; }
    public bool SpawnUpgrade { get; private init; }
    private SewerLayoutBuilder.Shape Shape { get; }

    public SewerLayoutResult BuildLayout(FloorCreation floor, int maxAttempts = 256)
    {
        if (floor.Id.Branch != 0 || floor.Id.Depth != State.Depth || Rooms.IsEmpty)
            throw new ArgumentException("Expected the matching regular sewer floor.", nameof(floor));
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        floor.Token.ThrowIfCancellationRequested();
        var result = SewerLayoutBuilder.BuildSelected(floor.Random, Shape, Rooms, SewerLayoutOptions.Regular,
            maxAttempts, floor.Token);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Floor {floor.Id} (seed {floor.Seed}) exhausted {result.Attempts} {result.Kind} layout attempts.");
        return result;
    }

    private SewerFloorPlan(SewerGenerationState state, ImmutableArray<SewerRoomSpec> rooms,
        SewerLayoutBuilder.Shape shape) => (State, Rooms, Shape) = (state, rooms, shape);

    internal static SewerFloorPlan PrepareFirst(long rootSeed, FloorCreation floor,
        RunIdentificationTable labels, string heroClassId, FloorTrinkets trinkets = default)
    {
        return PrepareRegular(floor, null, InitializeRun(rootSeed, labels, heroClassId, out _), rootSeed, trinkets);
    }

    internal static RunSpecialRoomDeckState InitializeRun(long rootSeed, RunIdentificationTable labels,
        string heroClassId, out JavaRandomStream init)
    {
        init = new JavaRandomStream(unchecked(rootSeed + 1));
        labels.InitializeDeterministic(init, heroClassId);
        return RunSpecialRoomDeckState.CreateInitialized(init);
    }

    public static SewerFloorPlan Prepare(long rootSeed, FloorCreation floor, SewerGenerationState? previous, FloorTrinkets trinkets = default)
    {
        int depth = floor.Id.Depth;
        if (!trinkets.Valid() || floor.Id.Branch != 0 || depth is < 1 or > 5 ||
            !(depth == 1 ? previous is null : previous?.IsValid(depth - 1) == true))
            throw new ArgumentException($"Invalid sewer predecessor for {floor.Id}.");
        if (depth == 5)
            return new(previous! with { Depth = depth, Feeling = SewerFeeling.Normal, Trinkets = default, LaboratoryPage = null }, [], default);

        return previous is null
            ? PrepareFirst(rootSeed, floor, new RunIdentificationTable(), "warrior", trinkets)
            : PrepareRegular(floor, previous, RunSpecialRoomDeckState.Restore(previous.Deck), rootSeed, trinkets);
    }

    private static SewerFloorPlan PrepareRegular(FloorCreation floor, SewerGenerationState? previous,
        RunSpecialRoomDeckState deck, long rootSeed, FloorTrinkets trinkets)
    {
        int depth = floor.Id.Depth;
        var rng = floor.Random;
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
        int moss = previous?.MossDraws ?? 0, trap = previous?.TrapDraws ?? 0;
        var feeling = depth == 1 ? SewerFeeling.Normal : RollFeeling(rng);
        if (depth != 1 && feeling == SewerFeeling.Normal)
            feeling = trinkets.Override(rootSeed, rng, ref moss, ref trap);
        var shape = SewerLayoutBuilder.Shape.Roll(rng);
        bool large = feeling == SewerFeeling.Large;
        var rooms = new SewerRoomFactory(depth, large).Create(rng)
            .AddRange(deck.RollSpecialsForFloor(depth, large, rng))
            .AddRange(deck.RollSecretsForFloor(depth, feeling == SewerFeeling.Secrets, rng));
        return new(new(depth, feeling, strength, upgrades, styli, intuition, catalyst, deck.Capture(), trinkets, moss, trap), rooms, shape)
        {
            PreviousLoot = previous?.Loot,
            SpawnIntuition = intuition && previous?.Intuition != true,
            SpawnStylus = styli > (previous?.Styli ?? 0),
            SpawnCatalyst = catalyst && previous?.Catalyst != true,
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
        return feeling;
    }
}
