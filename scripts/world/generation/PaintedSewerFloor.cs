using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum SewerFeeling { Normal, Large, Water, Grass, Chasm, Traps, Secrets, Dark }

public enum SewerTrapType
{
    WornDart, Chilling, Shocking, Toxic, Alarm, Ooze, Confusion, Flock,
    Summoning, Teleportation, Gateway, Burning, Explosive,
    Gripping, PoisonDart, Rockfall, ToxicVent
}

public readonly record struct PaintedTrap(int Cell, SewerTrapType Kind, bool Visible, bool Active);

public enum RoomContentKind
{
    Plant, Piranha, RingPrize, TombPrize, TombGold, StudyPrize, Potion, Scroll, Chest, Mimic,
    GooBoss, RatKing, RatKingGold,
    LockedChest, CrystalChest, SkeletonHeap, WellHealth, WellAwareness, AnimatedStatue,
    WeaponOrArmor, MissileItem, FoodItem, GoldPile, GoldenKey, CrystalKey,
    AlchemyPot, SacrificeAltar, SentryTurret, DistantWell, SungrassPlant, StarflowerPlant, SeedPod, DewCatcher, BlandfruitBush,
    PhantomPiranha, LooseItem, Bee
}

public enum FloorBonusSpawnKind
{
    IronKey,
    CrystalKey,
    PotionLiquidFlame,
    PotionLevitation,
    PotionInvisibility,
    PotionPurity,
    PotionFrost,
    PotionHaste
}

public enum VaultCategory { Wand, Ring, Artifact }

public readonly record struct VaultPrize(VaultCategory Category, int Level, bool Cursed, bool Mimic);

public readonly record struct RoomContent(int Cell, RoomContentKind Kind, int Amount = 0,
    VaultPrize? Vault = null, plants.PlantKind? Seed = null, GroundItemSpec? Prize = null, GroundItemSpec? Extra = null);

public enum PaintStage { Room, Passages, Water, Grass, Traps, Decoration }

/// <summary>内容回调仅用于同步抽样，不能发布实体。成功返回的 Content 才可用于放置。</summary>
public sealed record SewerPaintOptions(
    int Depth,
    SewerFeeling Feeling = SewerFeeling.Normal,
    bool HideEntranceDoors = false,
    float TrapRevealChance = 0,
    Action<RoomContent, IRandomStream>? OnRoomContent = null,
    Action<PaintStage, ReadOnlySpan<TerrainType>>? ObserveStage = null,
    FloorTrinkets Trinkets = default)
{
    internal SewerLoot? Loot { get; init; }
    // 无玩家档案的逐层对照沿用原版探针的文献全解锁条件。
    internal int? LaboratoryPage { get; init; }

    internal void Validate(bool allowBossDepth = false)
    {
        var maxDepth = allowBossDepth ? 5 : 4;
        if (Depth < 1 || Depth > maxDepth)
            throw new ArgumentOutOfRangeException(nameof(Depth), allowBossDepth
                ? "Expected a sewer floor (1–5)."
                : "Expected a regular sewer floor (1–4).");
        if (!Enum.IsDefined(Feeling))
            throw new ArgumentOutOfRangeException(nameof(Feeling), "Unknown sewer feeling.");
        if (!float.IsFinite(TrapRevealChance) || TrapRevealChance is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(TrapRevealChance), "Trap reveal chance must be in [0, 1].");
    }
}

public readonly record struct PaintedRoom(DungeonRoom Bounds, SewerRoomSpec Spec, DungeonRoom? BridgeSpace = null);

public sealed record PaintedSewerFloor(
    SewerBaseMap Base,
    ImmutableArray<PaintedRoom> Rooms,
    ImmutableArray<TerrainType> Terrain,
    ImmutableArray<PaintedTrap> Traps,
    ImmutableArray<RoomContent> Content,
    ImmutableArray<FloorBonusSpawnKind> FloorSpawns = default);
