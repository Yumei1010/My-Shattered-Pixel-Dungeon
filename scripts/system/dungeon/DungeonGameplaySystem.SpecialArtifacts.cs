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
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? UseSpecialArtifact(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance item, HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        bool noTarget = intent.TargetCell == -1 && intent.TargetItemId == 0;
        switch (item.DefinitionId, intent.Action)
        {
            case (HolyTome, ArtifactAction.GuidingLight) when item.CurCharges > 0 && intent.TargetItemId == 0:
                if (!floor.Size.ContainsCell(intent.TargetCell) || intent.TargetCell == hero.Cell) return null;
                var ray = TraceProjectile(floor, BuildOccupiedMobMask(floor), hero.Cell,
                    intent.TargetCell, BallisticaFlags.MagicBolt);
                if (ray.CollisionPos == hero.Cell) return null;
                int dx = intent.TargetCell % floor.Size.Width - hero.Cell % floor.Size.Width;
                if (dx != 0) hero.FacingLeft = dx < 0;
                var mob = FindAliveMobAt(floor, ray.CollisionPos);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WandZapped, hero.Cell, ray.CollisionPos, 0, HolyTome)
                    { WandImpact = mob == null ? WandImpactKind.None : WandImpactKind.Hit });
                if (mob != null)
                {
                    rng.NextFloat(); // Hero.heroDamageIntRange 先判定四叶草。
                    ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation,
                        rng.NormalIntRange(2, 8), "神导之光", rng, feedback);
                    if (mob.IsAlive) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Illuminated, short.MaxValue);
                }
                else PressWandCell(runId, dungeon, floor, hero, actors, simulation, ray.CollisionPos, rng, feedback);
                SpendTomeCharge(hero, item, ArtifactState.SpellCost(intent.Action));
                return 1;

            case (HolyTome, ArtifactAction.HolyWeapon or ArtifactAction.HolyWard) when noTarget:
                bool weapon = intent.Action == ArtifactAction.HolyWeapon;
                int cost = ArtifactState.SpellCost(intent.Action);
                if (item.CurCharges < cost) return null;
                BuffRules.AffectDuration(hero.Buffs, weapon ? BuffKind.HolyWeapon : BuffKind.HolyWard, 50);
                SpendTomeCharge(hero, item, cost);
                return 0;

            case (SkeletonKey, ArtifactAction.Insert) when intent.TargetItemId == 0:
                return InsertKey(runId, dungeon, floor, hero, actors, simulation, rng, item, intent.TargetCell, feedback);
            case (DriedRose, ArtifactAction.Summon or ArtifactAction.Direct or ArtifactAction.Outfit):
                return UseRose(runId, dungeon, floor, hero, actors, simulation, rng, item, intent, feedback);
            case (UnstableSpellbook, ArtifactAction.Read) when noTarget:
                return ReadSpellbook(runId, dungeon, hero, floor, actors, simulation, rng, item, feedback);
            case (UnstableSpellbook, ArtifactAction.Add) when intent.TargetCell == -1:
                return SpellbookRules.TryInfuse(hero.Belongings, item, intent.TargetItemId) ? 2 : null;
            default:
                return null;
        }
    }

    private static void SpendTomeCharge(HeroState hero, ItemInstance tome, int cost)
    {
        DispelStealth(hero);
        tome.CurCharges -= cost;
        ArtifactRules.GainCastExperience(tome, hero.Level, cost);
    }
}
