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
    AlchemyPot, SacrificeAltar, SentryTurret, DistantWell, SungrassPlant, StarflowerPlant, SeedPod, DewCatcher, BlandfruitBush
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

public readonly record struct RoomContent(int Cell, RoomContentKind Kind, int Amount = 0);

/// <summary>内容生成方可在原房间的抽样位置接续物品与实体随机消费。未提供时只记录位置和类别。</summary>
public sealed record SewerPaintOptions(
    int Depth,
    SewerFeeling Feeling = SewerFeeling.Normal,
    bool HideEntranceDoors = false,
    float TrapRevealChance = 0,
    Action<RoomContent, IRandomStream>? OnRoomContent = null)
{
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

public readonly record struct PaintedRoom(DungeonRoom Bounds, SewerRoomSpec Spec);

public sealed record PaintedSewerFloor(
    SewerBaseMap Base,
    ImmutableArray<PaintedRoom> Rooms,
    ImmutableArray<TerrainType> Terrain,
    ImmutableArray<PaintedTrap> Traps,
    ImmutableArray<RoomContent> Content,
    ImmutableArray<FloorBonusSpawnKind> FloorSpawns = default);
