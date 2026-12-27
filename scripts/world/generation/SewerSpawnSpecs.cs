using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum MobVariant { None, Albino, GnollExile, HermitCrab, PhantomPiranha, CrystalMimic, EbonyMimic, CausticSlime, Bandit }

public readonly record struct MobSpawnSpec(
    MobKind Kind,
    int Cell,
    int DepthScale = 0,
    bool HiddenMimic = false,
    ImmutableArray<GroundItemSpec> CarriedLoot = default,
    bool IsPassiveNpc = false, MobVariant Variant = MobVariant.None, bool ThiefArtifact = false);

public readonly record struct PlantSpawnSpec(PlantKind Kind, int Cell);

public readonly record struct WellSpawnSpec(WellKind Kind, int Cell);

public readonly record struct GroundHeapSpec(
    GroundHeapKind Kind,
    int Cell,
    ImmutableArray<GroundItemSpec> Items);

public readonly record struct GroundItemSpec(
    GroundItemKind Kind,
    int Quantity,
    int Cell,
    string DefinitionId = "",
    int Level = 0,
    bool Identified = true,
    bool Cursed = false,
    bool CursedKnown = false,
    ArmorGlyph? Glyph = null,
    WeaponModifier? Modifier = null, bool Hidden = false)
{
    public string? SpellbookPages { get; init; }
    public int Page { get; init; }

    public static GroundItemSpec FromEquipment(EquipmentRoll roll, int cell) =>
        new(GroundItemKind.Equipment, roll.Quantity, cell, roll.DefinitionId, roll.Level, false,
            roll.Cursed, roll.CursedKnown, roll.Glyph, roll.Modifier);

    public ItemInstance CreateInstance(int itemId)
    {
        var item = ItemInstance.Create(itemId, ResolvedDefinitionId, Quantity, Level, Identified, Cursed,
            spellbookPages: SpellbookPages);
        item.CursedKnown |= CursedKnown;
        item.Glyph = Glyph;
        item.Modifier = Modifier;
        return item;
    }

    public string ResolvedDefinitionId =>
        !string.IsNullOrWhiteSpace(DefinitionId)
            ? DefinitionId
            : Kind switch
            {
                GroundItemKind.Gold => ItemDefinitionId.Gold,
                GroundItemKind.Dewdrop => ItemDefinitionId.Dewdrop,
                GroundItemKind.HealingPotion => ItemDefinitionId.PotionHealing,
                GroundItemKind.Ration => ItemDefinitionId.Ration,
                GroundItemKind.StrengthPotion => ItemDefinitionId.PotionStrength,
                GroundItemKind.UpgradeScroll => ItemDefinitionId.ScrollUpgrade,
                GroundItemKind.IdentifyScroll => ItemDefinitionId.ScrollIdentify,
                _ => ItemDefinitionId.Gold
            };
}

/// <summary>
/// 确定性生成的单层下水道静态拓扑与初始刷怪/掉落/植物/宝箱清单（纯值结构，无 Godot 依赖）。
/// </summary>
public sealed record SewerFloorData(
    int Depth,
    long FloorSeed,
    GridSize Size,
    ImmutableArray<TerrainType> Terrain,
    ImmutableArray<byte> TileVariance,
    int EntranceCell,
    int ExitCell,
    ImmutableArray<DungeonRoom> Rooms,
    ImmutableArray<MobSpawnSpec> MobSpawns,
    ImmutableArray<GroundItemSpec> GroundItems,
    ImmutableArray<TrapSpawnSpec> Traps = default,
    bool IsBossFloor = false,
    ImmutableArray<PlantSpawnSpec> PlantSpawns = default,
    ImmutableArray<GroundHeapSpec> HeapSpawns = default,
    ImmutableArray<WellSpawnSpec> WellSpawns = default,
    SewerGenerationState? Generation = null,
    DungeonRoom? WeakFloor = null, DungeonRoom? PitRoom = null)
{
    public GroundItemSpec? SacrificePrize { get; init; }
    public int? DistantWellCell { get; init; }
    public SewerGenerationTrace? Trace { get; init; }
}

// 只保留候选生成结果中的阶段边界，不把诊断数据写进存档。
public sealed record SewerGenerationTrace(long Selection, long Layout, long Paint, long Mobs, long Next,
    ImmutableArray<PaintedRoom> Rooms, ImmutableArray<PaintedPassage> Passages,
    ImmutableArray<(int Room, long Next)> PaintTrace = default, int LayoutAttempts = 1,
    ImmutableArray<int> RoomRewards = default);
