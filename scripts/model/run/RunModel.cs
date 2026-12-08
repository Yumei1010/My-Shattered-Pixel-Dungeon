using System.Collections.Immutable;
using GFramework.Core.Model;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.model.run;

/// <summary>
/// 单局权威生命周期与身份状态拥有者；所有状态迁移必须经受控方法校验。
/// </summary>
public sealed class RunModel : AbstractModel
{
    private readonly List<FloorId> _visitedFloors = [];
    private readonly HashSet<ActionId> _completedActionIds = [];
    private readonly HashSet<RunId> _closedRunIds = [];

    public bool HasRun => CurrentRunId.HasValue && Lifecycle != RunLifecycle.NoRun;
    public RunId? CurrentRunId { get; private set; }
    public RunLifecycle Lifecycle { get; private set; } = RunLifecycle.NoRun;
    public long StateRevision { get; private set; }
    public FloorId? CurrentFloorId { get; private set; }
    public FloorId? PendingTargetFloorId { get; private set; }
    public ActionId? PendingActionId { get; private set; }
    public long NextActionSequence { get; private set; } = 1;
    public string? EndReasonCode { get; private set; }
    public string? FaultReasonCode { get; private set; }
    public string? FaultStage { get; private set; }
    public string? FaultDiagnosticMessage { get; private set; }

    protected override void OnInit()
    {
    }

    public bool IsClosedRun(RunId runId) => runId.IsValid && _closedRunIds.Contains(runId);

    public bool IsActionCompleted(ActionId actionId) => actionId.IsValid && _completedActionIds.Contains(actionId);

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
        PendingActionId = null;
        NextActionSequence = 1;
        EndReasonCode = null;
        FaultReasonCode = null;
        FaultStage = null;
        FaultDiagnosticMessage = null;
        _visitedFloors.Clear();
        _completedActionIds.Clear();
    }

    public void BeginResumeRun(
        RunId restoredRunId,
        long restoredRevision,
        FloorId? restoredFloorId = null,
        IEnumerable<FloorId>? visitedFloors = null,
        long nextActionSequence = 1)
    {
        if (!restoredRunId.IsValid)
            throw new ArgumentException("A valid RunId is required to resume a run.", nameof(restoredRunId));
        if (restoredRevision < 1)
            throw new ArgumentOutOfRangeException(nameof(restoredRevision), restoredRevision, "Restored StateRevision must be at least 1.");
        if (nextActionSequence < 1)
            throw new ArgumentOutOfRangeException(nameof(nextActionSequence), nextActionSequence, "NextActionSequence must be at least 1.");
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
        PendingActionId = null;
        NextActionSequence = nextActionSequence;
        EndReasonCode = null;
        FaultReasonCode = null;
        FaultStage = null;
        FaultDiagnosticMessage = null;
        _visitedFloors.Clear();
        _visitedFloors.AddRange(validatedFloors);
        _completedActionIds.Clear();
    }

    public void MarkActive(RunId runId, FloorId? initialFloorId = null)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Starting)
            throw new InvalidOperationException($"Cannot transition to Active from lifecycle '{Lifecycle}'.");

        if (initialFloorId is { } floor)
        {
            if (!floor.IsValid)
                throw new ArgumentException("Initial FloorId must be valid when provided.", nameof(initialFloorId));

            CurrentFloorId = floor;
            if (!_visitedFloors.Contains(floor))
                _visitedFloors.Add(floor);
        }

        Lifecycle = RunLifecycle.Active;
        StateRevision++;
    }

    public void BeginFloorTransition(RunId runId, FloorId targetFloorId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot begin floor transition from lifecycle '{Lifecycle}'.");
        if (!targetFloorId.IsValid)
            throw new ArgumentException("A valid target FloorId is required.", nameof(targetFloorId));
        if (PendingActionId.HasValue)
            throw new InvalidOperationException("Cannot begin floor transition while an action is still pending.");

        PendingTargetFloorId = targetFloorId;
        Lifecycle = RunLifecycle.Transitioning;
        StateRevision++;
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

        CurrentFloorId = arrivedFloorId;
        if (!_visitedFloors.Contains(arrivedFloorId))
            _visitedFloors.Add(arrivedFloorId);

        PendingTargetFloorId = null;
        Lifecycle = RunLifecycle.Active;
        StateRevision++;
    }

    public ActionId AllocateAction(RunId runId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot allocate an action while lifecycle is '{Lifecycle}'.");
        if (PendingActionId.HasValue)
            throw new InvalidOperationException($"Action '{PendingActionId.Value}' is already pending.");

        var actionId = ActionId.Create(NextActionSequence);
        NextActionSequence++;
        PendingActionId = actionId;
        StateRevision++;
        return actionId;
    }

    public void CompleteAction(RunId runId, ActionId actionId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot complete an action while lifecycle is '{Lifecycle}'.");
        if (!actionId.IsValid)
            throw new ArgumentException("A valid ActionId is required.", nameof(actionId));
        if (_completedActionIds.Contains(actionId))
            throw new InvalidOperationException($"Action '{actionId}' has already been completed.");
        if (PendingActionId != actionId)
            throw new InvalidOperationException($"Action '{actionId}' does not match the currently pending action.");

        PendingActionId = null;
        _completedActionIds.Add(actionId);
        StateRevision++;
    }

    public void RecordVisitedFloor(RunId runId, FloorId floorId)
    {
        RequireMatchingRun(runId);

        if (Lifecycle != RunLifecycle.Active)
            throw new InvalidOperationException($"Cannot record floor while lifecycle is '{Lifecycle}'.");
        if (!floorId.IsValid)
            throw new ArgumentException("A valid FloorId is required.", nameof(floorId));

        CurrentFloorId = floorId;
        if (!_visitedFloors.Contains(floorId))
            _visitedFloors.Add(floorId);

        StateRevision++;
    }

    public void MarkEnded(RunId runId, string endReasonCode)
    {
        RequireMatchingRun(runId);

        if (!IsRunInProgress(Lifecycle))
            throw new InvalidOperationException($"Cannot end run from lifecycle '{Lifecycle}'.");
        if (string.IsNullOrWhiteSpace(endReasonCode))
            throw new ArgumentException("An English end reason code is required.", nameof(endReasonCode));

        Lifecycle = RunLifecycle.Ended;
        EndReasonCode = endReasonCode;
        PendingActionId = null;
        PendingTargetFloorId = null;
        _closedRunIds.Add(runId);
        StateRevision++;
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

        Lifecycle = RunLifecycle.Faulted;
        FaultReasonCode = faultReasonCode;
        FaultStage = faultStage;
        FaultDiagnosticMessage = diagnosticMessage ?? string.Empty;
        PendingActionId = null;
        PendingTargetFloorId = null;
        _closedRunIds.Add(runId);
        StateRevision++;
    }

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
