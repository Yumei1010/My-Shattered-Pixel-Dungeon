/*
 * Shattered Pixel Dungeon 4.0.3, items/potions and items/potions/exotic,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ItemDefinitionId
{
    public const string PotionMastery = "potion_of_mastery";
    public const string PotionShielding = "potion_of_shielding";
    public const string PotionMagicalSight = "potion_of_magical_sight";
    public const string PotionSnapFreeze = "potion_of_snap_freeze";
    public const string PotionDragonsBreath = "potion_of_dragons_breath";
    public const string PotionCorrosiveGas = "potion_of_corrosive_gas";
    public const string PotionStamina = "potion_of_stamina";
    public const string PotionShroudingFog = "potion_of_shrouding_fog";
    public const string PotionStormClouds = "potion_of_storm_clouds";
    public const string PotionEarthenArmor = "potion_of_earthen_armor";
    public const string PotionCleansing = "potion_of_cleansing";
    public const string PotionDivineInspiration = "potion_of_divine_inspiration";
}

public sealed record PendingPotion(int ItemId, string DefinitionId);

public static class PotionRules
{
    private sealed record Pair(string Regular, string Exotic, string Name, string Effect, bool Throw = false);

    private static readonly Pair[] Pairs =
    [
        new(PotionStrength, PotionMastery, "肌肉记忆合剂", "选一件武器或护甲，永久降低 2 点力量需求。同一件装备只能使用一次。"),
        new(PotionHealing, PotionShielding, "奥术护盾合剂", "获得相当于生命上限 60% 再加 10 点的临时屏障。"),
        new(PotionMindVision, PotionMagicalSight, "魔能透视合剂", "解除失明，50 回合内透视周围 12 格。"),
        new(PotionFrost, PotionSnapFreeze, "极速冰冻合剂", "立即冻结周围的生物，并用冰封住它们的双脚。", true),
        new(PotionLiquidFlame, PotionDragonsBreath, "火龙吐息合剂", "向选定方向喷出最远 6 格的扇形火焰，点燃并致残目标。"),
        new(PotionToxicGas, PotionCorrosiveGas, "腐蚀酸雾合剂", "释放扩散的酸雾，使接触者受到逐渐加重的腐蚀伤害。", true),
        new(PotionHaste, PotionStamina, "精力回复合剂", "100 回合内移动速度提高 50%。"),
        new(PotionInvisibility, PotionShroudingFog, "暗夜迷雾合剂", "释放遮蔽敌方视野的迷雾。", true),
        new(PotionLevitation, PotionStormClouds, "暴风骤雨合剂", "雨云扑灭火焰，淹没地面与陷阱。", true),
        new(PotionParalyticGas, PotionEarthenArmor, "大地护甲合剂", "获得随等级增强的树肤，每 50 回合衰减一层。"),
        new(PotionPurity, PotionCleansing, "全面净化合剂", "消除负面状态，恢复饱食度并短暂免疫负面效果。可投向生物。"),
        new(PotionExperience, PotionDivineInspiration, "神意启发合剂", "为选中的天赋阶层增加 2 点天赋点。每阶只能提升一次。")
    ];

    private static readonly Dictionary<string, Pair> Exotic = Pairs.ToDictionary(p => p.Exotic, StringComparer.Ordinal);
    internal static IEnumerable<ItemDefinition> Definitions => Pairs.Select((p, i) =>
        new ItemDefinition(p.Exotic, p.Name, "神秘合剂", p.Effect, ItemCategory.Potion, true, false, false, 0,
            new(i * 16, 368, 12, 14), UsesAppearanceTable: true, HarmfulPotion: p.Throw, QuickSlottable: true));

    // 外观和知识共享普通药剂的键，堆叠、快捷槽与使用始终保留各自的物品 ID。
    public static string Counterpart(string id)
    {
        var pair = Pairs.First(p => p.Regular == id || p.Exotic == id);
        return pair.Regular == id ? pair.Exotic : pair.Regular;
    }

    public static string KnowledgeKey(string id) => Exotic.TryGetValue(id, out var pair) ? pair.Regular : id;
    public static bool NeedsChoice(string id) => id is PotionMastery or PotionDragonsBreath or PotionDivineInspiration;
    public static bool CanThrow(ItemDefinition def) => def.HarmfulPotion ||
        def.Id is PotionPurity or PotionLevitation or PotionCleansing;
    public static bool Unique(string id) => id is PotionStrength or PotionMastery;
}
