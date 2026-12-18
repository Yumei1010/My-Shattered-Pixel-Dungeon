using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum ArtifactAction
{
    None, Prick, Stealth, Stasis, Freeze, Steal, Chains, Scry, Summon, Direct, Outfit,
    GuidingLight, HolyWard, HolyWeapon, Insert, Read, Add, Brew, Energize, CloseBrew,
    Snack, Eat, Store, Feed, Root
}

public sealed record ArtifactAwareness(int Actor, int Depth, int Cell, int Turns);

// 实例保存成长和正在运行的效果，穿戴关系由装备栏唯一确定。数组随快照共享，只能整体替换。
public sealed record ArtifactState(
    int Exp = 0, float Timer = 0, bool Active = false, bool Warning = false,
    string? Pages = null, string? Seed = null, int FedSeeds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> DelayedPresses = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> DetectedHeaps = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ArtifactAwareness> Awareness = default);
