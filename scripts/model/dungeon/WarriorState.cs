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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableDictionary<WarriorTalent, string>? Replacements { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int FocusDamage { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int EmpowerHits { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int EmpowerDamage { get; init; }

    public int TransformedRank(string id) =>
        Replacements?.Where(p => p.Value == id).Sum(p => Ranks.GetValueOrDefault(p.Key)) ?? 0;

    public WarriorState Replace(WarriorTalent slot, string id)
    {
        var changes = Replacements ?? ImmutableDictionary<WarriorTalent, string>.Empty;
        changes = id == slot.ToString() ? changes.Remove(slot) : changes.SetItem(slot, id);
        var state = this with { Replacements = changes.IsEmpty ? null : changes };
        return state with
        {
            Anger = state.Rank(WarriorTalent.ProvokedAnger) == 0 ? 0 : Anger,
            Protection = state.Rank(WarriorTalent.IronStomach) == 0 ? 0 : Protection,
            ProjectileCooldown = state.Rank(WarriorTalent.ImprovisedProjectiles) == 0 ? 0 : ProjectileCooldown,
            ExternalBarrier = ExternalBarrier || Barrier > 0 && state.Rank(WarriorTalent.LiquidWillpower) == 0
        };
    }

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
    // 对齐圣典等可累加计时的存档上界，防止叠加溢出。
    internal const int MaxAngerTurns = 1_000_000;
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
        && EmpowerHits == other.EmpowerHits && EmpowerDamage == other.EmpowerDamage
        && FocusDamage == other.FocusDamage && (Replacements?.Count ?? 0) == (other.Replacements?.Count ?? 0)
        && (Replacements == null || Replacements.All(p => other.Replacements?.GetValueOrDefault(p.Key) == p.Value))
        && Ranks.Count == other.Ranks.Count && Ranks.All(pair => other.Ranks.GetValueOrDefault(pair.Key) == pair.Value);

    public override int GetHashCode() => HashCode.Combine(Shield, Cooldown, Peace, Barrier, Ranks.Count);

    public int Rank(WarriorTalent talent) => Replacements?.ContainsKey(talent) == true ? 0 : Ranks.GetValueOrDefault(talent);
    public static int Tier(WarriorTalent talent) => talent < WarriorTalent.IronStomach ? 1 :
        talent < WarriorTalent.HoldFast ? 2 : 3;

    private static int LevelPoints(int level, int tier) => tier switch
    {
        1 => Math.Clamp(level - 1, 0, 5),
        2 => Math.Clamp(level - 6, 0, 6),
        _ => 0
    };

    public static bool GainsPointAt(int level) => LevelPoints(level, 1) > LevelPoints(level - 1, 1)
        || LevelPoints(level, 2) > LevelPoints(level - 1, 2);

    public int Available(int level, int tier) => LevelPoints(level, tier)
        + (tier is 1 or 2 && level >= (tier == 1 ? 1 : 6) && !CanInspire(tier) ? 2 : 0)
        - Ranks.Where(pair => Tier(pair.Key) == tier).Sum(pair => pair.Value);

    public bool Valid(int level) => InspiredTiers is >= 0 and <= 15 && Ranks is not null && Ranks.All(pair =>
        Enum.IsDefined(pair.Key) && Tier(pair.Key) <= 2 && pair.Value is 1 or 2)
        && (Replacements == null || Replacements.Count > 0 && Replacements.All(p => ScrollSelection.Allowed(p.Key, p.Value))
            && Replacements.Values.Distinct().Count() == Replacements.Count)
        && (EmpowerHits == 0 && EmpowerDamage == 0 || EmpowerHits is 1 or 2 && EmpowerDamage is >= 2 and <= 10)
        && FocusDamage is >= 0 and <= 15
        && Available(level, 1) >= 0 && Available(level, 2) >= 0
        && Shield >= 0 && (Shield == 0 || InitialShield > 0) && InitialShield is >= 0 and <= 15
        && Cooldown is >= 0 and <= 150 && Peace is >= 0 and < 5
        && (Anger == 0 || Rank(WarriorTalent.ProvokedAnger) > 0)
        && (Protection == 0 || Rank(WarriorTalent.IronStomach) > 0)
        && (ProjectileCooldown == 0 || Rank(WarriorTalent.ImprovisedProjectiles) > 0)
        && Barrier >= 0 && (ExternalBarrier ? Barrier > 0 : Barrier == 0 || Rank(WarriorTalent.LiquidWillpower) > 0)
        && Decay is >= 0 and < 1 && Anger is >= 0 and <= MaxAngerTurns
        && Protection is 0 or 1 && ProjectileCooldown is >= 0 and <= 50 && RestCell == -1;
}
