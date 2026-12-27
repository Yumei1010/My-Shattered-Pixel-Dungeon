using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using B = MyShatteredPixelDungeon.scripts.world.generation.FloorBonusSpawnKind;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;
using Id = MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public static partial class SewerFloorGenerator
{
    // 翻开暗门并解除障碍后，每间支房的入口和奖励必须能从楼梯抵达。仅有配套浮空药剂的谜题房允许跨越深渊。
    private static bool SideRoomsAccessible(PaintedSewerFloor floor, TerrainType[] terrain, GridPathfinder finder)
    {
        var size = floor.Base.Frame.Size;
        var open = new bool[size.Length];
        for (int i = 0; i < open.Length; i++)
        {
            var tile = terrain[i];
            open[i] = (TerrainRules.GetBaseFlags(tile) & TerrainFlags.Passable) != 0
                || tile is TerrainType.SecretDoor or TerrainType.LockedDoor or TerrainType.CrystalDoor
                    or TerrainType.Barricade or TerrainType.Trap or TerrainType.Well;
        }
        foreach (var room in floor.Rooms)
        {
            TerrainType? obstacle = room.Spec.Style switch
            {
                SewerRoomStyle.SecretChestChasm or SewerRoomStyle.Traps
                    when floor.FloorSpawns.Contains(B.PotionLevitation) => TerrainType.Chasm,
                SewerRoomStyle.SecretRunestone
                    when floor.FloorSpawns.Contains(B.PotionLiquidFlame) => TerrainType.Bookshelf,
                _ => null
            };
            if (obstacle == null) continue;
            var bounds = room.Bounds;
            for (int y = bounds.InnerTop; y <= bounds.InnerBottom; y++)
            for (int x = bounds.InnerLeft; x <= bounds.InnerRight; x++)
            {
                int cell = size.PointToCell(x, y);
                if (terrain[cell] == obstacle) open[cell] = true;
            }
        }
        var distances = finder.BuildDistanceMap(size, floor.Base.EntranceCell, open);
        foreach (var room in floor.Rooms)
        {
            var r = room.Bounds;
            if (r.Kind is not (DungeonRoomKind.Special or DungeonRoomKind.Secret)) continue;
            var passage = floor.Base.Passages.Single(p => p.A == r.Id || p.B == r.Id);
            if (distances[size.PointToCell(passage.Position)] == GridPathfinder.UnreachableDistance) return false;
            foreach (var slot in floor.Content)
            {
                if (slot.Kind is C.SentryTurret or C.AlchemyPot or C.DistantWell) continue;
                var point = size.CellToPoint(slot.Cell);
                if (r.ContainsInterior(point.X, point.Y) && distances[slot.Cell] == GridPathfinder.UnreachableDistance)
                    return false;
            }
        }
        return true;
    }

    // 在普通奖励分配完成后放钥匙和解谜药剂，避免它们被书房等重新分配。
    private static bool TryPlaceFloorBonuses(PaintedSewerFloor floor, TerrainType[] terrain,
        ImmutableArray<int> distances, HashSet<int> reserved, List<MobSpawnSpec> mobs,
        List<GroundItemSpec> items, IRandomStream rng)
    {
        if (floor.FloorSpawns.IsDefaultOrEmpty) return true;
        reserved.UnionWith(mobs.Select(m => m.Cell));
        reserved.UnionWith(items.Select(i => i.Cell));
        reserved.UnionWith(floor.Traps.Select(t => t.Cell));
        var size = floor.Base.Frame.Size;
        var candidates = new List<int>();
        foreach (var room in floor.Rooms)
        {
            var r = room.Bounds;
            if (r.Kind is not (DungeonRoomKind.Standard or DungeonRoomKind.Entrance)) continue;
            for (int y = r.InnerTop; y <= r.InnerBottom; y++)
            for (int x = r.InnerLeft; x <= r.InnerRight; x++)
            {
                int cell = size.PointToCell(x, y);
                if (cell == floor.Base.EntranceCell || cell == floor.Base.ExitCell || reserved.Contains(cell)
                    || distances[cell] == GridPathfinder.UnreachableDistance
                    || (TerrainRules.GetBaseFlags(terrain[cell]) & TerrainFlags.Passable) == 0) continue;
                candidates.Add(cell);
            }
        }
        if (candidates.Count < floor.FloorSpawns.Length) return false;
        foreach (var bonus in floor.FloorSpawns)
        {
            int index = rng.NextInt(candidates.Count);
            items.Add(Bonus(bonus) with { Cell = candidates[index] });
            candidates.RemoveAt(index);
        }
        return true;
    }

    internal static GroundItemSpec Bonus(B bonus)
    {
        var id = bonus switch
        {
            B.IronKey => Id.IronKey,
            B.CrystalKey => Id.CrystalKey,
            B.PotionLiquidFlame => Id.PotionLiquidFlame,
            B.PotionHaste => Id.PotionHaste,
            B.PotionPurity => Id.PotionPurity,
            B.PotionFrost => Id.PotionFrost,
            B.PotionInvisibility => Id.PotionInvisibility,
            B.PotionLevitation => Id.PotionLevitation,
            _ => throw new ArgumentOutOfRangeException(nameof(bonus))
        };
        return new(GroundItemKind.Equipment, 1, 0, id, Identified: bonus is B.IronKey or B.CrystalKey);
    }

    private static void PopulateRoomFeature(RoomContent slot, int depth,
        List<MobSpawnSpec> mobs, List<GroundItemSpec> items, List<PlantSpawnSpec> plants,
        List<GroundHeapSpec> heaps, List<WellSpawnSpec> wells)
    {
        int cell = slot.Cell;
        switch (slot.Kind)
        {
            case C.WellHealth:
            case C.WellAwareness:
                wells.Add(new(slot.Kind == C.WellHealth ? WellKind.Health : WellKind.Awareness, cell));
                break;
            case C.SungrassPlant:
            case C.StarflowerPlant:
                plants.Add(new(slot.Kind == C.SungrassPlant ? PlantKind.Sungrass : PlantKind.Starflower, cell));
                break;
            case C.PhantomPiranha:
            case C.Piranha:
                mobs.Add(new(MobKind.Piranha, cell, depth, Variant: slot.Kind == C.PhantomPiranha
                    ? MobVariant.PhantomPiranha : MobVariant.None));
                break;
            case C.Plant:
                plants.Add(new(slot.Seed ?? throw new InvalidOperationException("Missing plant seed."), cell));
                break;
            case C.TombGold:
                heaps.Add(new(GroundHeapKind.Tomb, cell, [new(GroundItemKind.Gold, slot.Amount, cell, Id.Gold)]));
                break;
            case C.GoldenKey: items.Add(new(GroundItemKind.Equipment, 1, cell, Id.GoldenKey)); break;
            case C.GoldPile when slot.Amount > 0:
                items.Add(new(GroundItemKind.Gold, slot.Amount, cell, Id.Gold));
                break;
            case C.BlandfruitBush: plants.Add(new(PlantKind.BlandfruitBush, cell)); break;
            case C.DewCatcher: plants.Add(new(PlantKind.Dewcatcher, cell)); break;
            case C.SeedPod: plants.Add(new(PlantKind.Seedpod, cell)); break;
            case C.SentryTurret:
                mobs.Add(new(MobKind.Sentry, cell, depth, IsPassiveNpc: true));
                break;
            case C.DistantWell:
                // 远井保留在深渊格上方，位置由楼层布局传递，不创建可饮用的井。
                break;
            case C.AlchemyPot:
                // 当前仅绘制地形，交互另行接入。
                break;
            default: throw new NotSupportedException($"Unsupported side room content: {slot.Kind}.");
        }
    }
}
