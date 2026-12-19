/*
 * Shattered Pixel Dungeon 4.0.3, items/trinkets, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public static partial class SewerFloorGenerator
{
    private static bool AddTrinketRewards(SewerFloorPlan plan, GridSize size, TerrainType[] terrain,
        List<DungeonRoom> rooms, HashSet<int> reserved, List<MobSpawnSpec> mobs, List<GroundItemSpec> items,
        List<GroundHeapSpec> heaps, IRandomStream floor, int entrance, int exit, SewerEquipment gear)
    {
        var ranks = plan.State.Trinkets;
        var used = new HashSet<int>(reserved) { entrance, exit };
        used.UnionWith(mobs.Select(m => m.Cell));
        used.UnionWith(items.Select(i => i.Cell));
        used.UnionWith(heaps.Select(h => h.Cell));
        bool Place(GroundItemSpec spec, IRandomStream random)
        {
            int count = items.Count;
            TryPlaceItem(size, terrain, rooms, used, spec, random, items);
            if (count == items.Count) return false;
            int cell = items[^1].Cell;
            if (spec.DefinitionId != ItemDefinitionId.TrinketCatalyst && terrain[cell] is (TerrainType.HighGrass or TerrainType.FurrowedGrass)) terrain[cell] = TerrainType.Grass;
            return true;
        }

        // 每项单独取子流，关闭一种奖励不能改变另一种奖励的概率骰。
        var ebony = new JavaRandomStream(floor.NextLong());
        var glass = new JavaRandomStream(floor.NextLong());
        var crystals = new JavaRandomStream(floor.NextLong());
        if (plan.SpawnCatalyst && !Place(new(GroundItemKind.Equipment, 1, 0, ItemDefinitionId.TrinketCatalyst), floor))
            return false;
        if (ebony.NextFloat() < .125f * ranks.Tooth)
        {
            var cells = ebony.NextInt(2) == 0 ? items.Where(i => rooms.Any(r => r.Kind == DungeonRoomKind.Standard &&
                r.ContainsInterior(i.Cell % size.Width, i.Cell / size.Width)) && mobs.All(m => m.Cell != i.Cell))
                .Select(i => i.Cell).Distinct().Order().ToList() : [];
            if (cells.Count == 0)
            {
                if (ebony.NextInt(5) == 0) cells.Add(exit);
                else cells.AddRange(Enumerable.Range(0, terrain.Length).Where(c => terrain[c] == TerrainType.Door && !used.Contains(c)));
            }
            if (cells.Count > 0)
            {
                int cell = cells[ebony.NextInt(cells.Count)];
                used.Add(cell);
                mobs.Add(new(MobKind.Mimic, cell, plan.State.Depth, HiddenMimic: true,
                    CarriedLoot: [RollRoomPrizeItem(cell, gear, ebony, false)], Variant: MobVariant.EbonyMimic));
            }
        }
        int extra = (int)(glass.NextFloat() + .375f * ranks.Glass);
        for (int i = 0; i < extra; i++)
        {
            var loot = RollRoomPrizeItem(0, gear, glass, false);
            if (!Place(loot with { Hidden = true }, glass)) return false;
        }
        if (crystals.NextFloat() < Math.Max(0, ranks.Crystals - 1) / 3f)
        {
            string id = crystals.NextInt(2) == 0 ? RollSewerRandomPotionId(crystals) : RollSewerRandomScrollId(crystals);
            if (!Place(new(GroundItemKind.Equipment, 1, 0, id, Identified: false), crystals)) return false;
        }
        if (plan.SpawnStylus && !Place(new(GroundItemKind.Equipment, 1, 0, ItemDefinitionId.Stylus), floor))
            return false;
        return true;
    }
}
