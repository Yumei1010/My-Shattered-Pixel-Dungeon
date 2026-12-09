using System.Collections.Immutable;
using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.simulation;

namespace MyShatteredPixelDungeon.scripts.model.actor;

/// <summary>
/// 单局 Actor 调度条目的唯一权威拥有者；区分换层 ClearForFloor（保留单局 NextActorId）与新局 ResetForRun。
/// </summary>
public sealed class ActorModel : AbstractModel
{
    private readonly Dictionary<ActorId, ActorScheduleEntry> _entries = [];

    internal ulong MutationVersion { get; private set; }
    public RunId? BoundRunId { get; private set; }
    public int NextActorIdValue { get; private set; } = 1;
    public int Count => _entries.Count;

    protected override void OnInit()
    {
    }

    public void ResetForNewRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to bind ActorModel.", nameof(runId));

        BoundRunId = runId;
        NextActorIdValue = 1;
        _entries.Clear();
        RecordMutation();
    }

    public void RestoreForRun(RunId runId, int nextActorIdValue = 1)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to restore ActorModel.", nameof(runId));
        if (nextActorIdValue < 1)
            throw new ArgumentOutOfRangeException(nameof(nextActorIdValue), nextActorIdValue, "NextActorIdValue must be at least 1.");

        BoundRunId = runId;
        NextActorIdValue = nextActorIdValue;
        _entries.Clear();
        RecordMutation();
    }

    /// <summary>
    /// 换层清空当前楼层调度队列，但不重置单局 BoundRunId 与 NextActorIdValue（TURN-07）。
    /// </summary>
    public void ClearForFloor(RunId runId)
    {
        RequireBoundRun(runId);
        if (_entries.Count == 0)
            return;

        _entries.Clear();
        RecordMutation();
    }

    public ActorId AllocateActorId(RunId runId)
    {
        RequireBoundRun(runId);
        if (NextActorIdValue == int.MaxValue)
            throw new OverflowException("ActorId sequence is exhausted and cannot allocate another ActorId.");

        var allocated = ActorId.Create(NextActorIdValue);
        NextActorIdValue = checked(NextActorIdValue + 1);
        RecordMutation();
        return allocated;
    }

    public ActorScheduleEntry RegisterActor(
        RunId runId,
        ActorId actorId,
        float baseTime,
        float delay,
        int priority,
        long registrationOrder)
    {
        RequireBoundRun(runId);
        if (!actorId.IsValid)
            throw new ArgumentException("A valid ActorId is required.", nameof(actorId));
        if (!float.IsFinite(baseTime))
            throw new ArgumentOutOfRangeException(nameof(baseTime), baseTime, "Base time must be finite.");
        if (!float.IsFinite(delay))
            throw new ArgumentOutOfRangeException(nameof(delay), delay, "Delay must be finite.");
        if (registrationOrder <= 0)
            throw new ArgumentOutOfRangeException(nameof(registrationOrder), registrationOrder, "RegistrationOrder must be positive.");
        if (_entries.ContainsKey(actorId))
            throw new InvalidOperationException($"Actor '{actorId}' is already registered in ActorModel.");

        // 与原版 Actor.addDelayed 一致：delay 夹取 >= 0 后叠加到基准时间。
        var effectiveDelay = MathF.Max(delay, 0f);
        var scheduledTime = baseTime + effectiveDelay;
        if (!float.IsFinite(scheduledTime))
            throw new ArgumentOutOfRangeException(nameof(delay), delay, "Scheduled actor time must be finite.");

        var entry = new ActorScheduleEntry(actorId, scheduledTime, priority, registrationOrder, Active: true);
        _entries.Add(actorId, entry);
        if (actorId.Value >= NextActorIdValue && actorId.Value < int.MaxValue)
            NextActorIdValue = actorId.Value + 1;

        RecordMutation();
        return entry;
    }

    public void RestoreEntry(RunId runId, ActorScheduleEntry entry)
    {
        RequireBoundRun(runId);
        if (!entry.ActorId.IsValid)
            throw new ArgumentException("Restored ActorScheduleEntry must have a valid ActorId.", nameof(entry));
        if (!float.IsFinite(entry.Time))
            throw new ArgumentOutOfRangeException(nameof(entry), entry.Time, "Restored actor time must be finite.");
        if (entry.RegistrationOrder <= 0)
            throw new ArgumentOutOfRangeException(nameof(entry), entry.RegistrationOrder, "Restored RegistrationOrder must be positive.");
        if (_entries.ContainsKey(entry.ActorId))
            throw new InvalidOperationException($"ActorId collision detected while restoring '{entry.ActorId}'.");

        _entries.Add(entry.ActorId, entry);
        if (entry.ActorId.Value >= NextActorIdValue && entry.ActorId.Value < int.MaxValue)
            NextActorIdValue = entry.ActorId.Value + 1;

        RecordMutation();
    }

    public bool RemoveActor(RunId runId, ActorId actorId)
    {
        RequireBoundRun(runId);
        if (!actorId.IsValid)
            throw new ArgumentException("A valid ActorId is required.", nameof(actorId));

        if (!_entries.Remove(actorId))
            return false;

        RecordMutation();
        return true;
    }

    public bool TryGetEntry(ActorId actorId, out ActorScheduleEntry entry) =>
        _entries.TryGetValue(actorId, out entry);

    public ActorScheduleEntry UpdateTime(RunId runId, ActorId actorId, float newTime)
    {
        RequireBoundRun(runId);
        if (!float.IsFinite(newTime))
            throw new ArgumentOutOfRangeException(nameof(newTime), newTime, "New actor time must be finite.");
        if (!_entries.TryGetValue(actorId, out var existing))
            throw new InvalidOperationException($"Actor '{actorId}' is not registered in ActorModel.");

        var updated = existing with { Time = newTime };
        _entries[actorId] = updated;
        RecordMutation();
        return updated;
    }

    public ActorScheduleEntry SetActive(RunId runId, ActorId actorId, bool active)
    {
        RequireBoundRun(runId);
        if (!_entries.TryGetValue(actorId, out var existing))
            throw new InvalidOperationException($"Actor '{actorId}' is not registered in ActorModel.");

        if (existing.Active == active)
            return existing;

        var updated = existing with { Active = active };
        _entries[actorId] = updated;
        RecordMutation();
        return updated;
    }

    public float ApplyFixTime(RunId runId)
    {
        RequireBoundRun(runId);
        var decrement = ActorTimeRules.ComputeFixTimeDecrement(_entries.Values);
        if (decrement == 0f)
            return 0f;

        var keys = _entries.Keys.ToArray();
        foreach (var id in keys)
        {
            var entry = _entries[id];
            if (!entry.Active)
                continue;
            _entries[id] = entry with { Time = ActorTimeRules.FixTime(entry.Time, decrement) };
        }

        RecordMutation();
        return decrement;
    }

    public ImmutableArray<ActorScheduleEntry> CaptureEntries() => [.. _entries.Values];

    private void RequireBoundRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (BoundRunId is not { } bound)
            throw new InvalidOperationException("ActorModel is not bound to a run.");
        if (bound != runId)
            throw new InvalidOperationException($"RunId '{runId}' does not match ActorModel-bound run '{bound}'.");
    }

    private void RecordMutation() => MutationVersion = unchecked(MutationVersion + 1);
}
