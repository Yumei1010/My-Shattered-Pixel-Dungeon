/*
 * Shattered Pixel Dungeon 4.0.3, items/bombs, items, actors/mobs/Bee and actors/hero/Hero,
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
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static ItemInstance? DetachForGround(RunId runId, DungeonModel dungeon, HeroState hero,
        int itemId, int quantity, bool throwing)
    {
        if (hero.Belongings.FindInBackpack(itemId) is { Definition.Category: ItemCategory.Bag } bag)
        {
            if (quantity != 1) return null;
            var dropped = hero.Belongings.DetachBag(bag);
            if (bag.DefinitionId == PotionBandolier && hero.HasWaterskin &&
                (dropped.BagContents?.Length ?? 0) < HeroBelongingsState.BagCapacity)
                DetachWaterskin(hero, bag.ItemId);
            return dropped;
        }
        if (itemId != HeroIntent.WaterskinQuickSlotItemId)
        {
            return hero.Belongings.TryDetachForGround(itemId, quantity, () => dungeon.AllocateItemId(runId),
                out var detached, keepPlaceholder: throwing) ? detached : null;
        }
        if (!hero.HasWaterskin || quantity != 1) return null;
        DetachWaterskin(hero, dungeon.AllocateItemId(runId));
        return new ItemInstance { ItemId = hero.DroppedWaterskinId, DefinitionId = Waterskin, CursedKnown = true };
    }

    private static void DetachWaterskin(HeroState hero, int holderId)
    {
        var slots = hero.Belongings.QuickSlots;
        for (int i = 0; i < slots.Slots.Count; i++)
            if (slots.GetSlot(i).Kind == QuickSlotBindingKind.Waterskin) slots.ClearSlot(i);
        hero.DroppedWaterskinId = holderId;
    }

    private (bool, float, bool, string?, string?) UseUtility(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, SimulationModel simulation, ItemInstance item, HeroIntent intent, IRandomStream rng)
    {
        if (intent.TargetItemId != 0 || intent.TargetCell != -1)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "该动作无需指定目标。");
        float time = 1;
        switch (item.DefinitionId)
        {
            case Ankh:
                if (!hero.HasWaterskin || hero.DewCharges < hero.MaxDewCharges)
                    return (false, 0, false, RunReasonCodes.InvalidTarget, "祝福十字架需要装满水袋。");
                hero.DewCharges = 0;
                item.DefinitionId = BlessedAnkh;
                dungeon.AppendLog(runId, "你用全部露水祝福了十字架。");
                break;
            case Torch:
                hero.Belongings.TryConsumeOneFromBackpack(item.ItemId, out _);
                BuffRules.AffectDuration(hero.Buffs, BuffKind.Light, 250);
                dungeon.AppendLog(runId, "你点燃了一支火把。");
                break;
            case Honeypot:
                if (!hero.Belongings.TryDetachForGround(item.ItemId, 1, () => dungeon.AllocateItemId(runId),
                        out var pot, keepPlaceholder: true) || pot == null)
                    return (false, 0, false, RunReasonCodes.InvalidTarget, "无法取出蜂蜜罐。");
                ShatterHoney(runId, dungeon, floor, hero, actors, simulation, pot, hero.Cell, true, rng);
                if (!hero.Belongings.TryCollect(pot))
                {
                    PlaceLooseItem(floor, pot, hero.Cell);
                    MoveBees(floor, -1, hero.Cell, 1);
                }
                time = 0;
                break;
            default:
                return (false, 0, false, RunReasonCodes.InvalidTarget, "该物品无法直接使用。");
        }
        dungeon.TouchMutation(runId);
        return (true, time, false, null, null);
    }

    private static void MoveBees(FloorRuntimeState floor, int from, int? to, int count)
    {
        foreach (var bee in floor.Mobs.Values.Where(m => m.IsAlive && !m.IsHeroAlly && m.PotCell == from)
            .OrderBy(m => m.ActorId.Value).Take(count))
            bee.PotCell = to;
    }

    // 地面按格号、英雄按 -1 锚定。被盗后按 ActorId 跟随，避免移动或换层重建时误认同格角色。
    private static void ReleaseStolenPot(FloorRuntimeState floor, MobState holder, int? cell)
    {
        if (holder.Kind != MobKind.Thief) return;
        foreach (var bee in floor.Mobs.Values)
        {
            if (bee.PotHolder != holder.ActorId) continue;
            bee.PotHolder = null;
            bee.PotCell = cell;
        }
    }

    private static MobState? ShatterHoney(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, ItemInstance pot, int cell, bool carried, IRandomStream rng)
    {
        int spawn = cell;
        if (hero.Cell == cell || FindAliveMobAt(floor, cell) != null)
        {
            int width = floor.Size.Width;
            var open = new[] { cell - width, cell + 1, cell + width, cell - 1 }
                .Where(n => floor.Size.IsInteriorCell(n) && n != hero.Cell && FindAliveMobAt(floor, n) == null
                    && (floor.GetCachedFlags()[n] & TerrainFlags.Solid) == 0).ToArray();
            if (open.Length == 0) return null;
            spawn = open[rng.NextInt(open.Length)];
        }
        var actor = actors.AllocateActorId(runId);
        var bee = MobState.Create(actor, MobKind.Bee, spawn, floor.Depth);
        bee.PotCell = carried ? -1 : cell;
        bee.NextBuffTickTime = MathF.Floor(simulation.Now) + 1;
        floor.Mobs.Add(actor, bee);
        // Honeypot.shatter 通过 GameScene.add 即时入队，不另加一回合延迟。
        actors.RegisterActor(runId, actor, simulation.Now, 0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
        pot.DefinitionId = ShatteredPot;
        return bee;
    }
}
