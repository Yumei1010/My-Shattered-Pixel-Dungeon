using System.Collections.Immutable;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public readonly record struct RunMilestones
{
    public ulong ReadPages { get; init; }
    public int SurpriseHits { get; init; }
    public int ThrownHits { get; init; }
    public PlayerBadges Badges { get; init; }
    public int EnemiesSlain { get; init; }
    public int FoodEaten { get; init; }
    public int ItemsCrafted { get; init; }
    public bool TracksTotals { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ulong SlainKinds { get; init; }

    internal static readonly ulong KnownKinds = Enum.GetValues<MobKind>().Aggregate(0UL, (mask, kind) => mask | 1UL << (int)kind);
    public RunMilestones Kill(MobKind kind) => this with
    {
        EnemiesSlain = Math.Min(int.MaxValue - 1, EnemiesSlain) + 1,
        SlainKinds = SlainKinds | 1UL << (int)kind
    };
    public RunMilestones Eat() => this with { FoodEaten = Math.Min(int.MaxValue - 1, FoodEaten) + 1 };
    public RunMilestones Craft() => this with { ItemsCrafted = Math.Min(int.MaxValue - 1, ItemsCrafted) + 1 };

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableArray<int>? TutorialDoors { get; init; }

    internal bool Valid(ulong pages, FloorRuntimeState floor) =>
        (ReadPages & ~pages) == 0 && SurpriseHits is >= 0 and <= 10 && ThrownHits is >= 0 and <= 10 &&
        EnemiesSlain >= System.Numerics.BitOperations.PopCount(SlainKinds) && (SlainKinds & ~KnownKinds) == 0 &&
        FoodEaten >= 0 && ItemsCrafted >= 0 &&
        (Badges & ~PlayerBadges.All) == 0 &&
        (TutorialDoors is not { } doors || (ReadPages & 1) == 0 && floor.Depth == 1 && floor.FloorId.Branch == 0 &&
            !doors.IsDefault && doors.Length <= 32 && doors.All(floor.Size.IsInteriorCell) &&
            doors.Distinct().Count() == doors.Length);

    public RunMilestones Award(PlayerBadges badge) => this with { Badges = Badges | badge };

    // Badges.validateLevelReached 会补齐跨过的等级，只有最高一枚产生显示反馈。
    internal static readonly ImmutableArray<PlayerBadges> LevelBadges =
        [PlayerBadges.Level6, PlayerBadges.Level12, PlayerBadges.Level18, PlayerBadges.Level24, PlayerBadges.Level30];

    internal RunMilestones ReachLevel(int level)
    {
        var badges = Badges;
        for (int index = 0; index < LevelBadges.Length && level >= (index + 1) * 6; index++)
            badges |= LevelBadges[index];
        return this with { Badges = badges };
    }
    public RunMilestones Hit(bool surprise, bool thrown)
    {
        int sneak = Math.Min(10, SurpriseHits + (surprise ? 1 : 0));
        int ranged = Math.Min(10, ThrownHits + (thrown ? 1 : 0));
        return this with
        {
            SurpriseHits = sneak, ThrownHits = ranged,
            Badges = Badges | (sneak == 10 ? PlayerBadges.Rogue : 0) | (ranged == 10 ? PlayerBadges.Huntress : 0)
        };
    }
}
