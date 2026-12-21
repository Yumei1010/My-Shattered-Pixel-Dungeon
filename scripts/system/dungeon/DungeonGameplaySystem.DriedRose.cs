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
using MyShatteredPixelDungeon.scripts.simulation.combat;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? UseRose(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance rose,
        HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        if (!hero.GhostQuestCompleted) return null;
        var ghost = floor.Mobs.Values.SingleOrDefault(m => m.IsAlive && m.Kind == MobKind.GhostHero);
        switch (intent.Action)
        {
            case ArtifactAction.Summon when ghost == null && rose.CurCharges == 100 &&
                intent.TargetCell == -1 && intent.TargetItemId == 0:
                var cells = Neighbors(floor.Size, hero.Cell).Where(c => FindAliveMobAt(floor, c) == null &&
                    (floor.GetCachedFlags()[c] & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0).ToArray();
                if (cells.Length == 0) return null;
                ghost = Summon(runId, dungeon, floor, actors, simulation, cells[rng.NextInt(cells.Length)],
                    MobKind.GhostHero, null);
                SyncGhostEquipment(hero, ghost, rose);
                ghost.Hp = ghost.MaxHp;
                rose.CurCharges = 0;
                rose.PartialCharge = 0;
                DispelStealth(hero);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, hero.Cell, ghost.Cell, 0, ghost.NameZh));
                return 1;

            case ArtifactAction.Direct when ghost != null && intent.TargetItemId == 0 && floor.Size.ContainsCell(intent.TargetCell):
                int cell = intent.TargetCell;
                bool hunt = floor.Visibility.IsVisible(cell) && FindAliveMobAt(floor, cell) is { } target && IsEnemy(target);
                ghost.AiState = hunt ? MobAiState.Hunting : MobAiState.Wandering;
                ghost.TargetCell = cell == hero.Cell ? -1 : cell;
                return 0;

            case ArtifactAction.Outfit when rose.Identified && intent.TargetCell == -1:
                var time = OutfitGhost(runId, dungeon, floor, hero, rose, intent.TargetItemId, intent.ScrollOption);
                if (time != null && ghost != null) SyncGhostEquipment(hero, ghost, rose);
                return time;
            default:
                return null;
        }
    }

    private static float? OutfitGhost(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ItemInstance rose, int itemId, int option)
    {
        var bag = hero.Belongings;
        if (itemId == 0)
        {
            var gear = option switch { 0 => rose.GhostWeapon, 1 => rose.GhostArmor, _ => null };
            if (gear == null) return null;
            if (option == 0) rose.GhostWeapon = null;
            else rose.GhostArmor = null;
            var released = gear.ReleaseOwnership();
            if (bag.TryCollect(released)) return 1;
            PlaceLooseItem(floor, released, hero.Cell);
            return 0;
        }

        if (option != 0 || bag.FindOwnedAnywhere(itemId) is not { } source || !GhostEquipmentRules.CanWear(source, rose.Level))
            return null;
        bool weapon = source.Definition.Category == ItemCategory.Weapon;
        if ((weapon ? rose.GhostWeapon : rose.GhostArmor) != null) return null;
        bool equipped = source == hero.EquippedWeapon || source == hero.EquippedArmor;
        if (!bag.TryDetachForGround(itemId, 1, () => dungeon.AllocateItemId(runId), out var detached)) return null;
        if (weapon) rose.GhostWeapon = detached;
        else rose.GhostArmor = detached;
        return equipped ? EquipmentRules.EquipTime : 0;
    }

    private static void SyncGhostEquipment(HeroState hero, MobState ghost, ItemInstance rose)
    {
        var weapon = rose.GhostWeapon;
        var armor = rose.GhostArmor;
        int strength = GhostEquipmentRules.Strength(rose.Level);
        ghost.MaxHp = 40 + 10 * rose.Level;
        ghost.DefenseSkill = Math.Max(0, hero.Level + 4 +
            (armor == null ? 0 : EquipmentRules.ArmorEvasionBonus(armor.EquipmentLevel, armor.Augment)));
        ghost.AttackSkill = (int)((hero.Level + 9) * (weapon?.Definition.AccuracyFactor ?? 1));
        ghost.DamageMin = weapon == null ? 1 : EquipmentRules.ComputeWeaponMin(weapon.Definition, weapon.EquipmentLevel);
        ghost.DamageMax = weapon == null ? strength - 8 : EquipmentRules.ComputeWeaponMax(weapon.Definition, weapon.EquipmentLevel);
        ghost.DrMax = armor == null ? 0 : EquipmentRules.ComputeArmorDrMax(armor.Definition, armor.EquipmentLevel, armor.Augment);
    }

    private static DefenseRoll GhostDefense(HeroState hero, MobState ghost)
    {
        var rose = hero.Belongings.EnumerateAllOwned().FirstOrDefault(i => i.DefinitionId == DriedRose);
        var armor = rose?.GhostArmor;
        var weapon = rose?.GhostWeapon;
        return new DefenseRoll(ghost.DefenseSkill, ghost.DrMax, CombatMultiplier(ghost.Buffs),
            DrMin: armor == null ? 0 : EquipmentRules.ComputeArmorDrMin(armor.Definition, armor.EquipmentLevel, armor.Augment),
            WeaponDr: weapon == null ? null : EquipmentRules.ComputeWeaponDefense(weapon.Definition, weapon.EquipmentLevel),
            HasArmor: armor != null, Guard: BuffRules.GetBuff(ghost.Buffs, BuffKind.Blocking)?.FlatPerTick ?? 0);
    }

    private float RunGhostTurn(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState ghost, ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var rose = hero.Belongings.EnumerateAllOwned().FirstOrDefault(i => i.DefinitionId == DriedRose);
        if (rose != null) SyncGhostEquipment(hero, ghost, rose);
        if (hero.Belongings.Artifact(DriedRose) == null || hero.MagicImmune)
        {
            ghost.TakeDamage(1);
            if (!ghost.IsAlive)
            {
                HandleMobDeath(runId, dungeon, floor, hero, ghost, actors, rng, feedback);
                return 1;
            }
        }
        if (BuffRules.IsParalyzed(ghost.Buffs)) return 1;

        bool defending = ghost.AiState == MobAiState.Wandering && ghost.TargetCell >= 0;
        var weapon = rose?.GhostWeapon;
        int reach = (weapon?.Definition.Reach ?? 1) + (weapon?.Modifier?.Id == WeaponModifierRules.Projecting ? 1 : 0);
        if (!defending || ghost.Cell == ghost.TargetCell)
        {
            var enemy = floor.Mobs.Values.Where(m => IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)
                    && !BuffRules.HasBuff(m.Buffs, BuffKind.Invisibility)
                    && (!defending || CanReach(floor, ghost.Cell, m.Cell, reach)))
                .OrderBy(m => m.Cell != ghost.TargetCell).ThenBy(m => floor.Size.ChebyshevDistance(ghost.Cell, m.Cell))
                .ThenBy(m => m.ActorId.Value).FirstOrDefault();
            if (enemy != null)
            {
                if (!defending)
                {
                    ghost.AiState = MobAiState.Hunting;
                    ghost.TargetCell = enemy.Cell;
                }
                return RunAllyTurn(runId, dungeon, floor, hero, ghost, actors, simulation, rng, feedback, enemy);
            }
        }

        if (!defending)
        {
            ghost.AiState = MobAiState.Wandering;
            ghost.TargetCell = -1;
        }
        int destination = defending ? ghost.TargetCell : hero.Cell;
        if (ghost.Cell == destination || !defending && floor.Size.AreAdjacent(ghost.Cell, destination)) return 1;
        var mask = BuildMobPassableMask(floor, hero.Cell, ghost.Cell, destination, flying: true);
        mask[hero.Cell] = !defending;
        if (_pathfinder.GetStep(floor.Size, ghost.Cell, destination, mask) is { } step
            && step != hero.Cell && FindAliveMobAt(floor, step) == null
            && TryRedirectStep(floor, hero, ghost, rng, ref step))
        {
            MoveMobThroughDoor(floor, hero, ghost, step, feedback);
            return defending ? 1 : .5f;
        }
        if (defending) ghost.TargetCell = ghost.Cell;
        return 1;
    }

    private static void MoveGhostToFloor(FloorRuntimeState from, FloorRuntimeState to, int arrival, float now)
    {
        var ghost = from.Mobs.Values.SingleOrDefault(m => m.IsAlive && m.Kind == MobKind.GhostHero);
        if (ghost == null) return;
        int next = Enumerable.Range(0, to.Size.Length).Where(c => c != arrival &&
                (to.GetCachedFlags()[c] & (TerrainFlags.Solid | TerrainFlags.Avoid)) == 0 && FindAliveMobAt(to, c) == null)
            .OrderBy(c => SquaredDistance(to.Size, c, arrival)).FirstOrDefault(-1);
        if (next < 0) return;
        from.Mobs.Remove(ghost.ActorId);
        ghost.Cell = next;
        ghost.TargetCell = -1;
        ghost.AiState = MobAiState.Wandering;
        ghost.NextBuffTickTime = MathF.Floor(now) + 1;
        to.Mobs.Add(ghost.ActorId, ghost);
    }
}
