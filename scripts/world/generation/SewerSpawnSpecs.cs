using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public readonly record struct MobSpawnSpec(MobKind Kind, int Cell);

public readonly record struct GroundItemSpec(GroundItemKind Kind, int Quantity, int Cell);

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
    ImmutableArray<GroundItemSpec> GroundItems);
