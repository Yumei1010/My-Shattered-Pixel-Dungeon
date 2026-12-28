/*
 * Shattered Pixel Dungeon 4.0.3, items/trinkets, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static float ShardBonus(HeroState hero)
    {
        int rank = hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion);
        if (rank == 0) return 0;
        int count = hero.Trinkets.Wand > 0 ? 1 : 0;
        if (hero.Trinkets.Thrown > 0) count++;
        if (hero.EquippedWeapon is { Identified: false }) count++;
        if (hero.EquippedArmor is { Identified: false }) count++;
        if (hero.EquippedRing1 is { Identified: false }) count++;
        if (hero.EquippedRing2 is { Identified: false }) count++;
        return .2f * Math.Min(count, rank);
    }

    private static void TickTrinkets(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng)
    {
        var timers = hero.Trinkets;
        if (timers.Wand > 0) timers.Wand--;
        if (timers.Thrown > 0) timers.Thrown--;
        if (timers.Pending is { } shot)
        {
            timers.Pending = null;
            if (floor.Depth == shot.Depth && floor.Size.IsInteriorCell(shot.Cell))
            {
                var gas = shot.Gas switch
                {
                    0 => floor.ToxicGas, 1 => floor.ConfusionGas, 2 => floor.StenchGas,
                    3 => floor.StormCloud, 4 => floor.SmokeScreen, 5 => floor.Regrowth,
                    6 => floor.LiquidFire, 7 => floor.Freezing, _ => floor.CorrosiveGas
                };
                if (shot.Gas == 8) floor.CorrosiveGasStrength = floor.PotionCorrosionStrength;
                SeedGas(gas, shot.Cell, shot.Gas % 3 == 2 ? 200 : 300);
            }
        }
        int rank = hero.Belongings.Rank(ItemDefinitionId.ChaoticCenser);
        if (rank > 0 && (timers.CheckDelay == 0 || --timers.CheckDelay == 0))
        {
            int average = 300 / rank;
            int left = timers.CenserLeft ?? int.MaxValue;
            if (left > average * 1.2f)
                left = rng.NextInt((int)(average * .833f), (int)(average * 1.2f) + 1);
            if (left <= 0 && AimCenser(floor, hero, rank, rng) is { } next)
            {
                timers.Pending = next;
                left += rng.NextInt((int)(average * .9f), (int)(average * 1.1f) + 1);
                dungeon.AppendLog(runId, "混沌香炉即将喷出气体！");
            }
            timers.CheckDelay = rng.NormalIntRange(1, 3);
            timers.CenserLeft = Math.Max(left - timers.CheckDelay, -average / 3);
        }

        if (floor.FloorId.Branch != 0 || floor.Depth > 4) return;
        if (floor.Depth >= 2) TickRegularRespawn(runId, dungeon, floor, hero, actors, simulation, rng);

        // SacrificialFire.evolve 独立于常规补怪计时器。mobCount 排除任务小首领和刷新权重为零的生物。
        if (floor.SacrificePrize is { } altar && floor.SacrificeRemaining > 0 && floor.SacrificeBonusSpawns > 0 &&
            hero.IsAlive && floor.Visibility.IsVisited(altar.Cell) &&
            !floor.Mobs.Values.Any(m => m.IsAlive && !m.IsHeroAlly && !m.IsPassiveNpc && !m.IsMiniboss &&
                m.Kind is not (MobKind.Statue or MobKind.Mimic or MobKind.GoldenMimic or MobKind.Piranha or MobKind.Wraith)) &&
            TryRespawn(runId, dungeon, floor, hero, actors, simulation, rng, minDistance: 4, standardRoomsOnly: true))
            floor.SacrificeBonusSpawns--;
    }

    private static void TickRegularRespawn(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng)
    {
        int dial = hero.Belongings.Rank(ItemDefinitionId.DimensionalSundial);
        float delay = floor.Generation?.Feeling == SewerFeeling.Dark ? 100f / 3 : 50;
        float rate = dial == 0 ? 1 : TrinketRules.SpawnFactor(dial, DateTime.Now.Hour);
        floor.RespawnProgress += rate / delay;
        if (floor.RespawnProgress < .999999f) return;
        floor.RespawnProgress = Math.Max(0, floor.RespawnProgress - 1);
        int limit = 3 + floor.Depth + rng.NextInt(3);
        if (floor.Generation?.Feeling == SewerFeeling.Large) limit = (int)MathF.Ceiling(limit * 1.33f);
        if (floor.Mobs.Values.Count(m => m.IsAlive && !m.IsHeroAlly && !m.IsPassiveNpc) >= limit) return;
        if (!TryRespawn(runId, dungeon, floor, hero, actors, simulation, rng, minDistance: 12))
            floor.RespawnProgress = 1; // 暂无合法位置，下一回合重试。
    }

    private static bool TryRespawn(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, int minDistance, bool standardRoomsOnly = false)
    {
        var mask = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: true);
        var paths = new GridPathfinder().BuildDistanceMap(floor.Size, hero.Cell, mask);
        var cells = Enumerable.Range(0, floor.Size.Length).Where(c => paths[c] >= minDistance && paths[c] < GridPathfinder.UnreachableDistance
            && !floor.Visibility.IsVisible(c) && FreeSummonCell(floor, hero, c)
            && (!standardRoomsOnly || IsRespawnRoom(c))).ToArray();
        if (cells.Length == 0) return false;
        int cell = cells[rng.NextInt(cells.Length)];
        var spec = SewerFloorGenerator.RollRespawn(floor.Depth, cell, FloorTrinkets.Capture(hero.Belongings).Skull, rng);
        var mob = Summon(runId, dungeon, floor, actors, simulation, cell, spec.Kind, null);
        mob.InitializeVariant(spec.Variant);
        mob.ThiefArtifact = spec.ThiefArtifact;
        if (mob.AiState != MobAiState.Passive) mob.AiState = MobAiState.Wandering;
        return true;

        bool IsRespawnRoom(int c)
        {
            if (c == floor.ExitCell || (floor.GetCachedFlags()[c] & TerrainFlags.Solid) != 0) return false;
            var p = floor.Size.CellToPoint(c);
            return floor.Rooms.Any(r => r.Spec.Kind is DungeonRoomKind.Standard or DungeonRoomKind.Exit &&
                r.Bounds.ContainsInterior(p.X, p.Y));
        }
    }

    private static CenserShot? AimCenser(FloorRuntimeState floor, HeroState hero, int rank, IRandomStream rng)
    {
        var target = floor.Mobs.Values.Where(m => m.IsAlive && !m.IsHiddenMimic && !m.IsPassiveNpc && !m.IsHeroAlly
            && floor.Visibility.IsVisible(m.Cell)).MinBy(m => floor.Size.ChebyshevDistance(hero.Cell, m.Cell));
        if (target == null) return null;
        float roll = rng.NextFloat(100);
        int group = roll < (rank switch { 1 => 80, 2 => 67, 3 => 54, _ => 40 }) ? 0 : roll < 100 - 10 * rank ? 1 : 2;
        int gas;
        do gas = group * 3 + rng.NextInt(3); while (gas == 5 && floor.IsLocked);
        var open = new bool[floor.Size.Length];
        var flags = floor.GetCachedFlags();
        for (int i = 0; i < flags.Length; i++) open[i] = (flags[i] & TerrainFlags.Solid) == 0;
        var distances = new GridPathfinder().BuildDistanceMap(floor.Size, hero.Cell, open);
        var cells = Enumerable.Range(0, open.Length).Where(c => floor.Size.IsInteriorCell(c)
            && distances[c] is >= 2 and <= 6 && floor.Visibility.IsVisible(c)).ToArray();
        if (cells.Length == 0) return null;
        int aim = target.Cell;
        if (floor.Size.EuclideanDistance(aim, hero.Cell) >= 4)
            aim = CubeCells(floor.Size, aim).Where(c => open[c]).Append(aim)
                .MinBy(c => floor.Size.EuclideanDistanceSquared(c, hero.Cell));
        int closest = cells.Min(c => floor.Size.ChebyshevDistance(c, aim));
        int Weight(int c) => (floor.Size.ChebyshevDistance(c, aim) - closest) switch { 0 => 8, 1 => 1, _ => 0 };
        float pick = rng.NextFloat(cells.Sum(Weight));
        foreach (int c in cells)
            if ((pick -= Weight(c)) < 0) return new(floor.Depth, c, gas);
        return null;
    }
}
