/*
 * Shattered Pixel Dungeon 4.0.3, items/bombs, items, actors/mobs/Bee and actors/hero/Hero,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */

using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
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
    private static void CompleteSacrifice(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, GroundItemSpec prize)
    {
        PlaceLooseItem(floor, prize.CreateInstance(dungeon.AllocateItemId(runId)), prize.Cell);
        floor.SacrificeRemaining = 0;
        floor.SacrificePrize = null;
        floor.SacrificeMarks = null;
        dungeon.AppendLog(runId, "火焰骤然升腾，继而消散，并留下一份奖励！", new(AdventureAction.SacrificeReward));
    }

    private static void FatalDamage(RunId runId, DungeonModel dungeon, string cause, int source,
        List<DungeonFeedbackEvent> feedback, bool starved = false, BuffKind? fatalBuff = null,
        AdventureMessage? fatalMessage = null)
    {
        var hero = dungeon.Hero!;
        if (hero.IsAlive || dungeon.IsGameOver) return;
        var bag = hero.Belongings;
        var blessed = bag.FindFirstInBackpackByDefinition(BlessedAnkh);
        // Hero.die 只在彻底阵亡或普通十字架选物前解除祭品标记。祝福十字架直接回血。
        var floor = dungeon.CurrentFloor;
        if (blessed == null && floor.SacrificePrize is { } altar &&
            floor.SacrificeMarks?.Contains(hero.ActorId) == true && floor.Size.ChebyshevDistance(altar.Cell, hero.Cell) <= 1)
        {
            hero.Milestones = hero.Milestones.Award(PlayerBadges.Sacrificed);
            CompleteSacrifice(runId, dungeon, floor, altar);
            feedback.Add(new(DungeonFeedbackKind.Sacrifice, hero.Cell, altar.Cell));
        }
        if (blessed == null && bag.FindFirstInBackpackByDefinition(Ankh) == null)
        {
            dungeon.MarkGameOver(runId, cause);
            if (starved) hero.Milestones = hero.Milestones.Award(PlayerBadges.Starved);
            var death = starved ? new AdventureMessage(AdventureAction.Starved)
                : fatalBuff is { } kind ? new AdventureMessage(AdventureAction.BuffDeath, BuffRules.ToBuffKindId(kind)) : fatalMessage;
            dungeon.AppendLog(runId, $"_{cause}_", death);
            feedback.Add(new(DungeonFeedbackKind.HeroDied, source, hero.Cell, 0, "阵亡"));
            return;
        }
        hero.PendingPotion = null;
        hero.PendingScroll = null;
        if (blessed != null)
        {
            bag.TryConsumeOneFromBackpack(blessed.ItemId, out _);
            hero.Hp = Math.Max(1, hero.MaxHp / 4);
            BuffRules.CureByHealingPotion(hero.Buffs);
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Invulnerability, 3);
            dungeon.AppendLog(runId, "受祝福的十字架让你原地复活了！", new(AdventureAction.Revive));
            feedback.Add(new(DungeonFeedbackKind.HeroRevived, hero.Cell, hero.Cell, hero.Hp));
            return;
        }
        // 在可保存的输入边界等待选取，期间只允许确认复活。
        hero.Hp = 1;
        hero.PendingResurrection = true;
        dungeon.AppendLog(runId, "十字架正在生效，请选择至多两件保留的物品。", new(AdventureAction.Ankh));
    }

    // 复用已有五层生成器，只恢复场地和角色。地面财物沿用旧实例，不能重复生成鼠王金币。
    private static FloorRuntimeState ResetSealedArena(DungeonModel dungeon, FloorRuntimeState previous,
        ActorModel actors, SimulationModel simulation, RandomModel random, IRandomStream rng)
    {
        var prior = dungeon.TryGetFloor(4, out var above) ? above.Generation : null;
        var data = SewerFloorGenerator.GenerateNext(random.RootSeed!.Value, 5, prior);
        var (arena, _, _) = BuildFloorRuntimeState(data with { GroundItems = [] }, simulation.Now,
            dungeon.NextItemId, actors.NextActorIdValue);
        var cells = LandingCells(arena);
        var preserved = previous.Items.Select(item => item.ToItemInstance())
            .Concat(previous.Mobs.Values.SelectMany(m => m.StuckMissiles))
            .Concat(previous.ReturningBoomerangs.Select(b => b.Item));
        foreach (var item in preserved)
            AddToGroundHeap(arena, item, cells[rng.NextInt(cells.Count)]);
        foreach (var pack in previous.Heaps.Values.Where(h => h.Kind == GroundHeapKind.LostBackpack))
        {
            int cell = cells[rng.NextInt(cells.Count)];
            cells.Remove(cell);
            var restored = new GroundHeapState { Cell = cell, Kind = pack.Kind };
            restored.Items.AddRange(pack.Items);
            if (dungeon.Hero is { } current && current.WaterskinBag == pack) current.WaterskinBag = restored;
            arena.Heaps.Add(cell, restored);
        }
        return arena;
    }

    private (bool, float, bool, string?, string?) ResolveResurrection(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation, RandomModel random,
        HeroIntent intent, IRandomStream rng)
    {
        var bag = hero.Belongings;
        int first = intent.ItemId, second = intent.TargetItemId;
        bool Valid(int id) => id == HeroIntent.WaterskinQuickSlotItemId ? hero.HasWaterskin :
            id == 0 || bag.FindOwnedAnywhere(id) is { } item
            && ConsumableRules.CanKeep(item.Definition);
        if (!hero.PendingResurrection || intent.Kind != HeroIntentKind.Resurrect
            || first != 0 && first == second || !Valid(first) || !Valid(second)
            || bag.FindFirstInBackpackByDefinition(Ankh) is not { } ankh)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请选择至多两件不同的物品，不能保留十字架或容器。");

        bool sealedFloor = floor.IsBossFloor && floor.IsLocked && floor.Depth == 5;
        if (sealedFloor) floor = ResetSealedArena(dungeon, floor, actors, simulation, random, rng);
        int deathCell = sealedFloor ? floor.EntranceCell : hero.Cell;
        var passable = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: false);
        passable[deathCell] = true;
        var distances = _pathfinder.BuildDistanceMap(floor.Size, deathCell, passable, limit: floor.Size.Length);
        var cells = Enumerable.Range(0, distances.Length).Where(n => distances[n] < floor.Size.Length
            && floor.Size.IsInteriorCell(n) && !floor.Traps.ContainsKey(n) && !floor.Heaps.ContainsKey(n)
            && !floor.Plants.ContainsKey(n) && FindAliveMobAt(floor, n) == null && floor.Terrain[n] != TerrainType.Chasm)
            .OrderByDescending(n => distances[n]).ToArray();
        int drop = floor.Heaps.ContainsKey(deathCell) || floor.Terrain[deathCell] == TerrainType.Chasm
            ? cells.LastOrDefault(deathCell) : deathCell;
        if (sealedFloor && cells.Length > 1) drop = cells[rng.IntRange(cells.Length / 2, cells.Length - 1)];
        if (floor.Heaps.ContainsKey(drop))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "附近没有放置背包的空间。");
        int destination = cells.Length == 0 ? deathCell : cells[rng.NextInt(Math.Max(1, cells.Length / 5))];
        bag.TryConsumeOneFromBackpack(ankh.ItemId, out _);
        var heap = new GroundHeapState { Cell = drop, Kind = GroundHeapKind.LostBackpack };
        bag.LeaveBackpack(heap, first, second, floor.FloorId is { Branch: 1, Depth: >= 11 and <= 14 });
        foreach (var item in heap.Items.Where(i => i.DefinitionId == ShatteredPot))
            MoveBees(floor, -1, drop, item.Quantity);
        if (hero.HasWaterskin && first != HeroIntent.WaterskinQuickSlotItemId && second != HeroIntent.WaterskinQuickSlotItemId)
            hero.WaterskinBag ??= heap;
        floor.Heaps.Add(drop, heap);
        hero.PendingResurrection = false;
        hero.Buffs.Clear();
        hero.DeferredDamage = hero.RootArmor = 0;
        hero.DeferredAt = 0;
        hero.Warrior = hero.Warrior with { Shield = 0, InitialShield = 0, Barrier = 0, Decay = 0, ExternalBarrier = false };
        // 普通复活重建 Hunger 和 Regeneration，浆果的 SeedCounter 跨复活保留。
        hero.Hunger.Level = hero.Hunger.PartialDamage = hero.Hunger.PartialRegen = 0;
        if (heap.Items.Any(i => i.DefinitionId == RingMight) || WandAndRingRules.HasEquippedRing(bag, RingMight))
            hero.UpdateMaxHpForRingsAndLevel(false);
        hero.Hp = hero.MaxHp;
        hero.Cell = destination;
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Invisibility, 3);
        var blank = new bool[floor.Size.Length];
        floor.Visibility.RestoreState(blank, blank, blank);
        if (sealedFloor)
        {
            dungeon.StoreFloor(runId, floor);
            RebuildActorScheduleForCurrentFloor(runId, simulation, actors, dungeon);
        }
        dungeon.AppendLog(runId, sealedFloor ? "你在重置的竞技场复活了。背包遗落在本层。"
            : "你在本层复活了。回到倒下的位置找回背包。", new(AdventureAction.Resurrected,
                Amount: floor.Depth, Extra: (int)(floor.Generation?.Feeling ?? SewerFeeling.Normal)));
        dungeon.TouchMutation(runId);
        return (true, 0, false, null, null);
    }
}
