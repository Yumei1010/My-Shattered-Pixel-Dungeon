/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static (bool, float, bool, string?, string?) UseMilestone(RunId runId, DungeonModel dungeon,
        HeroState hero, FloorRuntimeState floor, HeroIntent intent, IRandomStream rng)
    {
        var item = hero.Belongings.FindInBackpack(intent.ItemId);
        if (intent.Kind is HeroIntentKind.WearMask or HeroIntentKind.WearMaskRandomly)
        {
            bool random = intent.Kind == HeroIntentKind.WearMaskRandomly;
            var choices = QuestProgress.Choices.Where(c => c.Holder == hero.HeroClassId && (random || c.Id == intent.Subclass)).ToArray();
            if (item?.DefinitionId != TengusMask || hero.Quests.Subclass != null || choices.Length == 0 ||
                random && intent.Subclass != null || !hero.Belongings.TryConsumeOneFromBackpack(item.ItemId, out _))
                return (false, 0, false, RunReasonCodes.InvalidTarget, "无法选择这项专精。");
            var choice = choices[random ? rng.NextInt(choices.Length) : 0];
            hero.Quests = hero.Quests with { Subclass = choice.Id };
            dungeon.AppendLog(runId, "面具瓦解了，它所蕴含的能量涌入了你的身体。", new(AdventureAction.MaskUsed));
            dungeon.TouchMutation(runId);
            return (true, 1, false, null, null);
        }

        if (item?.DefinitionId != Amulet || hero.Quests.Amulet is AmuletStage.Ascending or AmuletStage.Won)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "护符已不可用。");
        if (intent.Kind == HeroIntentKind.EndWithAmulet) return WinWithAmulet(runId, dungeon, hero);
        if (intent.Kind == HeroIntentKind.KeepAmulet && hero.Quests.Amulet == AmuletStage.Choosing)
            hero.Quests = hero.Quests with { Amulet = AmuletStage.Staying };
        else if (intent.Kind == HeroIntentKind.BeginAscent && hero.Quests.Amulet == AmuletStage.Staying &&
                 floor.FloorId is { Branch: 0, Depth: 25 } && hero.Cell == floor.EntranceCell && !floor.IsLocked)
            hero.Quests = hero.Quests with { Amulet = AmuletStage.Ascending };
        else return (false, 0, false, RunReasonCodes.InvalidTarget, "无法在此开始返程。");
        dungeon.TouchMutation(runId);
        return (true, 0, false, null, null);
    }

    private static (bool, float, bool, string?, string?) WinWithAmulet(RunId runId, DungeonModel dungeon, HeroState hero)
    {
        hero.Quests = hero.Quests with { Amulet = AmuletStage.Won };
        dungeon.MarkGameOver(runId, "你带着 Yendor 护符离开了地牢。");
        return (true, 0, false, null, null);
    }
}
