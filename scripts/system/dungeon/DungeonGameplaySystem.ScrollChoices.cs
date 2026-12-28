/*
 * Shattered Pixel Dungeon 4.0.3, items/scrolls, items/scrolls/exotic and actors/hero/Talent,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    private static bool CanRead(HeroState hero) => !BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness)
        && !BuffRules.HasBuff(hero.Buffs, BuffKind.MagicImmune);

    private static bool NoScrollTarget(HeroIntent intent) => intent.TargetItemId == 0 && intent.TargetCell == -1
        && intent.ScrollSlot == 0 && intent.ScrollOption == -1 && !intent.DiscardScroll;

    private static void TakeScroll(HeroState hero, int source, string id, List<DungeonFeedbackEvent> feedback)
    {
        if (!hero.Belongings.TryConsumeOneFromBackpack(source, out _))
            throw new InvalidOperationException("Scroll source changed while reading.");
        if (hero.Belongings.MarkTypeIdentified(id))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, 0, ItemCatalog.Get(id).NameZh));
    }

    private static void FinishReading(HeroState hero, int source, string id, List<DungeonFeedbackEvent> feedback)
    {
        if (hero.PendingScroll == null) TakeScroll(hero, source, id, feedback);
        // 魔典可直接触发卷轴，也可在选择普通或异域效果后再指定物品。仅结算时发出实际读卷事件。
        else if (hero.PendingScroll.FromBook)
            feedback.Add(new(DungeonFeedbackKind.SpellbookRead, hero.Cell, hero.Cell, Label: id));
        hero.PendingScroll = null;
        hero.JustMovedThroughDoor = false;
        DispelStealth(hero);
    }

    private static (bool, float, bool, string?, string?) ChooseScroll(RunId runId, DungeonModel dungeon,
        FloorRuntimeState floor, HeroState hero, IRandomStream rng, string id, HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        var bag = hero.Belongings;
        var pending = hero.PendingScroll;
        bool resin = pending?.FromResin == true;
        float cost = resin ? 0 : EquipmentRules.ScrollReadTime;
        var invalid = (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择有效的卷轴目标。");
        bool noInput = intent.TargetItemId == 0 && intent.TargetCell == -1 && intent.ScrollSlot == 0;
        if (id == ScrollMetamorphosis && hero.HeroClassId != "warrior")
            return (false, 0, false, RunReasonCodes.InvalidTarget, "此职业尚无可蜕变的天赋。");
        if (intent.DiscardScroll)
        {
            if (!noInput || pending == null || intent.ScrollOption != -1) return invalid;
            hero.PendingScroll = null;
            dungeon.AppendLog(runId, resin ? "你放弃了树脂的蜕变效果。" : $"你放弃了 _{ItemCatalog.Get(id).NameZh}_ 的效果。");
            dungeon.TouchMutation(runId);
            return (true, cost, false, null, null);
        }

        // 已揭示的三选一或天赋列表只能提交原列表下标，不能修改目标或重新抽取。
        if (pending != null && !pending.Options.IsEmpty)
        {
            if (!noInput || (uint)intent.ScrollOption >= pending.Options.Length || !ScrollSelection.Valid(hero, pending))
                return invalid;
            string result = pending.Options[intent.ScrollOption];
            if (id == ScrollEnchantment)
            {
                var item = bag.FindOwnedAnywhere(pending.TargetId)!;
                ScrollRules.Enchant(item, result);
                ClearPreviousMissileModifiers(dungeon, item);
                dungeon.AppendLog(runId, $"注魔成功，获得 _{ScrollRules.EffectName(item.Definition.Category == ItemCategory.Armor, result)}_。");
            }
            else
            {
                var slot = (WarriorTalent)(pending.TalentSlot - 1);
                hero.Warrior = hero.Warrior.Replace(slot, result);
                string name = result == slot.ToString() ? ScrollSelection.SlotNames[(int)slot] : ScrollSelection.Name(result);
                dungeon.AppendLog(runId, $"天赋已蜕变为 _{name}_。");
            }
        }
        else
        {
            if (intent.ScrollOption != -1) return invalid;
            PendingScroll? next = null;
            if (noInput && pending == null && !bag.IsTypeIdentified(id))
                next = new(intent.ItemId, id, 0, 0, []);
            else if (id == ScrollEnchantment && intent.TargetCell == -1 && intent.ScrollSlot == 0
                && bag.FindOwnedAnywhere(intent.TargetItemId) is { } target && ScrollRules.CanEnchant(target.Definition))
                next = new(intent.ItemId, id, target.ItemId, 0, ScrollRules.Enchantments(target, rng));
            else if (id == ScrollMetamorphosis && intent.TargetCell == -1 && intent.TargetItemId == 0
                && ScrollSelection.Candidates(hero.Warrior, intent.ScrollSlot) is { IsEmpty: false } options)
                next = new(intent.ItemId, id, 0, intent.ScrollSlot, options, FromResin: resin);
            else if (id == ScrollSirensSong && intent.TargetItemId == 0 && intent.ScrollSlot == 0
                && floor.Size.ContainsCell(intent.TargetCell) && floor.Visibility.IsVisible(intent.TargetCell)
                && FindAliveMobAt(floor, intent.TargetCell) is { } enemy && IsEnemy(enemy))
                SingToEnemies(runId, dungeon, floor, hero, enemy, feedback);
            else return invalid;

            if (next != null)
            {
                if (pending == null) TakeScroll(hero, intent.ItemId, id, feedback);
                hero.PendingScroll = next;
                dungeon.TouchMutation(runId);
                return (true, 0, false, null, null);
            }
        }
        if (resin) hero.PendingScroll = null;
        else FinishReading(hero, intent.ItemId, id, feedback);
        dungeon.TouchMutation(runId);
        return (true, cost, false, null, null);
    }

    private static void SingToEnemies(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState target, List<DungeonFeedbackEvent> feedback)
    {
        bool resisted = target.IsBossOrMiniboss;
        foreach (var mob in floor.Mobs.Values.Where(m => IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)))
        {
            if (mob != target || resisted)
            {
                BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Charm, 10, hero.ActorId.Value);
                continue;
            }
            mob.Buffs.RemoveAll(b => b.Kind is BuffKind.Charm or BuffKind.Terror or BuffKind.Dread or BuffKind.Amok);
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Enthralled, 1);
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = -1;
            if (mob.ExpReward > 0 && hero.Level <= mob.MaxExpLevel)
                EarnExperience(runId, dungeon, hero, mob.ExpReward, feedback);
            mob.ExpReward = 0;
        }
        dungeon.AppendLog(runId, resisted ? "目标抵抗了沉沦，但仍受到魅惑。" : $"_{target.NameZh}_ 成为了你的盟友。");
    }
}
