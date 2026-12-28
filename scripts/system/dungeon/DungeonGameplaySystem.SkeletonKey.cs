/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/hero/spells and actors/mobs/npcs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? InsertKey(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance key, int cell,
        List<DungeonFeedbackEvent> feedback, out string? refusal)
    {
        const string prefix = "items.artifacts.skeletonkey.";
        refusal = prefix + "invalid_target";
        if (!floor.Size.IsInteriorCell(cell) || cell == hero.Cell || !floor.Visibility.IsVisited(cell) && !floor.Visibility.IsMapped(cell)) return null;
        if (floor.Size.AreAdjacent(hero.Cell, cell))
        {
            var terrain = floor.Terrain[cell];
            switch (terrain)
            {
                case TerrainType.LockedExit:
                    refusal = prefix + "wont_open";
                    return null;
                case TerrainType.HeroLockedDoor:
                    floor.SetTerrain(cell, TerrainType.Door);
                    return 1;
                case TerrainType.LockedDoor:
                case TerrainType.CrystalDoor:
                    bool iron = terrain == TerrainType.LockedDoor;
                    if (iron && (floor.IsLocked || floor.FloorId.Branch != 0)) { refusal = prefix + "wont_open"; return null; }
                    if (key.CurCharges < (iron ? 1 : 5))
                    {
                        refusal = prefix + (iron ? "iron_charges" : "crystal_charges");
                        return null;
                    }
                    floor.SetTerrain(cell, iron ? TerrainType.Door : TerrainType.Empty);
                    return Spend(iron ? 1 : 5, true);
                case TerrainType.Door:
                case TerrainType.OpenDoor:
                    if (key.CurCharges < 2) { refusal = prefix + "lock_charges"; return null; }
                    if (FindAliveMobAt(floor, cell) is { } occupant)
                    {
                        int opposite = 2 * cell - hero.Cell;
                        int push = Neighbors(floor.Size, cell)
                            .Where(c => c != hero.Cell && (floor.GetCachedFlags()[c] & TerrainFlags.Solid) == 0 &&
                                FindAliveMobAt(floor, c) == null && (!occupant.IsBoss || floor.GetCachedOpenSpace()[c]))
                            .OrderByDescending(c => c == opposite)
                            .ThenByDescending(c => SquaredDistance(floor.Size, c, hero.Cell)).FirstOrDefault(-1);
                        if (push < 0) { refusal = prefix + "lock_no_space"; return null; }
                        PushMob(runId, dungeon, floor, hero, occupant, actors, simulation, 1, rng, feedback, push, false, false);
                        if (occupant.Cell == cell) { refusal = prefix + "lock_no_space"; return null; }
                    }
                    floor.SetTerrain(cell, TerrainType.HeroLockedDoor);
                    var free = Neighbors(floor.Size, cell)
                        .Where(c => (floor.GetCachedFlags()[c] & TerrainFlags.Passable) != 0).ToArray();
                    if (free.Length > 0)
                        foreach (var item in floor.Items.Where(i => i.Cell == cell).Reverse().ToArray())
                        {
                            int destination = free[rng.NextInt(free.Length)];
                            if (item.DefinitionId == ShatteredPot) MoveBees(floor, cell, destination, item.Quantity);
                            item.Cell = destination;
                        }
                    return Spend(2, false);
            }

            if (floor.Heaps.TryGetValue(cell, out var heap) &&
                heap.Kind is GroundHeapKind.LockedChest or GroundHeapKind.CrystalChest)
            {
                int cost = heap.Kind == GroundHeapKind.LockedChest ? 2 : 5;
                if (key.CurCharges < cost)
                {
                    refusal = prefix + (cost == 2 ? "gold_charges" : "crystal_charges");
                    return null;
                }
                OpenHeapContents(runId, dungeon, floor, hero, actors, simulation, heap, rng, feedback);
                return Spend(cost, true);
            }
        }

        if (key.CurCharges < 2) { refusal = prefix + "wall_charges"; return null; }
        int width = floor.Size.Width;
        int[] directions = [-width - 1, -width, -width + 1, 1, width + 1, width, width - 1, -1];
        int index = Enumerable.Range(0, 8).MinBy(i => SquaredDistance(floor.Size, cell, hero.Cell + directions[i]));
        int forward = directions[index];
        if (!WallAllowed(hero.Cell + forward) || (floor.GetCachedFlags()[hero.Cell + forward] & TerrainFlags.Solid) != 0)
            return null;
        int left = directions[(index + 7) % 8], right = directions[(index + 1) % 8];
        PlaceWall(hero.Cell + forward);
        PlaceWall(hero.Cell + left);
        PlaceWall(hero.Cell + right);
        if (index % 2 == 0)
        {
            PlaceWall(hero.Cell + 2 * left);
            PlaceWall(hero.Cell + 2 * right);
        }
        return Spend(2, false);

        // 不用 SetTerrain 覆盖出入口、陷阱和植物的独立状态。
        bool WallAllowed(int c) => floor.Size.IsInteriorCell(c) && c != floor.EntranceCell && c != floor.ExitCell &&
            !floor.Plants.ContainsKey(c) && !floor.Wells.ContainsKey(c) &&
            (floor.KeyWalls.ContainsKey(c) || SkeletonKeyRules.CanCover(floor.Terrain[c]));

        void PlaceWall(int c)
        {
            if (!WallAllowed(c)) return;
            if (floor.KeyWalls.TryGetValue(c, out var wall))
            {
                floor.KeyWalls[c] = wall with { Turns = 10 };
                return;
            }
            if ((floor.GetCachedFlags()[c] & TerrainFlags.Solid) != 0) return;
            if (FindAliveMobAt(floor, c) is { } mob)
            {
                if (!IsEnemy(mob)) return;
                PushMob(runId, dungeon, floor, hero, mob, actors, simulation, 1, rng, feedback, c + forward, false, false);
                if (mob.Cell == c) return;
            }
            floor.KeyWalls[c] = new(floor.Terrain[c], 10);
            floor.SetTerrain(c, TerrainType.Wall);
        }

        float Spend(int charges, bool opened)
        {
            key.CurCharges -= charges;
            if (opened)
            {
                floor.KeysReplaced = true;
                TrimExcessKeys(floor, hero);
            }
            if (key.Level < 10)
            {
                int xp = key.Artifact!.Exp + charges + (opened ? 2 : 0);
                int threshold = 4 + key.Level;
                if (xp > threshold)
                {
                    xp -= threshold;
                    ArtifactRules.Upgrade(key);
                }
                key.Artifact = key.Artifact with { Exp = xp };
            }
            return 1;
        }
    }

    private static void TickKeyWalls(FloorRuntimeState floor)
    {
        if (floor.KeyWalls.Count == 0) return;
        foreach (var (cell, wall) in floor.KeyWalls.ToArray())
        {
            if (floor.Terrain[cell] != TerrainType.Wall)
                floor.KeyWalls.Remove(cell);
            else if (wall.Turns > 1)
                floor.KeyWalls[cell] = wall with { Turns = wall.Turns - 1 };
            else
            {
                floor.KeyWalls.Remove(cell);
                floor.SetTerrain(cell, wall.Original);
            }
        }
    }

    // 只有神器开过锁的楼层才清理多余钥匙。剩余门与箱子的集合是唯一计数来源。
    private static void TrimExcessKeys(FloorRuntimeState floor, HeroState hero)
    {
        if (!floor.KeysReplaced) return;
        int iron = floor.Terrain.Count(t => t == TerrainType.LockedDoor);
        int gold = floor.Heaps.Values.Count(h => h.Kind == GroundHeapKind.LockedChest);
        int crystal = floor.Terrain.Count(t => t == TerrainType.CrystalDoor) +
            floor.Heaps.Values.Count(h => h.Kind == GroundHeapKind.CrystalChest);
        var counts = hero.KeyRing.EnumerateAll().Select(entry => entry.Depth != floor.Depth ? entry :
            (entry.Depth, entry.Kind, Math.Min(entry.Count, entry.Kind switch
            {
                KeyKind.Iron => iron, KeyKind.Golden => gold, KeyKind.Crystal => crystal, _ => entry.Count
            }))).ToArray();
        hero.KeyRing.Restore(counts);
    }
}
