/*
 * Shattered Pixel Dungeon 4.0.3, items/scrolls, items/scrolls/exotic and actors/hero/Talent,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public static class ScrollSelection
{
    // 按现有战士两阶槽位排序。跨职业只开放已经有触发入口的候选。
    public static readonly ImmutableArray<string> SlotNames =
        ["丰盛一餐", "老兵直觉", "受衅怒火", "钢铁意志", "钢铁之胃", "液蕴意志", "刻印转移", "手起刀落", "即兴投掷"];
    private static readonly string[][] Alternatives =
    [
        ["backup_barrier", "thiefs_intuition", "natures_aid", "adventurers_intuition", "satiated_spells"],
        ["energizing_meal", "mystical_meal", "invigorating_meal", "focused_meal", "enlightening_meal"]
    ];

    public static string Name(string key) => key switch
    {
        "backup_barrier" => "备用屏障", "thiefs_intuition" => "窃贼直觉", "natures_aid" => "自然助力",
        "adventurers_intuition" => "探险直觉", "satiated_spells" => "圣餐礼文",
        "energizing_meal" => "充能一餐", "mystical_meal" => "秘术祭食", "invigorating_meal" => "活力一餐",
        "focused_meal" => "专注一餐", "enlightening_meal" => "启蒙圣餐",
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    public static bool Allowed(WarriorTalent talent, string id) => (uint)talent < SlotNames.Length
        && Alternatives[WarriorState.Tier(talent) - 1].Contains(id);

    public static ImmutableArray<string> Candidates(WarriorState state, int slot)
    {
        if (slot < 1 || slot > SlotNames.Length) return [];
        var talent = (WarriorTalent)(slot - 1);
        var pool = Alternatives[WarriorState.Tier(talent) - 1];
        var prior = state.Replacements?.GetValueOrDefault(talent);
        return [.. pool.Where(id => state.Replacements?.Values.Contains(id) != true),
            .. prior == null ? Array.Empty<string>() : new[] { talent.ToString() }];
    }

    public static bool Valid(HeroState hero, PendingScroll choice)
    {
        if (string.IsNullOrWhiteSpace(choice.DefinitionId)) return false;
        if (choice.FromSpell)
            return !choice.FromBook && !choice.FromResin && !choice.ChooseExotic && choice.TargetId == 0 &&
                choice.TalentSlot == 0 && !choice.Options.IsDefault && choice.Options.IsEmpty &&
                choice.DefinitionId is ScrollIdentify or ScrollRemoveCurse or ScrollTransmutation;
        if (choice.FromResin && (choice.FromBook || choice.DefinitionId != ScrollMetamorphosis ||
            hero.Belongings.FindInBackpack(choice.ItemId)?.DefinitionId != WondrousResin)) return false;
        if (choice.FromBook)
        {
            if (choice.TargetId != 0 || choice.TalentSlot != 0 || choice.Options.IsDefault || !choice.Options.IsEmpty ||
                hero.Belongings.Artifact(UnstableSpellbook) is not { Cursed: false } book ||
                book.ItemId != choice.ItemId || hero.MagicImmune) return false;
            var regular = ScrollRules.KnowledgeKey(choice.DefinitionId);
            // 选项和目标都在扣费后出现。等待输入期间不能回充或更换神器。
            int spent = choice.DefinitionId == regular ? 1 : 2;
            if (!SpellbookRules.CanDraw(regular) || book.CurCharges > book.MaxCharges - spent) return false;
            if (choice.ChooseExotic)
                return regular == choice.DefinitionId && book.CurCharges > 0 && SpellbookRules.Infused(book, regular);
            return ScrollRules.Selects(choice.DefinitionId)
                && (choice.DefinitionId == regular || SpellbookRules.Infused(book, regular));
        }
        if (choice.ChooseExotic || !ScrollRules.Selects(choice.DefinitionId) || !choice.FromResin && !hero.Belongings.IsTypeIdentified(choice.DefinitionId)
            || choice.Options.IsDefault || choice.DefinitionId == ScrollMetamorphosis && hero.HeroClassId != "warrior")
            return false;
        if (choice.Options.IsEmpty) return choice.TargetId == 0 && choice.TalentSlot == 0;
        return choice.DefinitionId switch
        {
            ScrollEnchantment => choice.TalentSlot == 0 && hero.Belongings.FindOwnedAnywhere(choice.TargetId) is { } item
                && ScrollRules.ValidEnchantments(item, choice.Options),
            ScrollMetamorphosis => choice.TargetId == 0 && Candidates(hero.Warrior, choice.TalentSlot).SequenceEqual(choice.Options),
            _ => false
        };
    }
}
