/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Hunger.java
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
    Ooze = 5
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
    public int FlatPerTick { get; set; }
    public bool Acted { get; set; }

    public bool IsExpired => Kind switch
    {
        BuffKind.Bleeding => (int)MathF.Round(Remaining) <= 0,
        _ => Remaining <= 0f
    };

    public string NameZh => Kind switch
    {
        BuffKind.Bleeding => "流血",
        BuffKind.Burning => "燃烧",
        BuffKind.Poison => "中毒",
        BuffKind.Healing => "持续治疗",
        BuffKind.Ooze => "苛性淤泥",
        _ => Kind.ToString()
    };
}
