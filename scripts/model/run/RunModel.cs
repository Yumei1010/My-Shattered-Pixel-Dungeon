using System.Collections.Immutable;
using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.model.run;

/// <summary>
/// 单局权威身份、生命周期与状态版本拥有者；动作挂起状态与序号由 SimulationModel 独占。
/// </summary>
public sealed class RunModel : AbstractModel
{
    // 为终态转换（Ended / Faulted）严格预留最后一个版本号 long.MaxValue，
    // 进行中状态最高仅可到达 MaxInProgressRevision，恢复进入 Starting 最高仅可到达 MaxRestorableRevision。
    internal const long MaxTerminalRevision = long.MaxValue;
    internal const long MaxInProgressRevision = MaxTerminalRevision - 1;
    internal const long MaxRestorableRevision = MaxInProgressRevision - 1;

    private readonly List<FloorId> _visitedFloors = [];
    private readonly HashSet<RunId> _closedRunIds = [];

    internal ulong MutationVersion { get; private set; }
    public bool HasRun => CurrentRunId.HasValue && Lifecycle != RunLifecycle.NoRun;
    public RunId? CurrentRunId { get; private set; }
    public RunLifecycle Lifecycle { get; private set; } = RunLifecycle.NoRun;
    public long StateRevision { get; private set; }
    public FloorId? CurrentFloorId { get; private set; }
    public FloorId? PendingTargetFloorId { get; private set; }
    public string? EndReasonCode { get; private set; }
    public string? FaultReasonCode { get; private set; }
    public string? FaultStage { get; private set; }
    public string? FaultDiagnosticMessage { get; private set; }

    protected override void OnInit()
    {
    }

    public bool IsClosedRun(RunId runId) => runId.IsValid && _closedRunIds.Contains(runId);

    public ImmutableArray<FloorId> CaptureVisitedFloors() => [.. _visitedFloors];

    public void BeginNewRun(RunId newRunId)
    {
        if (!newRunId.IsValid)
            throw new ArgumentException("A valid RunId is required to begin a new run.", nameof(newRunId));

        if (IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot begin a new run while lifecycle is '{Lifecycle}'.");

        if (CurrentRunId == newRunId || _closedRunIds.Contains(newRunId))
            throw new InvalidOperationException($"RunId '{newRunId}' was already used by a previous run; restart requires a new RunId.");

        CurrentRunId = newRunId;
        Lifecycle = RunLifecycle.Starting;
        StateRevision = 1;
        CurrentFloorId = null;
        PendingTargetFloorId = null;
        EndReasonCode = null;
        FaultReasonCode = null;
        FaultStage = null;
        FaultDiagnosticMessage = null;
        _visitedFloors.Clear();
        RecordMutation();
    }

    public void BeginResumeRun(
        RunId restoredRunId,
        long restoredRevision,
        FloorId? restoredFloorId = null,
        IEnumerable<FloorId>? visitedFloors = null)
    {
        if (!restoredRunId.IsValid)
            throw new ArgumentException("A valid RunId is required to resume a run.", nameof(restoredRunId));

        // 恢复进入 Starting 后须同时保留激活推进（-> Active）与终态推进（-> Ended/Faulted）的版本余量。
        if (restoredRevision < 1 || restoredRevision > MaxRestorableRevision)
            throw new ArgumentOutOfRangeException(
                nameof(restoredRevision),
                restoredRevision,
                $"Restored StateRevision must be in [1, {MaxRestorableRevision}] so activation and terminal transitions cannot exhaust revision headroom.");

        if (restoredFloorId is { } floor && !floor.IsValid)
            throw new ArgumentException("Restored CurrentFloorId must be valid when provided.", nameof(restoredFloorId));

        if (IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot resume a run while lifecycle is '{Lifecycle}'.");

        // Ended/Faulted 的旧局不能凭同一 RunId 恢复为活动局。
        if (_closedRunIds.Contains(restoredRunId))
            throw new InvalidOperationException($"Closed or faulted RunId '{restoredRunId}' cannot be resumed.");

        var validatedFloors = new List<FloorId>();
        if (visitedFloors is not null)
        {
            foreach (var visited in visitedFloors)
            {
                if (!visited.IsValid)
                    throw new ArgumentException($"Visited floor '{visited}' is not a valid FloorId.", nameof(visitedFloors));

                if (!validatedFloors.Contains(visited))
                    validatedFloors.Add(visited);
            }
        }

        if (restoredFloorId is { } currentFloor && !validatedFloors.Contains(currentFloor))
        {
            validatedFloors.Add(currentFloor);
        }

        CurrentRunId = restoredRunId;
        Lifecycle = RunLifecycle.Starting;
        StateRevision = restoredRevision;
        CurrentFloorId = restoredFloorId;
        PendingTargetFloorId = null;
        EndReasonCode = null;
        FaultReasonCode = null;
        FaultStage = null;
        FaultDiagnosticMessage = null;
        _visitedFloors.Clear();
        _visitedFloors.AddRange(validatedFloors);
        RecordMutation();
    }

    public void MarkActive(RunId runId, FloorId? initialFloorId = null)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Starting)
            throw new InvalidOperationException($"Cannot transition to Active from lifecycle '{Lifecycle}'.");

        if (initialFloorId is { } checkFloor && !checkFloor.IsValid)
            throw new ArgumentException("Initial FloorId must be valid when provided.", nameof(initialFloorId));

        var nextRevision = ComputeNextInProgressRevision();

        if (initialFloorId is { } validFloor)
        {
            CurrentFloorId = validFloor;
            if (!_visitedFloors.Contains(validFloor))
                _visitedFloors.Add(validFloor);
        }

        Lifecycle = RunLifecycle.Active;
        StateRevision = nextRevision;
        RecordMutation();
    }

