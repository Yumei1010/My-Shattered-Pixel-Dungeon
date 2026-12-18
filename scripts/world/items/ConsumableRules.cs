/*
 * Shattered Pixel Dungeon 4.0.3, items/bombs, items, actors/mobs/Bee and actors/hero/Hero,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ItemDefinitionId
{
    public const string Bomb = "bomb";
    public const string DoubleBomb = "double_bomb";
    public const string Firebomb = "firebomb";
    public const string FrostBomb = "frost_bomb";
    public const string RegrowthBomb = "regrowth_bomb";
    public const string SmokeBombItem = "smoke_bomb";
    public const string FlashBangBomb = "flash_bang_bomb";
    public const string HolyBomb = "holy_bomb";
    public const string WoollyBomb = "woolly_bomb";
    public const string Noisemaker = "noisemaker";
    public const string ArcaneBomb = "arcane_bomb";
    public const string ShrapnelBomb = "shrapnel_bomb";
    public const string Ankh = "ankh";
    public const string BlessedAnkh = "ankh__blessed";
    public const string Honeypot = "honeypot";
    public const string ShatteredPot = "shattered_pot";
    public const string Torch = "torch";
}

public static class ConsumableRules
{
    internal static IEnumerable<ItemDefinition> Definitions =>
    [
        Explosive(Bomb, 0, "炸弹", "点燃投掷后两回合爆炸，破坏相邻地形和物品。"),
        Explosive(DoubleBomb, 1, "一对炸弹", "拾取后获得两枚普通炸弹。"),
        Explosive(Firebomb, 2, "燃烧弹", "爆炸后在两格内点燃烈火。"),
        Explosive(FrostBomb, 3, "冰霜炸弹", "爆炸后冻结两格内的生物和物品。"),
        Explosive(RegrowthBomb, 4, "再生炸弹", "在三格内催生植物，治疗友军并使生物扎根。"),
        Explosive(SmokeBombItem, 5, "烟雾弹", "爆炸后产生遮挡敌人视线的浓烟。"),
        Explosive(FlashBangBomb, 6, "闪光弹", "爆炸后电击并麻痹两格内的生物。"),
        Explosive(HolyBomb, 7, "神圣炸弹", "爆炸对亡灵和恶魔造成额外伤害。"),
        Explosive(WoollyBomb, 8, "绵绵炸弹", "爆炸后在四格内召唤魔法绵羊。"),
        Explosive(Noisemaker, 9, "噪音地雷", "启动后反复吸引敌人，生物踏上时爆炸。"),
        Explosive(ArcaneBomb, 10, "奥术炸弹", "忽略护甲伤害两格内的生物，保留地形和物品。"),
        Explosive(ShrapnelBomb, 11, "破片炸弹", "破片击中八格视野内的生物，保留地形和物品。"),
        Utility(Ankh, "重生十字架", "阵亡后可保留两件物品复活。可用一整袋露水祝福。", new(0, 48, 10, 16), false),
        Utility(BlessedAnkh, "受祝福的十字架", "阵亡时原地恢复四分之一生命，短暂无敌，保留全部物品。", new(0, 48, 10, 16), false),
        Utility(Torch, "火把", "点燃后提供 250 回合照明。", new(48, 48, 12, 15)),
        Utility(Honeypot, "蜂蜜罐", "投掷或打碎，释放守护碎罐的蜜蜂。", new(80, 48, 14, 12)),
        Utility(ShatteredPot, "破碎蜂蜜罐", "蜜蜂会追逐携带碎罐的人。", new(96, 48, 14, 12))
    ];

    private static ItemDefinition Explosive(string id, int col, string name, string effect) =>
        new(id, name, name, effect, ItemCategory.Bomb, id != DoubleBomb, false, true, 0,
            new(col * 16, 80, col == 1 ? 14 : col is >= 2 and <= 5 ? 13 : 10, col is >= 2 and <= 5 ? 12 : 13),
            QuickSlottable: id != DoubleBomb);

    private static ItemDefinition Utility(string id, string name, string effect, ItemSpriteRect sprite, bool stacks = true) =>
        new(id, name, name, effect, ItemCategory.Utility, stacks, false, true, 0, sprite, QuickSlottable: stacks);

    public static bool CanKeep(ItemDefinition def) => def.Category != ItemCategory.Bag && def.Id is not (Ankh or BlessedAnkh);
    public static bool Aim(ItemDefinition def) => def.Category == ItemCategory.Bomb || def.Id is Honeypot or ShatteredPot;
    public static int Radius(string id) => id switch
    {
        Bomb or DoubleBomb => 1, RegrowthBomb => 3, ShrapnelBomb => 8, _ => 2
    };
    public static bool Destructive(string id) => id is not (ArcaneBomb or ShrapnelBomb or RegrowthBomb);

    public static int DropsNeeded(int hp, int maximum, int available) =>
        Math.Clamp((int)MathF.Ceiling((maximum - hp) * 20f / maximum - 0.01f), 1, available);
    public static int DewHealing(int hp, int maximum, int drops) =>
        Math.Min(maximum - hp, (int)MathF.Floor(maximum * 0.05f * drops + 0.5f));
}
