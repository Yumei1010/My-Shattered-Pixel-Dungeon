/*
 * Shattered Pixel Dungeon 4.0.3, items/armor/curses and actors/blobs,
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
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private void TriggerArmorCurse(string id, RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState? attacker, ActorModel actors, SimulationModel simulation, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var center = hero.Cell;
        dungeon.AppendLog(runId, $"护甲的 _{ArmorGlyphRules.Prefix(hero.EquippedArmor!.Glyph!)}_ 诅咒触发了！");
        switch (id)
        {
            case ArmorGlyphRules.AntiEntropy:
                foreach (var cell in Neighbors(floor.Size, center))
                {
                    if (FindAliveMobAt(floor, cell) is not { } mob
                        || BuffRules.IsImmuneToElementalHazard(mob.Buffs, BuffKind.Frost)) continue;
                    BuffRules.RemoveBuff(mob.Buffs, BuffKind.Burning);
                    BuffRules.RemoveBuff(mob.Buffs, BuffKind.Chill);
                    BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Frost,
                        BuffRules.FrostDuration * (floor.Terrain[cell] == TerrainType.Water ? 3 : 1));
                }
                if (floor.Terrain[center] != TerrainType.Water)
                    ArmorGlyphEffects.TryIgnite(hero, rng, 4f);
                break;

            case ArmorGlyphRules.Corrosion:
                SplashOoze(hero.Buffs);
                foreach (var cell in Neighbors(floor.Size, center))
                    if (FindAliveMobAt(floor, cell) is { } mob) SplashOoze(mob.Buffs);
                break;

            case ArmorGlyphRules.Displacement:
                TryTeleportHeroOnCurrentFloor(runId, dungeon, floor, hero, rng, feedback, displacement: true);
                if (hero.Cell != center && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                    PressGround(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
                break;

            case ArmorGlyphRules.Metabolism:
                int healing = Math.Min((int)HeroHungerState.StarvingThreshold / 100, hero.MaxHp - hero.Hp);
                if (healing <= 0 || hero.Hunger.IsStarving) return;
                BuffRules.AffectHunger(hero.Hunger, -10 * healing, hero.MaxHp, hero.Buffs);
                hero.Hp += healing;
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, center, center, healing, $"+{healing}"));
                break;

            case ArmorGlyphRules.Overgrowth:
                ActivatePlant(runId, dungeon, floor, hero, actors, simulation, center, PlantCatalog.RollDefaultSeed(rng), rng, feedback);
                break;

            case ArmorGlyphRules.Stench:
                floor.ToxicGas[center] = (int)Math.Min(int.MaxValue, floor.ToxicGas.GetValueOrDefault(center) + 250L);
                break;

            case ArmorGlyphRules.Multiplicity:
                SpawnDuplicate(runId, dungeon, floor, hero, attacker, actors, simulation, rng, feedback);
                break;
        }
    }

    private static IEnumerable<int> Neighbors(GridSize size, int cell)
    {
        var p = size.CellToPoint(cell);
        for (int y = p.Y - 1; y <= p.Y + 1; y++)
        for (int x = p.X - 1; x <= p.X + 1; x++)
            if (size.ContainsPoint(x, y) && (x != p.X || y != p.Y))
                yield return size.PointToCell(x, y);
    }

    private static void SplashOoze(List<ActorBuffState> buffs)
    {
        if (BuffRules.IsImmuneToElementalHazard(buffs, BuffKind.Ooze)) return;
        // Ooze.set 覆盖剩余时长，而非延长现有淤泥。
        BuffRules.RemoveBuff(buffs, BuffKind.Ooze);
        BuffRules.ApplyOoze(buffs, BuffRules.OozeDuration / 2f);
    }

    private static void TickToxicGas(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var gas = floor.ToxicGas;
        if (gas.Count == 0) return;
        int damage = 1 + floor.Depth / 5;
        if (gas.ContainsKey(hero.Cell) && !BuffRules.HasBuff(hero.Buffs, BuffKind.BlobImmunity))
        {
            var taken = WarriorRules.Absorb(hero, damage);
            hero.Hp = Math.Max(0, hero.Hp - taken);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, taken, $"毒气 -{taken}"));
            if (!hero.IsAlive)
            {
                dungeon.MarkGameOver(runId, "你死于恶臭诅咒释放的毒气。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, hero.Cell, hero.Cell, 0, "阵亡"));
                return;
            }
        }
        foreach (var mob in floor.Mobs.Values.Where(m => m.IsAlive && gas.ContainsKey(m.Cell))
                     .OrderBy(m => m.Cell % floor.Size.Width).ThenBy(m => m.Cell))
        {
            if (mob.Kind == MobKind.RatKing || BuffRules.HasBuff(mob.Buffs, BuffKind.BlobImmunity)) continue;
            BuffRules.RecoverCharm(mob.Buffs);
            mob.Hp = Math.Max(0, mob.Hp - damage);
            if (!mob.IsAlive) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        }
        SpreadToxicGas(floor);
    }

    // Blob.evolve 读取旧浓度，向四邻扩散，固体阻隔，平均后每格衰减一单位。
    private static void SpreadToxicGas(FloorRuntimeState floor)
    {
        var gas = floor.ToxicGas;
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
