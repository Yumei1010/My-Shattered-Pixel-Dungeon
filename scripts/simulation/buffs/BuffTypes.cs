/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Hunger.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Awareness.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Shadows.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Bleeding.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Burning.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Poison.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Healing.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Ooze.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.simulation.buffs;

public enum BuffKind
{
    Bleeding = 1,
    Burning = 2,
    Poison = 3,
    Healing = 4,
    Ooze = 5,
    Haste = 6,
    Invisibility = 7,
    Levitation = 8,
    MindVision = 9,
    BlobImmunity = 10,
    Recharging = 11,
    Chill = 12,
    Frost = 13,
    Paralysis = 14,
    Blindness = 15,
    Terror = 16,
    MagicCharge = 17,
    Bless = 18,
    Charm = 19,
    Cripple = 20,
    ShurikenCooldown = 21,
    Corrosion = 22,
    DartAwareness = 23,
    Wayward = 24,
    Blocking = 25,
    ConservedDamage = 26,
    Corruption = 27,
    Adrenaline = 28,
    WellFed = 29,
    Barkskin = 30,
    Roots = 31,
    Slow = 32,
    Vertigo = 33,
    Sungrass = 34,
    TimeBubble = 35,
    Cleanse = 36,
    MagicalSight = 37,
    Stamina = 38,
    EarthenArmor = 39,
    MagicImmune = 40,
    Foresight = 41,
    ArtifactRecharge = 42,
    ChallengeArena = 43,
    Weakness = 44,
    Dread = 45,
    Enthralled = 46,
    PrismaticGuard = 47,
    Amok = 48,
    Drowsy = 49,
    MagicalSleep = 50,
    Aggression = 51,
    SheepLife = 52,
    Light = 53,
    Invulnerability = 54,
    Vulnerable, Hex, Doom, Barrier, RockArmor, TimeStasis, HeroDisguise, GravityChaos, HolyWeapon, HolyWard, Illuminated,
    FeatherFall, ArcaneArmor, AquaHealing, FireImbue, FrostImbue, ToxicImbue, Awareness, Shadows
}

public enum HungerStatus
{
    Satisfied = 0,
    Hungry = 1,
    Starving = 2
}

/// <summary>
/// 英雄饥饿度与自然回复权威状态（遵循原版 HUNGRY=300 / STARVING=450 阈值与饥饿停自然回血规则）。
/// </summary>
public sealed class HeroHungerState
{
    public const float HungryThreshold = 300f;
    public const float StarvingThreshold = 450f;
    public const float RationEnergy = 300f;
    public const float SearchExtraHunger = 4f;
    public const float RegenerationDelay = 10f;

    public float Level { get; set; }
    public float PartialDamage { get; set; }
    public float PartialRegen { get; set; }
    public bool BerrySeedPending { get; set; }

    public bool IsHungry => Level >= HungryThreshold && Level < StarvingThreshold;
    public bool IsStarving => Level >= StarvingThreshold;

    public HungerStatus Status =>
        IsStarving ? HungerStatus.Starving
        : IsHungry ? HungerStatus.Hungry
        : HungerStatus.Satisfied;

    public int DisplayLevel => (int)MathF.Ceiling(Level);
}

/// <summary>
/// 挂接在英雄或怪物上的单个持续状态 Buff 实例（无 Godot 依赖）。
/// </summary>
public sealed class ActorBuffState
{
    public required BuffKind Kind { get; init; }
    public float Remaining { get; set; }
    public float PercentPerTick { get; set; }
    public bool SpareAllies { get; set; }
    public int VialRank { get; set; }
    public int FlatPerTick { get; set; }
    public bool Acted { get; set; }
    public float PartialHeal { get; set; }
    public int[]? ArenaCells { get; set; }
    public List<int>? DelayedPresses { get; set; }

