using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public enum WarriorTalent
{
    HeartyMeal, VeteransIntuition, ProvokedAnger, IronWill,
    IronStomach, LiquidWillpower, RunicTransference, LethalMomentum, ImprovisedProjectiles,
    HoldFast, Strongman
}

public sealed record WarriorState
{
    public ImmutableDictionary<WarriorTalent, int> Ranks { get; init; } = ImmutableDictionary<WarriorTalent, int>.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int InspiredTiers { get; init; }
    public bool CanInspire(int tier) => tier is >= 1 and <= 4 && (InspiredTiers & (1 << (tier - 1))) == 0;
    public bool SealSeen { get; init; }
    public bool PouchGranted { get; init; }
    public int Shield { get; init; }
    public int InitialShield { get; init; }
    public int Cooldown { get; init; }
    public float Peace { get; init; }
    public int Barrier { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    // 沿用旧档键。刻印和食物提供的屏障均不要求战士天赋。
    [JsonPropertyName("barrierFromGlyph")]
    public bool ExternalBarrier { get; init; }
    public float Decay { get; init; }
    public int Anger { get; init; }
    public int Protection { get; init; }
    public int ProjectileCooldown { get; init; }
    public int RestCell { get; init; } = -1;
    public bool Equals(WarriorState? other) => ReferenceEquals(this, other) || other != null
        && InspiredTiers == other.InspiredTiers && SealSeen == other.SealSeen && PouchGranted == other.PouchGranted
        && Shield == other.Shield && InitialShield == other.InitialShield && Cooldown == other.Cooldown
        && Peace == other.Peace && Barrier == other.Barrier && ExternalBarrier == other.ExternalBarrier
        && Decay == other.Decay && Anger == other.Anger
        && Protection == other.Protection && ProjectileCooldown == other.ProjectileCooldown && RestCell == other.RestCell
        && Ranks.Count == other.Ranks.Count && Ranks.All(pair => other.Rank(pair.Key) == pair.Value);

    public override int GetHashCode() => HashCode.Combine(Shield, Cooldown, Peace, Barrier, Ranks.Count);

    public int Rank(WarriorTalent talent) => Ranks.GetValueOrDefault(talent);
    public static int Tier(WarriorTalent talent) => talent < WarriorTalent.IronStomach ? 1 :
        talent < WarriorTalent.HoldFast ? 2 : 3;

    public int Available(int level, int tier) => (tier switch
    {
        1 => Math.Clamp(level - 1, 0, 5),
        2 => Math.Clamp(level - 6, 0, 6),
        _ => 0
    }) + (tier is 1 or 2 && level >= (tier == 1 ? 1 : 6) && !CanInspire(tier) ? 2 : 0)
        - Ranks.Where(pair => Tier(pair.Key) == tier).Sum(pair => pair.Value);

    public bool Valid(int level) => InspiredTiers is >= 0 and <= 15 && Ranks is not null && Ranks.All(pair =>
        Enum.IsDefined(pair.Key) && Tier(pair.Key) <= 2 && pair.Value is 1 or 2)
        && Available(level, 1) >= 0 && Available(level, 2) >= 0
        && Shield >= 0 && (Shield == 0 || InitialShield > 0) && InitialShield is >= 0 and <= 15
        && Cooldown is >= 0 and <= 150 && Peace is >= 0 and < 5
        && (Anger == 0 || Rank(WarriorTalent.ProvokedAnger) > 0)
        && (Protection == 0 || Rank(WarriorTalent.IronStomach) > 0)
        && (ProjectileCooldown == 0 || Rank(WarriorTalent.ImprovisedProjectiles) > 0)
        && Barrier >= 0 && (ExternalBarrier ? Barrier > 0 : Barrier == 0 || Rank(WarriorTalent.LiquidWillpower) > 0)
        && Decay is >= 0 and < 1 && Anger is >= 0 and <= 5
        && Protection is 0 or 1 && ProjectileCooldown is >= 0 and <= 50 && RestCell == -1;
}
