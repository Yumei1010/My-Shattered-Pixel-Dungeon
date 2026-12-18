/*
 * Shattered Pixel Dungeon 4.0.3, items/trinkets, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class TrinketRules
{
    public const int MaxLevel = 3;

    private static ItemDefinition Passive(string id, string name, string description, int index, int width, int height) =>
        new(id, name, name, description, ItemCategory.Trinket, false, false, false, 0,
            new(index % 16 * 16, 272 + index / 16 * 16, width, height));

    internal static IEnumerable<ItemDefinition> Definitions =>
    [
        Passive(RatSkull, "巨鼠头骨", "提高稀有敌人的出现概率。", 0, 16, 11),
        Passive(ParchmentScrap, "残魔余卷", "改变新装备附魔、刻印和诅咒的概率。", 1, 10, 14),
        Passive(PetrifiedSeed, "石化种子", "踩踏高草时可能用符石替代种子。", 2, 9, 9),
        Passive(ExoticCrystals, "奇异能晶", "增加消耗品并使部分药剂与卷轴变为异域版本。", 3, 15, 13),
        Passive(MossyClump, "苔藓丛簇", "普通楼层可能变为草木或积水楼层。", 4, 12, 11),
        Passive(DimensionalSundial, "位面日晷", "白天减少敌人再生，夜间加快再生。", 5, 16, 12),
        Passive(ThirteenLeafClover, "十三叶草", "伤害掷骰可能改为取最大值或最小值。", 6, 11, 15),
        Passive(TrapMechanism, "陷阱元件", "普通楼层可能变为陷阱或深渊楼层，并揭示部分陷阱。", 7, 13, 15),
        Passive(MimicTooth, "拟箱利齿", "提高拟态怪出现概率并增强伪装。", 8, 8, 15),
        Passive(WondrousResin, "奇迹树脂", "法杖可能额外触发正面失控效果。", 9, 12, 11),
        Passive(EyeOfNewt, "蝾螈魔眼", "缩小视野，同时感知附近敌人。", 10, 12, 12),
        Passive(SaltCube, "盐晶立方", "减慢饥饿和自然恢复。", 11, 12, 13),
        Passive(VialOfBlood, "凝血试管", "提高治疗总量并限制每回合的治疗量。", 12, 6, 15),
        Passive(ShardOfOblivion, "遗忘碎片", "阻止自动鉴定，未鉴定装备提高掉落率。可主动鉴定已掌握的装备。", 13, 7, 14),
        Passive(ChaoticCenser, "混沌香炉", "定期向附近喷射随机气体。", 14, 13, 15),
        Passive(FerretTuft, "雪貂绒束", "提高双方的闪避能力。", 15, 16, 15),
        Passive(CrackedSpyglass, "幻象裂镜", "普通楼层可能出现额外的隐藏物品。", 16, 15, 15),
        new(TrinketCatalyst, "魔能触媒", "魔能触媒", "炼金时用于制作饰品。", ItemCategory.Catalyst,
            false, false, true, 0, new(96, 64, 12, 11))
    ];

    // 缺席为 0，+0 至 +3 分别为 1 至 4。离包和读档后无需撤销或重新注册被动。
    public static int Rank(this HeroBelongingsState bag, string id) =>
        bag.FindFirstInBackpackByDefinition(id)?.Level + 1 ?? 0;

    public static int? UpgradeCost(ItemInstance item) =>
        item.Definition.Category != ItemCategory.Trinket || item.Level is < 0 or >= MaxLevel ? null :
        item.DefinitionId is MossyClump or ParchmentScrap or WondrousResin ? 10 + 5 * item.Level : 6 + 2 * item.Level;

    public static float EnchantFactor(int rank) => rank switch { 1 => 2, 2 => 4, 3 => 7, 4 => 10, _ => 1 };
    public static float CurseFactor(int rank) => rank switch { 1 => 1.5f, 2 => 2, 4 => 0, _ => 1 };
    public static float RegenFactor(int rank) => rank switch { 1 => .84f, 2 => .73f, 3 => .66f, 4 => .6f, _ => 1 };
    public static float StoneChance(int rank) => rank switch { 1 => .25f, 2 => .46f, 3 => .65f, 4 => .8f, _ => 0 };
    public static float SpawnFactor(int rank, int hour) =>
        rank == 0 ? 1 : hour is >= 20 or <= 7 ? 1.25f + .25f * (rank - 1) : .95f - .05f * (rank - 1);
    public static int HealCap(int rank, int hp) => rank == 0 ? hp :
        5 - rank + (int)(hp * (rank switch { 1 => .15f, 2 => .10f, 3 => .07f, _ => .05f }) + .5f);
}
