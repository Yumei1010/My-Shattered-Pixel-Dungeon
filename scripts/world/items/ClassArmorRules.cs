/*
 * Shattered Pixel Dungeon 4.0.3, items/armor/ClassArmor, items/KingsCrown, actors/hero/HeroClass,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using System.Collections.Immutable;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.world.items.ArmorAbility;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum ArmorAbility
{
    HeroicLeap = 1, Shockwave = 2, Endure = 3,
    ElementalBlast = 4, WildMagic = 5, WarpBeacon = 6,
    SmokeBomb = 7, DeathMark = 8, ShadowClone = 9,
    SpectralBlades = 10, NaturesPower = 11, SpiritHawk = 12,
    Challenge = 13, ElementalStrike = 14, Feint = 15,
    AscendedForm = 16, Trinity = 17, PowerOfMany = 18
}

public readonly record struct ClassArmorState(
    [property: System.Text.Json.Serialization.JsonRequired] int Tier,
    [property: System.Text.Json.Serialization.JsonRequired] float Charge);
public sealed record ArmorAbilityChoice(ArmorAbility Ability, string NameZh, int? BaseChargeCost);

public static class ClassArmorRules
{
    private sealed record Profile(string HeroClass, string Id, string Name, ItemSpriteRect Sprite,
        ImmutableArray<ArmorAbilityChoice> Choices);

    private static readonly Profile[] Profiles =
    [
        new("warrior", WarriorArmor, "英雄板甲", new(80, 176, 12, 12),
            [new(HeroicLeap, "英勇之跃", 35), new(Shockwave, "震地冲击", 35), new(Endure, "苦痛坚忍", 50)]),
        new("mage", MageArmor, "英雄法袍", new(96, 176, 15, 15),
            [new(ElementalBlast, "元素风暴", 35), new(WildMagic, "狂野魔法", 25), new(WarpBeacon, "空间信标", 35)]),
        new("rogue", RogueArmor, "英雄风衣", new(112, 176, 14, 12),
            [new(SmokeBomb, "烟幕爆炸", 50), new(DeathMark, "夺命印记", 25), new(ShadowClone, "暗影映像", 35)]),
        new("huntress", HuntressArmor, "英雄披风", new(128, 176, 13, 15),
            [new(SpectralBlades, "灵魂飞刃", 25), new(NaturesPower, "自然之力", 35), new(SpiritHawk, "灵能飞鹰", 35)]),
        new("duelist", DuelistArmor, "英雄胸铠", new(144, 176, 12, 13),
            [new(Challenge, "公平决斗", 50), new(ElementalStrike, "元素打击", 25), new(Feint, "虚晃一招", 35)]),
        new("cleric", ClericArmor, "英雄祭服", new(160, 176, 13, 14),
            [new(AscendedForm, "超凡升天", 50), new(Trinity, "三位一体", null), new(PowerOfMany, "万物一心", 35)])
    ];

    // 外观固定使用第六行。按实例继承的原甲阶级共享只读定义，避免每次查询重新分配。
    private static readonly Dictionary<string, ItemDefinition[]> ByTier = Profiles.ToDictionary(p => p.Id,
        p => Enumerable.Range(1, 5).Select(tier => new ItemDefinition(p.Id, p.Name, p.Name,
            "由矮人国王的皇冠转化而来，可吸收另一件护甲的属性。", ItemCategory.Armor,
            false, true, true, tier, p.Sprite, AppearanceTier: 6)).ToArray());

    internal static IEnumerable<ItemDefinition> Definitions => ByTier.Values.Select(tiers => tiers[^1]);
    internal static ItemDefinition Definition(string id, int tier) => ByTier[id][tier - 1];
    public static bool IsClassArmor(string id) => ByTier.ContainsKey(id);
    public static string ArmorFor(string heroClass) => Profiles.Single(p => p.HeroClass == heroClass).Id;
    public static ImmutableArray<ArmorAbilityChoice> Choices(string heroClass) =>
        Profiles.FirstOrDefault(p => p.HeroClass == heroClass)?.Choices ?? [];

    public static bool Valid(string id, ClassArmorState? state) => IsClassArmor(id)
        ? state is { Tier: >= 1 and <= 5, Charge: >= 0 and <= 100 }
        : state == null;

    public static void Recharge(HeroBelongingsState bag, bool regeneration)
    {
        if (!regeneration || bag.EquippedArmor is not { ClassArmor: { Charge: < 100 } state } armor) return;
        var gain = 0.2f * WandAndRingRules.ComputeEnergyRechargeMultiplier(bag);
        armor.ClassArmor = state with { Charge = Math.Min(100f, state.Charge + gain) };
    }

    internal static void Upgrade(ItemInstance armor, string heroClass)
    {
        int tier = armor.Definition.Tier;
        armor.DefinitionId = ArmorFor(heroClass);
        armor.ClassArmor = new(tier, 50);
        armor.CursedKnown = true;
        armor.UsesLeftToId = armor.AvailableUsesToId = 0;
    }

    internal static void Absorb(ItemInstance receiver, ItemInstance donor, int transferRank)
    {
        var state = receiver.ClassArmor!.Value;
        receiver.ClassArmor = state with { Tier = donor.Definition.Tier };
        receiver.Level = donor.Level;
        receiver.Augment = donor.Augment;
        receiver.Cursed = donor.Cursed;
        receiver.CursedKnown = true;
        receiver.Identified = donor.Identified;
        // 带章的供甲已计入纹章等级。否则自动把职业甲原有的章贴回，优先采用供甲刻印。
        if (donor.Seal != null)
        {
            receiver.Seal = donor.Seal;
            receiver.Glyph = donor.Glyph;
        }
        else if (receiver.Seal != null)
        {
            receiver.Level += receiver.Seal.Level;
            receiver.Glyph = donor.Glyph ?? SealRules.Transfer(receiver, transferRank);
        }
        else receiver.Glyph = donor.Glyph;
        // ClassArmor.transfer 保留接收甲的硬化，精通和注能来自供甲。
        receiver.Bonuses = donor.Bonuses with { Hardened = receiver.Bonuses.Hardened };
        if (receiver.Identified) receiver.UsesLeftToId = receiver.AvailableUsesToId = 0;
    }
}
