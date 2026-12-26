// SPD 4.0.3 (0fbf411d), Rankings, RegularLevel.levelExplorePercent and VelvetPouch.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// SPDX-License-Identifier: GPL-3.0-or-later
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public static class RankingScore
{
    public static int Treasure(HeroState hero)
    {
        long value = Math.Min(20000L, hero.GoldCollected);
        foreach (var item in hero.Belongings.EnumerateAllOwned())
            value += item.DefinitionId == ItemDefinitionId.VelvetPouch ? 30 : AlchemySale.Price(item, item.Quantity);
        return (int)Math.Min(20000L, value);
    }

    public static int Exploration(FloorRuntimeState floor, HeroKeyRingState keys, int regularFloors)
    {
        if (floor.IsBossFloor || floor.FloorId.Branch != 0) return 0;
        // 初生布局在生成和读档两条路径均由 BindRooms 提供，同室的多个障碍只扣一次。
        HashSet<int> missed = [];
        int RoomAt(int cell)
        {
            if (!floor.Size.ContainsCell(cell)) return -1;
            var point = floor.Size.CellToPoint(cell);
            for (int i = 0; i < floor.Rooms.Length; i++)
                if (floor.Rooms[i].Bounds.ContainsInterior(point.X, point.Y)) return i;
            return -1;
        }
        void Mark(int cell) => missed.Add(RoomAt(cell));
        foreach (var item in floor.Items)
            if (!floor.Visibility.IsVisited(item.Cell) || HeroKeyRingState.TryFromDefinitionId(item.DefinitionId, out _))
                Mark(item.Cell);
        foreach (var heap in floor.Heaps.Values)
            if (heap.Kind != GroundHeapKind.LostBackpack &&
                (heap.Kind != GroundHeapKind.CrystalChest || !floor.Visibility.IsVisited(heap.Cell) ||
                 heap.Items.Any(i => i.Definition.Category == ItemCategory.Key))) Mark(heap.Cell);

        bool statue = false;
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.Hp <= 0 || mob.IsHeroAlly) continue;
            if (mob.Kind is MobKind.Mimic or MobKind.GoldenMimic) Mark(mob.Cell);
            if (mob.Kind == MobKind.Statue) statue = true;
        }
        bool crystal = keys.GetCount(floor.Depth, KeyKind.Crystal) > 0;
        for (int i = 0; i < floor.Rooms.Length; i++)
            if (floor.Rooms[i].Spec.Style switch
            {
                SewerRoomStyle.MagicalFire => !floor.FireExtinguished && !floor.EternalFire.IsEmpty,
                SewerRoomStyle.Sacrifice => floor.SacrificePrize != null,
                SewerRoomStyle.Statue => statue,
                SewerRoomStyle.CrystalPath or SewerRoomStyle.CrystalChoice or SewerRoomStyle.CrystalVault => crystal,
                _ => false
            }) missed.Add(i);

        int width = floor.Size.Width;
        ReadOnlySpan<int> directions = [-width, -1, 1, width];
        for (int i = 0; i < floor.Terrain.Length && missed.Count < 3; i++)
        {
            if (floor.Terrain[i] is not (TerrainType.SecretDoor or TerrainType.Barricade or TerrainType.LockedDoor)) continue;
            int adjacent = -1;
            foreach (int delta in directions)
            {
                int room = RoomAt(i + delta);
                if (room < 0) continue;
                adjacent = room;
                if (missed.Contains(room)) break;
            }
            if (adjacent >= 0) missed.Add(adjacent);
        }
        return regularFloors * (missed.Count switch { 0 => 50, 1 => 25, 2 => 10, _ => 0 });
    }
}
