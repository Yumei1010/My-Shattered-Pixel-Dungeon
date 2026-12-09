using MyShatteredPixelDungeon.scripts.model.actor;

namespace MyShatteredPixelDungeon.scripts.simulation;

/// <summary>
/// 纯时间线选择器：按 Time 升序、Priority 降序、单局稳定 RegistrationOrder 升序挑选下一个活动 Actor。
/// </summary>
public static class TimelineRules
{
    public static ActorId? SelectNext(IEnumerable<ActorScheduleEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var hasCandidate = false;
        ActorScheduleEntry best = default;

        foreach (var entry in entries)
        {
            if (!entry.Active)
                continue;
            if (!entry.ActorId.IsValid)
                throw new ArgumentException("Active schedule entry must have a valid ActorId.", nameof(entries));
            if (!float.IsFinite(entry.Time))
                throw new ArgumentOutOfRangeException(nameof(entries), entry.Time, "Active schedule entry time must be finite.");
            if (entry.RegistrationOrder <= 0)
                throw new ArgumentOutOfRangeException(nameof(entries), entry.RegistrationOrder, "Active schedule entry RegistrationOrder must be positive.");

            if (!hasCandidate || IsEarlier(entry, best))
            {
                best = entry;
                hasCandidate = true;
            }
        }

        return hasCandidate ? best.ActorId : null;
    }

    private static bool IsEarlier(ActorScheduleEntry candidate, ActorScheduleEntry currentBest)
    {
        if (candidate.Time < currentBest.Time)
            return true;
        if (candidate.Time > currentBest.Time)
            return false;

        if (candidate.Priority > currentBest.Priority)
            return true;
        if (candidate.Priority < currentBest.Priority)
            return false;

        return candidate.RegistrationOrder < currentBest.RegistrationOrder;
    }
}
