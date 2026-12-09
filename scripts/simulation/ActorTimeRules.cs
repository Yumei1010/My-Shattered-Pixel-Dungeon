/*
 * Ported from Shattered Pixel Dungeon (fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6):
 *   core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Actor.java
 *
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

namespace MyShatteredPixelDungeon.scripts.simulation;

/// <summary>
/// 严格按原版 Actor.java 语义实现的时间推进、推迟、整点微修与相对时间平移规则。
/// 允许内部负值调整（如 clearTime 退还/平移），但拒绝 NaN/Infinity。
/// </summary>
public static class ActorTimeRules
{
    public const float Tick = 1f;
    public const float WholeSnapThreshold = 0.001f;

    public static float SpendConstant(float currentTime, float delta)
    {
        RequireFinite(currentTime, nameof(currentTime));
        RequireFinite(delta, nameof(delta));

        var next = currentTime + delta;
        RequireFinite(next, nameof(delta));
        return SnapNearWholeIfNeeded(next);
    }

    public static float Postpone(float currentTime, float now, float delay)
    {
        RequireFinite(currentTime, nameof(currentTime));
        RequireFinite(now, nameof(now));
        RequireFinite(delay, nameof(delay));

        var target = now + delay;
        RequireFinite(target, nameof(delay));

        if (currentTime < target)
            return SnapNearWholeIfNeeded(target);

        return currentTime;
    }

    public static float SpendToWhole(float currentTime)
    {
        RequireFinite(currentTime, nameof(currentTime));
        return MathF.Ceiling(currentTime);
    }

    public static float Cooldown(float actorTime, float now)
    {
        RequireFinite(actorTime, nameof(actorTime));
        RequireFinite(now, nameof(now));
        return actorTime - now;
    }

    public static float ComputeFixTimeDecrement(IEnumerable<ActorScheduleEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var hasAny = false;
        var min = float.MaxValue;
        foreach (var entry in entries)
        {
            if (!entry.Active)
                continue;
            RequireFinite(entry.Time, nameof(entries));
            if (!hasAny || entry.Time < min)
            {
                min = entry.Time;
                hasAny = true;
            }
        }

        // 原版 Actor.fixTime(): min = (int)min，仅按整数截断向零平移，保持回合整点对齐。
        return hasAny ? MathF.Truncate(min) : 0f;
    }

    public static float FixTime(float currentTime, float wholeDecrement)
    {
        RequireFinite(currentTime, nameof(currentTime));
        RequireFinite(wholeDecrement, nameof(wholeDecrement));
        return currentTime - wholeDecrement;
    }

    private static float SnapNearWholeIfNeeded(float time)
    {
        // 原版条件：float ex = Math.abs(this.time % 1f); if (ex < .001f) this.time = Math.round(this.time);
        var ex = MathF.Abs(time % 1f);
        if (ex < WholeSnapThreshold)
            return MathF.Floor(time + 0.5f);

        return time;
    }

    private static void RequireFinite(float value, string paramName)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Simulation time value must be finite.");
    }
}
