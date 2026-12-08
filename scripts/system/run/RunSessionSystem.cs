using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.Systems;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.system.run;

/// <summary>
/// 单局会话协调与串行入口系统：统一处理身份守卫、外部串行队列、嵌套重入与部分失败故障转换。
/// </summary>
[Log]
public sealed partial class RunSessionSystem : AbstractSystem
{
    private readonly RunOperationGate _gate = new();

    public bool IsInsideSerializedOperation => _gate.IsInsideCurrentOperation;

    protected override void OnInit()
    {
    }

    protected override void OnDestroy()
    {
        _gate.Dispose();
    }

    public async Task RequestSnapshotAsync(RequestId requestId, CancellationToken cancellationToken = default)
    {
        RequireValidRequestId(requestId);

        try
        {
            await _gate.ExecuteAsync(async () =>
            {
                _log.Debug($"Starting RequestRunSnapshot. RequestId={requestId}.");
                var result = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                var revision = result.Header?.StateRevision ?? 0;

                this.SendEvent(new RunSnapshotReadyEvent
                {
                    RequestId = requestId,
                    Result = result
                });

                this.SendEvent(new RunRequestResultEvent
                {
                    RunId = result.Header?.RunId,
                    RequestId = requestId,
                    Status = RunRequestStatus.Accepted,
                    ReasonCode = RunReasonCodes.None,
                    StateRevision = revision,
                    StateChanged = false,
                    TimeConsumed = false
                });

                _log.Debug($"Completed RequestRunSnapshot. RequestId={requestId}; HasRun={result.HasRun}; Revision={revision}.");
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            PublishCancellationBeforeMutation(null, requestId, null, "RequestRunSnapshot cancelled before execution.");
            throw;
        }
    }

    public async Task<RunId?> BeginRunInitializationAsync(RequestId requestId, CancellationToken cancellationToken = default)
    {
        RequireValidRequestId(requestId);

        try
        {
            return await _gate.ExecuteAsync<RunId?>(async () =>
            {
                var model = GetRunModel();
                var beforeRevision = model.StateRevision;
                _log.Debug($"Starting BeginRunInitialization. RequestId={requestId}; Lifecycle={model.Lifecycle}; BeforeRevision={beforeRevision}.");

                if (model.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                {
                    PublishRejection(
                        model.CurrentRunId,
                        requestId,
                        RunReasonCodes.InvalidLifecyclePhase,
                        model.StateRevision,
                        null,
                        $"Cannot begin a new run while current lifecycle is '{model.Lifecycle}'.");
                    return null;
                }

                // 仅进入 Starting，不向 UI 暴露“空模型即 Active 开局成功”的入口；由后续 M2 开局协调器推进到 Active。
                var newRunId = RunId.NewId();
                await this.SendCommandAsync(new BeginRunModelInitializationCommand(newRunId)).ConfigureAwait(false);
                var snapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                var header = snapshot.Header
                    ?? throw new InvalidOperationException("Run snapshot header was missing after run initialization.");

                this.SendEvent(new RunStateChangedEvent
                {
                    RunId = header.RunId,
                    RequestId = requestId,
                    PreviousRevision = beforeRevision,
                    StateRevision = header.StateRevision,
                    Snapshot = header
                });

                this.SendEvent(new RunRequestResultEvent
                {
                    RunId = header.RunId,
                    RequestId = requestId,
                    Status = RunRequestStatus.Accepted,
                    ReasonCode = RunReasonCodes.None,
                    StateRevision = header.StateRevision,
                    StateChanged = true,
                    TimeConsumed = false
                });

                _log.Debug($"Completed BeginRunInitialization. RunId={header.RunId}; RequestId={requestId}; AfterRevision={header.StateRevision}; Lifecycle={header.Lifecycle}.");
                return header.RunId;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            PublishCancellationBeforeMutation(null, requestId, null, "BeginRunInitialization cancelled before execution.");
            throw;
        }
    }

    public async Task<RunId?> ResumeRunInitializationAsync(
        RequestId requestId,
        RunId restoredRunId,
        long restoredRevision,
        FloorId? restoredFloorId = null,
        IReadOnlyList<FloorId>? visitedFloors = null,
        long nextActionSequence = 1,
        CancellationToken cancellationToken = default)
    {
        RequireValidRequestId(requestId);

        try
        {
            return await _gate.ExecuteAsync<RunId?>(async () =>
            {
                var model = GetRunModel();
                var beforeRevision = model.StateRevision;
                var currentRunId = model.HasRun ? model.CurrentRunId : null;
                _log.Debug($"Starting ResumeRunInitialization. RequestId={requestId}; RestoredRunId={restoredRunId}; Lifecycle={model.Lifecycle}.");

                if (model.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                {
                    PublishRejection(
                        currentRunId,
                        requestId,
                        RunReasonCodes.InvalidLifecyclePhase,
                        model.StateRevision,
                        null,
                        $"Cannot resume a run while current lifecycle is '{model.Lifecycle}'.");
                    return null;
                }

                if (!restoredRunId.IsValid || restoredRevision < 1 || nextActionSequence < 1)
                {
                    PublishRejection(
                        currentRunId,
                        requestId,
                        RunReasonCodes.InvalidRequest,
                        model.StateRevision,
                        null,
                        "Resume request requires a valid RunId, StateRevision >= 1, and NextActionSequence >= 1.");
                    return null;
                }

                if (model.IsClosedRun(restoredRunId))
                {
                    PublishRejection(
                        currentRunId,
                        requestId,
                        RunReasonCodes.StaleRun,
                        model.StateRevision,
                        null,
                        $"Ended or faulted RunId '{restoredRunId}' cannot be resumed; start a new run with a new RunId.");
                    return null;
                }

                if (restoredFloorId is { } floor && !floor.IsValid)
                {
                    PublishRejection(
                        currentRunId,
                        requestId,
                        RunReasonCodes.InvalidTarget,
                        model.StateRevision,
                        null,
                        $"Restored floor '{floor}' is invalid.");
                    return null;
                }

                if (visitedFloors is not null && visitedFloors.Any(v => !v.IsValid))
                {
                    PublishRejection(
                        currentRunId,
                        requestId,
                        RunReasonCodes.InvalidTarget,
                        model.StateRevision,
                        null,
                        "Visited floors collection contains an invalid FloorId.");
                    return null;
                }

                await this.SendCommandAsync(new ResumeRunModelInitializationCommand(
                    restoredRunId,
                    restoredRevision,
                    restoredFloorId,
                    visitedFloors,
                    nextActionSequence)).ConfigureAwait(false);

                var snapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                var header = snapshot.Header
                    ?? throw new InvalidOperationException("Run snapshot header was missing after run resume initialization.");

                this.SendEvent(new RunStateChangedEvent
                {
                    RunId = header.RunId,
                    RequestId = requestId,
                    PreviousRevision = beforeRevision,
                    StateRevision = header.StateRevision,
                    Snapshot = header
                });

                this.SendEvent(new RunRequestResultEvent
                {
                    RunId = header.RunId,
                    RequestId = requestId,
                    Status = RunRequestStatus.Accepted,
                    ReasonCode = RunReasonCodes.None,
                    StateRevision = header.StateRevision,
                    StateChanged = true,
                    TimeConsumed = false
                });

                _log.Debug($"Completed ResumeRunInitialization. RunId={header.RunId}; RequestId={requestId}; AfterRevision={header.StateRevision}; Lifecycle={header.Lifecycle}.");
                return header.RunId;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            PublishCancellationBeforeMutation(null, requestId, null, "ResumeRunInitialization cancelled before execution.");
            throw;
        }
    }

    public Task EndRunAsync(RunRequestContext context, string endReasonCode, CancellationToken cancellationToken = default)
    {
        return ExecuteSerializedOperationAsync(
            context,
            "EndRun",
            async scope =>
            {
                if (string.IsNullOrWhiteSpace(endReasonCode))
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        "EndRun requires a non-empty English end reason code.");
                }

                var model = GetRunModel();
                if (model.Lifecycle is not (RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning))
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot end run from lifecycle '{model.Lifecycle}'.");
                }

                scope.EnterStage("commit_run_end");
                await this.SendCommandAsync(new CommitRunEndCommand(context.RunId, endReasonCode)).ConfigureAwait(false);
                scope.MarkMutated();
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            actionId: null,
            cancellationToken: cancellationToken);
    }

    public Task CompleteActionAsync(RunActionRequestContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return ExecuteSerializedOperationAsync(
            context.Request,
            "CompleteRunAction",
            async scope =>
            {
                if (!context.ActionId.IsValid)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        "A valid positive ActionId is required.");
                }

                var model = GetRunModel();
                if (model.Lifecycle != RunLifecycle.Active)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot complete action while lifecycle is '{model.Lifecycle}'.");
                }

                if (model.IsActionCompleted(context.ActionId))
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.DuplicateCompletion,
                        $"Action '{context.ActionId}' has already been completed.");
                }

                if (model.PendingActionId != context.ActionId)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.UnknownAction,
                        $"Action '{context.ActionId}' does not match the currently pending action.");
                }

                scope.EnterStage("read_pre_action_snapshot");
                _ = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);

                scope.EnterStage("commit_action_completion");
                await this.SendCommandAsync(new CommitRunActionCompletionCommand(context.RunId, context.ActionId)).ConfigureAwait(false);
                scope.MarkMutated();
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            actionId: context.ActionId,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// 在单局串行边界内执行既有局业务操作：前置校验身份与故障状态、允许嵌套 CQRS 重入、部分写入异常时转入可诊断 Faulted 状态。
    /// </summary>
    public async Task ExecuteSerializedOperationAsync(
        RunRequestContext context,
        string operationName,
        Func<RunOperationScope, Task<RunOperationOutcome>> operation,
        ActionId? actionId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(operation);
        if (string.IsNullOrWhiteSpace(operationName))
            throw new ArgumentException("Operation name must not be empty.", nameof(operationName));

        RequireValidRequestId(context.RequestId);

        var terminalEventPublished = false;
        try
        {
            await _gate.ExecuteAsync(async () =>
            {
                var model = GetRunModel();
                var beforeRevision = model.StateRevision;
                var beforeLifecycle = model.Lifecycle;
                var beforeFloorId = model.CurrentFloorId;

                _log.Debug($"Starting {operationName}. RunId={context.RunId}; RequestId={context.RequestId}; ActionId={actionId}; BeforeRevision={beforeRevision}; Lifecycle={beforeLifecycle}.");

                if (!context.RunId.IsValid)
                {
                    PublishRejection(
                        model.HasRun ? model.CurrentRunId : null,
                        context.RequestId,
                        RunReasonCodes.InvalidRequest,
                        beforeRevision,
                        actionId,
                        "A valid RunId is required for existing-run operations.");
                    terminalEventPublished = true;
                    return;
                }

                if (!model.HasRun || model.Lifecycle == RunLifecycle.NoRun)
                {
                    PublishRejection(
                        null,
                        context.RequestId,
                        RunReasonCodes.NoActiveRun,
                        beforeRevision,
                        actionId,
                        "No run is currently active.");
                    terminalEventPublished = true;
                    return;
                }

                if (model.CurrentRunId != context.RunId)
                {
                    PublishRejection(
                        model.CurrentRunId,
                        context.RequestId,
                        RunReasonCodes.StaleRun,
                        beforeRevision,
                        actionId,
                        $"Request RunId '{context.RunId}' does not match current run '{model.CurrentRunId}'.");
                    terminalEventPublished = true;
                    return;
                }

                if (model.Lifecycle == RunLifecycle.Faulted)
                {
                    PublishRejection(
                        model.CurrentRunId,
                        context.RequestId,
                        RunReasonCodes.RunFaulted,
                        beforeRevision,
                        actionId,
                        $"Current run '{model.CurrentRunId}' is in Faulted state (stage='{model.FaultStage}', reason='{model.FaultReasonCode}') and cannot accept normal requests.");
                    terminalEventPublished = true;
                    return;
                }

                var scope = new RunOperationScope();
                try
                {
                    var outcome = await operation(scope).ConfigureAwait(false);
                    var afterRevision = model.StateRevision;
                    var stateChanged = afterRevision != beforeRevision || outcome.StateChanged;

                    if (stateChanged && outcome.Status == RunRequestStatus.Accepted)
                    {
                        var snapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                        if (snapshot.Header is { } header)
                        {
                            this.SendEvent(new RunStateChangedEvent
                            {
                                RunId = header.RunId,
                                RequestId = context.RequestId,
                                PreviousRevision = beforeRevision,
                                StateRevision = header.StateRevision,
                                Snapshot = header
                            });
                        }
                    }

                    this.SendEvent(new RunRequestResultEvent
                    {
                        RunId = model.CurrentRunId,
                        RequestId = context.RequestId,
                        Status = outcome.Status,
                        ReasonCode = outcome.ReasonCode,
                        StateRevision = afterRevision,
                        StateChanged = stateChanged,
                        TimeConsumed = outcome.TimeConsumed,
                        ActionId = actionId,
                        DiagnosticMessage = outcome.DiagnosticMessage
                    });
                    terminalEventPublished = true;

                    _log.Debug($"Completed {operationName}. RunId={context.RunId}; RequestId={context.RequestId}; Status={outcome.Status}; ReasonCode={outcome.ReasonCode}; BeforeRevision={beforeRevision}; AfterRevision={afterRevision}.");
                }
                catch (OperationCanceledException) when (!HasObservedMutation(scope, model, beforeRevision, beforeLifecycle, beforeFloorId))
                {
                    PublishCancellationBeforeMutation(
                        model.CurrentRunId,
                        context.RequestId,
                        actionId,
                        $"{operationName} cancelled before state mutation at stage '{scope.CurrentStage}'.");
                    terminalEventPublished = true;
                    throw;
                }
                catch (Exception exception)
                {
                    var mutated = HasObservedMutation(scope, model, beforeRevision, beforeLifecycle, beforeFloorId);
                    var diagnostic = FormatExceptionDiagnostic(scope.CurrentStage, exception);
                    var reasonCode = mutated ? RunReasonCodes.PartialFailure : RunReasonCodes.UnexpectedFault;

                    _log.Error(
                        $"Faulted {operationName}. RunId={context.RunId}; RequestId={context.RequestId}; ActionId={actionId}; Stage={scope.CurrentStage}; Mutated={mutated}; BeforeRevision={beforeRevision}; CurrentRevision={model.StateRevision}; Detail={diagnostic}",
                        exception);

                    if (mutated && model.CurrentRunId is { } faultRunId &&
                        model.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                    {
                        await this.SendCommandAsync(new CommitRunFaultCommand(
                            faultRunId,
                            RunReasonCodes.PartialFailure,
                            scope.CurrentStage,
                            diagnostic)).ConfigureAwait(false);

                        var faultSnapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                        if (faultSnapshot.Header is { } faultHeader)
                        {
                            this.SendEvent(new RunStateChangedEvent
                            {
                                RunId = faultHeader.RunId,
                                RequestId = context.RequestId,
                                PreviousRevision = beforeRevision,
                                StateRevision = faultHeader.StateRevision,
                                Snapshot = faultHeader
                            });
                        }
                    }

                    this.SendEvent(new RunRequestResultEvent
                    {
                        RunId = model.CurrentRunId,
                        RequestId = context.RequestId,
                        Status = RunRequestStatus.Faulted,
                        ReasonCode = reasonCode,
                        StateRevision = model.StateRevision,
                        StateChanged = mutated,
                        TimeConsumed = false,
                        ActionId = actionId,
                        DiagnosticMessage = diagnostic
                    });
                    terminalEventPublished = true;

                    // 故障落盘并通知后继续抛出原始异常，不以默认成功隐藏异常。
                    throw;
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!terminalEventPublished)
        {
            var model = GetRunModel();
            PublishCancellationBeforeMutation(
                model.HasRun ? model.CurrentRunId : null,
                context.RequestId,
                actionId,
                $"{operationName} cancelled while waiting for serial run gate.");
            throw;
        }
    }

    private RunModel GetRunModel() =>
        this.GetModel<RunModel>()
        ?? throw new InvalidOperationException("RunModel is not registered.");

    private static void RequireValidRequestId(RequestId requestId)
    {
        if (!requestId.IsValid)
            throw new ArgumentException("A non-empty RequestId is required.", nameof(requestId));
    }

    private static bool HasObservedMutation(
        RunOperationScope scope,
        RunModel model,
        long beforeRevision,
        RunLifecycle beforeLifecycle,
        FloorId? beforeFloorId)
    {
        return scope.HasMutatedState
               || model.StateRevision != beforeRevision
               || model.Lifecycle != beforeLifecycle
               || model.CurrentFloorId != beforeFloorId;
    }

    private void PublishRejection(
        RunId? runId,
        RequestId requestId,
        string reasonCode,
        long stateRevision,
        ActionId? actionId,
        string diagnosticMessage)
    {
        _log.Debug($"Rejected run request. RunId={runId}; RequestId={requestId}; ActionId={actionId}; ReasonCode={reasonCode}; Revision={stateRevision}; Message={diagnosticMessage}");
        this.SendEvent(new RunRequestResultEvent
        {
            RunId = runId,
            RequestId = requestId,
            Status = RunRequestStatus.Rejected,
            ReasonCode = reasonCode,
            StateRevision = stateRevision,
            StateChanged = false,
            TimeConsumed = false,
            ActionId = actionId,
            DiagnosticMessage = diagnosticMessage
        });
    }

    private void PublishCancellationBeforeMutation(
        RunId? runId,
        RequestId requestId,
        ActionId? actionId,
        string diagnosticMessage)
    {
        var model = GetRunModel();
        _log.Debug($"Cancelled run request before mutation. RunId={runId}; RequestId={requestId}; ActionId={actionId}; Revision={model.StateRevision}; Message={diagnosticMessage}");
        this.SendEvent(new RunRequestResultEvent
        {
            RunId = runId,
            RequestId = requestId,
            Status = RunRequestStatus.Cancelled,
            ReasonCode = RunReasonCodes.RequestCancelled,
            StateRevision = model.StateRevision,
            StateChanged = false,
            TimeConsumed = false,
            ActionId = actionId,
            DiagnosticMessage = diagnosticMessage
        });
    }

    private static string FormatExceptionDiagnostic(string stage, Exception exception)
    {
        var inner = exception.InnerException is { } innerEx
            ? $" Inner={innerEx.GetType().Name}: {innerEx.Message}"
            : string.Empty;
        return $"Stage={stage}; Exception={exception.GetType().Name}: {exception.Message}.{inner}";
    }
}
