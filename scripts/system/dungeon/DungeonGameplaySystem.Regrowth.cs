/*
 * Shattered Pixel Dungeon 4.0.3, items/bombs, items, actors/mobs/Bee and actors/hero/Hero,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */

using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private void Regrow(FloorRuntimeState floor, HeroState hero, int[] cells, IRandomStream rng)
    {
        var vacant = new List<int>();
        foreach (int cell in cells)
        {
            floor.Regrowth[cell] = 10;
            var mob = FindAliveMobAt(floor, cell);
            if (cell == hero.Cell) Heal(hero.Buffs, hero.MaxHp);
            else if (mob?.IsHeroAlly == true) Heal(mob.Buffs, mob.MaxHp);
            else if (mob == null && !floor.Plants.ContainsKey(cell) && !floor.Traps.ContainsKey(cell)
                && floor.Terrain[cell] is TerrainType.Empty or TerrainType.EmptyDeco or TerrainType.Embers
                    or TerrainType.Grass or TerrainType.FurrowedGrass or TerrainType.HighGrass)
                vacant.Add(cell);
        }
        int plants = rng.NextInt(3) == 2 ? 3 : 2;
        for (int i = 0; i < plants && vacant.Count > 0; i++) Plant(PlantCatalog.RollDefaultSeed(rng));
        if (vacant.Count > 0) Plant(rng.NextInt(10) switch
        {
            < 6 => PlantKind.Dewcatcher, < 9 => PlantKind.Seedpod, _ => PlantKind.Starflower
        });

        void Plant(PlantKind kind)
        {
            int cell = vacant[rng.NextInt(vacant.Count)];
            vacant.Remove(cell);
            floor.SetTerrain(cell, TerrainType.Grass);
            floor.Plants.Add(cell, new() { Cell = cell, Kind = kind });
        }

        void Heal(List<ActorBuffState> buffs, int hp)
        {
            BuffRules.CureByHealingPotion(buffs);
            BuffRules.ApplyHealing(buffs, BuffRules.ComputePotionHealingTotal(hp), vialRank: buffs == hero.Buffs ? hero.Belongings.Rank(ItemDefinitionId.VialOfBlood) : 0);
        }
    }

    private static void TickRegrowth(FloorRuntimeState floor, HeroState hero)
    {
        var field = floor.Regrowth;
        var previous = new Dictionary<int, int>(field);
        SpreadGas(floor, field);
        foreach (var (cell, amount) in field)
        {
            var buffs = cell == hero.Cell ? hero.Buffs : FindAliveMobAt(floor, cell)?.Buffs;
            if (buffs != null && amount > 1) BuffRules.ApplyDurationBuff(buffs, BuffKind.Roots, 1);
            bool tall = previous.GetValueOrDefault(cell) > 9 && buffs == null && !floor.Plants.ContainsKey(cell);
            if (floor.Terrain[cell] is TerrainType.Empty or TerrainType.EmptyDeco or TerrainType.Embers
                || tall && floor.Terrain[cell] is TerrainType.Grass or TerrainType.FurrowedGrass)
                floor.SetTerrain(cell, tall ? TerrainType.HighGrass : TerrainType.Grass);
        }
    }

    private void ScatterHarvest(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        int cell, PlantKind kind, IRandomStream rng)
    {
        bool dew = kind == PlantKind.Dewcatcher;
        int count = dew ? rng.NormalIntRange(3, 6) : rng.NormalIntRange(2, 4);
        var candidates = StoneArea(floor, cell, 1).Where(n => n != cell && n != floor.EntranceCell && n != floor.ExitCell
            && (floor.GetCachedFlags()[n] & TerrainFlags.Passable) != 0).ToList();
        while (count-- > 0 && candidates.Count > 0)
        {
            int n = candidates[rng.NextInt(candidates.Count)];
            candidates.Remove(n);
            AddToGroundHeap(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                dew ? Dewdrop : SeedRules.RollDefault(rng), 1, 0, true, false), n);
        }
    }
}
