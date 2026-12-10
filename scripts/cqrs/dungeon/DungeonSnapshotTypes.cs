using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

public enum DungeonFeedbackKind
{
    HeroMoved = 0,
    HeroAttackHit = 1,
    HeroAttackMiss = 2,
    HeroSurpriseHit = 3,
    MobAttackHit = 4,
    MobAttackMiss = 5,
    MobDied = 6,
    HeroHealed = 7,
    LevelUp = 8,
    DoorOpened = 9,
    SecretFound = 10,
    GrassTrampled = 11,
    ItemPickedUp = 12,
    FloorChanged = 13,
    HeroDied = 14
}

public readonly record struct DungeonFeedbackEvent(
    DungeonFeedbackKind Kind,
    int SourceCell,
    int TargetCell,
    int Amount = 0,
    string Label = "");

public sealed record HeroSnapshot(
    ActorId ActorId,
    string HeroClassId,
    string NameZh,
    int Cell,
    bool FacingLeft,
    int Hp,
    int MaxHp,
    int Level,
    int Exp,
    int MaxExp,
    int Strength,
    int Gold,
    int ArmorTier,
    string WeaponNameZh,
    int WeaponMin,
    int WeaponMax,
    int DewCharges,
    int MaxDewCharges,
    int HealingPotions,
    int Rations,
    bool IsAlive);

public sealed record MobSnapshot(
    ActorId ActorId,
    MobKind Kind,
    string NameZh,
    int Cell,
    bool FacingLeft,
    int Hp,
    int MaxHp,
    bool IsSleeping);

public sealed record GroundItemSnapshot(
    int ItemId,
    GroundItemKind Kind,
    int Quantity,
    int Cell);

public sealed record DungeonViewSnapshot(
    RunId RunId,
    FloorId FloorId,
    int Depth,
    long FloorSeed,
    GridSize Size,
    int EntranceCell,
    int ExitCell,
    int TurnCount,
    bool IsGameOver,
    string? DeathCauseZh,
    HeroSnapshot Hero,
    ImmutableArray<TerrainType> Terrain,
    ImmutableArray<byte> TileVariance,
    ImmutableArray<bool> Visible,
    ImmutableArray<bool> Visited,
    ImmutableArray<MobSnapshot> VisibleMobs,
    ImmutableArray<GroundItemSnapshot> KnownItems,
    ImmutableArray<string> RecentLogs,
    ImmutableArray<DungeonFeedbackEvent> Feedback);
