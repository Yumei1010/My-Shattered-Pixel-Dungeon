/*
 * Shattered Pixel Dungeon 4.0.3, items/food, items/Generator and items/potions/Potion, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class FoodRules
{
    private sealed record Food(ItemDefinition Definition, int Energy);

    private static Food Meal(string id, string name, int energy, ItemSpriteRect sprite, string effect = "", string? description = null)
    {
        description ??= energy == 0 ? effect : $"恢复 {energy} 点饱食度。{effect}";
        return new(new ItemDefinition(id, name, name, description, ItemCategory.Food, true, false, true, 0, sprite,
            QuickSlottable: id != Blandfruit), energy);
    }

    private static Food Fruit(string id, string name) =>
        Meal(id, name, 450, new(128, 432, 9, 12), Shatters(id) ? "食用或投掷可释放药效，投碎后留下果块。" : "食用时释放药效。");

    private static readonly Dictionary<string, Food> Foods = new Food[]
    {
        Meal(MysteryMeat, "神秘生肉", 150, new(0, 432, 15, 11), description: "从深水食人鱼身上切下的生肉，直接食用恢复 150 饱食度但可能触发未知效果。"),
        Meal(ChargrilledMeat, "烤肉", 150, new(16, 432, 15, 11)),
        Meal(StewedMeat, "炖肉", 150, new(32, 432, 15, 11)),
        Meal(SmallRation, "小包口粮", 150, new(48, 432, 14, 11)),
        Meal(FrozenCarpaccio, "冷冻生肉片", 150, new(64, 432, 15, 11), "可能获得额外益处。"),
        Meal(Ration, "口粮", 300, new(80, 432, 16, 12), description: "干粮一份，食用耗时 3 回合并恢复饱食度。"),
        Meal(Pasty, "馅饼", 450, new(96, 432, 16, 11)),
        Meal(MeatPie, "全肉大饼", 900, new(112, 432, 16, 12), "饱腹期间暂停饥饿并额外回血。"),
        Meal(Blandfruit, "无味果", 0, new(128, 432, 9, 12), "需要先与种子一起烹饪。"),
        Meal(BlandfruitChunks, "无味果块", 450, new(144, 432, 14, 6)),
        Meal(Berry, "地牢浆果", 100, new(160, 432, 9, 11), "吃两颗后掉落一粒种子。"),
        Meal(PhantomMeat, "幻影鱼肉", 450, new(176, 432, 15, 11), "获得树肤和隐形，恢复生命并解除多种异常。"),
        Meal(SupplyRation, "备用口粮", 200, new(192, 432, 16, 12), "额外恢复 5 点生命。"),
        Meal(LunarFish, "清蒸荷叶鱼", 300, new(0, 448, 16, 12), "还会留下一份余鱼。"),
        Meal(FishLeftover, "余鱼", 150, new(16, 448, 16, 12)),
        Meal(ChocolateAmulet, "Yendor护符？", 450, new(32, 448, 16, 16)),
        Meal(EasterEgg, "复活节彩蛋", 450, new(48, 448, 12, 14)),
        Meal(RainbowPotion, "虹色药剂", 450, new(64, 448, 12, 14), "魅惑相邻的一名普通敌人。"),
        Meal(ShatteredCake, "绿色蛋糕", 450, new(80, 448, 14, 13), "获得经验。"),
        Meal(PumpkinPie, "南瓜派", 450, new(96, 448, 16, 12), "恢复少量生命。"),
        Meal(VanillaCake, "蓝色蛋糕", 450, new(112, 448, 14, 13), "获得经验。"),
        Meal(CandyCane, "拐杖糖", 450, new(128, 448, 13, 16), "为法杖充能。"),
        Meal(SparklingPotion, "气泡药剂", 450, new(144, 448, 7, 16), "获得临时屏障。"),
        Fruit(Sunfruit, "阳光果"), Fruit(Rotfruit, "腐朽果"), Fruit(Earthfruit, "地缚果"),
        Fruit(Blindfruit, "目盲果"), Fruit(Firefruit, "火焰果"), Fruit(Icefruit, "冰霜果"),
        Fruit(Fadefruit, "渐隐果"), Fruit(Sorrowfruit, "忧伤果"), Fruit(Stormfruit, "暴风果"),
        Fruit(Dreamfruit, "法皇果"), Fruit(Starfruit, "星陨果"), Fruit(Swiftfruit, "速行果")
    }.ToDictionary(f => f.Definition.Id, StringComparer.Ordinal);

    internal static IEnumerable<ItemDefinition> Definitions => Foods.Values.Select(f => f.Definition);
    public static int Energy(string id) => Foods[id].Energy;
    public static bool IsSnack(string id) => id is Berry or SupplyRation;
    public static bool DefaultThrow(string id) => id is Firefruit or Sorrowfruit or Earthfruit or Icefruit;
    public static bool Shatters(string id) => DefaultThrow(id) || id is Stormfruit or Dreamfruit;
}
