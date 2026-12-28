using MyShatteredPixelDungeon.scripts.cqrs.persistence;
/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/plants/*.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/blobs/{WaterOfHealth,WaterOfAwareness}.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Heap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/mobs/Piranha.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/mobs/Mimic.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/mobs/Wraith.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// 房内实体与地面堆系统：12 种植物触发与播种、宝箱/墓碑容器开启与怨灵召唤、
/// 食人鱼水域限制与离水死亡、拟态怪伪装揭示与偷袭反击（无 Godot 依赖）。
/// </summary>
public sealed partial class DungeonGameplaySystem
{
    // 黄金莲范围内的植株立即作用于落点角色，其余等待再次压格。
    private void LandSeed(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, ItemInstance seed, PlantKind kind, int cell,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var terrain = floor.Terrain[cell];
        if (terrain is TerrainType.Alchemy or TerrainType.Chasm || floor.Traps.ContainsKey(cell))
        {
            PlaceLooseItem(floor, seed, cell);
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
            dungeon.AppendLog(runId, $"_{seed.Definition.NameZh}_ 落在无法生根的地面上。");
            return;
        }

        WitherPlant(runId, dungeon, floor, cell, rng, feedback);
        if (terrain is TerrainType.HighGrass or TerrainType.FurrowedGrass or TerrainType.Empty
            or TerrainType.EmptyDeco or TerrainType.Embers)
            floor.SetTerrain(cell, TerrainType.Grass);
        PlantWithLotus(runId, dungeon, floor, hero, actors, simulation, cell, kind, rng, feedback);
        dungeon.AppendLog(runId, $"种下了一株 _{PlantCatalog.GetNameZh(kind)}_。", new(AdventureAction.HistoryOnly));
    }

    // 替换和踩踏都会枯萎，但只有踩踏才激活效果。腐莓覆写 wither，必定返种。
    private static PlantRuntimeState? WitherPlant(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool triggered = false)
    {
        if (!floor.Plants.Remove(cell, out var plant)) return null;
        if (floor.Visibility.IsVisible(cell))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.PlantWithered, cell, cell)
                { EffectBuff = triggered && plant.Kind == PlantKind.Sungrass ? BuffKind.Sungrass : null });
        if (plant.Kind == PlantKind.Rotberry)
            PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                ItemDefinitionId.SeedRotberry, 1, 0, true, false), cell);
        else if (rng.NextFloat() < SeedPreservation(floor, cell) && plant.Kind is not (PlantKind.Dewcatcher or PlantKind.Seedpod or PlantKind.BlandfruitBush))
            PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                PlantCatalog.ToSeedDefinitionId(plant.Kind), 1, 0, true, false), cell);
        return plant;
    }

    private bool TryTriggerPlantAtCell(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, int cell, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool delayed = false)
    {
        if (!floor.Plants.ContainsKey(cell)) return false;
        if (!delayed && DelayPress(hero, cell)) return false;
        // 消逝叶可能将同一角色连续送到其他植株。先移株再迭代，避免递归触发。
        while (WitherPlant(runId, dungeon, floor, cell, rng, feedback, triggered: true) is { } plant)
        {
            bool heroWasHere = hero.Cell == cell;
            var mob = heroWasHere ? null : FindAliveMobAt(floor, cell);
            ActivatePlant(runId, dungeon, floor, hero, actors, simulation, cell, plant.Kind, rng, feedback);
            if (plant.Kind != PlantKind.Fadeleaf || !hero.IsAlive) break;
            int destination = mob?.Cell ?? hero.Cell;
            if (destination == cell || mob == null && !heroWasHere
                || (mob?.Flying ?? BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))) break;
            cell = destination;
            if (mob == null)
            {
                CleanseInWater(floor, hero);
                TryTriggerWellForHero(runId, dungeon, floor, hero, cell, feedback);
            }
            if (floor.Plants.ContainsKey(cell) && DelayPress(hero, cell)) break;
        }
        return true;
    }

    private static bool DelayPress(HeroState hero, int cell)
    {
        if (ActiveHourglass(hero) is { Artifact: { } state } glass)
        {
            var cells = state.DelayedPresses;
            if (cells.IsDefaultOrEmpty || !cells.Contains(cell))
                glass.Artifact = state with { DelayedPresses = cells.IsDefaultOrEmpty ? [cell] : cells.Add(cell) };
            return true;
        }
        if (BuffRules.GetBuff(hero.Buffs, BuffKind.TimeBubble) is not { } bubble) return false;
        var presses = bubble.DelayedPresses ??= [];
        if (!presses.Contains(cell)) presses.Add(cell);
        return true;
    }

    private void EndTimeBubble(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var presses = BuffRules.GetBuff(hero.Buffs, BuffKind.TimeBubble)?.DelayedPresses;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.TimeBubble);
        if (presses == null) return;
        TriggerDelayedPresses(runId, dungeon, floor, hero, actors, simulation, rng, feedback, presses);
    }

    private void TriggerDelayedPresses(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback,
        IEnumerable<int> presses)
    {
        // 延时的是格子。期间若换种，释放时按当前植株和当前站位结算一次。
        foreach (int cell in presses)
        {
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback, delayed: true);
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback, delayed: true);
            if (!hero.IsAlive) break;
        }
    }

    private static void DisarmDelayedPresses(FloorRuntimeState floor, HeroState hero)
    {
        if (ActiveHourglass(hero) is { Artifact: { } state } glass && !state.DelayedPresses.IsDefaultOrEmpty)
        {
            foreach (int cell in state.DelayedPresses)
            {
                if (floor.Plants.TryGetValue(cell, out var plant) && plant.Kind != PlantKind.Rotberry)
                    floor.Plants.Remove(cell);
                Disarm(cell);
            }
            glass.Artifact = state with { DelayedPresses = [] };
        }
        var bubble = BuffRules.GetBuff(hero.Buffs, BuffKind.TimeBubble);
        if (bubble?.DelayedPresses == null) return;
        foreach (int cell in bubble.DelayedPresses) Disarm(cell);
        bubble.DelayedPresses = null;

        void Disarm(int cell)
        {
            if (floor.Traps.TryGetValue(cell, out var trap) && trap.Active)
            {
                trap.Active = false;
                trap.Visible = true;
                floor.SetTerrain(cell, TerrainType.InactiveTrap);
            }
        }
    }

    private bool ActivatePlant(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, PlantKind kind, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var plantName = PlantCatalog.GetNameZh(kind);
        if (floor.Visibility.IsVisible(cell) && hero.Warrior.TransformedRank("natures_aid") is > 0 and var aid)
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Barkskin, 1 + 2 * aid);
        var heroOnCell = hero.IsAlive && hero.Cell == cell;
        var mobOnCell = FindAliveMobAt(floor, cell);
        if (mobOnCell is not null && mobOnCell.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, mobOnCell, feedback);

        var buffs = heroOnCell ? hero.Buffs : mobOnCell?.Buffs;
        int maxHp = heroOnCell ? hero.MaxHp : mobOnCell?.MaxHp ?? 0;
        switch (kind)
        {
            case PlantKind.BlandfruitBush:
                PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                    ItemDefinitionId.Blandfruit, 1, 0, true, false), cell);
                break;
            case PlantKind.Dewcatcher:
            case PlantKind.Seedpod:
                ScatterHarvest(runId, dungeon, floor, cell, kind, rng);
                break;
            case PlantKind.Firebloom:
                IgniteCellAndNeighbors(runId, dungeon, floor, hero, actors, cell, rng, feedback, radius: 0);
                // 火焰花绽放时可引燃相邻木质路障（对应原版 Fire 火焰蔓延至易燃路障）。
                BurnAdjacentBarricades(runId, dungeon, floor, cell);
                dungeon.AppendLog(runId, $"_{plantName}_ 骤然绽放烈焰！");
                break;

            case PlantKind.Icecap:
            {
                var center = floor.Size.CellToPoint(cell);
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy)) continue;
                    var n = floor.Size.PointToCell(center.X + dx, center.Y + dy);
                    if ((TerrainRules.GetBaseFlags(floor.Terrain[n]) & TerrainFlags.Solid) != 0) continue;
                    FreezeAt(runId, dungeon, floor, hero, cell, n, rng, feedback, root: false);
                    FreezeGroundItems(runId, dungeon, floor, hero, n, rng, feedback);
                }
                dungeon.AppendLog(runId, $"_{plantName}_ 爆裂出刺骨寒霜，冰封了周围区域！");
                break;
            }

            case PlantKind.Sungrass:
                if (buffs != null) BuffRules.AffectDuration(buffs, BuffKind.Sungrass, maxHp);
                break;
            case PlantKind.Sorrowmoss:
                if (buffs != null && mobOnCell?.Kind is not (MobKind.RatKing or MobKind.Statue or MobKind.Wraith))
                    BuffRules.ApplyPoison(buffs, 6 + (2 * floor.Depth + 1) / 3);
                break;
            case PlantKind.Blindweed:
                if (buffs != null)
                {
                    BuffRules.ApplyDurationBuff(buffs, BuffKind.Blindness, 10);
                    BuffRules.ApplyDurationBuff(buffs, BuffKind.Cripple, 10);
                    if (mobOnCell != null)
                    {
                        if (mobOnCell.AiState == MobAiState.Hunting) mobOnCell.AiState = MobAiState.Wandering;
                        mobOnCell.TargetCell = FindRandomTeleportDestination(floor, hero.Cell, rng);
                    }
                }
                break;
            case PlantKind.Stormvine:
                if (buffs != null) BuffRules.AffectDuration(buffs, BuffKind.Vertigo, 10);
                break;
            case PlantKind.Swiftthistle:
                if (buffs != null) BuffRules.ResetTimeBubble(buffs);
                break;

            case PlantKind.Fadeleaf:
                if (heroOnCell)
                {
                    var dest = FindRandomTeleportDestination(floor, hero.Cell, rng, cell);
                    if (dest >= 0)
                    {
                        var oldCell = hero.Cell;
                        hero.Cell = dest;
                        hero.JustMovedThroughDoor = false;
                        dungeon.AppendLog(runId, $"_{plantName}_ 闪耀微光，你将身影瞬间传送至本层他处！");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroTeleported, oldCell, dest, 0, "消逝传送!"));
                    }
                }
                else if (mobOnCell is { IsBoss: false, Immovable: false })
                {
                    var dest = FindRandomTeleportDestination(floor, hero.Cell, rng, cell);
                    if (dest >= 0)
                    {
                        mobOnCell.Cell = dest;
                        mobOnCell.AiState = MobAiState.Wandering;
                        mobOnCell.TargetCell = -1;
                        dungeon.AppendLog(runId, $"_{mobOnCell.NameZh}_ 踩中 _{plantName}_，瞬间被传送消失！");
                    }
                }
                break;

            case PlantKind.Mageroyal:
                if (buffs != null)
                {
                    int cleared = BuffRules.CureByHealingPotion(buffs);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, cell, cell, cleared, plantName));
                }
                break;
            case PlantKind.Earthroot:
                if (heroOnCell) hero.RootArmor = Math.Max(hero.RootArmor, maxHp);
                else if (mobOnCell != null) mobOnCell.RootArmor = Math.Max(mobOnCell.RootArmor, maxHp);
                break;
            case PlantKind.Starflower:
                if (buffs != null) BuffRules.ApplyDurationBuff(buffs, BuffKind.Bless, 30);
                break;
            case PlantKind.Rotberry:
                SeedGas(floor.ToxicGas, cell, 100);
                break;
        }
        if (kind is not (PlantKind.Firebloom or PlantKind.Icecap or PlantKind.Fadeleaf))
            dungeon.AppendLog(runId, $"触发了 _{plantName}_。", new(AdventureAction.HistoryOnly));

        dungeon.TouchMutation(runId);
        return true;
    }

    private void FreezeAt(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        int cell, int n, IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool root)
    {
        if (floor.EternalFire.Contains(n)) floor.ExtinguishBarrier();
        floor.LiquidFire.Remove(n);
        var target = n == hero.Cell && hero.IsAlive ? hero.Buffs : FindAliveMobAt(floor, n)?.Buffs;
        if (target != null && !BuffRules.IsImmuneToElementalHazard(target, BuffKind.Frost))
        {
            bool fresh = !BuffRules.HasBuff(target, BuffKind.Frost);
            BuffRules.RemoveBuff(target, BuffKind.Burning);
            BuffRules.RemoveBuff(target, BuffKind.Chill);
            int duration = (int)BuffRules.FrostDuration * (floor.Terrain[n] == TerrainType.Water ? 3 : 1);
            BuffRules.ApplyDurationBuff(target, BuffKind.Frost, duration);
            if (fresh && n == hero.Cell)
                FreezeBackpackItem(runId, dungeon, floor, hero, rng, feedback);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, n, duration, "冰冻!"));
        }
        if (root && target != null && !(FindAliveMobAt(floor, n)?.Flying ?? BuffRules.HasBuff(target, BuffKind.Levitation)))
            BuffRules.ApplyDurationBuff(target, BuffKind.Roots, 10);
    }

    private void IgniteCellAndNeighbors(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        int cell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        int radius, float heroBurnDuration = BuffRules.BurningDuration)
    {
        var center = floor.Size.CellToPoint(cell);
        for (var dy = -radius; dy <= radius; dy++)
        for (var dx = -radius; dx <= radius; dx++)
        {
            if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy)) continue;
            var n = floor.Size.PointToCell(center.X + dx, center.Y + dy);
            var t = floor.Terrain[n];
            if (t == TerrainType.Barricade)
            {
                floor.SetTerrain(n, TerrainType.Embers);
                dungeon.AppendLog(runId, "_烈焰烧毁了木质路障！_");
            }
            else if (t is TerrainType.HighGrass or TerrainType.Grass or TerrainType.FurrowedGrass or TerrainType.Bookshelf)
            {
                floor.SetTerrain(n, TerrainType.Embers);
            }
            if (floor.Terrain[n] == TerrainType.Water) continue;
            BurnGroundItems(runId, dungeon, floor, n, rng, feedback);

            IgniteOccupants(runId, dungeon, floor, hero, cell, n, rng, feedback, heroBurnDuration, (int)BuffRules.BurningDuration);
        }
    }

    private void IgniteOccupants(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        int source, int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback, float heroDuration, int duration)
    {
        if (hero.IsAlive && hero.Cell == cell)
        {
            bool burning = BuffRules.HasBuff(hero.Buffs, BuffKind.Burning);
            if (ArmorGlyphEffects.TryIgnite(hero, rng, heroDuration))
            {
                BuffRules.RemoveBuff(hero.Buffs, BuffKind.Chill);
                if (!burning)
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, source, cell, duration, "着火!"));
            }
        }
        var mob = FindAliveMobAt(floor, cell);
        if (mob == null || mob.Kind is MobKind.Piranha or MobKind.RatKing ||
            BuffRules.IsImmuneToElementalHazard(mob.Buffs, BuffKind.Burning)) return;
        if (mob.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, mob, feedback);
        if (mob.Kind == MobKind.Statue && mob.IsPassiveNpc)
        {
            mob.IsPassiveNpc = false;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        if (!BuffRules.HasBuff(mob.Buffs, BuffKind.Burning))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, source, cell, duration, "着火!"));
        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Chill);
        BuffRules.ApplyBurning(mob.Buffs, duration);
        if (mob.AiState == MobAiState.Sleeping)
        {
            mob.AlertOnNextAct = true;
            mob.AiState = MobAiState.Hunting;
        }
    }

    private static void BurnAdjacentBarricades(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell)
    {
        var center = floor.Size.CellToPoint(cell);
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dy == 0) continue;
            if (!floor.Size.ContainsPoint(center.X + dx, center.Y + dy)) continue;
            var n = floor.Size.PointToCell(center.X + dx, center.Y + dy);
            if (floor.Terrain[n] == TerrainType.Barricade)
            {
                floor.SetTerrain(n, TerrainType.Embers);
                dungeon.AppendLog(runId, "_烈焰蔓延并烧毁了木质路障！_");
            }
        }
    }

    private static int ClearNegativeBuffs(List<ActorBuffState> buffs)
    {
        var removed = 0;
        for (var i = buffs.Count - 1; i >= 0; i--)
        {
            if (buffs[i].Kind is BuffKind.Bleeding or BuffKind.Burning or BuffKind.Poison or BuffKind.Ooze
                or BuffKind.Chill or BuffKind.Frost or BuffKind.Paralysis or BuffKind.Blindness or BuffKind.Terror)
            {
                buffs.RemoveAt(i);
                removed++;
            }
        }
        return removed;
    }

    private int FindRandomTeleportDestination(FloorRuntimeState floor, int excludeCell, IRandomStream rng, int origin = -1)
    {
        var distance = floor.IsLocked && origin >= 0
            ? _pathfinder.BuildDistanceMap(floor.Size, origin, TerrainRules.BuildPassableMask(floor.GetCachedFlags()))
            : default;
        var candidates = new List<int>();
        for (var i = 0; i < floor.Size.Length; i++)
        {
            if (i == excludeCell || (floor.IsLocked && origin >= 0 && distance[i] == int.MaxValue)) continue;
            if ((TerrainRules.GetBaseFlags(floor.Terrain[i]) & TerrainFlags.Passable) == 0) continue;
            if (floor.Terrain[i] is TerrainType.Trap or TerrainType.SecretTrap) continue;
            if (FindAliveMobAt(floor, i) is not null) continue;
            candidates.Add(i);
        }
        return candidates.Count == 0 ? -1 : candidates[rng.NextInt(candidates.Count)];
    }

    private static void RevealHiddenMimic(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        MobState mimic,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!mimic.IsHiddenMimic)
            return;

        mimic.IsHiddenMimic = false;
        mimic.AiState = MobAiState.Hunting;
        mimic.TargetCell = hero.Cell;
        mimic.SawHeroLastTurn = true;
        dungeon.AppendLog(runId, "_这居然是一只伪装成宝箱的拟态怪！_");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, mimic.Cell, mimic.Cell, 0, "拟态怪!"));
        dungeon.TouchMutation(runId);
    }

    /// <summary>
    /// 英雄主动触碰/开启伪装中的拟态怪（对应原版 Mimic.interact）：
    /// 揭示本体并在英雄未隐形时发动一次必中反击咬伤（伤害 2 + 2*depth）。
    /// </summary>
    private void InteractWithHiddenMimic(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        MobState mimic,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        RevealHiddenMimic(runId, dungeon, floor, hero, mimic, feedback);
        if (HeroInvisible(hero))
            return;

        var rawDmg = 2 + 2 * Math.Max(1, floor.Depth);
        if (mimic.Variant == MobVariant.EbonyMimic) rawDmg *= 2;
        var dr = hero.ArmorDrMax > hero.ArmorDrMin
            ? rng.NormalIntRange(hero.ArmorDrMin, hero.ArmorDrMax)
            : hero.ArmorDrMin;
        int push = 0;
        rawDmg = ArmorGlyphEffects.OnHit(rng, hero, mimic,
            new AttackRoll(mimic.AttackSkill, rawDmg, rawDmg, CombatMultiplier(mimic.Buffs)), HeroDefense(hero),
            rawDmg, floor.Depth, floor.Size.AreAdjacent(hero.Cell, mimic.Cell) ? power => push = power : null,
            id => TriggerArmorCurse(id, runId, dungeon, floor, hero, mimic, actors, simulation, rng, feedback));
        var finalDmg = ArmorGlyphEffects.Defer(hero, Math.Max(0, rawDmg - dr), simulation.Now);
        finalDmg = ApplyHeroDamage(hero, finalDmg, out var damageBeat);
        dungeon.AppendLog(runId, $"_拟态怪_ 突然张开血盆大口突袭了你，造成 _{finalDmg}_ 点伤害！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, mimic.Cell, hero.Cell, finalDmg, $"偷袭 -{finalDmg}") { HeroDamage = damageBeat });

        if (push > 0 && hero.IsAlive)
            RepelAttacker(runId, dungeon, floor, hero, mimic, actors, simulation, push, rng, feedback);
        else if (!hero.IsAlive)
        {
            var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被拟态怪突袭杀死了。";
            FatalDamage(runId, dungeon, cause, mimic.Cell, feedback);
        }
    }

    private bool TryOpenHeapAtCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        int cell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Heaps.TryGetValue(cell, out var heap))
            return false;

        if (heap.Kind == GroundHeapKind.LockedChest)
        {
            if (!hero.KeyRing.TryConsumeKey(floor.Depth, KeyKind.Golden))
            {
                dungeon.AppendLog(runId, "这个 _金宝箱_ 上了锁，需要本层的 _金钥匙_ 才能打开。");
                return false;
            }
        }
        if (heap.Kind == GroundHeapKind.CrystalChest)
        {
            if (!hero.KeyRing.TryConsumeKey(floor.Depth, KeyKind.Crystal))
            {
                var hint = GroundHeapCatalog.BuildHintZh(heap);
                var hintSuffix = string.IsNullOrEmpty(hint) ? string.Empty : $"（内部{hint}）";
                dungeon.AppendLog(runId, $"这个 _水晶宝箱_ 需要本层的 _水晶钥匙_ 才能开启{hintSuffix}。");
                return false;
            }
        }

        OpenHeapContents(runId, dungeon, floor, hero, actors, simulation, heap, rng, feedback);
        TrimExcessKeys(floor, hero);
        return true;
    }

    private bool TryTriggerWellForHero(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int cell,
        List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Terrain[cell] != TerrainType.Well || !floor.Wells.TryGetValue(cell, out var kind))
            return false;

        floor.Wells.Remove(cell);
        floor.SetTerrain(cell, TerrainType.EmptyWell);

        switch (kind)
        {
            case WellKind.Health:
            {
                var previousHp = hero.Hp;
                hero.Hp = hero.MaxHp;
                hero.Hunger.Level = 0f;
                var clearedBuffs = ClearNegativeBuffs(hero.Buffs);
                var uncursed = 0;
                foreach (var eq in new[] { hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedRing1, hero.EquippedRing2, hero.Belongings.EquippedArtifact1, hero.Belongings.EquippedArtifact2 })
                {
                    if (eq is null) continue;
                    if (EquipmentRules.Cleanse(eq))
                    {
                        hero.Milestones = hero.Milestones.Award(PlayerBadges.Cleric);
                        uncursed++;
                    }
                    eq.CursedKnown = true;
                }
                hero.UpdateMaxHpForRingsAndLevel(boostHp: false);
                hero.Hp = hero.MaxHp;
                dungeon.AppendLog(runId, "你小酌一口后，立刻感到所有伤口都痊愈了。", new(AdventureAction.DrinkHealthWell));
                feedback.Add(new DungeonFeedbackEvent(
                    DungeonFeedbackKind.HeroHealed,
                    cell,
                    cell,
                    Math.Max(0, hero.MaxHp - previousHp),
                    uncursed > 0 || clearedBuffs > 0 ? "全面净化!" : "生命全满!")
                {
                    TriggeredWell = kind,
                    Overheal = Math.Min(previousHp, hero.MaxHp)
                });
                break;
            }

            case WellKind.Awareness:
            {
                foreach (var eq in new[] { hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedRing1, hero.EquippedRing2, hero.Belongings.EquippedArtifact1, hero.Belongings.EquippedArtifact2 })
                {
                    if (eq is null) continue;
                    eq.Identified = true;
                    eq.CursedKnown = true;
                    eq.UsesLeftToId = 0f;
                    if (eq.Definition.UsesAppearanceTable)
                        hero.Belongings.MarkTypeIdentified(eq.DefinitionId);
                }
                foreach (var bagItem in hero.Belongings.Backpack)
                    bagItem.CursedKnown = true;

                var secrets = 0;
                for (var i = 0; i < floor.Terrain.Length; i++)
                {
                    if (floor.Terrain[i] == TerrainType.SecretDoor)
                    {
                        floor.SetTerrain(i, TerrainType.Door);
                        secrets++;
                    }
                    else if (floor.Terrain[i] == TerrainType.SecretTrap && floor.Traps.TryGetValue(i, out var tr))
                    {
                        floor.SetTerrain(i, tr.Active ? TerrainType.Trap : TerrainType.InactiveTrap);
                        tr.Visible = true;
                        secrets++;
                    }
                }
                BuffRules.AffectDuration(hero.Buffs, BuffKind.Awareness, BuffRules.AwarenessDuration);
                RecomputeHeroFov(floor, hero);
                dungeon.AppendLog(runId, "在你小酌一口时，你感觉到知识涌入了你的头脑。", new(AdventureAction.DrinkAwarenessWell));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WellUsed, cell, cell, secrets) { TriggeredWell = kind });
                break;
            }
        }

        dungeon.TouchMutation(runId);
        return true;
    }

    private bool TryTriggerWellForItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int cell,
        ItemInstance item,
        List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Terrain[cell] != TerrainType.Well || !floor.Wells.TryGetValue(cell, out var kind))
            return false;

        switch (kind)
        {
            case WellKind.Health:
                if (item.DefinitionId == ItemDefinitionId.Ankh)
                {
                    item.DefinitionId = ItemDefinitionId.BlessedAnkh;
                    floor.Wells.Remove(cell);
                    floor.SetTerrain(cell, TerrainType.EmptyWell);
                    dungeon.AppendLog(runId, "生命之泉祝福了十字架。", new(AdventureAction.HistoryOnly));
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, cell, cell) { TriggeredWell = kind });
                    return true;
                }
                var cleansed = EquipmentRules.Cleanse(item);
                if (cleansed || !item.CursedKnown && !item.Identified && item.Definition.Category is
                    ItemCategory.Weapon or ItemCategory.MissileWeapon or ItemCategory.SpiritBow or ItemCategory.Armor
                    or ItemCategory.Ring or ItemCategory.Wand or ItemCategory.Artifact)
                {
                    if (cleansed) hero.Milestones = hero.Milestones.Award(PlayerBadges.Cleric);
                    item.CursedKnown = true;
                    floor.Wells.Remove(cell);
                    floor.SetTerrain(cell, TerrainType.EmptyWell);
                    // 只确认没有诅咒时同样耗水，但不播放解除诅咒的暗影。
                    feedback.Add(new DungeonFeedbackEvent(cleansed ? DungeonFeedbackKind.BuffCleared : DungeonFeedbackKind.WellUsed,
                        cell, cell) { TriggeredWell = kind });
                    dungeon.TouchMutation(runId);
                    return true;
                }
                if (hero.DewCharges < hero.MaxDewCharges &&
                    (item.DefinitionId == ItemDefinitionId.Waterskin && item.ItemId == hero.DroppedWaterskinId ||
                     item.DefinitionId == ItemDefinitionId.Dewdrop && hero.HasWaterskin))
                {
                    hero.DewCharges = hero.MaxDewCharges;
                    floor.Wells.Remove(cell);
                    floor.SetTerrain(cell, TerrainType.EmptyWell);
                    dungeon.AppendLog(runId, "生命之泉将你的水袋注满了。", new(AdventureAction.HistoryOnly));
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.WellUsed, cell, cell, hero.MaxDewCharges) { TriggeredWell = kind });
                    dungeon.TouchMutation(runId);
                    return true;
                }
                return false;

            case WellKind.Awareness:
            {
                var idTable = hero.Belongings.Identification;
                if (!IsIdentifyCandidate(item, idTable))
                    return false;

                item.Identified = true;
                item.CursedKnown = true;
                item.UsesLeftToId = item.AvailableUsesToId = 0f;
                if (item.Definition.Category == ItemCategory.Wand)
                    item.CurChargeKnown = true;
                if (item.Definition.UsesAppearanceTable)
                    hero.Belongings.MarkTypeIdentified(item.DefinitionId);

                floor.Wells.Remove(cell);
                floor.SetTerrain(cell, TerrainType.EmptyWell);
                var name = item.FormatDisplayNameZh(idTable, heroLevel: hero.Level);
                dungeon.AppendLog(runId, $"你的物品已被鉴定为：{name}。", new(AdventureAction.ScrollIdentifiedItem, name));
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, cell, cell, item.EffectiveLevel(hero.Level), "已鉴定") { TriggeredWell = kind });
                dungeon.TouchMutation(runId);
                return true;
            }

            default:
                return false;
        }
    }

    private void OpenHeapContents(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        GroundHeapState heap,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var cell = heap.Cell;
        floor.Heaps.Remove(cell);
        var heapName = GroundHeapCatalog.GetNameZh(heap.Kind);

        if (heap.Kind == GroundHeapKind.LostBackpack)
        {
            if (hero.WaterskinBag == heap) hero.WaterskinBag = null;
            foreach (var lost in heap.Items.OrderByDescending(i => i.Definition.Category == ItemCategory.Bag))
            {
                if (hero.Belongings.TryCollect(lost))
                {
                    if (lost.DefinitionId == ItemDefinitionId.ShatteredPot) MoveBees(floor, cell, -1, lost.Quantity);
                }
                else AddToGroundHeap(floor, lost, cell);
            }
            dungeon.AppendLog(runId, "你找回了遗失的背包。");
            return;
        }

        var anyCursed = false;
        foreach (var item in heap.Items)
        {
            if (item.Cursed) anyCursed = true;
            floor.Items.Add(GroundItemState.FromItemInstance(item, cell));
        }

        dungeon.AppendLog(runId, heap.Items.Count > 0
            ? $"你打开了 _{heapName}_，发现了其中的宝物！"
            : $"你翻查了 _{heapName}_，里面空无一物。",
            heap.Items.Count > 0 && heap.Kind == GroundHeapKind.Chest ? new(AdventureAction.HistoryOnly) : null);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, heap.Items.Count, $"开启 {heapName}")
            { OpenedHeap = heap.Kind });

        if (heap.Kind == GroundHeapKind.Tomb)
        {
            var spawned = SpawnWraithsAround(runId, dungeon, floor, hero, actors, simulation, cell, countLimit: 4, rng, feedback);
            if (spawned > 0)
                dungeon.AppendLog(runId, $"惊动墓碑唤醒了 _{spawned}_ 只 _怨灵_！");
        }
        else if (heap.Kind == GroundHeapKind.Skeleton && anyCursed)
        {
            var spawned = SpawnWraithsAround(runId, dungeon, floor, hero, actors, simulation, cell, countLimit: 1, rng, feedback);
            if (spawned > 0)
                dungeon.AppendLog(runId, "被诅咒的遗骸中升起了一只 _怨灵_！");
        }

        dungeon.TouchMutation(runId);
    }

    private int SpawnWraithsAround(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        int originCell,
        int countLimit,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var origin = floor.Size.CellToPoint(originCell);
        ReadOnlySpan<(int Dx, int Dy)> cardinals = [(0, -1), (0, 1), (-1, 0), (1, 0)];
        var spawned = 0;

        foreach (var (dx, dy) in cardinals)
        {
            if (spawned >= countLimit) break;
            var nx = origin.X + dx;
            var ny = origin.Y + dy;
            if (!floor.Size.ContainsPoint(nx, ny)) continue;
            var cand = floor.Size.PointToCell(nx, ny);
            if ((TerrainRules.GetBaseFlags(floor.Terrain[cand]) & TerrainFlags.Solid) != 0) continue;
            if (cand == hero.Cell || FindAliveMobAt(floor, cand) is not null) continue;

            var wraithId = actors.AllocateActorId(runId);
            var wraith = MobState.Create(wraithId, MobKind.Wraith, cand, floor.Depth);
            wraith.TargetCell = hero.Cell;
            wraith.SawHeroLastTurn = true;
            wraith.NextBuffTickTime = MathF.Floor(simulation.Now) + 1.0f;
            floor.Mobs[wraithId] = wraith;
            actors.RegisterActor(runId, wraithId, simulation.Now, delay: 2.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, originCell, cand, 0, "怨灵现身!"));
            spawned++;
        }

        return spawned;
    }

    private static bool[] BuildPiranhaWaterPassableMask(FloorRuntimeState floor, int heroCell, int selfCell, int goalCell)
    {
        var mask = new bool[floor.Size.Length];
        for (var i = 0; i < mask.Length; i++)
        {
            mask[i] = floor.Terrain[i] == TerrainType.Water;
        }
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && mob.Cell != selfCell)
                mask[mob.Cell] = false;
        }
        mask[selfCell] = true;
        if (floor.Size.ContainsCell(goalCell) && (goalCell == heroCell || floor.Terrain[goalCell] == TerrainType.Water))
            mask[goalCell] = true;
        return mask;
    }
}