    public bool IsExpired => Kind switch
    {
        BuffKind.TimeBubble => Remaining < -0.001f,
        BuffKind.Bleeding => BuffRules.BleedDamage(Remaining) <= 0,
        _ => Remaining <= 0f
    };

    public string NameZh => Kind switch
    {
        BuffKind.Sungrass => "阳草治疗",
        BuffKind.Cleanse => "全面净化",
        BuffKind.MagicalSight => "魔能透视",
        BuffKind.Stamina => "精力回复",
        BuffKind.EarthenArmor => "大地护甲",
        BuffKind.MagicImmune => "驱魔",
        BuffKind.Foresight => "先见",
        BuffKind.HolyWeapon => "神圣武器",
        BuffKind.HolyWard => "神圣护甲",
        BuffKind.FeatherFall => "羽落",
        BuffKind.ArcaneArmor => "秘法护甲",
        BuffKind.AquaHealing => "水灵恢复",
        BuffKind.FireImbue => "火焰灌注",
        BuffKind.FrostImbue => "寒霜灌注",
        BuffKind.ToxicImbue => "毒素灌注",
        BuffKind.Illuminated => "照明",
        BuffKind.ArtifactRecharge => "神器充能",
        BuffKind.ChallengeArena => "决斗区域",
        BuffKind.Vulnerable => "易伤",
        BuffKind.Hex => "厄运",
        BuffKind.Doom => "末日",
        BuffKind.Barrier => "屏障",
        BuffKind.RockArmor => "岩甲",
        BuffKind.TimeStasis => "时间静止",
        BuffKind.HeroDisguise => "伪装",
        BuffKind.GravityChaos => "重力紊乱",
        BuffKind.Weakness => "虚弱",
        BuffKind.Dread => "梦魇",
        BuffKind.Enthralled => "沉沦",
        BuffKind.PrismaticGuard => "虹光守卫",
        BuffKind.Amok => "狂乱",
        BuffKind.Drowsy => "困倦",
        BuffKind.MagicalSleep => "魔法睡眠",
        BuffKind.Aggression => "敌意",
        BuffKind.SheepLife => "羊群",
        BuffKind.Light => "照明",
        BuffKind.Invulnerability => "无敌",
        BuffKind.TimeBubble => "时间气泡",
        BuffKind.WellFed => "饱腹",
        BuffKind.Barkskin => "树肤",
        BuffKind.Roots => "缠绕",
        BuffKind.Vertigo => "眩晕",
        BuffKind.Slow => "迟缓",
        BuffKind.Wayward => "妄为",
        BuffKind.Blocking => "招架",
        BuffKind.ConservedDamage => "恒动",
        BuffKind.Corruption => "腐化",
        BuffKind.Adrenaline => "激素涌动",
        BuffKind.Bleeding => "流血",
        BuffKind.Burning => "燃烧",
        BuffKind.Poison => "中毒",
        BuffKind.Healing => "持续治疗",
        BuffKind.Ooze => "苛性淤泥",
        BuffKind.Haste => "极速",
        BuffKind.Invisibility => "隐形",
        BuffKind.Cripple => "残废",
        BuffKind.Corrosion => "腐蚀",
        BuffKind.DartAwareness => "传送飞镖感知",
        BuffKind.ShurikenCooldown => "手里剑冷却",
        BuffKind.Levitation => "浮空",
        BuffKind.MindVision => "灵视",
        BuffKind.Awareness => "觉察",
        BuffKind.Shadows => "暗影融合",
        BuffKind.BlobImmunity => "净化免疫",
        BuffKind.Recharging => "充能加速",
        BuffKind.Chill => "寒冷",
        BuffKind.Frost => "冰冻",
        BuffKind.Paralysis => "麻痹",
        BuffKind.Blindness => "致盲",
        BuffKind.Terror => "恐惧",
        BuffKind.MagicCharge => "魔力强化",
        BuffKind.Bless => "祝福",
        BuffKind.Charm => "魅惑",
        _ => Kind.ToString()
    };
}
