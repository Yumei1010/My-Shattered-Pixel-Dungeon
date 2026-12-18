/*
 * Shattered Pixel Dungeon 4.0.3, items/stones, items/Generator, items/bombs/Bomb, items/Heap,
 * actors/mobs/npcs/Sheep, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ItemDefinitionId
{
    public const string StoneOfAggression = "stone_of_aggression";
    public const string StoneOfBlast = "stone_of_blast";
    public const string StoneOfBlink = "stone_of_blink";
    public const string StoneOfClairvoyance = "stone_of_clairvoyance";
    public const string StoneOfDeepSleep = "stone_of_deep_sleep";
    public const string StoneOfDetectMagic = "stone_of_detect_magic";
    public const string StoneOfFear = "stone_of_fear";
    public const string StoneOfFlock = "stone_of_flock";
    public const string StoneOfIntuition = "stone_of_intuition";
    public const string StoneOfShock = "stone_of_shock";
}

public static class RunestoneRules
{
    private static readonly (string Id, string Name, string Effect)[] Stones =
    [
        (StoneOfAggression, "敌意符石", "标记命中的普通生物，令周围敌人优先攻击它，持续 20 回合。"),
        (StoneOfAugmentation, "强化符石", "调整武器的速度与伤害或护甲的闪避与防御，也可解除强化。"),
        (StoneOfFear, "恐惧符石", "令命中的敌人逃离你，持续 20 回合。"),
        (StoneOfBlast, "震爆符石", "在落点引发爆炸，摧毁易燃地形和普通物品，伤及附近生物。"),
        (StoneOfBlink, "闪现符石", "传送至落点。途中遇到生物时，停在它的前一格。"),
        (StoneOfClairvoyance, "明示符石", "揭示落点周围 20 格的地形、暗门与陷阱。"),
        (StoneOfDeepSleep, "沉睡符石", "令命中的普通敌人陷入魔法睡眠，受伤时醒来。"),
        (StoneOfDetectMagic, "探魔符石", "探测装备或法杖的正面和负面魔力，揭示诅咒状态。"),
        (StoneOfEnchantment, "附魔符石", "为可升级的武器或护甲赋予不同的附魔或刻印。"),
        (StoneOfFlock, "羊群符石", "在落点周围 2 格召唤一群暂时阻挡通路的魔法绵羊。"),
        (StoneOfIntuition, "感知符石", "猜测未知药剂、卷轴或戒指的种类。猜对即可识别，每猜两次消耗一枚。"),
        (StoneOfShock, "电击符石", "麻痹落点周围 2 格内的生物 1 回合，并根据命中数为法杖充能。")
    ];

    internal static IEnumerable<ItemDefinition> Definitions => Stones.Select((s, i) =>
        new ItemDefinition(s.Id, s.Name, s.Name, s.Effect, ItemCategory.Runestone, true, false, true, 0,
            new(i * 16, 336, 14, 12), QuickSlottable: true));

    public static bool Inventory(string id) => id is StoneOfAugmentation or StoneOfEnchantment or StoneOfDetectMagic or StoneOfIntuition;
    public static bool Thrown(ItemDefinition def) => def.Category == ItemCategory.Runestone && !Inventory(def.Id);

    public static bool CanDetectMagic(ItemDefinition target, bool identified, bool curseKnown) =>
        (!identified || !curseKnown) && target.Category is ItemCategory.Weapon or ItemCategory.Armor
            or ItemCategory.SpiritBow or ItemCategory.MissileWeapon or ItemCategory.Ring or ItemCategory.Wand or ItemCategory.Artifact;

    public static bool Selectable(string stone, ItemDefinition target, bool detectable, bool typeKnown) =>
        stone switch
        {
            StoneOfAugmentation or StoneOfEnchantment => ScrollRules.CanEnchant(target),
            StoneOfDetectMagic => detectable,
            StoneOfIntuition => !typeKnown && target.Category is ItemCategory.Potion or ItemCategory.Scroll or ItemCategory.Ring,
            _ => false
        };

    // 候选只依赖可观察的类别、普通或异域形态以及图鉴知识。
    public static IEnumerable<string> Guesses(ItemDefinition target, Func<string, bool> known)
    {
        bool exotic = RunIdentificationTable.KnowledgeKey(target.Id) != target.Id;
        IReadOnlyList<string> pool = target.Category switch
        {
            ItemCategory.Potion => ItemCatalog.AllPotionIds,
            ItemCategory.Scroll => ItemCatalog.AllScrollIds,
            ItemCategory.Ring => ItemCatalog.AllRingIds,
            _ => []
        };
        foreach (var id in pool)
            if (!known(id))
                yield return !exotic ? id : target.Category == ItemCategory.Potion
                    ? PotionRules.Counterpart(id) : ScrollRules.Counterpart(id);
    }

    private static readonly string[] Defaults = [StoneOfIntuition, StoneOfDetectMagic, StoneOfFlock, StoneOfShock,
        StoneOfBlink, StoneOfDeepSleep, StoneOfClairvoyance, StoneOfAggression, StoneOfBlast, StoneOfFear];

    internal static string RollDefault(IRandomStream rng) => Defaults[(int)rng.NextFloat(Defaults.Length)];

    internal static string Different(string current, IRandomStream rng)
    {
        string id;
        do id = RollDefault(rng); while (id == current);
        return id;
    }
}
