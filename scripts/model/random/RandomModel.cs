using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.model.random;

/// <summary>
/// 单局规则随机上下文的唯一权威拥有者；私有封装 RuleRandomContext，绑定 RunId 并向故障边界暴露统一写入版本。
/// </summary>
public sealed class RandomModel : AbstractModel
{
    private RuleRandomContext? _context;

    internal ulong MutationVersion { get; private set; }
    public RunId? BoundRunId { get; private set; }
    public bool HasContext => BoundRunId.HasValue && _context is not null;
    public long? RootSeed => _context?.RootSeed;
    public int Depth => _context?.Depth ?? 0;

    protected override void OnInit()
    {
    }

    public void ResetForNewRun(RunId runId, long rawRunSeed)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to bind RandomModel.", nameof(runId));

        _context = new RuleRandomContext(rawRunSeed);
        BoundRunId = runId;
        RecordMutation();
    }

    public void RestoreForRun(RunId runId, RandomStackState savedState)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to restore RandomModel.", nameof(runId));
        ArgumentNullException.ThrowIfNull(savedState);

        // 先在临时上下文中完整校验安全点状态，失败不污染现有局随机上下文。
        var restored = new RuleRandomContext(0L);
        restored.RestoreStack(savedState);

        _context = restored;
        BoundRunId = runId;
        RecordMutation();
    }

    public void ClearForRunTermination(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));

        if (BoundRunId != runId)
            return;

        if (_context is null)
            return;

        _context = null;
        RecordMutation();
    }

    public IDisposable PushSeed(RunId runId, long rawSeed) =>
        RequireContext(runId).PushSeed(rawSeed);

    public RandomStackState CaptureStack(RunId runId) =>
        RequireContext(runId).CaptureStack();

    public RandomStackState CaptureForSave(RunId runId) =>
        RequireContext(runId).CaptureForSave();

    public int NextInt(RunId runId) => SampleAndTrack(runId, static c => c.NextInt());
    public int NextInt(RunId runId, int exclusiveMax) => SampleAndTrack(runId, c => c.NextInt(exclusiveMax));
    public int NextInt(RunId runId, int min, int exclusiveMax) => SampleAndTrack(runId, c => c.NextInt(min, exclusiveMax));
    public int IntRange(RunId runId, int min, int inclusiveMax) => SampleAndTrack(runId, c => c.IntRange(min, inclusiveMax));
    public int NormalIntRange(RunId runId, int min, int inclusiveMax) => SampleAndTrack(runId, c => c.NormalIntRange(min, inclusiveMax));
    public long NextLong(RunId runId) => SampleAndTrack(runId, static c => c.NextLong());
    public float NextFloat(RunId runId) => SampleAndTrack(runId, static c => c.NextFloat());
    public float NextFloat(RunId runId, float max) => SampleAndTrack(runId, c => c.NextFloat(max));
    public float NextFloat(RunId runId, float min, float max) => SampleAndTrack(runId, c => c.NextFloat(min, max));
    public float NormalFloat(RunId runId, float min, float max) => SampleAndTrack(runId, c => c.NormalFloat(min, max));

    private T SampleAndTrack<T>(RunId runId, Func<RuleRandomContext, T> sampler)
    {
        var context = RequireContext(runId);
        var beforeTop = context.CaptureStack().Frames[^1];
        var result = sampler(context);
        var afterTop = context.CaptureStack().Frames[^1];
        if (afterTop != beforeTop)
            RecordMutation();
        return result;
    }

    private RuleRandomContext RequireContext(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (BoundRunId is not { } bound || _context is null)
            throw new InvalidOperationException("RandomModel is not bound to an active run.");
        if (bound != runId)
            throw new InvalidOperationException($"RunId '{runId}' does not match RandomModel-bound run '{bound}'.");

        return _context;
    }

    private void RecordMutation() => MutationVersion = unchecked(MutationVersion + 1);
}
