// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Rapier.lungeAbility and MeleeWeapon.execute.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// SPDX-License-Identifier: GPL-3.0-or-later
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

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteRapierLunge(
        AttackGate attacks, RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        if (hero.HeroClassId != "duelist" || hero.EquippedWeapon is not { DefinitionId: ItemDefinitionId.Rapier } rapier ||
            rapier.ItemId != intent.ItemId)
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.NeedEquip);
        if (hero.EffectiveStrength < hero.WeaponStrReq)
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.LowStrength);
        if (hero.Quests.WeaponCharge < 1)
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.NoCharge);

        int origin = hero.Cell, target = intent.TargetCell, reach = hero.WeaponReach;
        if (!floor.Size.ContainsCell(target))
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.Range);
        var enemy = FindAliveMobAt(floor, target);
        if (enemy != null && (!(IsEnemy(enemy) || enemy.IsHiddenMimic || enemy.Kind == MobKind.Statue)
            || BuffRules.IsCharmedBy(hero.Buffs, enemy.ActorId.Value))) enemy = null;
        if (floor.Visibility.IsVisible(target) && enemy == null)
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.NoTarget);

        int distance = floor.Size.ChebyshevDistance(origin, target);
        if (distance < 2 || distance > reach + 1 || BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.Range);

        // 按原版八邻格顺序打破等距平局。可落脚范围用棋盘距离，择近用直线距离。
        var flags = floor.GetCachedFlags();
        var allowed = TerrainFlags.Passable;
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation)) allowed |= TerrainFlags.Avoid;
        int landing = -1, nearest = int.MaxValue;
        foreach (int cell in Neighbors(floor.Size, origin))
        {
            if ((flags[cell] & allowed) == 0 || floor.Size.ChebyshevDistance(cell, target) > reach ||
                FindAliveMobAt(floor, cell) != null) continue;
            int distanceSquared = floor.Size.EuclideanDistanceSquared(cell, target);
            if (distanceSquared >= nearest) continue;
            landing = cell;
            nearest = distanceSquared;
        }
        if (landing < 0)
            return (false, 0, false, RunReasonCodes.InvalidTarget, WeaponRefusal.Range);

        // 先落地并触发地形，不走普通拾取和搜索。落地后再判断目标是否仍可攻击。
        hero.Cell = landing;
        int dx = target % floor.Size.Width - origin % floor.Size.Width;
        if (dx != 0) hero.FacingLeft = dx < 0;
        hero.JustMovedThroughDoor = false;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, origin, landing) { IsRapierLunge = true });
        LeaveDoor(floor, hero, origin);
        EnterDoor(floor, hero, landing, feedback);
        if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
            PressGround(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
        RecomputeHeroFov(floor, hero);
        dungeon.TouchMutation(runId);
        if (hero.IsAlive && enemy is { IsAlive: true } && floor.Mobs.GetValueOrDefault(enemy.ActorId) == enemy &&
            (floor.Size.AreAdjacent(hero.Cell, enemy.Cell) || reach > 1 && CanReach(floor, hero.Cell, enemy.Cell, reach)))
        {
            if (enemy.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, enemy, feedback);
            return BeginHeroMelee(attacks, runId, dungeon, floor, hero, enemy, actors, simulation, rng, feedback, HeroIntentKind.RapierLunge);
        }

        // 盲区空刺仍前进并消耗充能，耗时按移动速度而非攻击速度。
        hero.Quests = hero.Quests with { WeaponCharge = hero.Quests.WeaponCharge - 1 };
        dungeon.AppendLog(runId, WeaponRefusal.NoTarget, new(AdventureAction.LungeNoTarget));
        return (true, HeroMovementTime(floor, hero, simulation.Now), false, null, null);
    }
}
