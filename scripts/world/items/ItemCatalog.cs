/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/ItemSpriteSheet.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/weapon/melee/*.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/armor/*.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.items;

public readonly record struct ItemSpriteRect(int X, int Y, int Width, int Height);

public sealed record ItemDefinition(
    string Id,
    string NameZh,
    string UnidentifiedNameZh,
    string DescriptionZh,
    ItemCategory Category,
    bool Stackable,
    bool Upgradable,
    bool DefaultIdentified,
    int Tier,
    ItemSpriteRect SpriteRect,
    float AccuracyFactor = 1f,
    float DelayFactor = 1f,
    int Reach = 1,
    int DefenseBonus = 0,
    float SurpriseDamageFloorRatio = 0f,
    int? CustomMaxBase = null,
    int? CustomMaxPerLevel = null,
    int AppearanceTier = 0,
    int BaseUses = 0,
    bool Sticky = false,
    int InitialCharges = 0,
    bool UsesAppearanceTable = false,
    bool HarmfulPotion = false,
    bool ScrollRequiresItemTarget = false,
    bool QuickSlottable = false,
    int StrengthOffset = 0,
    int DefensePerLevel = 0,
    bool PreventsSurprise = false)
{
    // 武器的 unique 限制金库带出和生成结果，不影响作为转化材料。
    public bool IsUniqueWeapon => Id is ItemDefinitionId.SpiritBow or ItemDefinitionId.MirrorSword
        or ItemDefinitionId.MagesStaff or ItemDefinitionId.Pickaxe;
}

/// <summary>
/// 无 Godot 依赖的原版 M3-01 武器、护甲与核心消耗品静态定义目录（含经核对的 items.png 裁切坐标）。
/// </summary>
public static class ItemCatalog
{
    private static readonly Dictionary<string, ItemDefinition> Definitions;

    public static IReadOnlyCollection<ItemDefinition> All => Definitions.Values;

    static ItemCatalog()
    {
        var list = new ItemDefinition[]
        {
            new(ItemDefinitionId.KingsCrown, "矮人国王的皇冠", "矮人国王的皇冠", "选择一种护甲能力，将穿戴中的护甲转化为职业护甲。",
                ItemCategory.Crown, false, false, true, 0, new(192, 48, 13, 7)),
            new(ItemDefinitionId.BrokenSeal, "破损纹章", "破损纹章", "可附着在护甲上，在危急时提供护盾。",
                ItemCategory.Seal, false, true, true, 0, new(32, 48, 13, 13)),
            new(ItemDefinitionId.Stylus, "奥术刻笔", "奥术刻笔", "为已知未受诅咒的护甲刻上一个不同的随机刻印。",
                ItemCategory.Stylus, true, false, true, 0, new(16, 48, 12, 13), QuickSlottable: true),
            new(ItemDefinitionId.PotionBandolier, "药剂挎带", "药剂挎带", "收纳药剂。",
                ItemCategory.Bag, false, false, true, 0, new(64, 480, 15, 16), QuickSlottable: true),
            new(ItemDefinitionId.ScrollHolder, "卷轴筒", "卷轴筒", "收纳卷轴。",
                ItemCategory.Bag, false, false, true, 0, new(48, 480, 16, 16), QuickSlottable: true),
            new(ItemDefinitionId.MagicalHolster, "魔法枪套", "魔法枪套", "收纳法杖和投掷武器，加速充能并提高投掷武器耐久。",
                ItemCategory.Bag, false, false, true, 0, new(80, 480, 15, 16), QuickSlottable: true),
            new(ItemDefinitionId.VelvetPouch, "绒布袋", "绒布袋", "收纳种子与炼金材料。",
                ItemCategory.Bag, false, false, true, 0, new(32, 480, 14, 15), QuickSlottable: true),
            // --- Tier 1 初始武器 ---
            new(ItemDefinitionId.WornShortsword, "破旧的短剑", "破旧的短剑", "久经风霜的短剑，胜在可靠。",
                ItemCategory.Weapon, false, true, true, 1, new(0, 96, 13, 13)),
            new(ItemDefinitionId.MagesStaff, "法师魔杖", "法师魔杖", "凝聚奥术魔力的木杖，近战伤害略低。",
                ItemCategory.Weapon, false, true, true, 1, new(80, 96, 15, 16), CustomMaxBase: 6, CustomMaxPerLevel: 2),
            new(ItemDefinitionId.Dagger, "匕首", "匕首", "轻巧锋利的短刃，伏击突袭伤害极高。",
                ItemCategory.Weapon, false, true, true, 1, new(64, 96, 12, 13), SurpriseDamageFloorRatio: 0.75f, CustomMaxBase: 8, CustomMaxPerLevel: 2),
            new(ItemDefinitionId.Gloves, "嵌钉手套", "嵌钉手套", "极速双连击武器，攻速为普通武器两倍。",
                ItemCategory.Weapon, false, true, true, 1, new(32, 96, 12, 16), DelayFactor: 0.5f, CustomMaxBase: 5, CustomMaxPerLevel: 1),
            new(ItemDefinitionId.Rapier, "细剑", "细剑", "优雅的刺剑，附带 +1 招架防御。",
                ItemCategory.Weapon, false, true, true, 1, new(48, 96, 13, 14), DefenseBonus: 1, CustomMaxBase: 8, CustomMaxPerLevel: 2),
            new(ItemDefinitionId.Cudgel, "短棒", "短棒", "沉实的木棒，命中率提升 40%。",
                ItemCategory.Weapon, false, true, true, 1, new(16, 96, 15, 15), AccuracyFactor: 1.40f, CustomMaxBase: 8, CustomMaxPerLevel: 2),

            // --- Tier 2 下水道武器 ---
            new(ItemDefinitionId.Shortsword, "短剑", "短剑", "精钢锻造的标准 2 阶短剑，攻守均衡。",
                ItemCategory.Weapon, false, true, false, 2, new(128, 96, 13, 13)),
            new(ItemDefinitionId.HandAxe, "手斧", "手斧", "顺手的单手斧，命中率提升 32%。",
                ItemCategory.Weapon, false, true, false, 2, new(144, 96, 12, 14), AccuracyFactor: 1.32f, CustomMaxBase: 12, CustomMaxPerLevel: 3),
            new(ItemDefinitionId.Spear, "长矛", "长矛", "射程 2 格的长柄武器，但挥舞较慢（1.5x 耗时）。",
                ItemCategory.Weapon, false, true, false, 2, new(160, 96, 16, 16), DelayFactor: 1.5f, Reach: 2, CustomMaxBase: 20, CustomMaxPerLevel: 4),
            new(ItemDefinitionId.Quarterstaff, "长棍", "长棍", "硬木长棍，装备时额外提供 0–2 格挡减伤。",
                ItemCategory.Weapon, false, true, false, 2, new(176, 96, 16, 16), DefenseBonus: 2, CustomMaxBase: 12, CustomMaxPerLevel: 3),
            new(ItemDefinitionId.Dirk, "短刃", "短刃", "刺客喜爱的 2 阶短刃，突袭伤害显著提高。",
                ItemCategory.Weapon, false, true, false, 2, new(192, 96, 13, 14), SurpriseDamageFloorRatio: 0.67f, CustomMaxBase: 12, CustomMaxPerLevel: 3),

            // --- Tier 3 进阶武器 ---
            new(ItemDefinitionId.Sword, "长剑", "长剑", "锋利的 3 阶骑士长剑，基础伤害优异。",
                ItemCategory.Weapon, false, true, false, 3, new(0, 112, 14, 14)),
            new(ItemDefinitionId.Mace, "钉头锤", "钉头锤", "沉重的 3 阶破甲锤，命中率提升 28%。",
                ItemCategory.Weapon, false, true, false, 3, new(16, 112, 15, 15), AccuracyFactor: 1.28f, CustomMaxBase: 16, CustomMaxPerLevel: 4),

            new(ItemDefinitionId.Sickle, "短柄镰", "短柄镰", "一种手持农具，也可被用作一把强大但笨重的武器。",
                ItemCategory.Weapon, false, true, false, 2, new(208, 96, 15, 15), CustomMaxBase: 20, CustomMaxPerLevel: 3, AccuracyFactor: 0.68f),
            new(ItemDefinitionId.Pickaxe, "镐子", "镐子", "这是一件笨重但十分耐用的凿岩工具。不需要装备上就能作为挖掘工具使用，但在紧要关头也能作为武器装备。",
                ItemCategory.Weapon, false, true, false, 2, new(64, 464, 14, 14), StrengthOffset: 2),
            new(ItemDefinitionId.Scimitar, "弯刀", "弯刀", "一把厚重的弯刀。它的形状能让它进行更快但不甚强力的攻击。",
                ItemCategory.Weapon, false, true, false, 3, new(32, 112, 13, 16), CustomMaxBase: 16, CustomMaxPerLevel: 4, DelayFactor: 0.8f),
            new(ItemDefinitionId.RoundShield, "圆盾", "圆盾", "这个大盾可以有效格挡攻击，在危机时刻也可以作为不错的武器使用。",
                ItemCategory.Weapon, false, true, false, 3, new(48, 112, 16, 16), CustomMaxBase: 12, CustomMaxPerLevel: 2, DefenseBonus: 4, DefensePerLevel: 1),
            new(ItemDefinitionId.Sai, "双钗", "双钗", "一对轻薄的铁刃，刚好一手一把。在快速斩击方面十分出色。",
                ItemCategory.Weapon, false, true, false, 3, new(64, 112, 16, 16), CustomMaxBase: 10, CustomMaxPerLevel: 2, DelayFactor: 0.5f),
            new(ItemDefinitionId.Whip, "长鞭", "长鞭", "虽然这把武器另一端带倒刺的绳子伤害不高，但它的攻击范围是数一数二的。",
                ItemCategory.Weapon, false, true, false, 3, new(80, 112, 14, 14), CustomMaxBase: 15, CustomMaxPerLevel: 3, Reach: 3),
            new(ItemDefinitionId.Longsword, "长剑", "长剑", "这柄剑的厚长利刃闪烁着令人宽心的寒光，不过这长度也确实让它非常沉重。",
                ItemCategory.Weapon, false, true, false, 4, new(128, 112, 15, 15)),
            new(ItemDefinitionId.BattleAxe, "战斧", "战斧", "这把有着硕大钢制头部的战斧能将庞大的力量倾注在每次挥舞之中。",
                ItemCategory.Weapon, false, true, false, 4, new(144, 112, 16, 16), CustomMaxBase: 20, CustomMaxPerLevel: 5, AccuracyFactor: 1.24f),
            new(ItemDefinitionId.Flail, "链枷", "链枷", "铁链上附着的一个带刺的钢球。笨重难用，能命中的话威力极强。",
                ItemCategory.Weapon, false, true, false, 4, new(160, 112, 14, 14), CustomMaxBase: 35, CustomMaxPerLevel: 8, AccuracyFactor: 0.8f, PreventsSurprise: true),
            new(ItemDefinitionId.RunicBlade, "符文之刃", "符文之刃", "来自失落之地的神秘武器，有着明亮的蓝色刀刃。",
                ItemCategory.Weapon, false, true, false, 4, new(176, 112, 14, 14), CustomMaxBase: 20, CustomMaxPerLevel: 6),
            new(ItemDefinitionId.AssassinsBlade, "暗杀之刃", "暗杀之刃", "黑曜石制的波浪形短刃，虽轻便但不易用，如果能击中要害足以致命。",
                ItemCategory.Weapon, false, true, false, 4, new(192, 112, 14, 15), CustomMaxBase: 20, CustomMaxPerLevel: 5, SurpriseDamageFloorRatio: 0.5f),
            new(ItemDefinitionId.Crossbow, "十字弩", "十字弩", "这是一件看起来相当精密复杂的装置，能够将飞镖一样的小型箭矢以极高的速度射出。这把十字弩掂在手里沉甸甸的，比想象中结实很多，虽然完全违背了设计初衷，不过也能够在肉搏战中起到作用。",
                ItemCategory.Weapon, false, true, false, 4, new(208, 112, 15, 15), CustomMaxBase: 20, CustomMaxPerLevel: 4),
            new(ItemDefinitionId.Katana, "武士刀", "武士刀", "一把在握柄上方带有巨大金属护手的修长刀刃。",
                ItemCategory.Weapon, false, true, false, 4, new(224, 112, 15, 16), CustomMaxBase: 20, CustomMaxPerLevel: 5, DefenseBonus: 3),
            new(ItemDefinitionId.SpiritBow, "灵能弓", "灵能弓", "射出灵能箭，伤害随英雄等级提高。无需弹药。",
                ItemCategory.SpiritBow, false, false, true, 1, new(0, 144, 16, 16), QuickSlottable: true),
            new(ItemDefinitionId.Greatsword, "巨剑", "巨剑", "这把大剑进行的每次沉重挥舞都能造成大量伤害。",
                ItemCategory.Weapon, false, true, false, 5, new(0, 128, 16, 16)),
            new(ItemDefinitionId.WarHammer, "战锤", "战锤", "很少有生物能抵挡这铅铁巨块的辗压，但也只有最强壮的冒险家才能有效使用它。",
                ItemCategory.Weapon, false, true, false, 5, new(16, 128, 16, 16), CustomMaxBase: 24, CustomMaxPerLevel: 6, AccuracyFactor: 1.2f),
            new(ItemDefinitionId.Glaive, "关刀", "关刀", "一支在末端装有剑刃的重型长柄武器。",
                ItemCategory.Weapon, false, true, false, 5, new(32, 128, 16, 16), CustomMaxBase: 40, CustomMaxPerLevel: 8, DelayFactor: 1.5f, Reach: 2),
            new(ItemDefinitionId.Greataxe, "巨斧", "巨斧", "这个巨型的战斧无坚不摧，重如泰山，举过肩才有空间挥舞。",
                ItemCategory.Weapon, false, true, false, 5, new(48, 128, 12, 16), CustomMaxBase: 45, CustomMaxPerLevel: 6, StrengthOffset: 2),
            new(ItemDefinitionId.Greatshield, "巨型方盾", "巨型方盾", "与其说它是一面盾，不如说它是一堵能移动的墙。这一大块金属对于防御十分有效，但没有在攻击方面留下多少余地。",
                ItemCategory.Weapon, false, true, false, 5, new(64, 128, 12, 16), CustomMaxBase: 18, CustomMaxPerLevel: 4, DefenseBonus: 6, DefensePerLevel: 2),
            new(ItemDefinitionId.Gauntlet, "魔岩拳套", "魔岩拳套", "这个巨大的拳套由一匹红布和层层覆盖在布上的魔法岩石交织而成。戴上后，布料紧紧裹住你的整个前臂，让厚重的岩板变得像一层坚硬的皮肤。要有足够的力量才能将如此沉重的武器自如挥舞，但正是这种力量和重量的结合让这件武器发挥出可怕的威力。",
                ItemCategory.Weapon, false, true, false, 5, new(80, 128, 13, 15), CustomMaxBase: 15, CustomMaxPerLevel: 3, DelayFactor: 0.5f),
            new(ItemDefinitionId.WarScythe, "战镰", "战镰", "这件巨大又笨重的农具被加固了。现在比起收割庄稼，它更适宜于收割敌人。",
                ItemCategory.Weapon, false, true, false, 5, new(96, 128, 14, 15), CustomMaxBase: 40, CustomMaxPerLevel: 6, AccuracyFactor: 0.8f),

            // --- Tier 1–5 护甲 ---
            new(ItemDefinitionId.ArmorCloth, "布甲", "布甲", "轻便的 1 阶布甲，基础护甲减伤 0–2。",
                ItemCategory.Armor, false, true, true, 1, new(0, 176, 15, 12), AppearanceTier: 1),
            new(ItemDefinitionId.ArmorLeather, "皮甲", "皮甲", "坚韧的 2 阶皮甲，基础护甲减伤 0–4，力量需求 12。",
                ItemCategory.Armor, false, true, false, 2, new(16, 176, 14, 13), AppearanceTier: 2),
            new(ItemDefinitionId.ArmorMail, "锁子甲", "锁子甲", "金属环编织的 3 阶锁子甲，基础护甲减伤 0–6，力量需求 14。",
                ItemCategory.Armor, false, true, false, 3, new(32, 176, 14, 12), AppearanceTier: 3),
            new(ItemDefinitionId.ArmorScale, "鳞甲", "鳞甲", "重型 4 阶鳞甲，基础护甲减伤 0–8，力量需求 16。",
                ItemCategory.Armor, false, true, false, 4, new(48, 176, 14, 11), AppearanceTier: 4),
            new(ItemDefinitionId.ArmorPlate, "板甲", "板甲", "顶级 5 阶全身板甲，基础护甲减伤 0–10，力量需求 18。",
                ItemCategory.Armor, false, true, false, 5, new(64, 176, 12, 12), AppearanceTier: 5),

            // --- 投掷 / 远程武器（原版 items.png 第 10–11 行坐标）---
            new(ItemDefinitionId.ThrowingStone, "投掷石", "投掷石", "随手捡起的尖石块，虽简陋但能有效远程消耗敌人（不黏附目标）。",
                ItemCategory.MissileWeapon, true, true, true, 1, new(48, 144, 12, 10), BaseUses: 5, Sticky: false, QuickSlottable: true),
            new(ItemDefinitionId.ThrowingKnife, "飞刀", "飞刀", "精准平衡的盗贼飞刀，远程突袭时造成极高下限伤害。",
                ItemCategory.MissileWeapon, true, true, true, 1, new(32, 144, 12, 13), SurpriseDamageFloorRatio: 0.75f, CustomMaxBase: 6, CustomMaxPerLevel: 2, BaseUses: 5, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.ThrowingSpike, "投掷铁刺", "投掷铁刺", "轻巧耐用的投掷铁刺，基础耐久高达 12 次。",
                ItemCategory.MissileWeapon, true, true, true, 1, new(16, 144, 11, 10), BaseUses: 12, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.FishingSpear, "鱼叉", "鱼叉", "2 阶重型投掷鱼叉，命中后可黏附于敌人身上。",
                ItemCategory.MissileWeapon, true, true, true, 2, new(64, 144, 11, 11), BaseUses: 8, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.ThrowingClub, "投掷棒", "投掷棒", "2 阶回旋木棒，结实耐用且命中后落地弹开。",
                ItemCategory.MissileWeapon, true, true, true, 2, new(96, 144, 12, 12), CustomMaxBase: 8, CustomMaxPerLevel: 2, BaseUses: 12, Sticky: false, QuickSlottable: true),
            new(ItemDefinitionId.Shuriken, "手里剑", "手里剑", "一些轻便到可以在移动时快速掷出的锋利星形金属刃片。",
                ItemCategory.MissileWeapon, true, true, true, 2, new(80, 144, 12, 12), CustomMaxBase: 8, CustomMaxPerLevel: 2, BaseUses: 5, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.ThrowingSpear, "投矛", "投矛", "这些有着非常纤细的木杆的轻便短矛是一种投掷武器，不适合用于近战。",
                ItemCategory.MissileWeapon, true, true, true, 3, new(112, 144, 13, 13), BaseUses: 8, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.Kunai, "苦无", "苦无", "技巧高深者能用这种小刀造成可观的伤害。",
                ItemCategory.MissileWeapon, true, true, true, 3, new(144, 144, 15, 15), CustomMaxBase: 12, CustomMaxPerLevel: 3, BaseUses: 8, Sticky: true, SurpriseDamageFloorRatio: 0.6f, QuickSlottable: true),
            new(ItemDefinitionId.Bolas, "流星索", "流星索", "这种造型特殊的远程武器造成的伤害不高，但能够有效迟滞目标的移动。",
                ItemCategory.MissileWeapon, true, true, true, 3, new(128, 144, 15, 14), CustomMaxBase: 9, CustomMaxPerLevel: 2, BaseUses: 5, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.Javelin, "标枪", "标枪", "这些大号投掷用长枪上的配重保证它们会以尖端为首飞向目标。",
                ItemCategory.MissileWeapon, true, true, true, 4, new(160, 144, 16, 16), BaseUses: 8, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.Tomahawk, "飞斧", "飞斧", "这些飞斧的锯刃只要卡在敌人身上就能造成流血的撕裂伤口。",
                ItemCategory.MissileWeapon, true, true, true, 4, new(176, 144, 13, 13), CustomMaxBase: 16, CustomMaxPerLevel: 3, BaseUses: 5, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.HeavyBoomerang, "重型回旋镖", "重型回旋镖", "这把大号回旋镖笨重难用，但能造成可观的伤害。",
                ItemCategory.MissileWeapon, true, true, true, 4, new(192, 144, 14, 14), CustomMaxBase: 16, CustomMaxPerLevel: 3, BaseUses: 5, QuickSlottable: true),
            new(ItemDefinitionId.Trident, "三叉戟", "三叉戟", "一把尖端有着三根致命尖叉的特大号投掷用长枪。威力极大，但也很重。",
                ItemCategory.MissileWeapon, true, true, true, 5, new(208, 144, 16, 16), BaseUses: 8, Sticky: true, QuickSlottable: true),
            new(ItemDefinitionId.ThrowingHammer, "投掷锤", "投掷锤", "这些重锤是用来扔向敌人的。其光滑的全金属构造让它们非常耐用。",
                ItemCategory.MissileWeapon, true, true, true, 5, new(224, 144, 12, 12), CustomMaxBase: 20, CustomMaxPerLevel: 5, BaseUses: 12, QuickSlottable: true),
            new(ItemDefinitionId.ForceCube, "震爆方石", "震爆方石", "这些奇形怪状的魔力方块小到可以握在你的手里，但出乎意料地非常重。",
                ItemCategory.MissileWeapon, true, true, true, 5, new(240, 144, 11, 12), BaseUses: 5, QuickSlottable: true),
            new(ItemDefinitionId.Dart, "飞镖", "飞镖", "轻便且永不损毁的经典铁飞镖，可反复回收使用。",
                ItemCategory.MissileWeapon, true, false, true, 1, new(0, 160, 15, 15), CustomMaxBase: 2, CustomMaxPerLevel: 2, BaseUses: 1000, Sticky: true, QuickSlottable: true),

            // --- 核心法杖（原版 items.png 第 14 行坐标 y=208, 14x14）---
            new(ItemDefinitionId.WandMagicMissile, "魔弹法杖", "魔弹法杖", "发射纯净奥术魔弹，命中后使其他低级法杖短时间内共享本杖强化等级。",
                ItemCategory.Wand, false, true, false, 0, new(0, 208, 14, 14), InitialCharges: 3, QuickSlottable: true),
            new(ItemDefinitionId.WandFireblast, "焰浪法杖", "焰浪法杖", "依据剩余充能一次性倾泻 1–3 格魔力喷射扇形烈焰，点燃路径并造成致残或麻痹。",
                ItemCategory.Wand, false, true, false, 0, new(16, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandLivingEarth, "灵壤法杖", "灵壤法杖", "击中敌人时积累岩甲，岩甲足够时唤出大地守卫。再次命中可为守卫治疗。",
                ItemCategory.Wand, false, true, false, 0, new(112, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandWarding, "哨卫法杖", "哨卫法杖", "在目标位置放置哨卫。对已有哨卫施放可升级或维修，所有哨卫共享能量上限。",
                ItemCategory.Wand, false, true, false, 0, new(160, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandRegrowth, "再生法杖", "再生法杖", "在扇形区域内生长草木并缠绕目标。三充能时可召出黄金莲，过度使用会使土壤贫瘠。",
                ItemCategory.Wand, false, true, false, 0, new(176, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandCorruption, "腐化法杖", "腐化法杖", "削弱敌人，或令虚弱的敌人转而为你战斗。",
                ItemCategory.Wand, false, true, false, 0, new(144, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandTransfusion, "注魂法杖", "注魂法杖", "魅惑敌人并获得屏障，对亡灵造成伤害。消耗生命治疗友军或受魅惑的敌人，多余治疗转为屏障。",
                ItemCategory.Wand, false, true, false, 0, new(192, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandCorrosion, "酸蚀法杖", "酸蚀法杖", "向目标格发射穿过生物的酸雾弹，毒雾会扩散并逐渐腐蚀其中的生物。",
                ItemCategory.Wand, false, true, false, 0, new(96, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandFrost, "冰霜法杖", "冰霜法杖", "发射寒霜魔弹施加寒冷减速，涉水目标多受两回合寒意，已有寒意会降低伤害。",
                ItemCategory.Wand, false, true, false, 0, new(32, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandLightning, "雷霆法杖", "雷霆法杖", "释放连锁闪电在临近敌人与积水间跳跃传导（涉水目标受全额伤害，贴身慎用）。",
                ItemCategory.Wand, false, true, false, 0, new(48, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandDisintegration, "解离法杖", "解离法杖", "射出穿透墙壁与多重敌人的毁灭射线，穿透目标和墙体越多伤害越高。",
                ItemCategory.Wand, false, true, false, 0, new(64, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandBlastWave, "冲击波法杖", "冲击波法杖", "在落点引爆强力冲击波，击退 3×3 范围内的目标并将撞墙者击晕麻痹。",
                ItemCategory.Wand, false, true, false, 0, new(128, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),
            new(ItemDefinitionId.WandPrismaticLight, "棱光法杖", "棱光法杖", "照亮沿途区域、揭示隐藏暗门与陷阱，并对命中目标概率施加致盲。",
                ItemCategory.Wand, false, true, false, 0, new(80, 208, 14, 14), InitialCharges: 2, QuickSlottable: true),

            // --- 12 种完整戒指（默认图块为宝石占位，单局由 RunIdentificationTable 绑定真实宝石外观）---
            new(ItemDefinitionId.RingAccuracy, "精准之戒", "神秘戒指", "每级提升 30% 近战与远程攻击命中率。",
                ItemCategory.Ring, false, true, false, 0, new(0, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingArcana, "奥术之戒", "神秘戒指", "每级提升 17.5% 武器附魔与护甲刻印的威力。",
                ItemCategory.Ring, false, true, false, 0, new(16, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingElements, "元素之戒", "神秘戒指", "每级提供 17.5% 燃烧/中毒/淤泥/寒霜等元素伤害与持续时间抗性。",
                ItemCategory.Ring, false, true, false, 0, new(32, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingEnergy, "能量之戒", "神秘戒指", "每级提升 17.5% 法杖自动充能速度。",
                ItemCategory.Ring, false, true, false, 0, new(48, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingEvasion, "闪避之戒", "神秘戒指", "每级提升 12.5% 闪避防御属性。",
                ItemCategory.Ring, false, true, false, 0, new(64, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingForce, "武力之戒", "神秘戒指", "大幅增强徒手搏击伤害，并在持握武器时按阶附加额外伤害。",
                ItemCategory.Ring, false, true, false, 0, new(80, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingFuror, "狂怒之戒", "神秘戒指", "每级提升 9.05% 攻击速度（+7 级接近双倍攻速）。",
                ItemCategory.Ring, false, true, false, 0, new(96, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingHaste, "疾速之戒", "神秘戒指", "每级提升 15% 移动速度。",
                ItemCategory.Ring, false, true, false, 0, new(112, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingMight, "根骨之戒", "神秘戒指", "佩戴时每级提供 +1 有效力量与 5% 最大生命上限加成。",
                ItemCategory.Ring, false, true, false, 0, new(128, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingSharpshooting, "神射之戒", "神秘戒指", "每级为投掷武器提供 +1 等效强化与 25% 耐久加成。",
                ItemCategory.Ring, false, true, false, 0, new(144, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingTenacity, "韧性之戒", "神秘戒指", "生命值越低减伤越强，每级最高减免 15% 受到的伤害。",
                ItemCategory.Ring, false, true, false, 0, new(160, 224, 8, 10), UsesAppearanceTable: true),
            new(ItemDefinitionId.RingWealth, "财富之戒", "神秘戒指", "每级提升 20% 击败敌人时的额外金币与战利品掉落率。",
                ItemCategory.Ring, false, true, false, 0, new(176, 224, 8, 10), UsesAppearanceTable: true),

            // --- 12 种完整药剂（单局由 RunIdentificationTable 随机绑定 12 种药瓶色）---
            new(ItemDefinitionId.PotionStrength, "力量药剂", "神秘药剂", "饮用后永久提升 1 点力量，使你能够驾驭更高阶装备。",
                ItemCategory.Potion, true, false, false, 0, new(16, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionHealing, "治疗药剂", "神秘药剂", "饮用后迅速恢复大量生命值，并清除流血与中毒状态。",
                ItemCategory.Potion, true, false, false, 0, new(0, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionMindVision, "灵视药剂", "神秘药剂", "20 回合内看穿墙壁迷雾，感应本层所有存活敌人的位置。",
                ItemCategory.Potion, true, false, false, 0, new(32, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionFrost, "冰霜药剂", "神秘药剂", "投掷碎裂后释放极寒气雾，冻结并减速 3×3 范围内的目标。",
                ItemCategory.Potion, true, false, false, 0, new(48, 352, 12, 14), UsesAppearanceTable: true, HarmfulPotion: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionLiquidFlame, "液火药剂", "神秘药剂", "投掷碎裂后化为猛烈火海，点燃 3×3 范围内的草丛与目标。",
                ItemCategory.Potion, true, false, false, 0, new(64, 352, 12, 14), UsesAppearanceTable: true, HarmfulPotion: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionToxicGas, "毒气药剂", "神秘药剂", "投掷后释放扩散的毒气，持续伤害处在雾中的生物。",
                ItemCategory.Potion, true, false, false, 0, new(80, 352, 12, 14), UsesAppearanceTable: true, HarmfulPotion: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionHaste, "极速药剂", "神秘药剂", "20 回合内移动速度提升至 3 倍，轻松拉扯或脱离险境。",
                ItemCategory.Potion, true, false, false, 0, new(96, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionInvisibility, "隐形药剂", "神秘药剂", "20 回合内隐匿身形不被敌人察觉，主动进攻将打破隐身并触发必中突袭。",
                ItemCategory.Potion, true, false, false, 0, new(112, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionLevitation, "浮空药剂", "神秘药剂", "饮用后浮空 20 回合。投掷后释放令人眩晕的气体。",
                ItemCategory.Potion, true, false, false, 0, new(128, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionParalyticGas, "麻痹药剂", "神秘药剂", "投掷后释放扩散的黄雾，使雾中的生物麻痹。",
                ItemCategory.Potion, true, false, false, 0, new(144, 352, 12, 14), UsesAppearanceTable: true, HarmfulPotion: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionPurity, "净化药剂", "神秘药剂", "投掷后清除附近的气体。饮用后获得 20 回合的气体免疫。",
                ItemCategory.Potion, true, false, false, 0, new(160, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.PotionExperience, "经验药剂", "神秘药剂", "浓缩的战斗经验，饮用后立即获得升至下一级所需的全部经验值。",
                ItemCategory.Potion, true, false, false, 0, new(176, 352, 12, 14), UsesAppearanceTable: true, QuickSlottable: true),

            // --- 12 种完整卷轴（单局由 RunIdentificationTable 随机绑定 12 种卢恩符文）---
            new(ItemDefinitionId.ScrollUpgrade, "升级卷轴", "符文卷轴", "强化一件武器、护甲、法杖、戒指或投掷武器 +1，解除诅咒并按阶降低力量需求。",
                ItemCategory.Scroll, true, false, false, 0, new(0, 304, 15, 14), UsesAppearanceTable: true, ScrollRequiresItemTarget: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollIdentify, "鉴定卷轴", "符文卷轴", "立即揭示一件未鉴定装备、法杖、戒指或未知药剂/卷轴类型的真实属性。",
                ItemCategory.Scroll, true, false, false, 0, new(16, 304, 15, 14), UsesAppearanceTable: true, ScrollRequiresItemTarget: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollRemoveCurse, "祛邪卷轴", "符文卷轴", "清除一件武器、护甲、法杖或戒指上的诅咒，并揭示其是否受诅咒。",
                ItemCategory.Scroll, true, false, false, 0, new(32, 304, 15, 14), UsesAppearanceTable: true, ScrollRequiresItemTarget: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollMirrorImage, "镜像卷轴", "符文卷轴", "在身旁最多召唤两个镜像，协助你攻击敌人。",
                ItemCategory.Scroll, true, false, false, 0, new(48, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollRecharging, "充能卷轴", "符文卷轴", "30 回合内为随身携带的所有法杖大幅加速充能（每回合额外 +0.25 充能）。",
                ItemCategory.Scroll, true, false, false, 0, new(64, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollTeleportation, "传送卷轴", "符文卷轴", "立即将英雄随机传送至本层另一处安全可达区域（优先未探索房间）。",
                ItemCategory.Scroll, true, false, false, 0, new(80, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollLullaby, "催眠卷轴", "符文卷轴", "奏响轻柔催眠曲令视野内敌人昏昏欲睡，并舒缓恢复英雄体力。",
                ItemCategory.Scroll, true, false, false, 0, new(96, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollMagicMapping, "探地卷轴", "符文卷轴", "瞬间测绘整层地形并揭示全部隐藏暗门与隐藏陷阱。",
                ItemCategory.Scroll, true, false, false, 0, new(112, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollRage, "盛怒卷轴", "符文卷轴", "发出震耳怒吼惊动整层怪物，令视野内敌人陷入狂躁并暴露行踪。",
                ItemCategory.Scroll, true, false, false, 0, new(128, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollRetribution, "复仇卷轴", "符文卷轴", "根据已损生命比例向视野内所有敌人倾泻毁灭圣光（同时致盲自身与敌人）。",
                ItemCategory.Scroll, true, false, false, 0, new(144, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollTerror, "恐惧卷轴", "符文卷轴", "释放摄魂黑光令视野内所有非 Boss 敌人陷入 20 回合恐惧四散逃窜。",
                ItemCategory.Scroll, true, false, false, 0, new(160, 304, 15, 14), UsesAppearanceTable: true, QuickSlottable: true),
            new(ItemDefinitionId.ScrollTransmutation, "嬗变卷轴", "符文卷轴", "将一瓶药剂或一张卷轴在普通与异域形态间转换，也可随机改变装备、法杖、戒指或一粒种子。",
                ItemCategory.Scroll, true, false, false, 0, new(176, 304, 15, 14), UsesAppearanceTable: true, ScrollRequiresItemTarget: true, QuickSlottable: true),

            // --- 基础容器、食物与货币 ---
            new(ItemDefinitionId.Waterskin, "水袋", "水袋", "可储存最多 20 滴露珠，每滴恢复 5% 最大生命。",
                ItemCategory.Waterskin, false, false, true, 0, new(0, 480, 16, 14), QuickSlottable: true),
            new(ItemDefinitionId.Gold, "金币", "金币", "地牢通用货币。",
                ItemCategory.Currency, true, false, true, 0, new(32, 16, 15, 13)),
            new(ItemDefinitionId.Dewdrop, "露珠", "露珠", "清澈的露珠，自动注入水袋或直接回血。",
                ItemCategory.Dewdrop, true, false, true, 0, new(80, 16, 10, 9)),

            // --- 按层钥匙（原版 items.png 第 4 行 y=48，col 7..10，8x14）---
            new(ItemDefinitionId.IronKey, "铁钥匙", "铁钥匙", "可打开本层一扇上锁的铁门。",
                ItemCategory.Key, true, false, true, 0, new(112, 48, 8, 14)),
            new(ItemDefinitionId.GoldenKey, "金钥匙", "金钥匙", "可打开本层一个上锁的金宝箱。",
                ItemCategory.Key, true, false, true, 0, new(128, 48, 8, 14)),
            new(ItemDefinitionId.CrystalKey, "水晶钥匙", "水晶钥匙", "可开启本层一扇水晶门或一只水晶宝箱。",
                ItemCategory.Key, true, false, true, 0, new(144, 48, 8, 14)),
            new(ItemDefinitionId.WornKey, "磨损钥匙", "磨损钥匙", "开启 Boss 层封印出口的古老钥匙。",
                ItemCategory.Key, true, false, true, 0, new(160, 48, 8, 14)),

            // --- 12 种植物种子（原版 items.png 第 25 行 y=384，10x10）---
            new(ItemDefinitionId.SeedRotberry, "腐莓种子", "腐莓种子", "掷出后种下腐莓灌木，枯萎时返还种子，踩踏时释放毒气。",
                ItemCategory.Seed, true, false, true, 0, new(0, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedFirebloom, "烈焰花种子", "烈焰花种子", "掷出后种下烈焰花，触发时瞬间引燃目标及周围易燃物。",
                ItemCategory.Seed, true, false, true, 0, new(16, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedSwiftthistle, "迅捷蓟种子", "迅捷蓟种子", "掷出后种下迅捷蓟，踩踏时暂停时间，期间踩踏的植物和陷阱延后触发。",
                ItemCategory.Seed, true, false, true, 0, new(32, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedSungrass, "阳草种子", "阳草种子", "掷出后种下阳草，停留在原地时持续恢复生命。",
                ItemCategory.Seed, true, false, true, 0, new(48, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedIcecap, "冰冠花种子", "冰冠花种子", "掷出后种下冰冠花，触发时冰冻 3×3 范围内的生物并扑灭火焰。",
                ItemCategory.Seed, true, false, true, 0, new(64, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedStormvine, "风暴藤种子", "风暴藤种子", "掷出后种下风暴藤，触发时使生物眩晕，移动时随机转向。",
                ItemCategory.Seed, true, false, true, 0, new(80, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedSorrowmoss, "悲伤苔种子", "悲伤苔种子", "掷出后种下悲伤苔，触发时施加剧烈中毒效果。",
                ItemCategory.Seed, true, false, true, 0, new(96, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedMageroyal, "魔皇草种子", "魔皇草种子", "掷出后种下魔皇草，踩踏时清除中毒、残废、流血、致盲、眩晕和迟缓。",
                ItemCategory.Seed, true, false, true, 0, new(112, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedEarthroot, "地根草种子", "地根草种子", "掷出后种下地根草，踩踏时获得草根护甲，离开原地后失效。",
                ItemCategory.Seed, true, false, true, 0, new(128, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedStarflower, "星花种子", "星花种子", "掷出后种下星花，踩踏时赋予 30 回合祝福。",
                ItemCategory.Seed, true, false, true, 0, new(144, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedFadeleaf, "消逝叶种子", "消逝叶种子", "掷出后种下消逝叶，触发时将生物随机传送至本层他处。",
                ItemCategory.Seed, true, false, true, 0, new(160, 384, 10, 10), QuickSlottable: true),
            new(ItemDefinitionId.SeedBlindweed, "致盲草种子", "致盲草种子", "掷出后种下致盲草，触发时使生物失明并残废。",
                ItemCategory.Seed, true, false, true, 0, new(176, 384, 10, 10), QuickSlottable: true)
        };

        // 镜中巨剑继承巨剑的全部战斗属性。+3 和附魔只来自金库奖励。
        var mirrorSword = list.Single(d => d.Id == ItemDefinitionId.Greatsword) with { Id = ItemDefinitionId.MirrorSword };
        Definitions = list.Append(mirrorSword)
            .Concat(FoodRules.Definitions)
            .Concat(PotionRules.Definitions)
            .Concat(ScrollRules.Definitions)
            .Concat(RunestoneRules.Definitions)
            .Concat(ConsumableRules.Definitions)
            .Concat(DartRules.Definitions)
            .Concat(ClassArmorRules.Definitions)
            .Concat(ArtifactRules.Definitions)
            .Concat(TrinketRules.Definitions)
            .Concat(QuestItemRules.Definitions)
            .Concat(AlchemyItems.Definitions)
            .ToDictionary(d => d.Id, StringComparer.Ordinal);
    }

    public static bool TryGet(string? definitionId, out ItemDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definitionId))
        {
            definition = null!;
            return false;
        }
        return Definitions.TryGetValue(definitionId, out definition!);
    }

    public static ItemDefinition Get(string definitionId) =>
        TryGet(definitionId, out var def)
            ? def
            : throw new KeyNotFoundException($"Unknown item definition id '{definitionId}'.");

    public static string GetStarterWeaponId(string? heroClassId) => (heroClassId ?? "warrior").ToLowerInvariant() switch
    {
        "mage" => ItemDefinitionId.MagesStaff,
        "rogue" => ItemDefinitionId.Dagger,
        "huntress" => ItemDefinitionId.Gloves,
        "duelist" => ItemDefinitionId.Rapier,
        "cleric" => ItemDefinitionId.Cudgel,
        _ => ItemDefinitionId.WornShortsword
    };

    /// <summary>
    /// 按原版 HeroClass.java 返回各职业初始投掷武器及数量（战士 3 投掷石、盗贼 3 飞刀、决斗家 2 铁刺）。
    /// </summary>
    public static (string DefinitionId, int Quantity)? GetStarterMissile(string? heroClassId) => (heroClassId ?? "warrior").ToLowerInvariant() switch
    {
        "warrior" => (ItemDefinitionId.ThrowingStone, 3),
        "rogue" => (ItemDefinitionId.ThrowingKnife, 3),
        "duelist" => (ItemDefinitionId.ThrowingSpike, 2),
        _ => null
    };

    /// <summary>
    /// 按原版 HeroClass.initMage 为法师的初始魔杖注入魔弹（4/4 充能）。
    /// </summary>
    public static string? GetStarterWandId(string? heroClassId) =>
        string.Equals(heroClassId, "mage", StringComparison.OrdinalIgnoreCase)
            ? ItemDefinitionId.WandMagicMissile
            : null;

    public static IReadOnlyList<string> AllPotionIds { get; } =
    [
        ItemDefinitionId.PotionStrength,
        ItemDefinitionId.PotionHealing,
        ItemDefinitionId.PotionMindVision,
        ItemDefinitionId.PotionFrost,
        ItemDefinitionId.PotionLiquidFlame,
        ItemDefinitionId.PotionToxicGas,
        ItemDefinitionId.PotionHaste,
        ItemDefinitionId.PotionInvisibility,
        ItemDefinitionId.PotionLevitation,
        ItemDefinitionId.PotionParalyticGas,
        ItemDefinitionId.PotionPurity,
        ItemDefinitionId.PotionExperience
    ];

    public static IReadOnlyList<string> AllScrollIds { get; } =
    [
        ItemDefinitionId.ScrollUpgrade,
        ItemDefinitionId.ScrollIdentify,
        ItemDefinitionId.ScrollRemoveCurse,
        ItemDefinitionId.ScrollMirrorImage,
        ItemDefinitionId.ScrollRecharging,
        ItemDefinitionId.ScrollTeleportation,
        ItemDefinitionId.ScrollLullaby,
        ItemDefinitionId.ScrollMagicMapping,
        ItemDefinitionId.ScrollRage,
        ItemDefinitionId.ScrollRetribution,
        ItemDefinitionId.ScrollTerror,
        ItemDefinitionId.ScrollTransmutation
    ];

    public static IReadOnlyList<string> AllRingIds { get; } =
    [
        ItemDefinitionId.RingAccuracy,
        ItemDefinitionId.RingArcana,
        ItemDefinitionId.RingElements,
        ItemDefinitionId.RingEnergy,
        ItemDefinitionId.RingEvasion,
        ItemDefinitionId.RingForce,
        ItemDefinitionId.RingFuror,
        ItemDefinitionId.RingHaste,
        ItemDefinitionId.RingMight,
        ItemDefinitionId.RingSharpshooting,
        ItemDefinitionId.RingTenacity,
        ItemDefinitionId.RingWealth
    ];

    public static IReadOnlyList<string> AllWandIds { get; } =
    [
        ItemDefinitionId.WandMagicMissile, ItemDefinitionId.WandLightning, ItemDefinitionId.WandDisintegration,
        ItemDefinitionId.WandFireblast, ItemDefinitionId.WandCorrosion, ItemDefinitionId.WandBlastWave,
        ItemDefinitionId.WandLivingEarth, ItemDefinitionId.WandFrost, ItemDefinitionId.WandPrismaticLight,
        ItemDefinitionId.WandWarding, ItemDefinitionId.WandTransfusion, ItemDefinitionId.WandCorruption,
        ItemDefinitionId.WandRegrowth
    ];

    public static IReadOnlyList<string> TransmutableWandIds => AllWandIds;

    public static IReadOnlyList<string> AllSeedIds { get; } =
    [
        ItemDefinitionId.SeedRotberry,
        ItemDefinitionId.SeedFirebloom,
        ItemDefinitionId.SeedSwiftthistle,
        ItemDefinitionId.SeedSungrass,
        ItemDefinitionId.SeedIcecap,
        ItemDefinitionId.SeedStormvine,
        ItemDefinitionId.SeedSorrowmoss,
        ItemDefinitionId.SeedMageroyal,
        ItemDefinitionId.SeedEarthroot,
        ItemDefinitionId.SeedStarflower,
        ItemDefinitionId.SeedFadeleaf,
        ItemDefinitionId.SeedBlindweed
    ];
}
