/*
 * Shattered Pixel Dungeon 4.0.3, items/scrolls, items/scrolls/exotic and actors/hero/Talent,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ItemDefinitionId
{
    public const string ScrollEnchantment = "scroll_of_enchantment";
    public const string ScrollDivination = "scroll_of_divination";
    public const string ScrollAntiMagic = "scroll_of_anti_magic";
    public const string ScrollPrismaticImage = "scroll_of_prismatic_image";
    public const string ScrollMysticalEnergy = "scroll_of_mystical_energy";
    public const string ScrollPassage = "scroll_of_passage";
    public const string ScrollSirensSong = "scroll_of_sirens_song";
    public const string ScrollForesight = "scroll_of_foresight";
    public const string ScrollChallenge = "scroll_of_challenge";
    public const string ScrollPsionicBlast = "scroll_of_psionic_blast";
    public const string ScrollDread = "scroll_of_dread";
    public const string ScrollMetamorphosis = "scroll_of_metamorphosis";
}

// 只保存稳定的候选键。显示文本来自目录，恢复时不再抽样。
public sealed record PendingScroll(int ItemId, string DefinitionId, int TargetId, int TalentSlot, ImmutableArray<string> Options,
    bool FromBook = false, bool ChooseExotic = false, bool FromResin = false, bool FromSpell = false);

public static class ScrollRules
{
    private sealed record Pair(string Regular, string Exotic, string Name, string Description);
    private static readonly Pair[] Pairs =
    [
        new(ScrollUpgrade, ScrollEnchantment, "注魔秘卷", "为武器或护甲从三种不同的魔法中选择一种。"),
        new(ScrollIdentify, ScrollDivination, "预知秘卷", "揭示最多四种未知的药剂、卷轴或戒指。"),
        new(ScrollRemoveCurse, ScrollAntiMagic, "驱魔秘卷", "20 回合内阻断魔法，无法阅读卷轴或施放法杖。"),
        new(ScrollMirrorImage, ScrollPrismaticImage, "虹卫秘卷", "召唤虹光守卫，在敌人靠近时现身。已有守卫时恢复生命。"),
        new(ScrollRecharging, ScrollMysticalEnergy, "魔能秘卷", "为随身神器提供 30 回合的额外充能。"),
        new(ScrollTeleportation, ScrollPassage, "归返秘卷", "返回上一区域的首层。下水道内返回第一层入口。"),
        new(ScrollLullaby, ScrollSirensSong, "魅音秘卷", "使选中的普通敌人永久成为盟友，暂时魅惑视野内其他敌人。"),
        new(ScrollMagicMapping, ScrollForesight, "先见秘卷", "400 回合内持续感知周围 8 格的地形、暗门与陷阱。"),
        new(ScrollRage, ScrollChallenge, "决斗秘卷", "吸引敌人，在决斗区域内减伤 33% 并暂停饥饿，最多 100 回合。"),
        new(ScrollRetribution, ScrollPsionicBlast, "灵爆秘卷", "重创视野内的生物，自己受到反噬、失明和虚弱。目标越多反噬越轻。"),
        new(ScrollTerror, ScrollDread, "梦魇秘卷", "令可见敌人逃跑，逃出视野且相距至少 6 格的普通敌人会离开地牢。"),
        new(ScrollTransmutation, ScrollMetamorphosis, "蜕变秘卷", "选择一个职业天赋，将其变为同阶的其他职业天赋，保留已投入点数。")
    ];

    internal static IEnumerable<ItemDefinition> Definitions => Pairs.Select((p, i) =>
        new ItemDefinition(p.Exotic, p.Name, "符文秘卷", p.Description, ItemCategory.Scroll, true, false, false, 0,
            new(i * 16, 320, 15, 14), UsesAppearanceTable: true, QuickSlottable: true));

    private static readonly Dictionary<string, string> Regular = Pairs.ToDictionary(p => p.Exotic, p => p.Regular);
    public static string Counterpart(string id)
    {
        var pair = Pairs.First(p => p.Regular == id || p.Exotic == id);
        return pair.Regular == id ? pair.Exotic : pair.Regular;
    }

    public static string KnowledgeKey(string id) => Regular.GetValueOrDefault(id, id);
    public static bool Exotic(string id) => Regular.ContainsKey(id);
    public static bool Inventory(string id) => id is ScrollUpgrade or ScrollIdentify or ScrollRemoveCurse or ScrollTransmutation;
    public static bool Selects(string id) => Inventory(id) || id is ScrollEnchantment or ScrollMetamorphosis or ScrollSirensSong;
    // ScrollOfIdentify 按已知信息筛选。药水和卷轴只需识别种类，戒指和法杖还有独立的鉴定进度。
    public static bool CanIdentify(ItemCategory category, bool typeKnown, bool levelKnown, bool curseKnown, bool chargeKnown) =>
        category switch
        {
            ItemCategory.Potion or ItemCategory.Scroll => !typeKnown,
            ItemCategory.Ring => !typeKnown || !levelKnown || !curseKnown,
            ItemCategory.Wand => !levelKnown || !curseKnown || !chargeKnown,
            _ => !levelKnown
        };

    public static bool CanTransmute(ItemDefinition def, bool imbued = false) =>
        def.Id == MagesStaff && imbued || def.Category == ItemCategory.Trinket ||
        def.Category == ItemCategory.Artifact && def.Id is not (CloakOfShadows or HolyTome) ||
        def.Category is ItemCategory.Weapon or ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Potion or ItemCategory.Scroll or ItemCategory.MissileWeapon or ItemCategory.Seed or ItemCategory.Runestone
        && def.Id is not (MagesStaff or Dart);

    public static bool CanEnchant(ItemDefinition def) =>
        WeaponModifierRules.CanEnchant(def) || def is { Category: ItemCategory.Armor, Upgradable: true };

    private static IEnumerable<(string Id, GlyphGrade Grade, string Name)> Effects(bool armor) =>
        armor ? ArmorGlyphRules.Entries : WeaponModifierRules.Entries;
    public static string EffectName(bool armor, string id) => Effects(armor).First(e => e.Id == id).Name;
    private static IEnumerable<(string Id, GlyphGrade Grade, string Name)> Eligible(ItemInstance item) =>
        Effects(item.Definition.Category == ItemCategory.Armor)
            .Where(e => e.Grade != GlyphGrade.Curse && e.Id != (item.Glyph?.Id ?? item.Modifier?.Id));

    public static ImmutableArray<string> Enchantments(ItemInstance item, IRandomStream rng)
    {
        var pool = Eligible(item).ToList();
        string Draw(GlyphGrade grade)
        {
            var options = pool.Where(e => e.Grade == grade).ToArray();
            var selected = options[rng.NextInt(options.Length)];
            pool.Remove(selected);
            return selected.Id;
        }
        return [Draw(GlyphGrade.Common), Draw(GlyphGrade.Uncommon),
            Draw(rng.NextFloat() switch { < 0.5f => GlyphGrade.Common, < 0.9f => GlyphGrade.Uncommon, _ => GlyphGrade.Rare })];
    }

    public static bool ValidEnchantments(ItemInstance item, ImmutableArray<string> options) =>
        CanEnchant(item.Definition) && options.Length == 3 && options.Distinct().Count() == 3
        && options.All(id => Eligible(item).Any(e => e.Id == id))
        && Eligible(item).Any(e => e.Id == options[0] && e.Grade == GlyphGrade.Common)
        && Eligible(item).Any(e => e.Id == options[1] && e.Grade == GlyphGrade.Uncommon);

    public static void Enchant(ItemInstance item, string id)
    {
        if (item.Definition.Category == ItemCategory.Armor)
            item.Glyph = new ArmorGlyph(id, Eligible(item).First(e => e.Id == id).Grade);
        else
            item.Modifier = new WeaponModifier(id);
        item.Bonuses = item.Bonuses with { CurseInfused = false };
    }
}
