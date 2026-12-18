/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/plants/*.java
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
    private static bool CanPlantAtCell(FloorRuntimeState floor, int cell)
    {
        if (!floor.Size.ContainsCell(cell))
            return false;
        var terrain = floor.Terrain[cell];
        if (terrain is TerrainType.Water or TerrainType.Chasm or TerrainType.Entrance or TerrainType.EntranceSp
            or TerrainType.Exit or TerrainType.LockedExit or TerrainType.UnlockedExit
            or TerrainType.Well or TerrainType.EmptyWell or TerrainType.Trap or TerrainType.SecretTrap or TerrainType.InactiveTrap)
            return false;
        return (TerrainRules.GetBaseFlags(terrain) & TerrainFlags.Passable) != 0;
    }

    private void PlantOrTriggerSeed(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        ItemInstance seedItem,
        PlantKind kind,
        int cell,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!CanPlantAtCell(floor, cell))
        {
            AddToGroundHeap(floor, seedItem, cell);
            dungeon.AppendLog(runId, $"_{seedItem.Definition.NameZh}_ 落在无法生根的地面上。");
            return;
        }

        floor.Plants[cell] = new PlantRuntimeState { Cell = cell, Kind = kind };
        dungeon.AppendLog(runId, $"你在前方种下了一株 _{PlantCatalog.GetNameZh(kind)}_。");

        // 若落点已有生物（英雄或怪物），立即触发植物效果（对应原版 Plant.Seed.onThrow）。
        if (hero.Cell == cell || FindAliveMobAt(floor, cell) is not null)
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
    }

    private bool TryTriggerPlantAtCell(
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
        if (!floor.Plants.Remove(cell, out var plant))
            return false;

        if (floor.Terrain[cell] is TerrainType.HighGrass or TerrainType.Grass)
            floor.SetTerrain(cell, TerrainType.FurrowedGrass);
        return ActivatePlant(runId, dungeon, floor, hero, actors, simulation, cell, plant.Kind, rng, feedback);
    }

    private bool ActivatePlant(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, int cell, PlantKind kind, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var plantName = PlantCatalog.GetNameZh(kind);
        var heroOnCell = hero.IsAlive && hero.Cell == cell;
        var mobOnCell = FindAliveMobAt(floor, cell);
        if (mobOnCell is not null && mobOnCell.IsHiddenMimic)
            RevealHiddenMimic(runId, dungeon, floor, hero, mobOnCell, feedback);

        switch (kind)
        {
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
                    if (hero.Cell == n && hero.IsAlive)
                    {
                        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Burning);
                        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Chill, 6f);
                        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Frost, 4f);
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 4, "冰冻!"));
                    }
                    var m = FindAliveMobAt(floor, n);
                    if (m is not null)
                    {
                        if (m.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, m, feedback);
                        BuffRules.RemoveBuff(m.Buffs, BuffKind.Burning);
                        BuffRules.ApplyDurationBuff(m.Buffs, BuffKind.Chill, 8f);
                        BuffRules.ApplyDurationBuff(m.Buffs, BuffKind.Frost, 6f);
                        if (m.AiState == MobAiState.Sleeping) m.AiState = MobAiState.Hunting;
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, m.Cell, 6, "冰冻!"));
                    }
                }
                dungeon.AppendLog(runId, $"_{plantName}_ 爆裂出刺骨寒霜，冰封了周围区域！");
                break;
            }

            case PlantKind.Sungrass:
                if (heroOnCell)
                {
                    var healTotal = hero.MaxHp;
                    BuffRules.ApplyHealing(hero.Buffs, healTotal, percentPerTick: 0.05f, flatPerTick: 1);
                    dungeon.AppendLog(runId, $"你踩碎 _{plantName}_，柔和的草药生机涌入体内（总计回复约 _{healTotal}_ HP）！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, healTotal, "草药回血"));
                }
                else if (mobOnCell is not null)
                {
                    var heal = Math.Max(4, mobOnCell.MaxHp / 4);
                    mobOnCell.Hp = Math.Min(mobOnCell.MaxHp, mobOnCell.Hp + heal);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobHealed, cell, mobOnCell.Cell, heal, $"+{heal}"));
                }
                break;

            case PlantKind.Sorrowmoss:
            {
                var poison = 5 + floor.Depth;
                if (heroOnCell)
                {
                    BuffRules.ApplyPoison(hero.Buffs, poison);
                    dungeon.AppendLog(runId, $"_{plantName}_ 释放出剧毒孢子，你中毒了！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, poison, "中毒!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyPoison(mobOnCell.Buffs, poison);
                    if (mobOnCell.AiState == MobAiState.Sleeping) mobOnCell.AiState = MobAiState.Hunting;
                    dungeon.AppendLog(runId, $"_{mobOnCell.NameZh}_ 踩中 _{plantName}_ 陷入了剧毒！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, mobOnCell.Cell, poison, "中毒!"));
                }
                break;
            }

            case PlantKind.Blindweed:
                if (heroOnCell)
                {
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, 8f);
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Chill, 6f);
                    dungeon.AppendLog(runId, $"_{plantName}_ 爆出刺眼强光，你暂时失明并行动迟缓！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 8, "致盲!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Blindness, 10f);
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Chill, 8f);
                    if (mobOnCell.AiState == MobAiState.Hunting) mobOnCell.AiState = MobAiState.Wandering;
                    dungeon.AppendLog(runId, $"_{mobOnCell.NameZh}_ 被 _{plantName}_ 致盲并陷入迟缓！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, mobOnCell.Cell, 10, "致盲!"));
                }
                break;

            case PlantKind.Stormvine:
                if (heroOnCell)
                {
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, 4f);
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, 6f);
                    dungeon.AppendLog(runId, $"_{plantName}_ 卷起静电风暴，你一阵天旋地转！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 4, "眩晕!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Paralysis, 6f);
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Blindness, 8f);
                    dungeon.AppendLog(runId, $"_{mobOnCell.NameZh}_ 陷入 _{plantName}_ 的风暴眩晕！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, mobOnCell.Cell, 6, "眩晕!"));
                }
                break;

            case PlantKind.Swiftthistle:
                if (heroOnCell)
                {
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Haste, 5f);
                    dungeon.AppendLog(runId, $"_{plantName}_ 触发时间气泡，你获得了短暂极速！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 5, "时间加速!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Haste, 4f);
                }
                break;

            case PlantKind.Fadeleaf:
                if (heroOnCell)
                {
                    var dest = FindRandomTeleportDestination(floor, hero.Cell, rng);
                    if (dest >= 0)
                    {
                        var oldCell = hero.Cell;
                        hero.Cell = dest;
                        dungeon.AppendLog(runId, $"_{plantName}_ 闪耀微光，你将身影瞬间传送至本层他处！");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroTeleported, oldCell, dest, 0, "消逝传送!"));
                    }
                }
                else if (mobOnCell is not null && !mobOnCell.IsBoss)
                {
                    var dest = FindRandomTeleportDestination(floor, mobOnCell.Cell, rng);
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
                if (heroOnCell)
                {
                    var cleared = ClearNegativeBuffs(hero.Buffs);
                    dungeon.AppendLog(runId, cleared > 0
                        ? $"_{plantName}_ 的魔力清除了你身上全部 _{cleared}_ 项负面状态！"
                        : $"你踩过 _{plantName}_，一阵清凉魔力拂过全身。");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, cell, hero.Cell, cleared, "魔皇净化"));
                }
                else if (mobOnCell is not null)
                {
                    ClearNegativeBuffs(mobOnCell.Buffs);
                }
                break;

            case PlantKind.Earthroot:
                if (heroOnCell)
                {
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Bless, 15f);
                    var shieldHeal = Math.Max(3, hero.MaxHp / 5);
                    hero.Hp = Math.Min(hero.MaxHp, hero.Hp + shieldHeal);
                    dungeon.AppendLog(runId, $"_{plantName}_ 根须缠绕护体，为你恢复 _{shieldHeal}_ 生命并施加祝福护佑！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, cell, hero.Cell, shieldHeal, $"+{shieldHeal}"));
                }
                break;

            case PlantKind.Starflower:
                if (heroOnCell)
                {
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Bless, 30f);
                    dungeon.AppendLog(runId, $"_{plantName}_ 洒下璀璨星辉，赋予你 30 回合祝福！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 30, "星辉祝福!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyDurationBuff(mobOnCell.Buffs, BuffKind.Bless, 30f);
                }
                if (rng.NextInt(5) == 0)
                {
                    floor.Items.Add(new GroundItemState
                    {
                        ItemId = dungeon.AllocateItemId(runId),
                        Kind = GroundItemKind.Equipment,
                        DefinitionId = ItemDefinitionId.SeedStarflower,
                        Quantity = 1,
                        Identified = true,
                        Cell = cell
                    });
                }
                break;

            case PlantKind.Rotberry:
                if (heroOnCell)
                {
                    BuffRules.ApplyPoison(hero.Buffs, 6 + floor.Depth);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 6 + floor.Depth, "腐毒!"));
                }
                else if (mobOnCell is not null)
                {
                    BuffRules.ApplyPoison(mobOnCell.Buffs, 6 + floor.Depth);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, mobOnCell.Cell, 6 + floor.Depth, "腐毒!"));
                }
                // 腐莓触发后必返还腐莓种子（与原版 Rotberry.activate 一致）。
                floor.Items.Add(new GroundItemState
                {
                    ItemId = dungeon.AllocateItemId(runId),
                    Kind = GroundItemKind.Equipment,
                    DefinitionId = ItemDefinitionId.SeedRotberry,
                    Quantity = 1,
                    Identified = true,
                    Cell = cell
                });
                dungeon.AppendLog(runId, $"_{plantName}_ 散出腐败毒雾并留下一枚 _腐莓种子_！");
                break;
        }

        dungeon.TouchMutation(runId);
        return true;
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
        int radius)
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

            if (hero.IsAlive && hero.Cell == n && ArmorGlyphEffects.TryIgnite(hero, rng))
            {
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, hero.Cell, 8, "着火!"));
            }
            var m = FindAliveMobAt(floor, n);
            if (m is not null && m.Kind != MobKind.Piranha && m.Kind != MobKind.RatKing)
            {
                if (m.IsHiddenMimic) RevealHiddenMimic(runId, dungeon, floor, hero, m, feedback);
                if (m.IsPassiveNpc)
                {
                    m.IsPassiveNpc = false;
                    m.AiState = MobAiState.Hunting;
                    m.TargetCell = hero.Cell;
                }
                BuffRules.ApplyDurationBuff(m.Buffs, BuffKind.Burning, 8f);
                if (m.AiState == MobAiState.Sleeping) m.AiState = MobAiState.Hunting;
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, cell, m.Cell, 8, "着火!"));
            }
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

    private static int FindRandomTeleportDestination(FloorRuntimeState floor, int excludeCell, IRandomStream rng)
    {
        var candidates = new List<int>();
        for (var i = 0; i < floor.Size.Length; i++)
        {
            if (i == excludeCell) continue;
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
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Invisibility))
            return;

        var rawDmg = 2 + 2 * Math.Max(1, floor.Depth);
        var dr = hero.ArmorDrMax > hero.ArmorDrMin
            ? rng.NormalIntRange(hero.ArmorDrMin, hero.ArmorDrMax)
            : hero.ArmorDrMin;
        int push = 0;
        rawDmg = ArmorGlyphEffects.OnHit(rng, hero, mimic,
            new AttackRoll(mimic.AttackSkill, rawDmg, rawDmg, CombatMultiplier(mimic.Buffs)), HeroDefense(hero),
            rawDmg, floor.Depth, floor.Size.AreAdjacent(hero.Cell, mimic.Cell) ? power => push = power : null,
            id => TriggerArmorCurse(id, runId, dungeon, floor, hero, mimic, actors, simulation, rng, feedback));
        var finalDmg = ArmorGlyphEffects.Defer(hero, Math.Max(0, rawDmg - dr), simulation.Now);
        finalDmg = WarriorRules.Absorb(hero, finalDmg);
        hero.Hp = Math.Max(0, hero.Hp - finalDmg);
        dungeon.AppendLog(runId, $"_拟态怪_ 突然张开血盆大口突袭了你，造成 _{finalDmg}_ 点伤害！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackHit, mimic.Cell, hero.Cell, finalDmg, $"偷袭 -{finalDmg}"));

        if (push > 0 && hero.IsAlive)
            RepelAttacker(runId, dungeon, floor, hero, mimic, actors, simulation, push, rng, feedback);
        else if (!hero.IsAlive)
        {
            var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被拟态怪突袭杀死了。";
            dungeon.MarkGameOver(runId, cause);
            dungeon.AppendLog(runId, $"_{cause}_");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, mimic.Cell, hero.Cell, 0, "阵亡"));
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
            dungeon.AppendLog(runId, "你用本层的 _金钥匙_ 解开了金宝箱的锁。");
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
            dungeon.AppendLog(runId, "你用本层的 _水晶钥匙_ 开启了水晶宝箱。");
        }

        OpenHeapContents(runId, dungeon, floor, hero, actors, simulation, heap, rng, feedback);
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
                var healed = Math.Max(0, hero.MaxHp - hero.Hp);
                hero.Hp = hero.MaxHp;
                hero.Hunger.Level = 0f;
                var clearedBuffs = ClearNegativeBuffs(hero.Buffs);
                var uncursed = 0;
                foreach (var eq in new[] { hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedRing1, hero.EquippedRing2 })
                {
                    if (eq is null) continue;
                    if (EquipmentRules.Cleanse(eq))
                    {
                        uncursed++;
                    }
                    eq.CursedKnown = true;
                }
                hero.UpdateMaxHpForRingsAndLevel(boostHp: false);
                hero.Hp = hero.MaxHp;
                dungeon.AppendLog(runId, "_治疗之井_ 的甘泉洗涤全身：生命全满、饱食恢复，并清除了异常状态与穿戴装备的诅咒！");
                feedback.Add(new DungeonFeedbackEvent(
                    DungeonFeedbackKind.HeroHealed,
                    cell,
                    cell,
                    Math.Max(1, healed),
                    uncursed > 0 || clearedBuffs > 0 ? "全面净化!" : "生命全满!"));
                break;
            }

            case WellKind.Awareness:
            {
                foreach (var eq in new[] { hero.EquippedWeapon, hero.EquippedArmor, hero.EquippedRing1, hero.EquippedRing2 })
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
                    floor.Visibility.MarkMapped(i);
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
                dungeon.AppendLog(runId, "_洞察之井_ 的灵泉令你豁然开朗：穿戴装备全部鉴定、背包诅咒明晰，整层地形与暗门尽收眼底！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, cell, cell, secrets, "洞察全图!"));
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
                if (EquipmentRules.Cleanse(item))
                {
                    item.CursedKnown = true;
                    floor.Wells.Remove(cell);
                    floor.SetTerrain(cell, TerrainType.EmptyWell);
                    dungeon.AppendLog(runId, $"_治疗之井_ 净化了 _{item.FormatDisplayNameZh(hero.Belongings.Identification)}_ 上的邪恶诅咒！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, cell, cell, 0, "诅咒净化!"));
                    dungeon.TouchMutation(runId);
                    return true;
                }
                if (item.DefinitionId == ItemDefinitionId.Dewdrop && hero.DewCharges < hero.MaxDewCharges)
                {
                    hero.DewCharges = hero.MaxDewCharges;
                    floor.Wells.Remove(cell);
                    floor.SetTerrain(cell, TerrainType.EmptyWell);
                    dungeon.AppendLog(runId, "_治疗之井_ 溢出甘泉，将你的水袋注满了！");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, cell, cell, hero.MaxDewCharges, "水袋注满!"));
                    dungeon.TouchMutation(runId);
                    return true;
                }
                return false;

            case WellKind.Awareness:
            {
                var idTable = hero.Belongings.Identification;
                var needsId = !item.Identified
                              || !item.CursedKnown
                              || (item.Definition.UsesAppearanceTable && !idTable.IsTypeIdentified(item.DefinitionId));
                if (!needsId)
                    return false;

                item.Identified = true;
                item.CursedKnown = true;
                item.UsesLeftToId = 0f;
                if (item.Definition.Category == ItemCategory.Wand)
                    item.CurChargeKnown = true;
                if (item.Definition.UsesAppearanceTable)
                    hero.Belongings.MarkTypeIdentified(item.DefinitionId);

                floor.Wells.Remove(cell);
                floor.SetTerrain(cell, TerrainType.EmptyWell);
                dungeon.AppendLog(runId, $"_洞察之井_ 揭示了 _{item.FormatDisplayNameZh(idTable)}_ 的真实属性！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, cell, cell, item.EffectiveLevel(hero.Level), "已鉴定"));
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

        var anyCursed = false;
        foreach (var item in heap.Items)
        {
            if (item.Cursed) anyCursed = true;
            floor.Items.Add(GroundItemState.FromItemInstance(item, cell));
        }

        dungeon.AppendLog(runId, heap.Items.Count > 0
            ? $"你打开了 _{heapName}_，发现了其中的宝物！"
            : $"你翻查了 _{heapName}_，里面空无一物。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, heap.Items.Count, $"开启 {heapName}"));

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

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ConsumeMysteryMeat(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int itemId,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
        hero.JustMovedThroughDoor = false;
        BuffRules.AffectHunger(hero.Hunger, HeroHungerState.RationEnergy * 0.5f, hero.MaxHp);

        switch (rng.NextInt(5))
        {
            case 0:
                if (!ArmorGlyphEffects.TryIgnite(hero, rng, 6f)) break;
                dungeon.AppendLog(runId, "你吃下 _神秘生肉_——好辣！全身燃起了火焰！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 6, "着火!"));
                break;
            case 1:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, 4f);
                dungeon.AppendLog(runId, "你吃下 _神秘生肉_——四肢一阵发麻！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 4, "麻痹!"));
                break;
            case 2:
                BuffRules.ApplyPoison(hero.Buffs, 4);
                dungeon.AppendLog(runId, "你吃下 _神秘生肉_——感觉不太妙，你中毒了！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 4, "中毒!"));
                break;
            case 3:
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Chill, 8f);
                dungeon.AppendLog(runId, "你吃下 _神秘生肉_——冰冷刺骨，行动变慢了。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 8, "寒冷!"));
                break;
            default:
                dungeon.AppendLog(runId, "你吃下 _神秘生肉_，味道古怪但暂时顶饱了。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, hero.Cell, hero.Cell, 0, "饱食恢复"));
                break;
        }

        dungeon.TouchMutation(runId);
        return (true, WarriorRules.Eat(hero), false, null, null);
    }
}
