/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/Trap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/WornDartTrap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/PoisonDartTrap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/OozeTrap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/BurningTrap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/traps/AlarmTrap.java
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/tiles/TerrainFeaturesTilemap.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.world.traps;

public enum TrapKind
{
    WornDart = 0,
    PoisonDart = 1,
    Ooze = 2,
    Burning = 3,
    Alarm = 4,
    Chilling, Shocking, Toxic, Confusion, Flock, Summoning, Teleportation, Gateway, Gripping, Rockfall, Explosive, ToxicVent
}

public enum TrapColor
{
    Red = 0,
    Orange = 1,
    Yellow = 2,
    Green = 3,
    Teal = 4,
    Violet = 5,
    White = 6,
    Grey = 7,
    Black = 8
}

public enum TrapShape
{
    Dots = 0,
    Waves = 1,
    Grill = 2,
    Stars = 3,
    Diamond = 4,
    Crosshair = 5,
    LargeDot = 6
}

public sealed record TrapDefinition(
    TrapKind Kind,
    string Id,
    string NameZh,
    string DescriptionZh,
    TrapColor Color,
    TrapShape Shape,
    bool CanBeHidden,
    bool AvoidsClosedSpaces);

public readonly record struct TrapSpawnSpec(
    TrapKind Kind,
    int Cell,
    bool Visible,
    bool Active = true);

public sealed class TrapRuntimeState
{
    public required int Cell { get; init; }
    public required TrapKind Kind { get; init; }
    public bool Visible { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>
/// 原版下水道陷阱目录与 terrain_features.png（256x256, 16x16 栅格）映射表（无 Godot 依赖）。
/// </summary>
public static class TrapCatalog
{
    private static readonly Dictionary<TrapKind, TrapDefinition> ByKind = new()
    {
        [TrapKind.WornDart] = new(
            TrapKind.WornDart, "worn_dart", "陈旧飞镖陷阱", "触发后向视线内最近的目标发射一支飞镖（4–8 伤害）。",
            TrapColor.Grey, TrapShape.Crosshair, CanBeHidden: false, AvoidsClosedSpaces: true),
        [TrapKind.PoisonDart] = new(
            TrapKind.PoisonDart, "poison_dart", "毒镖陷阱", "触发后向视线内最近的目标发射淬毒飞镖，造成伤害并附加剧毒。",
            TrapColor.Green, TrapShape.Crosshair, CanBeHidden: false, AvoidsClosedSpaces: true),
        [TrapKind.Ooze] = new(
            TrapKind.Ooze, "ooze", "淤泥陷阱", "在周围 3×3 范围内泼洒苛性淤泥，使地面单位持续受蚀（踩水可洗去）。",
            TrapColor.Green, TrapShape.Dots, CanBeHidden: true, AvoidsClosedSpaces: false),
        [TrapKind.Burning] = new(
            TrapKind.Burning, "burning", "火焰陷阱", "在周围 3×3 范围内引燃烈火，使目标陷入 8 回合燃烧（踩水可熄灭）。",
            TrapColor.Orange, TrapShape.Dots, CanBeHidden: true, AvoidsClosedSpaces: false),
        [TrapKind.Chilling] = new(TrapKind.Chilling, "chilling", "寒霜陷阱", "寒霜陷阱", TrapColor.White, TrapShape.Dots, true, false),
        [TrapKind.Shocking] = new(TrapKind.Shocking, "shocking", "电击陷阱", "电击陷阱", TrapColor.Yellow, TrapShape.Dots, true, false),
        [TrapKind.Toxic] = new(TrapKind.Toxic, "toxic", "毒气陷阱", "毒气陷阱", TrapColor.Green, TrapShape.Grill, true, false),
        [TrapKind.Confusion] = new(TrapKind.Confusion, "confusion", "混乱陷阱", "混乱陷阱", TrapColor.Teal, TrapShape.Grill, true, false),
        [TrapKind.Flock] = new(TrapKind.Flock, "flock", "羊群陷阱", "羊群陷阱", TrapColor.White, TrapShape.Waves, true, false),
        [TrapKind.Summoning] = new(TrapKind.Summoning, "summoning", "召唤陷阱", "召唤陷阱", TrapColor.Teal, TrapShape.Waves, true, false),
        [TrapKind.Teleportation] = new(TrapKind.Teleportation, "teleportation", "传送陷阱", "传送陷阱", TrapColor.Teal, TrapShape.Dots, true, false),
        [TrapKind.Gateway] = new(TrapKind.Gateway, "gateway", "扭曲陷阱", "扭曲陷阱", TrapColor.Teal, TrapShape.Crosshair, true, true),
        [TrapKind.Gripping] = new(TrapKind.Gripping, "gripping", "捕兽陷阱", "捕兽陷阱", TrapColor.Grey, TrapShape.Dots, true, true),
        [TrapKind.Rockfall] = new(TrapKind.Rockfall, "rockfall", "落石陷阱", "落石陷阱", TrapColor.Grey, TrapShape.Diamond, true, false),
        [TrapKind.ToxicVent] = new(TrapKind.ToxicVent, "toxic_vent", "毒气喷口", "持续向房间释放毒气的地板喷口。", TrapColor.Grey, TrapShape.Diamond, true, false),
        [TrapKind.Explosive] = new(TrapKind.Explosive, "explosive", "爆炸陷阱", "爆炸陷阱", TrapColor.Orange, TrapShape.Diamond, true, false),
        [TrapKind.Alarm] = new(
            TrapKind.Alarm, "alarm", "警报陷阱", "发出刺耳警报，惊醒并吸引全层怪物向陷阱位置集结！",
            TrapColor.Red, TrapShape.Dots, CanBeHidden: true, AvoidsClosedSpaces: false)
    };

    private static readonly Dictionary<string, TrapKind> ById =
        ByKind.Values.ToDictionary(d => d.Id, d => d.Kind, StringComparer.Ordinal);

    public static TrapDefinition Get(TrapKind kind) => ByKind[kind];

    public static string ToKindId(TrapKind kind) => ByKind[kind].Id;

    public static bool TryParseKindId(string? id, out TrapKind kind)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            kind = default;
            return false;
        }
        return ById.TryGetValue(id, out kind);
    }

    /// <summary>
    /// 按原版 TerrainFeaturesTilemap 规则计算 terrain_features.png (16x16) 切片坐标：
    /// col = active ? color : BLACK(8)；row = shape。
    /// </summary>
    public static (int Col, int Row) GetAtlasTileCoords(TrapKind kind, bool active)
    {
        var def = ByKind[kind];
        var col = active ? (int)def.Color : (int)TrapColor.Black;
        var row = (int)def.Shape;
        return (col, row);
    }

    public static int ComputePoisonDartDuration(int depth) =>
        9 + (int)MathF.Round(2f * depth / 3f);
}
