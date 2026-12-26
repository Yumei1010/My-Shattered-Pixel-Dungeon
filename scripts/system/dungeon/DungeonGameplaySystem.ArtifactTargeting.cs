/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, actors/mobs/Mob and sewer mobs,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? CastChains(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        ItemInstance item, int target)
    {
        // 可穿越中间墙体，但不允许从封闭区外钩入。寻路只作连通性判断，不决定锁链轨迹。
        if (!floor.Visibility.IsVisited(target) && !floor.Visibility.IsMapped(target)) return null;
        var flags = floor.GetCachedFlags();
        var passable = TerrainRules.BuildPassableMask(flags, allowAvoid: true);
        if (_pathfinder.BuildDistanceMap(floor.Size, target, passable)[hero.Cell] == int.MaxValue) return null;

        int origin = hero.Cell;
        var mob = FindAliveMobAt(floor, target);
        int landing;
        if (mob != null)
        {
            if (mob.Immovable) return null;
            var ray = TraceProjectile(floor, [], origin, target, BallisticaFlags.StopTarget);
            landing = -1;
            foreach (int cell in ray.SubPathToCollision()[1..])
            {
                if ((flags[cell] & TerrainFlags.Solid) != 0 || FindAliveMobAt(floor, cell) != null) continue;
                landing = cell;
                break;
            }
            if (landing < 0) return null;
        }
        else
        {
            if (BuffRules.HasBuff(hero.Buffs, BuffKind.Roots) || !passable[target]
                || (flags[target] & TerrainFlags.Solid) != 0) return null;
            bool anchored = false;
            foreach (int n in Neighbors(floor.Size, target))
                if ((flags[n] & TerrainFlags.Solid) != 0) { anchored = true; break; }
            if (!anchored) return null;
            landing = target;
        }
        int cost = floor.Size.ChebyshevDistance(mob?.Cell ?? origin, landing);
        if (cost > item.CurCharges) return null;
        item.CurCharges -= cost;
        if (mob == null) hero.Cell = landing;
        else mob.Cell = landing;

        DispelStealth(hero);
        EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
        if (!hero.IsAlive) return 1;
        if (mob == null)
        {
            if (hero.Cell == landing && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                PressGround(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
        }
        else if (mob.IsAlive && mob.Cell == landing && !mob.Flying)
        {
            if (floor.Terrain[landing] == TerrainType.Chasm)
            {
                mob.Hp = 0;
                HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            }
            else
            {
                TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
                TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, landing, rng, feedback);
            }
        }
        return 1;
    }

    private static float? Steal(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ItemInstance armband, int target, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Size.AreAdjacent(hero.Cell, target) || FindAliveMobAt(floor, target) is not { } mob
            || !(IsEnemy(mob) || mob.IsHiddenMimic)) return null;
        bool surprised = HeroInvisible(hero) || !mob.SawHeroLastTurn || mob.AiState == MobAiState.Sleeping;
        float chance = mob.Kind switch
        {
            MobKind.Snake => .25f,
            MobKind.Gnoll => .5f,
            MobKind.Crab => .167f,
            MobKind.Swarm => 1f / (6 * (mob.SplitGeneration + 1)),
            MobKind.Piranha => 1f,
            _ => 0f
        };

        if (chance > 0 && mob.Theft == 0 && hero.Level <= mob.MaxExpLevel + 2)
        {
            chance *= WandAndRingRules.ComputeWealthDropMultiplier(hero.Belongings)
                * (1 + .1f * armband.Level + (surprised ? .5f : 0));
            // 尝试失败同样阻止再次抽奖，但死亡掉落仅在已偷到时取消。
            mob.Theft = rng.NextFloat() <= chance ? 2 : 1;
            if (mob.Theft == 2)
            {
                string label;
                if (mob.Kind == MobKind.Gnoll)
                {
                    int amount = rng.IntRange(30 + floor.Depth * 10, 60 + floor.Depth * 20);
                    amount = Math.Min(amount, int.MaxValue - hero.Gold);
                    hero.CollectGold(amount);
                    label = $"{amount} 金币";
                }
                else
                {
                    string id = mob.Kind switch
                    {
                        MobKind.Snake => SeedRules.RollDefault(rng),
                        MobKind.Swarm => PotionHealing,
                        _ => MysteryMeat
                    };
                    var loot = ItemInstance.Create(dungeon.AllocateItemId(runId), id, 1, 0,
                        id != PotionHealing || hero.Belongings.IsTypeIdentified(id), false);
                    label = loot.FormatDisplayNameZh(hero.Belongings.Identification);
                    if (!hero.Belongings.TryCollect(loot)) PlaceLooseItem(floor, loot, hero.Cell);
                }
                dungeon.AppendLog(runId, $"从{mob.NameZh}身上偷到了 _{label}_。");
                feedback.Add(new(DungeonFeedbackKind.ItemPickedUp, target, hero.Cell, 1, label));
            }
            else dungeon.AppendLog(runId, $"没能从{mob.NameZh}身上偷到物品。");
        }
        else dungeon.AppendLog(runId, $"{mob.NameZh}身上没有可偷的物品。");

        int duration = 3 + armband.Level / 2 + (surprised ? 2 : 0);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, duration);
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Cripple, duration);
        if (surprised) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Weakness, duration);
        armband.CurCharges--;
        int experience = armband.Artifact!.Exp + (surprised ? 5 : 3);
        while (armband.Level < 10)
        {
            int threshold = 10 + (int)(3.33f * armband.Level + .5f);
            if (experience < threshold) break;
            experience -= threshold;
            ArtifactRules.Upgrade(armband);
        }
        armband.Artifact = armband.Artifact with { Exp = experience };
        return 0f;
    }
}
