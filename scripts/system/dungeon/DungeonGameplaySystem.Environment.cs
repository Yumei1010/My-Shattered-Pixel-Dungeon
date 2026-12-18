/*
 * Fall rules adapted from Shattered Pixel Dungeon, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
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

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 普通地面堆才受火冻影响。未开的箱、墓和遗骸内容由 floor.Heaps 另行持有。
    private static void BurnGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell, IRandomStream rng)
    {
        if (floor.Terrain[cell] == TerrainType.Water) return;
        WitherPlant(runId, dungeon, floor, cell, rng);
        foreach (var item in floor.Items.Where(i => i.Cell == cell).ToArray())
        {
            if (item.DefinitionId is ItemDefinitionId.MysteryMeat or ItemDefinitionId.FrozenCarpaccio)
                ReplaceMeat(runId, dungeon, floor, item, ItemDefinitionId.ChargrilledMeat);
            else if (item.DefinitionId == ItemDefinitionId.Dewdrop ||
                ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Scroll && item.DefinitionId != ItemDefinitionId.ScrollUpgrade)
                floor.Items.Remove(item);
        }
    }

    // 冰冠花首次冻结英雄时，只有主背包中的普通药瓶与生肉参与抽样。
    private void FreezeBackpackItem(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var candidates = bag.Backpack.Where(i => i.ContainerId == 0 && (i.DefinitionId == ItemDefinitionId.MysteryMeat
            || i.Definition.Category == ItemCategory.Potion && i.DefinitionId != ItemDefinitionId.PotionStrength)).ToArray();
        if (candidates.Length == 0) return;
        var item = candidates[rng.NextInt(candidates.Length)];
        if (!bag.TryConsumeOneFromBackpack(item.ItemId, out _))
            throw new InvalidOperationException("Frozen item is missing from the backpack.");
        if (item.DefinitionId == ItemDefinitionId.MysteryMeat)
        {
            var meat = ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.FrozenCarpaccio, 1, 0, true, false);
            if (!bag.TryCollect(meat)) PlaceLooseItem(floor, meat, hero.Cell);
        }
        else ShatterPotionAtCell(runId, dungeon, floor, hero, item.DefinitionId, hero.Cell, rng, feedback);
    }

    private static void ReplaceMeat(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, GroundItemState original, string product)
    {
        var cooked = ItemInstance.Create(dungeon.AllocateItemId(runId), product, original.Quantity, 0, true, false);
        floor.Items.Remove(original);
        AddToGroundHeap(floor, cooked, original.Cell);
    }

    // 每堆药瓶先离开地面，再入队一次。相邻冰霜药剂互相覆盖时也不会重复碎裂。
    private static void FreezeGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, int cell,
        Queue<(string Id, int Cell)> chain)
    {
        foreach (var item in floor.Items.Where(i => i.Cell == cell).ToArray())
        {
            if (item.DefinitionId == ItemDefinitionId.MysteryMeat)
                ReplaceMeat(runId, dungeon, floor, item, ItemDefinitionId.FrozenCarpaccio);
            else if (item.DefinitionId != ItemDefinitionId.PotionStrength && ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Potion)
            {
                floor.Items.Remove(item);
                chain.Enqueue((item.DefinitionId, cell));
            }
        }
    }

    private void FreezeGroundItems(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        int cell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Items.Any(i => i.Cell == cell)) return;
        var chain = new Queue<(string Id, int Cell)>();
        FreezeGroundItems(runId, dungeon, floor, cell, chain);
        ResolveBrokenPotions(runId, dungeon, floor, hero, rng, feedback, chain);
    }

    private static bool IsFalling(FloorRuntimeState floor, HeroState hero) =>
        floor.Terrain[hero.Cell] == TerrainType.Chasm && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation);

    private static void PlaceLooseItem(FloorRuntimeState floor, ItemInstance item, int cell)
    {
        if (floor.Terrain[cell] == TerrainType.Chasm && floor.Depth < 5)
            floor.FallingItems.Add(GroundItemState.FromItemInstance(item, cell));
        else
            AddToGroundHeap(floor, item, cell);
    }

    private static void AddToGroundHeap(FloorRuntimeState floor, ItemInstance item, int cell)
    {
        if (item.Definition.Stackable)
        {
            var stack = floor.Items.FirstOrDefault(i => i.Cell == cell && i.DefinitionId == item.DefinitionId &&
                i.Quantity <= int.MaxValue - item.Quantity && i.ToItemInstance().CanStackWith(item));
            if (stack != null)
            {
                var merged = stack.ToItemInstance();
                merged.MergeStack(item);
                stack.Quantity = merged.Quantity;
                stack.Durability = merged.Durability;
                stack.Modifier = merged.Modifier;
                stack.Bonuses = merged.Bonuses;
                stack.Cursed = merged.Cursed;
                stack.CopyKnowledge(merged);
                return;
            }
        }
        floor.Items.Add(GroundItemState.FromItemInstance(item, cell));
    }

    private static void CleanseInWater(FloorRuntimeState floor, HeroState hero)
    {
        if (floor.Terrain[hero.Cell] != TerrainType.Water) return;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Burning);
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Ooze);
    }

    private void PressGround(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, int cell,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        CleanseInWater(floor, hero);
        TryTriggerWellForHero(runId, dungeon, floor, hero, cell, feedback);
        TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
        if (hero.IsAlive)
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, cell, rng, feedback);
    }

    private static List<int> LandingCells(FloorRuntimeState floor)
    {
        var occupied = BuildOccupiedMobMask(floor);
        var flags = floor.GetCachedFlags();
        var cells = new List<int>();
        for (int cell = 0; cell < flags.Length; cell++)
        {
            if (floor.Size.IsInteriorCell(cell) && cell != floor.EntranceCell && cell != floor.ExitCell
                && (flags[cell] & (TerrainFlags.Passable | TerrainFlags.Solid)) == TerrainFlags.Passable
                && !occupied[cell]
                && !floor.Traps.ContainsKey(cell) && !floor.Plants.ContainsKey(cell)
                && !floor.Heaps.ContainsKey(cell))
                cells.Add(cell);
        }
        return cells;
    }

    private static int PickLanding(FloorRuntimeState floor, List<int> cells, DungeonRoom? pit, IRandomStream rng)
    {
        if (pit is { } room)
        {
            var interior = cells.FindAll(cell =>
            {
                var p = floor.Size.CellToPoint(cell);
                return room.ContainsInterior(p.X, p.Y);
            });
            if (interior.Count > 0) cells = interior;
        }
        return cells[rng.NextInt(cells.Count)];
    }

    private static void ApplyFall(RunId runId, DungeonModel dungeon, HeroState hero,
        SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        CleanseInWater(dungeon.CurrentFloor, hero);
        var bleed = MathF.Round(hero.MaxHp / (6f + 6f * hero.Hp / hero.MaxHp), MidpointRounding.AwayFromZero);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Cripple, 10f);
        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Bleeding, bleed);
        var half = hero.Hp / 2;
        var damage = WarriorRules.Absorb(hero, rng.NormalIntRange(half, Math.Max(half, hero.MaxHp / 4)));
        hero.Hp = Math.Max(0, hero.Hp - damage);
        dungeon.AppendLog(runId, $"你坠入了下水道第 {dungeon.CurrentDepth} 层，受到 {damage} 点伤害。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, damage, $"坠落 -{damage}"));
        if (hero.IsAlive) return;
        dungeon.MarkGameOver(runId, "你在坠落中丧生。");
        simulation.MarkTerminated(runId, SimulationPhase.Stopped);
    }
}
