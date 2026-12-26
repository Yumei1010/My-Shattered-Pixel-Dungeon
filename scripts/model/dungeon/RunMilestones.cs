using System.Collections.Immutable;
using System.Text.Json.Serialization;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public readonly record struct RunMilestones
{
    public ulong ReadPages { get; init; }
    public int SurpriseHits { get; init; }
    public int ThrownHits { get; init; }
    public PlayerBadges Badges { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableArray<int>? TutorialDoors { get; init; }

    internal bool Valid(ulong pages, FloorRuntimeState floor) =>
        (ReadPages & ~pages) == 0 && SurpriseHits is >= 0 and <= 10 && ThrownHits is >= 0 and <= 10 &&
        (Badges & ~PlayerBadges.All) == 0 &&
        (TutorialDoors is not { } doors || (ReadPages & 1) == 0 && floor.Depth == 1 && floor.FloorId.Branch == 0 &&
            !doors.IsDefault && doors.Length <= 32 && doors.All(floor.Size.IsInteriorCell) &&
            doors.Distinct().Count() == doors.Length);

    public RunMilestones Award(PlayerBadges badge) => this with { Badges = Badges | badge };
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
