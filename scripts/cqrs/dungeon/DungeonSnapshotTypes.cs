using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;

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
    HeroDied = 14,
    ItemUpgraded = 15,
    ItemIdentified = 16,
    StrengthIncreased = 17,
    EquipmentChanged = 18,
    ProjectileThrown = 19,
    BuffDamage = 20,
    BuffApplied = 21,
    BuffCleared = 22,
    TrapTriggered = 23,
    BossPumpUp = 24,
    BossSlain = 25,
    MobSplit = 26,
    MobHealed = 27
}

public readonly record struct DungeonFeedbackEvent(
    DungeonFeedbackKind Kind,
    int SourceCell,
    int TargetCell,
    int Amount = 0,
    string Label = "");

public sealed record BuffSnapshot(
    BuffKind Kind,
    string NameZh,
    float Remaining,
    string DescriptionZh);

public sealed record ItemSnapshot(
    int ItemId,
    string DefinitionId,
    string DisplayNameZh,
    string DescriptionZh,
    ItemCategory Category,
    int Quantity,
    int Level,
    bool Identified,
    bool Cursed,
    int StrReq,
    string StatSummaryZh,
    bool Upgradable,
    bool Equippable,
    bool RequiresTargetToUse,
    bool Throwable = false);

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
    bool IsAlive,
    int StrengthPotions,
    int UpgradeScrolls,
    int IdentifyScrolls,
    int WeaponStrReq,
    int WeaponReach,
    string ArmorNameZh,
    int ArmorDrMin,
    int ArmorDrMax,
    int ArmorStrReq,
    ItemSnapshot? EquippedWeapon,
    ItemSnapshot? EquippedArmor,
    ImmutableArray<ItemSnapshot> Backpack,
    int BackpackCapacity,
    HungerStatus HungerStatus,
    int HungerLevel,
    int HungerStarvingThreshold,
    ImmutableArray<BuffSnapshot> Buffs,
    int MissileCount,
    string? PrimaryMissileDefinitionId)
{
    public bool Equals(HeroSnapshot? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return ActorId == other.ActorId
               && string.Equals(HeroClassId, other.HeroClassId, StringComparison.Ordinal)
               && string.Equals(NameZh, other.NameZh, StringComparison.Ordinal)
               && Cell == other.Cell
               && FacingLeft == other.FacingLeft
               && Hp == other.Hp
               && MaxHp == other.MaxHp
               && Level == other.Level
               && Exp == other.Exp
               && MaxExp == other.MaxExp
               && Strength == other.Strength
               && Gold == other.Gold
               && ArmorTier == other.ArmorTier
               && string.Equals(WeaponNameZh, other.WeaponNameZh, StringComparison.Ordinal)
               && WeaponMin == other.WeaponMin
               && WeaponMax == other.WeaponMax
               && DewCharges == other.DewCharges
               && MaxDewCharges == other.MaxDewCharges
               && HealingPotions == other.HealingPotions
               && Rations == other.Rations
               && IsAlive == other.IsAlive
               && StrengthPotions == other.StrengthPotions
               && UpgradeScrolls == other.UpgradeScrolls
               && IdentifyScrolls == other.IdentifyScrolls
               && WeaponStrReq == other.WeaponStrReq
               && WeaponReach == other.WeaponReach
               && string.Equals(ArmorNameZh, other.ArmorNameZh, StringComparison.Ordinal)
               && ArmorDrMin == other.ArmorDrMin
               && ArmorDrMax == other.ArmorDrMax
               && ArmorStrReq == other.ArmorStrReq
               && Equals(EquippedWeapon, other.EquippedWeapon)
               && Equals(EquippedArmor, other.EquippedArmor)
               && BackpackCapacity == other.BackpackCapacity
               && Backpack.AsSpan().SequenceEqual(other.Backpack.AsSpan())
               && HungerStatus == other.HungerStatus
               && HungerLevel == other.HungerLevel
               && HungerStarvingThreshold == other.HungerStarvingThreshold
               && Buffs.AsSpan().SequenceEqual(other.Buffs.AsSpan())
               && MissileCount == other.MissileCount
               && string.Equals(PrimaryMissileDefinitionId, other.PrimaryMissileDefinitionId, StringComparison.Ordinal);
    }

    public override int GetHashCode() => HashCode.Combine(ActorId, Cell, Hp, MaxHp, Level, Exp, Gold, Backpack.Length);
}

public sealed record TrapSnapshot(
    int Cell,
    TrapKind Kind,
    string NameZh,
    bool Active);

public sealed record BossSnapshot(
    ActorId ActorId,
    string NameZh,
    int Hp,
    int MaxHp,
    bool IsEnraged,
    int PumpedUp);

public sealed record MobSnapshot(
    ActorId ActorId,
    MobKind Kind,
    string NameZh,
    int Cell,
    bool FacingLeft,
    int Hp,
    int MaxHp,
    bool IsSleeping,
    ImmutableArray<BuffSnapshot> Buffs = default,
    bool IsBoss = false,
    bool IsEnraged = false,
    int PumpedUp = 0)
{
    public bool Equals(MobSnapshot? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return ActorId == other.ActorId
               && Kind == other.Kind
               && string.Equals(NameZh, other.NameZh, StringComparison.Ordinal)
               && Cell == other.Cell
               && FacingLeft == other.FacingLeft
               && Hp == other.Hp
               && MaxHp == other.MaxHp
               && IsSleeping == other.IsSleeping
               && IsBoss == other.IsBoss
               && IsEnraged == other.IsEnraged
               && PumpedUp == other.PumpedUp
               && (Buffs.IsDefault ? ReadOnlySpan<BuffSnapshot>.Empty : Buffs.AsSpan())
                  .SequenceEqual(other.Buffs.IsDefault ? ReadOnlySpan<BuffSnapshot>.Empty : other.Buffs.AsSpan());
    }

    public override int GetHashCode() => HashCode.Combine(ActorId, Kind, Cell, Hp, MaxHp, IsSleeping, PumpedUp);
}

public sealed record GroundItemSnapshot(
    int ItemId,
    GroundItemKind Kind,
    int Quantity,
    int Cell,
    string DefinitionId,
    string DisplayNameZh,
    int Level,
    bool Identified);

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
    ImmutableArray<DungeonFeedbackEvent> Feedback,
    ImmutableArray<TrapSnapshot> KnownTraps = default,
    bool IsFloorLocked = false,
    bool BossDefeated = false,
    BossSnapshot? ActiveBoss = null);
