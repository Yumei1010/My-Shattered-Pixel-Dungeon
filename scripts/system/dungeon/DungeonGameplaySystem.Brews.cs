/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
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
    private static string RollUnstable(IRandomStream rng, bool scroll)
    {
        int n = (int)rng.NextFloat(22);
        return (scroll ? ItemCatalog.AllScrollIds : ItemCatalog.AllPotionIds)[n < 3 ? 1 : 2 + (n - 3) / 2];
    }

    private static string RollUnstablePotion(IRandomStream rng, bool thrown)
    {
        while (true)
        {
            string id = RollUnstable(rng, false);
            bool harmful = id is PotionFrost or PotionLiquidFlame or PotionToxicGas or PotionParalyticGas;
            if (harmful == thrown || id == PotionLevitation) return id;
        }
    }

    private void DrinkElixir(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        IRandomStream rng, string id, List<DungeonFeedbackEvent> feedback)
    {
        void Grant(BuffKind kind, int duration = 50) => BuffRules.ApplyDurationBuff(hero.Buffs, kind, duration);
        switch (id)
        {
            case ElixirAquaticRejuvenation: Grant(BuffKind.AquaHealing, (int)(1.5f * hero.MaxHp + .5f)); break;
            case ElixirArcaneArmor: Grant(BuffKind.ArcaneArmor, (5 + hero.Level / 2) * 80); break;
            case ElixirFeatherFall:
                Grant(BuffKind.FeatherFall);
                dungeon.AppendLog(runId, "你觉得自己身轻如燕！", new(AdventureAction.PotionEffect, id));
                break;
            case ElixirDragonsBlood:
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.Burning);
                Grant(BuffKind.FireImbue);
                break;
            case ElixirIcyTouch:
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.Chill);
                Grant(BuffKind.FrostImbue);
                break;
            case ElixirToxicEssence:
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.Poison);
                Grant(BuffKind.ToxicImbue);
                break;
            case ElixirHoneyedHealing:
                ApplyPotion(runId, dungeon, floor, hero, rng, PotionHealing, feedback);
                hero.Hunger.Level = Math.Max(0, hero.Hunger.Level - 150);
                break;
            case ElixirMight:
                hero.Strength++;
                hero.Alchemy = hero.Alchemy with { MightLevels = 5 };
                hero.UpdateMaxHpForRingsAndLevel(true);
                dungeon.AppendLog(runId, $"基础力量永久提升至 _{hero.Strength}_！", new(AdventureAction.PotionEffect, id, hero.Strength));
                break;
        }
        ApplyPotionTalent(hero, id, rng);
    }

    private void SplashBrew(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, string id, int cell, List<DungeonFeedbackEvent> feedback)
    {
        switch (id)
        {
            case UnstableBrew:
                ShatterPotionAtCell(runId, dungeon, floor, hero, RollUnstablePotion(rng, true), cell, rng, feedback);
                break;
            case BlizzardBrew: SeedCloud(floor, floor.Blizzard, cell, 120); break;
            case InfernalBrew: SeedCloud(floor, floor.Inferno, cell, 120); break;
            case AquaBrew:
                foreach (int n in StoneArea(floor, cell, 1).ToArray())
                {
                    floor.LiquidFire.Remove(n);
                    if (floor.Terrain[n] is TerrainType.Empty or TerrainType.Grass or TerrainType.HighGrass)
                        floor.SetTerrain(n, TerrainType.Water);
                    if (n != cell && FindAliveMobAt(floor, n) is { } victim)
                        PushMob(runId, dungeon, floor, hero, victim, actors, simulation, 2, rng, feedback,
                            n + (n - cell), true, false);
                }
                break;
            case ShockingBrew:
                foreach (int n in StoneArea(floor, cell, 3)) floor.Electricity[n] = 20;
                break;
            case CausticBrew:
                foreach (int n in StoneArea(floor, cell, 3))
                {
                    if (n == hero.Cell) BuffRules.ApplyOoze(hero.Buffs);
                    else if (FindAliveMobAt(floor, n) is { OozeImmune: false } mob) BuffRules.ApplyOoze(mob.Buffs);
                }
                break;
            case ElixirHoneyedHealing:
                if (FindAliveMobAt(floor, cell) is { } recipient)
                {
                    BuffRules.ApplyHealing(recipient.Buffs, BuffRules.ComputePotionHealingTotal(recipient.MaxHp));
                    if (recipient.Kind == MobKind.Bee)
                    {
                        recipient.ExpReward = 0;
                        recipient.PotCell = null;
                        recipient.PotHolder = null;
                        BuffRules.ApplyDurationBuff(recipient.Buffs, BuffKind.Enthralled, 1);
                    }
                }
                break;
        }
    }
}
