using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum ArtifactAction
{
    None, Prick, Stealth, Stasis, Freeze, Steal, Chains, Scry, Summon, Direct, Outfit,
    GuidingLight, HolyWard, HolyWeapon, Insert, Read, Add, Brew, Energize, CloseBrew,
    Snack, Eat, Store, Feed, Root, BindQuickSpell
}

public sealed record ArtifactAwareness(int Actor, int Depth, int Cell, int Turns);

// 实例保存成长和正在运行的效果，穿戴关系由装备栏唯一确定。数组随快照共享，只能整体替换。
public sealed record ArtifactState(
    int Exp = 0, float Timer = 0, bool Active = false, bool Warning = false,
    string? Pages = null, string? Seed = null, int FedSeeds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> DelayedPresses = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ArtifactAwareness> Awareness = default)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ArtifactAction QuickSpell { get; init; }

    public static int SpellCost(ArtifactAction action) => action switch
    {
        ArtifactAction.GuidingLight or ArtifactAction.HolyWard => 1,
        ArtifactAction.HolyWeapon => 2,
        _ => 0
    };

    public static bool IsTomeSpell(ArtifactAction action) => SpellCost(action) > 0;

    public bool Equals(ArtifactState? other) => ReferenceEquals(this, other) ||
        other != null && QuickSpell == other.QuickSpell && Exp == other.Exp && Timer.Equals(other.Timer) && Active == other.Active &&
        Warning == other.Warning && Pages == other.Pages && Seed == other.Seed && FedSeeds == other.FedSeeds &&
        DelayedPresses.AsSpan().SequenceEqual(other.DelayedPresses.AsSpan()) &&
        Awareness.AsSpan().SequenceEqual(other.Awareness.AsSpan());

    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(HashCode.Combine(QuickSpell, Exp, Timer, Active, Warning, Pages, Seed, FedSeeds));
        foreach (int cell in DelayedPresses.AsSpan()) hash.Add(cell);
        foreach (var entry in Awareness.AsSpan()) hash.Add(entry);
        return hash.ToHashCode();
    }
}
