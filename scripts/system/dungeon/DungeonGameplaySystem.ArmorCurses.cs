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
                    FreezeGroundItems(runId, dungeon, floor, hero, cell, rng, feedback);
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
                    if (FindAliveMobAt(floor, cell) is { OozeImmune: false } mob) SplashOoze(mob.Buffs);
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
                SeedGas(floor.ToxicGas, center, 250);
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
}
