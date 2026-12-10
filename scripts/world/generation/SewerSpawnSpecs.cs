using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public readonly record struct MobSpawnSpec(MobKind Kind, int Cell);

public readonly record struct GroundItemSpec(
    GroundItemKind Kind,
    int Quantity,
    int Cell,
    string DefinitionId = "",
    int Level = 0,
    bool Identified = true,
    bool Cursed = false)
{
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
/// 确定性生成的单层下水道静态拓扑与初始刷怪/掉落清单（纯值结构，无 Godot 依赖）。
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
    bool IsBossFloor = false);
