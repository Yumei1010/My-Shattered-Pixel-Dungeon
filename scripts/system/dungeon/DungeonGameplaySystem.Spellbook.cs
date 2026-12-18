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
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.system.run;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private float? ReadSpellbook(RunId runId, DungeonModel dungeon, HeroState hero, FloorRuntimeState floor,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance book, List<DungeonFeedbackEvent> feedback)
    {
        if (book.CurCharges < 1 || BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness)) return null;
        string id = SpellbookRules.Roll(rng);
        book.CurCharges--;
        bool choose = book.CurCharges > 0 && SpellbookRules.Infused(book, id);
        return BeginBookEffect(runId, dungeon, floor, hero, actors, simulation, rng, book, id, choose, feedback);
    }

    // 第一格能量在抽取时结算。目标选择沿用正常读卷命令，来源是魔典，不能再扣背包或解锁知识。
    private float BeginBookEffect(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, ItemInstance book, string id,
        bool choose, List<DungeonFeedbackEvent> feedback)
    {
        hero.PendingScroll = new PendingScroll(book.ItemId, id, 0, 0, [], FromBook: true, ChooseExotic: choose);
        if (choose || ScrollRules.Selects(id))
        {
            dungeon.TouchMutation(runId);
            return 0;
        }
        var result = ExecuteReadScroll(runId, dungeon, floor, hero, actors, simulation, rng,
            id, HeroIntent.ReadScroll(book.ItemId, pending: true), feedback);
        if (!result.Accepted)
            throw new InvalidOperationException($"Cannot resolve a previously validated book scroll: {id}.");
        return result.TimeCost;
    }

    private (bool, float, bool, string?, string?) ResolvePendingScroll(RunOperationScope scope, RunId runId,
        DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, ActorModel actors, SimulationModel simulation,
        RandomModel randomModel, IRandomStream rng, PendingScroll pending, HeroIntent intent, List<DungeonFeedbackEvent> feedback)
    {
        if (pending.FromResin)
        {
            if (!ScrollSelection.Valid(hero, pending))
                return (false, 0, false, RunReasonCodes.InvalidTarget, "树脂的蜕变选择已失效。");
            return scope.ExecuteInPlace(() => ChooseScroll(runId, dungeon, floor, hero, rng, pending.DefinitionId, intent, feedback));
        }
        if (!pending.ChooseExotic)
            return scope.ExecuteInPlace(() => ExecuteReadScroll(runId, dungeon, floor, hero, actors, simulation,
                rng, pending.DefinitionId, intent, feedback));

        if (!pending.FromBook || intent.ScrollOption is not (0 or 1) || intent.TargetItemId != 0 ||
            intent.TargetCell != -1 || intent.ScrollSlot != 0 || intent.DiscardScroll ||
            !ScrollSelection.Valid(hero, pending) || BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请从魔典已经抽出的两种卷轴中选择。");

        var book = hero.Belongings.Artifact(UnstableSpellbook)!;
        bool exotic = intent.ScrollOption == 1;
        string id = exotic ? ScrollRules.Counterpart(pending.DefinitionId) : pending.DefinitionId;
        if (id == ScrollPassage && floor.Depth > 1 && !floor.IsLocked)
        {
            var result = TransitionToDepth(scope, runId, 1, true, dungeon, actors, simulation, randomModel, feedback);
            if (result.Accepted)
            {
                book.CurCharges--;
                FinishReading(hero, book.ItemId, id, feedback);
            }
            return result;
        }

        return scope.ExecuteInPlace<(bool, float, bool, string?, string?)>(() =>
        {
            if (exotic) book.CurCharges--;
            var time = BeginBookEffect(runId, dungeon, floor, hero, actors, simulation, rng, book, id, false, feedback);
            return (true, time, false, null, null);
        });
    }
}
