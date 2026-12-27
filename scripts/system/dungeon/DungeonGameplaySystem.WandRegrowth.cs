using MyShatteredPixelDungeon.scripts.world.plants;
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
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static float SeedPreservation(FloorRuntimeState floor, int cell)
    {
        float chance = 0;
        foreach (var lotus in floor.Mobs.Values)
            if (lotus is { IsAlive: true, Kind: MobKind.Lotus, Summon: { Level: var level } }
                && SquaredDistance(floor.Size, cell, lotus.Cell) <= (long)level * level)
                chance = Math.Max(chance, .4f + .04f * level);
        return Math.Min(1, chance);
    }

    private void PlantWithLotus(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, PlantKind kind, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        floor.Plants.Add(cell, new() { Cell = cell, Kind = kind });
        if (floor.Visibility.IsVisible(cell))
            feedback.Add(new(DungeonFeedbackKind.PlantGrown, cell, cell));
        if ((cell == hero.Cell || FindAliveMobAt(floor, cell) != null) && SeedPreservation(floor, cell) > 0)
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
    }

    private void ZapRegrowth(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, ItemInstance wand, BallisticaResult bolt, int level, int cost,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var usage = wand.Regrowth ?? new RegrowthUsage();
        int limit = RegrowthUsage.Limit(hero.Level, wand.EquipmentLevel);
        float chance = usage.FurrowedChance(limit);
        int budget = (int)((3.67f + level / 3f) * cost + .5f);
        var cells = new List<int>();
        foreach (var cell in WandAim.Regrowth(cost).Area(floor.Size, floor.Terrain, bolt))
        {
            var terrain = floor.Terrain[cell];
            if (terrain is not (TerrainType.Empty or TerrainType.Embers or TerrainType.EmptyDeco
                or TerrainType.Grass or TerrainType.HighGrass or TerrainType.FurrowedGrass) || floor.Plants.ContainsKey(cell)) continue;
            var mob = FindAliveMobAt(floor, cell);
            if (mob?.StationarySummon == true || mob?.Kind == MobKind.Sheep) continue;
            if (terrain is not (TerrainType.HighGrass or TerrainType.FurrowedGrass)) floor.SetTerrain(cell, TerrainType.Grass);
            if (mob != null) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Roots, 4 * cost);
            cells.Add(cell);
        }
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, bolt.TargetPos, cells.Count, ItemDefinitionId.WandRegrowth));
        for (int n = cells.Count; n > 1; n--)
        {
            int j = rng.NextInt(n);
            (cells[n - 1], cells[j]) = (cells[j], cells[n - 1]);
        }
        if (cost == 3)
        {
            bool Valid(int cell) => cells.Contains(cell) && FreeSummonCell(floor, hero, cell);
            int dest = Valid(bolt.TargetPos) ? bolt.TargetPos : bolt.Path.LastOrDefault(Valid, -1);
            if (dest >= 0)
            {
                cells.Remove(dest);
                var lotus = Summon(runId, dungeon, floor, actors, simulation, dest, MobKind.Lotus, new(level));
                lotus.Hp = lotus.MaxHp = 25 + 3 * level;
            }
        }
        foreach (var cell in bolt.Path)
        {
            if (budget <= 0) break;
            if (!cells.Remove(cell)) continue;
            Grass(cell);
            cells.Add(cell);
        }
        if (cells.Count > 0 && rng.NextFloat() > chance && rng.NextInt(6) < cost)
            Grow(rng.NextInt(2) == 0 ? PlantKind.Seedpod : PlantKind.Dewcatcher);
        if (cells.Count > 0 && rng.NextFloat() > chance && rng.NextInt(3) < cost)
            Grow(PlantCatalog.RollDefaultSeed(rng));
        foreach (var cell in cells)
        {
            if (budget <= 0 || bolt.Path.Contains(cell)) break;
            if (floor.Terrain[cell] != TerrainType.HighGrass) Grass(cell);
        }
        wand.Regrowth = usage.Spend(cost, limit);

        void Grass(int cell)
        {
            floor.SetTerrain(cell, rng.NextFloat() > chance ? TerrainType.HighGrass : TerrainType.FurrowedGrass);
            budget--;
        }
        void Grow(PlantKind kind)
        {
            int cell = cells[0];
            cells.RemoveAt(0);
            floor.SetTerrain(cell, TerrainType.Grass);
            PlantWithLotus(runId, dungeon, floor, hero, actors, simulation, cell, kind, rng, feedback);
        }
    }
}
