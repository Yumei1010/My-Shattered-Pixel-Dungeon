/*
 * Shattered Pixel Dungeon 4.0.3, Dart.java and TippedDart.java, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static class DartRules
{
    private static ItemDefinition Tip(string id, string name, string description, ItemSpriteRect sprite) =>
        new(id, name, name, description, ItemCategory.MissileWeapon, true, false, true, 2, sprite,
            CustomMaxBase: 2, CustomMaxPerLevel: 2, BaseUses: id == ItemDefinitionId.RotDart ? 5 : 1,
            Sticky: true, QuickSlottable: true);

    private static readonly Dictionary<string, ItemDefinition> BySeed = new(StringComparer.Ordinal)
    {
        [ItemDefinitionId.SeedRotberry] = Tip(ItemDefinitionId.RotDart, "腐莓飞镖",
            "这种恶毒的飞镖上涂着一种由腐莓制成的酸蚀毒膏，能够蚀穿飞镖触及的任何事物。其上的蚀毒异常强大，寻常敌人触之即死，但强敌可消去其大半功效。相较于其他涂药飞镖，这类飞镖上的涂药药效更加耐用，但其耐用度无法被外力进一步提升。", new(16, 160, 15, 15)),
        [ItemDefinitionId.SeedSungrass] = Tip(ItemDefinitionId.HealingDart, "治疗飞镖",
            "这些飞镖上涂着一种由阳春草制成的药物，能强效治疗目标的伤势。这只飞镖仍能对敌人造成伤害，但不会伤及盟友 。", new(64, 160, 15, 15)),
        [ItemDefinitionId.SeedFadeleaf] = Tip(ItemDefinitionId.DisplacingDart, "传送飞镖",
            "这些飞镖上涂着一种由消逝草制成的药物，能把目标传送走一小段距离。", new(176, 160, 15, 15)),
        [ItemDefinitionId.SeedIcecap] = Tip(ItemDefinitionId.ChillingDart, "寒霜飞镖",
            "这些飞镖上涂着一种由冰冠花制成的药物，能显著地冻伤目标。", new(80, 160, 15, 15)),
        [ItemDefinitionId.SeedFirebloom] = Tip(ItemDefinitionId.IncendiaryDart, "燃烧飞镖",
            "这些飞镖上涂着一种由烈焰花制成的药物，命中后会燃起烈焰。", new(32, 160, 15, 15)),
        [ItemDefinitionId.SeedSorrowmoss] = Tip(ItemDefinitionId.PoisonDart, "毒液飞镖",
            "这些飞镖上涂着一种由断肠苔制成的药物，能使目标中毒。", new(112, 160, 15, 15)),
        [ItemDefinitionId.SeedSwiftthistle] = Tip(ItemDefinitionId.AdrenalineDart, "激素飞镖",
            "这些飞镖上涂着一种由速行蓟制成的药物。当目标为友方时，其移动速度和攻击速度都会有所提升，若为敌方则会短暂降低其移动速度。这只飞镖仍能对敌人造成伤害，但不会伤及盟友。", new(48, 160, 15, 15)),
        [ItemDefinitionId.SeedBlindweed] = Tip(ItemDefinitionId.BlindingDart, "致盲飞镖",
            "这些飞镖上涂着一种由致盲草制成的药物，能让目标失明一小段时间。药效比新鲜的致盲草弱，不会让目标迷失方向，所以目标会记住你之前在的位置。", new(192, 160, 15, 15)),
        [ItemDefinitionId.SeedStormvine] = Tip(ItemDefinitionId.ShockingDart, "电击飞镖",
            "这些飞镖上涂着一种由风暴藤制成的药物，能让目标受到强烈的电击。", new(96, 160, 15, 15)),
        [ItemDefinitionId.SeedEarthroot] = Tip(ItemDefinitionId.ParalyticDart, "麻痹飞镖",
            "这些飞镖上涂着一种由地缚根制成的药物，能让目标无助地麻痹一小段时间。", new(144, 160, 15, 15)),
        [ItemDefinitionId.SeedMageroyal] = Tip(ItemDefinitionId.CleansingDart, "净化飞镖",
            "这些飞镖上涂着一种由魔皇草制成的药物，能使友军暂时对所有负面效果免疫，也可以清除敌人身上的增益效果。敌人甚至会暂时忘记它正在攻击或逃离你。这只飞镖仍能对敌人造成伤害，但不会伤及盟友。", new(128, 160, 15, 15)),
        [ItemDefinitionId.SeedStarflower] = Tip(ItemDefinitionId.HolyDart, "神圣飞镖",
            "这些飞镖上涂着一种由星陨花制成的药物，能向目标体内注入神圣能量。友方或常规敌人将因此进入赐福状态，而亡灵或恶魔类敌人则会受到大量伤害。这只飞镖仍能对敌人造成伤害，但不会伤及盟友。", new(160, 160, 15, 15)),
    };

    private static readonly HashSet<string> Tips = BySeed.Values.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
    internal static IEnumerable<ItemDefinition> Definitions => BySeed.Values;
    public static bool IsTipped(string id) => Tips.Contains(id);
    public static bool IsDart(string id) => id == ItemDefinitionId.Dart || IsTipped(id);
    // Generator.SEED 的默认权重：腐莓 0、星陨花 1、其余各 2。
    private static readonly string[] WeightedTips = BySeed.Values
        .SelectMany(d => Enumerable.Repeat(d.Id, d.Id switch
        {
            ItemDefinitionId.RotDart => 0,
            ItemDefinitionId.HolyDart => 1,
            _ => 2
        })).ToArray();

    public static string RollDifferentTip(string current, IRandomStream rng)
    {
        string result;
        do result = WeightedTips[(int)rng.NextFloat(WeightedTips.Length)];
        while (result == current);
        return result;
    }

    public static string? TipForSeed(string seed) => BySeed.GetValueOrDefault(seed)?.Id;
}
