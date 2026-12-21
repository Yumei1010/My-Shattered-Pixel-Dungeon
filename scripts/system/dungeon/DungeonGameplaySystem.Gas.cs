/*
 * Shattered Pixel Dungeon 4.0.3, items/potions, actors/Char and actors/blobs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 眩晕只改变实际移动，不把随机碰到的角色当成攻击目标。
    private static bool TryRedirectStep(FloorRuntimeState floor, HeroState hero, MobState? mob,
        IRandomStream rng, ref int step)
    {
        if (mob != null && BuffRules.HasBuff(mob.Buffs, BuffKind.Roots)) return false;
        if (!BuffRules.HasBuff(mob?.Buffs ?? hero.Buffs, BuffKind.Vertigo)) return true;
        int origin = mob?.Cell ?? hero.Cell;
        int index = rng.NextInt(8);
        if (index >= 4) index++;
        int cell = origin + (index / 3 - 1) * floor.Size.Width + index % 3 - 1;
        if (!floor.Size.IsInteriorCell(cell) || cell == hero.Cell || FindAliveMobAt(floor, cell) != null)
            return false;
        var flags = floor.GetCachedFlags()[cell];
        if ((flags & (TerrainFlags.Passable | TerrainFlags.Avoid)) == 0) return false;
        step = cell;
        return true;
    }

    private static void SeedGas(Dictionary<int, int> gas, int cell, int amount) =>
        gas[cell] = (int)Math.Min(int.MaxValue, gas.GetValueOrDefault(cell) + (long)amount);

    private static void SeedCloud(FloorRuntimeState floor, Dictionary<int, int> gas, int center, int amount)
    {
        var flags = floor.GetCachedFlags();
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            int cell = center + y * floor.Size.Width + x;
            bool open = floor.Size.IsInteriorCell(cell) && (flags[cell] & TerrainFlags.Solid) == 0;
            SeedGas(gas, open ? cell : center, amount);
        }
    }

    private static void Flood(FloorRuntimeState floor, HeroState hero)
    {
        foreach (var cell in floor.StormCloud.Keys)
        {
            floor.LiquidFire.Remove(cell);
            if (floor.Terrain[cell] is TerrainType.Empty or TerrainType.EmptyDeco or TerrainType.EmptySp
                or TerrainType.Grass or TerrainType.HighGrass or TerrainType.FurrowedGrass or TerrainType.Embers
                or TerrainType.SecretTrap or TerrainType.Trap or TerrainType.InactiveTrap)
                floor.SetTerrain(cell, TerrainType.Water);
            if (floor.Terrain[cell] != TerrainType.Water) continue;
            var buffs = cell == hero.Cell ? hero.Buffs : FindAliveMobAt(floor, cell)?.Buffs;
            if (buffs != null) BuffRules.RemoveBuff(buffs, BuffKind.Burning);
        }
        SpreadGas(floor, floor.StormCloud);
    }

    private void DisperseGas(FloorRuntimeState floor, int hitCell)
    {
        var open = floor.GetCachedFlags().ToArray().Select(f => (f & TerrainFlags.Solid) == 0).ToArray();
        var distance = _pathfinder.BuildDistanceMap(floor.Size, hitCell, open, limit: 3);
        foreach (var field in new[] { floor.ToxicGas, floor.ParalyticGas, floor.ConfusionGas, floor.StenchGas,
                     floor.CorrosiveGas, floor.SmokeScreen, floor.StormCloud, floor.LiquidFire, floor.Freezing, floor.Blizzard, floor.Inferno, floor.Electricity, floor.Regrowth })
            foreach (var cell in field.Keys.Where(c => distance[c] <= 3).ToArray())
                field.Remove(cell);
        if (floor.CorrosiveGas.Count == 0) floor.CorrosiveGasStrength = 0;
    }

    // 当前浓度先影响同格角色。新扩散到的格子从下一次结算才开始生效。
    private void TickGases(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Blizzard.Count + floor.Inferno.Count + floor.Electricity.Count != 0)
        {
            TickBrewFields(runId, dungeon, floor, hero, actors, rng, feedback);
            if (!hero.IsAlive) return;
        }
        foreach (int vent in floor.GasVents)
            if (floor.Terrain[vent] == TerrainType.InactiveTrap && floor.ToxicGas.GetValueOrDefault(vent) <= 108)
                SeedGas(floor.ToxicGas, vent, 12);
        if (floor.ToxicGas.Count != 0)
        {
            TickToxicGas(runId, dungeon, floor, hero, actors, rng, feedback);
            if (!hero.IsAlive) return;
        }
        if (floor.ConfusionGas.Count != 0) Expose(floor.ConfusionGas, BuffKind.Vertigo, 2);
        if (floor.StenchGas.Count != 0) Expose(floor.StenchGas, BuffKind.Paralysis, BuffRules.ParalysisDuration / 5);
        if (floor.ParalyticGas.Count != 0) Expose(floor.ParalyticGas, BuffKind.Paralysis, BuffRules.ParalysisDuration);

        if (floor.Regrowth.Count != 0) TickRegrowth(floor, hero);
        if (floor.SmokeScreen.Count != 0) SpreadGas(floor, floor.SmokeScreen);
        if (floor.StormCloud.Count != 0) Flood(floor, hero);
        if (floor.EternalFire.Count != 0)
        {
            if (floor.EternalFire.Any(c => floor.Terrain[c] == TerrainType.Water ||
                floor.Freezing.Keys.Any(n => floor.Size.ChebyshevDistance(c, n) <= 1)))
                floor.ExtinguishBarrier();
            else
                foreach (int cell in floor.EternalFire) floor.LiquidFire[cell] = 4;
        }
        if (floor.LiquidFire.Count + floor.Freezing.Count > 0)
            TickHeatAndCold(runId, dungeon, floor, hero, actors, rng, feedback);
        if (floor.CorrosiveGas.Count != 0)
        {
            if (floor.CorrosiveGasStrength == 0) floor.CorrosiveGasStrength = floor.PotionCorrosionStrength;
            Expose(floor.CorrosiveGas, BuffKind.Corrosion, 2, 2 * floor.CorrosiveGasStrength);
            if (floor.CorrosiveGas.Count == 0) floor.CorrosiveGasStrength = 0;
        }

        void Expose(Dictionary<int, int> gas, BuffKind kind, float duration, int strength = 0)
        {
            if (gas.ContainsKey(hero.Cell) && !BuffRules.HasBuff(hero.Buffs, BuffKind.BlobImmunity))
                BuffRules.ApplyDurationBuff(hero.Buffs, kind, duration, strength);

            foreach (var mob in floor.Mobs.Values)
            {
                if (!mob.IsAlive || mob.Kind is MobKind.RatKing or MobKind.Piranha
                    || mob.Kind == MobKind.FetidRat && gas == floor.StenchGas
                    || !gas.ContainsKey(mob.Cell) || BuffRules.HasBuff(mob.Buffs, BuffKind.BlobImmunity)) continue;
                BuffRules.ApplyDurationBuff(mob.Buffs, kind, duration, strength);
            }
            SpreadGas(floor, gas);
        }
    }

    private static void TickToxicGas(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var gas = floor.ToxicGas;
        int damage = 1 + floor.Depth / 5;
        if (gas.ContainsKey(hero.Cell) && !BuffRules.HasBuff(hero.Buffs, BuffKind.BlobImmunity) && !BuffRules.HasBuff(hero.Buffs, BuffKind.ToxicImbue))
        {
            var taken = ApplyHeroDamage(hero, damage, out var damageBeat);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, taken, $"毒气 -{taken}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.ToxicGas });
            if (!hero.IsAlive)
            {
                FatalDamage(runId, dungeon, "你死于毒气。", hero.Cell, feedback);
                return;
            }
        }
        foreach (var mob in floor.Mobs.Values.Where(m => m.IsAlive && gas.ContainsKey(m.Cell))
                     .OrderBy(m => m.Cell % floor.Size.Width).ThenBy(m => m.Cell))
        {
            if (mob.Kind is MobKind.RatKing or MobKind.Statue or MobKind.Wraith or MobKind.Piranha
                || BuffRules.HasBuff(mob.Buffs, BuffKind.BlobImmunity)) continue;
            BuffRules.RecoverCharm(mob.Buffs);
            DamageMob(runId, dungeon, floor, mob, damage, feedback);
            if (!mob.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        }
        SpreadGas(floor, gas);
    }

    // Blob.evolve 读取旧浓度，向四邻扩散，固体阻隔，平均后每格衰减一单位。
    private static void SpreadGas(FloorRuntimeState floor, Dictionary<int, int> gas)
    {
        var size = floor.Size;
        int left = size.Width, top = size.Height, right = 0, bottom = 0;
        foreach (var cell in gas.Keys)
        {
            var p = size.CellToPoint(cell);
            left = Math.Min(left, p.X);
            right = Math.Max(right, p.X + 1);
            top = Math.Min(top, p.Y);
            bottom = Math.Max(bottom, p.Y + 1);
        }

        var next = new Dictionary<int, int>();
        bool Open(int cell) => (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & TerrainFlags.Solid) == 0;
        for (int y = top - 1; y <= bottom; y++)
        for (int x = left - 1; x <= right; x++)
        {
            if (!size.IsInterior(x, y)) continue;
            int cell = size.PointToCell(x, y);
            if (!Open(cell)) continue;
            long sum = gas.GetValueOrDefault(cell);
            int count = 1;
            void Include(int n)
            {
                if (!Open(n)) return;
                sum += gas.GetValueOrDefault(n);
                count++;
            }
            if (x > left) Include(cell - 1);
            if (x < right) Include(cell + 1);
            if (y > top) Include(cell - size.Width);
            if (y < bottom) Include(cell + size.Width);
            int value = (int)(sum / count) - 1;
            if (value <= 0) continue;
            next[cell] = value;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x + 1);
            bottom = Math.Max(bottom, y + 1);
        }
        gas.Clear();
        foreach (var pair in next) gas.Add(pair.Key, pair.Value);
    }
}
