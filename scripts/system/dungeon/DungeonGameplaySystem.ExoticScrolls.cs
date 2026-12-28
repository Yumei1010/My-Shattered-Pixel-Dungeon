/*
 * Shattered Pixel Dungeon 4.0.3, items/scrolls, items/scrolls/exotic and actors/hero/Talent,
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
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.visibility;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private void ApplyExoticScroll(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, string id, List<DungeonFeedbackEvent> feedback)
    {
        dungeon.AppendLog(runId, $"你阅读了 _{ItemCatalog.Get(id).NameZh}_。");
        switch (id)
        {
            case ScrollDivination:
                var revealed = Divination(hero.Belongings, rng);
                dungeon.AppendLog(runId, revealed.Count == 0 ? "已经没有未知的符文、药剂或戒指。" : $"你认出了{string.Join("、", revealed)}。");
                break;
            case ScrollAntiMagic:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MagicImmune, 20);
                hero.UpdateMaxHpForRingsAndLevel(boostHp: false);
                break;
            case ScrollForesight:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Foresight, 400);
                RevealNearby(floor, hero.Cell);
                break;
            case ScrollMysticalEnergy:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.ArtifactRecharge, 30);
                break;
            case ScrollPrismaticImage:
                int hp = hero.PrismaticMaxHp;
                if (floor.Mobs.Values.FirstOrDefault(m => m.IsAlive && m.IsPrismatic) is { } guard)
                    guard.Hp = guard.MaxHp;
                else BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.PrismaticGuard, hp);
                break;
            case ScrollPassage:
                if (!floor.IsLocked && FindAliveMobAt(floor, floor.EntranceCell) == null)
                {
                    hero.Cell = floor.EntranceCell;
                    RecomputeHeroFov(floor, hero);
                }
                else dungeon.AppendLog(runId, "暂时无法返回入口。");
                break;
            case ScrollDread:
                foreach (var mob in floor.Mobs.Values.Where(m => IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)))
                {
                    mob.AiState = MobAiState.Hunting;
                    if (!mob.IsBoss) BuffRules.RemoveBuff(mob.Buffs, BuffKind.Terror);
                    BuffRules.ApplyDurationBuff(mob.Buffs, mob.IsBossOrMiniboss ? BuffKind.Terror : BuffKind.Dread, 20);
                }
                break;
            case ScrollChallenge:
                foreach (var mob in floor.Mobs.Values.Where(IsEnemy))
                {
                    mob.ShowBeckon();
                    mob.AiState = MobAiState.Hunting;
                    mob.TargetCell = hero.Cell;
                }
                BeginChallenge(floor, hero);
                break;
            case ScrollPsionicBlast:
                var targets = floor.Mobs.Values.Where(m => m.IsAlive && floor.Visibility.IsVisible(m.Cell)).ToArray();
                foreach (var mob in targets)
                {
                    int damage = (int)MathF.Floor((mob.MaxHp + (float)mob.Hp) / 2f + 0.5f);
                    ApplyWandDamageToMob(runId, dungeon, floor, hero, mob, actors, simulation, damage, "灵爆秘卷", rng, feedback, DungeonDamageSource.PsionicBlast);
                    if (mob.IsAlive) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, BuffRules.BlindnessDuration);
                }
                int backlash = (int)(hero.MaxHp * 0.5f * Math.Pow(0.9, targets.Length) + 0.5);
                int taken = ApplyHeroDamage(hero, backlash, out var damageBeat);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, taken, "灵爆反噬") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.PsionicBlast });
                if (!hero.IsAlive)
                {
                    FatalDamage(runId, dungeon, "你死于灵爆秘卷的反噬。", hero.Cell, feedback);
                    break;
                }
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, BuffRules.BlindnessDuration);
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Weakness, 100);
                break;
            default:
                throw new InvalidOperationException($"Missing scroll behavior for {id}.");
        }
    }

    private static List<string> Divination(HeroBelongingsState bag, IRandomStream rng)
    {
        var pools = new[] { ItemCatalog.AllPotionIds, ItemCatalog.AllScrollIds, ItemCatalog.AllRingIds }
            .Select(ids => ids.Where(id => !bag.IsTypeIdentified(id)).ToList()).ToArray();
        int[] weights = [3, 3, 3];
        var names = new List<string>();
        while (names.Count < 4 && pools.Any(pool => pool.Count > 0))
        {
            for (int i = 0; i < pools.Length; i++)
                if (pools[i].Count == 0) weights[i] = 0;
            if (weights.Sum() == 0) { Array.Fill(weights, 3); continue; }
            int roll = rng.NextInt(weights.Sum());
            int category = 0;
            while (roll >= weights[category]) roll -= weights[category++];
            weights[category]--;
            var pool = pools[category];
            int pick = rng.NextInt(pool.Count);
            bag.MarkTypeIdentified(pool[pick]);
            names.Add(ItemCatalog.Get(pool[pick]).NameZh);
            pool.RemoveAt(pick);
        }
        return names;
    }

    private static void RevealNearby(FloorRuntimeState floor, int origin, int radius = 8)
    {
        var area = ShadowCaster.CastShadow(floor.Size, origin, new bool[floor.Size.Length], radius);
        for (int i = 0; i < area.Length; i++)
        {
            if (!area[i]) continue;
            floor.Visibility.MarkMapped(i);
            RevealSecret(floor, i);
        }
    }

    private static bool RevealSecret(FloorRuntimeState floor, int cell)
    {
        if (floor.Terrain[cell] == TerrainType.SecretDoor)
            floor.SetTerrain(cell, TerrainType.Door);
        else if (floor.Terrain[cell] == TerrainType.SecretTrap && floor.Traps.TryGetValue(cell, out var trap))
        {
            floor.SetTerrain(cell, trap.Active ? TerrainType.Trap : TerrainType.InactiveTrap);
            trap.Visible = true;
        }
        else return false;
        return true;
    }

    private void BeginChallenge(FloorRuntimeState floor, HeroState hero)
    {
        int visible = ShadowCaster.CastShadow(floor.Size, hero.Cell,
            TerrainRules.BuildLosBlockingMask(floor.GetCachedFlags()), 8).Count(b => b);
        int limit = floor.IsBossFloor || visible < 30 ? 1 : visible >= 100 ? 3 : 2;
        var distance = _pathfinder.BuildDistanceMap(floor.Size, hero.Cell,
            TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: true), limit: limit);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.ChallengeArena, 100);
        BuffRules.GetBuff(hero.Buffs, BuffKind.ChallengeArena)!.ArenaCells =
            [.. Enumerable.Range(0, floor.Size.Length).Where(i => distance[i] <= limit && floor.Size.IsInteriorCell(i))];
    }

    private static bool SpawnImages(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        int count, int guardHp = 0, int? center = null)
    {
        var points = Neighbors(floor.Size, center ?? hero.Cell).Where(cell => cell != hero.Cell && FindAliveMobAt(floor, cell) == null
            && (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & TerrainFlags.Passable) != 0).ToList();
        if (points.Count == 0) return false;
        while (count-- > 0 && points.Count > 0)
        {
            int index = rng.NextInt(points.Count);
            int cell = points[index];
            points.RemoveAt(index);
            var actorId = actors.AllocateActorId(runId);
            var image = MobState.Create(actorId, MobKind.MirrorImage, cell, floor.Depth);
            if (guardHp > 0)
            {
                image.IsPrismatic = true;
                image.MaxHp = hero.PrismaticMaxHp;
                image.Hp = Math.Min(guardHp, image.MaxHp);
                foreach (var enemy in floor.Mobs.Values.Where(m => IsEnemy(m) && floor.Size.AreAdjacent(m.Cell, cell)))
                    enemy.TargetCell = cell;
            }
            else BuffRules.ApplyDurationBuff(image.Buffs, BuffKind.Invisibility, short.MaxValue);
            image.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
            floor.Mobs.Add(actorId, image);
            actors.RegisterActor(runId, actorId, simulation.Now, 1f, SummonPriority(MobKind.MirrorImage), dungeon.AllocateRegistrationOrder(runId));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, hero.Cell, cell, 0, guardHp > 0 ? "虹光守卫" : "镜像"));
        }
        return true;
    }
}
