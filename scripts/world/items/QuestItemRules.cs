/*
 * Shattered Pixel Dungeon 4.0.3, items/remains, items/quest, items/journal, items/TengusMask,
 * items/Amulet, journal/Document, sprites/ItemSpriteSheet, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class QuestItemRules
{
    public static (int Gold, int Energy)? MaterialValue(string id, int quantity) => id switch
    {
        GooBlob => (30 * quantity, 3 * quantity),
        MetalShard => (50 * quantity, 3 * quantity),
        SealShard or BrokenStaff or CloakScrap or BowFragment or BrokenHilt or TornPage => (50, 0),
        _ => null
    };

    internal static IEnumerable<ItemDefinition> Definitions =>
    [
        Remains(SealShard, "纹章残片", "获得相当于最大生命值五分之一的屏障。", new(0,64,12,12)),
        Remains(BrokenStaff, "断裂魔杖", "为随身的法杖与已注魔的魔杖补充一点充能。", new(16,64,14,10)),
        Remains(CloakScrap, "斗篷碎片", "为装备中的神器补充四回合的魔力充能。", new(32,64,9,9)),
        Remains(BowFragment, "弓弦残片", "在身边生出草地，最多五格长出高草。", new(48,64,12,9)),
        Remains(BrokenHilt, "断剑柄", "强化接下来的两次物理命中。", new(64,64,9,9)),
        Remains(TornPage, "残页", "恢复最大生命值的十分之一。", new(80,64,11,13)),
        Page(Guidebook, "冒险家指南", new(224,48,13,16)),
        Page(GuidePage, "指南残页", new(0,496,10,11)),
        Page(AlchemyPage, "炼金指南残页", new(16,496,10,11)),
        Page(RegionLorePageSewers, "守卫的日记", new(32,496,10,11)),
        Page(RegionLorePagePrison, "典狱长的记录", new(48,496,10,11)),
        Page(RegionLorePageCaves, "探险者的手记", new(64,496,10,11)),
        Page(RegionLorePageCity, "术士的笔记", new(80,496,10,11)),
        Page(RegionLorePageHalls, "国王的手稿", new(96,496,10,11)),
        Quest(TengusMask, "天狗的面具", "选择本职业的一条专精路线。", new(176,48,11,9)),
        Quest(Amulet, "Yendor 护符", "带着护符离开，或接受返回地表的挑战。", new(208,48,16,16)),
        Quest(GooBlob, "黏咕球", "炼制腐蚀与防护类产物的材料。", new(112,464,10,9), true),
        Quest(MetalShard, "金属碎片", "炼制弹片炸弹等产物的材料。", new(128,464,8,10), true),
        Quest(DarkGold, "暗金矿", "交给巨魔铁匠的矿石。", new(80,464,15,15), true),
        Quest(CorpseDust, "尸尘", "引来怨灵，无法丢弃。交给老杖匠可解除诅咒。", new(16,464,12,11)),
        Quest(CeremonialCandle, "仪式蜡烛", "放在仪式中心的上下左右四格。", new(32,464,12,12), true),
        Quest(Embers, "元素余烬", "交给老杖匠或用于炼金。", new(48,464,12,11)),
        Quest(ImpStatue, "黑曜石雕像", "带出金库即可获得满分。", new(160,464,10,16), true),
        Quest(DwarfToken, "矮人徽记", "用于打开金库的徽记门。", new(96,464,12,12), true),
        Quest(EscapeCrystal, "逃脱水晶", "离开金库，取回寄存的物品。", new(144,464,8,16)),
        Quest(VaultBeacon, "返回信标", "传送至本层入口。", new(144,416,8,16), true)
    ];

    private static ItemDefinition Remains(string id, string name, string desc, ItemSpriteRect rect) =>
        new(id, name, name, desc, ItemCategory.Remains, false, false, true, 0, rect, QuickSlottable: true);

    private static ItemDefinition Page(string id, string name, ItemSpriteRect rect) =>
        new(id, name, name, "拾取后记入日志。", ItemCategory.Document, false, false, true, 0, rect);

    private static ItemDefinition Quest(string id, string name, string desc, ItemSpriteRect rect, bool stack = false) =>
        new(id, name, name, desc, ItemCategory.Quest, stack, false, true, 0, rect);
}