    public void BeginFloorTransition(RunId runId, FloorId targetFloorId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot begin floor transition from lifecycle '{Lifecycle}'.");
        if (!targetFloorId.IsValid)
            throw new ArgumentException("A valid target FloorId is required.", nameof(targetFloorId));

        var nextRevision = ComputeNextInProgressRevision();

        PendingTargetFloorId = targetFloorId;
        Lifecycle = RunLifecycle.Transitioning;
        StateRevision = nextRevision;
        RecordMutation();
    }

    public void CompleteFloorTransition(RunId runId, FloorId arrivedFloorId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Transitioning)
            throw new InvalidOperationException($"Cannot complete floor transition from lifecycle '{Lifecycle}'.");
        if (!arrivedFloorId.IsValid)
            throw new ArgumentException("A valid arrived FloorId is required.", nameof(arrivedFloorId));
        if (PendingTargetFloorId is { } expected && expected != arrivedFloorId)
            throw new InvalidOperationException($"Arrived floor '{arrivedFloorId}' does not match pending transition target '{expected}'.");

        var nextRevision = ComputeNextInProgressRevision();

        CurrentFloorId = arrivedFloorId;
        if (!_visitedFloors.Contains(arrivedFloorId))
            _visitedFloors.Add(arrivedFloorId);

        PendingTargetFloorId = null;
        Lifecycle = RunLifecycle.Active;
        StateRevision = nextRevision;
        RecordMutation();
    }

    public void RecordVisitedFloor(RunId runId, FloorId floorId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot record floor while lifecycle is '{Lifecycle}'.");
        if (!floorId.IsValid)
            throw new ArgumentException("A valid FloorId is required.", nameof(floorId));

        var nextRevision = ComputeNextInProgressRevision();

        CurrentFloorId = floorId;
        if (!_visitedFloors.Contains(floorId))
            _visitedFloors.Add(floorId);

        StateRevision = nextRevision;
        RecordMutation();
    }

    public void AdvanceRevision(RunId runId)
    {
        RequireMatchingRun(runId);

        if (!IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot advance revision while lifecycle is '{Lifecycle}'.");

        StateRevision = ComputeNextInProgressRevision();
        RecordMutation();
    }

    /// <summary>
    /// 存档后将当前活跃单局挂起回标题页（不将 RunId 加入 _closedRunIds，以便后续凭同一 RunId 读档续局）。
    /// </summary>
    public void SuspendToMenu(RunId runId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot suspend run from lifecycle '{Lifecycle}'.");

        CurrentRunId = null;
        Lifecycle = RunLifecycle.NoRun;
        StateRevision = 0;
        CurrentFloorId = null;
        PendingTargetFloorId = null;
        EndReasonCode = null;
        FaultReasonCode = null;
        FaultStage = null;
        FaultDiagnosticMessage = null;
        _visitedFloors.Clear();
        RecordMutation();
    }

    public void MarkEnded(RunId runId, string endReasonCode)
    {
        RequireMatchingRun(runId);

        if (!IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot end run from lifecycle '{Lifecycle}'.");
        if (string.IsNullOrWhiteSpace(endReasonCode))
            throw new ArgumentException("An English end reason code is required.", nameof(endReasonCode));

        var nextRevision = ComputeNextTerminalRevision();

        Lifecycle = RunLifecycle.Ended;
        EndReasonCode = endReasonCode;
        PendingTargetFloorId = null;
        _closedRunIds.Add(runId);
        StateRevision = nextRevision;
        RecordMutation();
    }

    public void MarkFaulted(RunId runId, string faultReasonCode, string faultStage, string diagnosticMessage)
    {
        RequireMatchingRun(runId);

        if (!IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot mark run as faulted from lifecycle '{Lifecycle}'.");
        if (string.IsNullOrWhiteSpace(faultReasonCode))
            throw new ArgumentException("An English fault reason code is required.", nameof(faultReasonCode));
        if (string.IsNullOrWhiteSpace(faultStage))
            throw new ArgumentException("A fault stage name is required.", nameof(faultStage));

        var nextRevision = ComputeNextTerminalRevision();

        Lifecycle = RunLifecycle.Faulted;
        FaultReasonCode = faultReasonCode;
        FaultStage = faultStage;
        FaultDiagnosticMessage = diagnosticMessage ?? string.Empty;
        PendingTargetFloorId = null;
        _closedRunIds.Add(runId);
        StateRevision = nextRevision;
        RecordMutation();
    }

    private long ComputeNextInProgressRevision()
    {
        if (StateRevision >= MaxInProgressRevision)
            throw new OverflowException(
                $"StateRevision has reached the in-progress limit ({MaxInProgressRevision}) and cannot advance without exhausting terminal transition headroom.");

        return checked(StateRevision + 1);
    }

    private long ComputeNextTerminalRevision()
    {
        if (StateRevision >= MaxTerminalRevision)
            throw new OverflowException(
                $"StateRevision has reached {MaxTerminalRevision} and cannot be incremented.");

        return checked(StateRevision + 1);
    }

    private void RecordMutation() => MutationVersion = unchecked(MutationVersion + 1);

    private void RequireMatchingRun(RunId runId)
    {
        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (CurrentRunId is not { } activeRunId || Lifecycle == RunLifecycle.NoRun)
            throw new InvalidOperationException("No run is currently loaded in RunModel.");
        if (activeRunId != runId)
            throw new InvalidOperationException($"RunId '{runId}' does not match current run '{activeRunId}'.");
    }

    private static bool IsRunInProgress(RunLifecycle lifecycle) =>
        lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning;
}
