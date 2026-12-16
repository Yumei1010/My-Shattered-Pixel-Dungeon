using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.model.simulation;

/// <summary>
/// 按 shared-api-v1 归属保存最小模拟与动作身份状态；调度器与推进循环留待 M1-04 实现。
/// </summary>
public sealed class SimulationModel : AbstractModel
{
    private readonly HashSet<ActionId> _completedActionIds = [];

    // 统一权威写入计数：任何受控写入落盘后即单调推进，避免故障边界依赖手工字段清单漏检部分写入。
    internal ulong MutationVersion { get; private set; }
    internal int ZeroTimeStreak { get; private set; }

    internal void SetZeroTimeStreak(int count)
    {
        if (ZeroTimeStreak == count) return;
        ZeroTimeStreak = count;
        RecordMutation();
    }

    public RunId? BoundRunId { get; private set; }
    public float Now { get; private set; }
    public SimulationPhase Phase { get; private set; } = SimulationPhase.Stopped;
    public ActorId? CurrentActorId { get; private set; }
    public ActionId? PendingActionId { get; private set; }
    public long NextActionSequence { get; private set; } = 1;
    public long NextRegistrationOrder { get; private set; } = 1;

    protected override void OnInit()
    {
    }

    public bool IsActionCompleted(ActionId actionId) => actionId.IsValid && _completedActionIds.Contains(actionId);

    public void ResetForNewRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to bind SimulationModel.", nameof(runId));

        ZeroTimeStreak = 0;
        BoundRunId = runId;
        Now = 0f;
        Phase = SimulationPhase.Stopped;
        CurrentActorId = null;
        PendingActionId = null;
        NextActionSequence = 1;
        NextRegistrationOrder = 1;
        _completedActionIds.Clear();
        RecordMutation();
    }

    public void RestoreForRun(
        RunId runId,
        long nextActionSequence = 1,
        long nextRegistrationOrder = 1,
        SimulationPhase phase = SimulationPhase.Stopped,
        float now = 0f)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required to restore SimulationModel.", nameof(runId));
        if (nextActionSequence < 1)
            throw new ArgumentOutOfRangeException(nameof(nextActionSequence), nextActionSequence, "NextActionSequence must be at least 1.");
        if (nextRegistrationOrder < 1)
            throw new ArgumentOutOfRangeException(nameof(nextRegistrationOrder), nextRegistrationOrder, "NextRegistrationOrder must be at least 1.");
        if (float.IsNaN(now) || float.IsInfinity(now))
            throw new ArgumentOutOfRangeException(nameof(now), now, "Simulation time must be finite.");

        ZeroTimeStreak = 0;
        BoundRunId = runId;
        Now = now;
        Phase = phase;
        CurrentActorId = null;
        PendingActionId = null;
        NextActionSequence = nextActionSequence;
        NextRegistrationOrder = nextRegistrationOrder;
        _completedActionIds.Clear();
        RecordMutation();
    }

    public ActionId AllocateAction(RunId runId)
    {
        RequireBoundRun(runId);

        if (Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot allocate an action while SimulationModel is Faulted.");
        if (PendingActionId.HasValue)
            throw new InvalidOperationException($"Action '{PendingActionId.Value}' is already pending.");

        // 写任何字段前校验下一序号不溢出，确保 NextActionSequence 永不回绕为负数且不遗留挂起动作。
        if (NextActionSequence >= long.MaxValue)
            throw new OverflowException("NextActionSequence is exhausted and cannot allocate another ActionId.");

        var nextSequence = checked(NextActionSequence + 1);
        var allocated = ActionId.Create(NextActionSequence);

        NextActionSequence = nextSequence;
        PendingActionId = allocated;
        Phase = SimulationPhase.AwaitingPresentation;
        RecordMutation();
        return allocated;
    }

    public void CompleteAction(RunId runId, ActionId actionId)
    {
        RequireBoundRun(runId);

        if (Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot complete an action while SimulationModel is Faulted.");
        if (!actionId.IsValid)
            throw new ArgumentException("A valid ActionId is required.", nameof(actionId));
        if (_completedActionIds.Contains(actionId))
            throw new InvalidOperationException($"Action '{actionId}' has already been completed.");
        if (PendingActionId != actionId)
            throw new InvalidOperationException($"Action '{actionId}' does not match the currently pending action.");

        PendingActionId = null;
        _completedActionIds.Add(actionId);
        Phase = SimulationPhase.AwaitingInput;
        RecordMutation();
    }

    public long AllocateRegistrationOrder(RunId runId)
    {
        RequireBoundRun(runId);

        if (Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot allocate a registration order while SimulationModel is Faulted.");

        if (NextRegistrationOrder >= long.MaxValue)
            throw new OverflowException("NextRegistrationOrder is exhausted and cannot allocate another order.");

        var nextOrder = checked(NextRegistrationOrder + 1);
        var allocated = NextRegistrationOrder;
        NextRegistrationOrder = nextOrder;
        RecordMutation();
        return allocated;
    }

    public void SetClockAndActor(RunId runId, float now, ActorId? currentActorId, SimulationPhase phase)
    {
        RequireBoundRun(runId);
        if (Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot update clock or actor while SimulationModel is Faulted.");
        if (!float.IsFinite(now))
            throw new ArgumentOutOfRangeException(nameof(now), now, "Simulation time must be finite.");
        if (currentActorId is { } actor && !actor.IsValid)
            throw new ArgumentException("CurrentActorId must be valid when provided.", nameof(currentActorId));

        if (BitConverter.SingleToInt32Bits(Now) == BitConverter.SingleToInt32Bits(now)
            && CurrentActorId == currentActorId
            && Phase == phase)
        {
            return;
        }

        Now = now;
        CurrentActorId = currentActorId;
        Phase = phase;
        RecordMutation();
    }

    public void SetPhase(RunId runId, SimulationPhase phase)
    {
        RequireBoundRun(runId);
        if (Phase == SimulationPhase.Faulted && phase != SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot leave Faulted simulation phase without starting a new run.");

        if (Phase == phase)
            return;

        Phase = phase;
        RecordMutation();
    }

    public void ApplyFixTime(RunId runId, float wholeDecrement)
    {
        RequireBoundRun(runId);
        if (Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Cannot apply fixTime while SimulationModel is Faulted.");
        if (!float.IsFinite(wholeDecrement))
            throw new ArgumentOutOfRangeException(nameof(wholeDecrement), wholeDecrement, "FixTime decrement must be finite.");
        if (wholeDecrement == 0f)
            return;

        Now -= wholeDecrement;
        RecordMutation();
    }

    public void MarkTerminated(RunId runId, SimulationPhase terminalPhase)
    {
        if (terminalPhase is not (SimulationPhase.Stopped or SimulationPhase.Faulted))
            throw new ArgumentException("Terminal simulation phase must be Stopped or Faulted.", nameof(terminalPhase));

        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));

        if (BoundRunId != runId)
            return;

        if (PendingActionId is null && CurrentActorId is null && Phase == terminalPhase)
            return;

        PendingActionId = null;
        CurrentActorId = null;
        Phase = terminalPhase;
        RecordMutation();
    }

    private void RecordMutation() => MutationVersion = unchecked(MutationVersion + 1);

    private void RequireBoundRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (BoundRunId is not { } bound)
            throw new InvalidOperationException("SimulationModel is not bound to an active run.");
        if (bound != runId)
            throw new InvalidOperationException($"RunId '{runId}' does not match simulation-bound run '{bound}'.");
    }
}
