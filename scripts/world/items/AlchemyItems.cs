/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ItemDefinitionId
{
    public const string Alchemize = "alchemize";
    public const string AquaBrew = "aqua_brew";
    public const string ArcaneResin = "arcane_resin";
    public const string BeaconOfReturning = "beacon_of_returning";
    public const string BeaconOfReturningSet = "beacon_of_returning__set";
    public const string BlizzardBrew = "blizzard_brew";
    public const string CausticBrew = "caustic_brew";
    public const string CurseInfusion = "curse_infusion";
    public const string ElixirAquaticRejuvenation = "elixir_of_aquatic_rejuvenation";
    public const string ElixirArcaneArmor = "elixir_of_arcane_armor";
    public const string ElixirDragonsBlood = "elixir_of_dragons_blood";
    public const string ElixirFeatherFall = "elixir_of_feather_fall";
    public const string ElixirHoneyedHealing = "elixir_of_honeyed_healing";
    public const string ElixirIcyTouch = "elixir_of_icy_touch";
    public const string ElixirMight = "elixir_of_might";
    public const string ElixirToxicEssence = "elixir_of_toxic_essence";
    public const string EnergyCrystal = "energy_crystal";
    public const string InfernalBrew = "infernal_brew";
    public const string LiquidMetal = "liquid_metal";
    public const string MagicalInfusion = "magical_infusion";
    public const string PhaseShift = "phase_shift";
    public const string ReclaimTrap = "reclaim_trap";
    public const string ReclaimTrapStored = "reclaim_trap__stored";
    public const string Recycle = "recycle";
    public const string ShockingBrew = "shocking_brew";
    public const string SummonElemental = "summon_elemental";
    public const string SummonElementalChaos = "summon_elemental__chaos";
    public const string SummonElementalFire = "summon_elemental__fire";
    public const string SummonElementalFrost = "summon_elemental__frost";
    public const string SummonElementalShock = "summon_elemental__shock";
    public const string TelekineticGrab = "telekinetic_grab";
    public const string UnstableBrew = "unstable_brew";
    public const string UnstableSpell = "unstable_spell";
    public const string WildEnergy = "wild_energy";
}

public static class AlchemyItems
{
    public static bool Elemental(string id) => id is SummonElemental or SummonElementalChaos or SummonElementalFire
        or SummonElementalFrost or SummonElementalShock;

    private static ItemDefinition Make(string id, string name, string effect, ItemCategory category, ItemSpriteRect rect) =>
        new(id, name, name, effect, category, true, false, true, 0, rect, QuickSlottable: id == LiquidMetal);

    internal static IEnumerable<ItemDefinition> Definitions =>
    [
        Make(Alchemize, "炼金菱晶", "将一件或整堆物品转化为金币或炼金能量。", ItemCategory.Spell, new(96, 416, 12, 12)),
        Make(AquaBrew, "水爆魔药", "在落点喷水，扑灭火焰并推开附近的生物。", ItemCategory.Brew, new(64, 400, 9, 11)),
        Make(ArcaneResin, "奥术树脂", "消耗法杖等级加一份树脂，最多强化至 +3。", ItemCategory.AlchemyMaterial, new(208, 304, 12, 11)),
        Make(BeaconOfReturning, "返回晶柱", "设置返回地点，返回时才消耗一枚。", ItemCategory.Spell, new(144, 416, 8, 16)),
        Make(BlizzardBrew, "冰暴魔药", "冰暴向周围扩散，减速并冻结生物。", ItemCategory.Brew, new(16, 400, 11, 13)),
        Make(CausticBrew, "淤泥魔药", "向三格范围内溅出腐蚀淤泥。", ItemCategory.Brew, new(48, 400, 12, 14)),
        Make(CurseInfusion, "诅咒菱晶", "为装备注入诅咒，强化武器、护甲和法杖。", ItemCategory.Spell, new(64, 416, 10, 16)),
        Make(ElixirAquaticRejuvenation, "水灵秘药", "站在水中时逐渐治疗，储量为生命上限的 1.5 倍。", ItemCategory.Elixir, new(144, 400, 12, 14)),
        Make(ElixirArcaneArmor, "抗魔秘药", "减免魔法伤害，每 80 回合衰减一级。", ItemCategory.Elixir, new(224, 400, 12, 14)),
        Make(ElixirDragonsBlood, "龙血秘药", "50 回合内免疫燃烧，攻击有机会点燃敌人。", ItemCategory.Elixir, new(176, 400, 12, 14)),
        Make(ElixirFeatherFall, "羽落秘药", "羽落持续 50 回合。每次免除坠落伤害时，剩余时间额外缩短 10 回合。", ItemCategory.Elixir, new(240, 400, 12, 14)),
        Make(ElixirHoneyedHealing, "圣愈蜜药", "治疗并缓解饥饿，也可投向其他生物。", ItemCategory.Elixir, new(128, 400, 12, 14)),
        Make(ElixirIcyTouch, "晶触秘药", "50 回合内免疫寒冷，攻击使敌人冻伤。", ItemCategory.Elixir, new(208, 400, 12, 14)),
        Make(ElixirMight, "根骨秘药", "永久提高一点力量，额外生命上限随升级衰减。", ItemCategory.Elixir, new(160, 400, 12, 14)),
        Make(ElixirToxicEssence, "毒粹秘药", "50 回合内释放毒气并抵御毒素。", ItemCategory.Elixir, new(192, 400, 12, 14)),
        Make(EnergyCrystal, "能量晶体", "拾取时增加等量炼金能量。", ItemCategory.AlchemyMaterial, new(48, 16, 16, 16)),
        Make(InfernalBrew, "炼狱魔药", "烈火向周围扩散，与冰暴相消。", ItemCategory.Brew, new(0, 400, 11, 13)),
        Make(LiquidMetal, "液金", "修补投掷武器的耐久或补充缺损的投掷武器。", ItemCategory.AlchemyMaterial, new(208, 352, 8, 15)),
        Make(MagicalInfusion, "注魔菱晶", "升级一件物品，保留附魔、刻印与诅咒。", ItemCategory.Spell, new(80, 416, 10, 14)),
        Make(PhaseShift, "转移结晶", "将目标传送至本层其他位置，麻痹普通敌人。", ItemCategory.Spell, new(16, 416, 12, 10)),
        Make(ReclaimTrap, "陷阱晶柱", "先捕获可见的活动陷阱，再在指定位置触发。", ItemCategory.Spell, new(128, 416, 14, 11)),
        Make(Recycle, "转换菱晶", "转换一件消耗品，保留类别及异域属性。", ItemCategory.Spell, new(112, 416, 12, 13)),
        Make(ShockingBrew, "雷鸣魔药", "释放持续 20 回合的电流，可沿水面传导。", ItemCategory.Brew, new(32, 400, 12, 14)),
        Make(SummonElemental, "唤魔晶柱", "召唤或召回友方元素。可用药剂或卷轴注入属性。", ItemCategory.Spell, new(160, 416, 8, 16)),
        Make(SummonElementalChaos, "唤魔晶柱·混沌", "召唤混沌元素，或召回已有的友方元素。", ItemCategory.Spell, new(224, 416, 8, 16)),
        Make(SummonElementalFire, "唤魔晶柱·火焰", "召唤火焰元素，或召回已有的友方元素。", ItemCategory.Spell, new(176, 416, 8, 16)),
        Make(SummonElementalFrost, "唤魔晶柱·寒霜", "召唤寒霜元素，或召回已有的友方元素。", ItemCategory.Spell, new(192, 416, 8, 16)),
        Make(SummonElementalShock, "唤魔晶柱·雷电", "召唤雷电元素，或召回已有的友方元素。", ItemCategory.Spell, new(208, 416, 8, 16)),
        Make(TelekineticGrab, "念力结晶", "拾取远处的物品或取回卡住的投掷武器。", ItemCategory.Spell, new(32, 416, 10, 10)),
        Make(UnstableBrew, "紊乱魔药", "饮用时随机产生有益效果，投掷时产生范围效果。", ItemCategory.Brew, new(80, 400, 11, 13)),
        Make(UnstableSpell, "无序结晶", "根据是否看见敌人随机触发卷轴效果。", ItemCategory.Spell, new(48, 416, 12, 13)),
        Make(WildEnergy, "强能结晶", "为法杖和神器充能，并释放一次失控魔法。", ItemCategory.Spell, new(0, 416, 6, 15))
    ];
}
