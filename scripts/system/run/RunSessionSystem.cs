using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.Systems;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.run;

/// <summary>
/// 单局会话协调与串行入口系统：
/// - 统一治理初始化、恢复、快照发布、结束、动作完成及通用串行操作的串行门、故障边界与通知边界；
/// - 内部读取使用 GetRunSnapshotQuery，原子写入使用对应 Command（不经串行门，无自锁）；
/// - 外部入口在根操作执行体期间被误嵌套时拒绝并延迟拒绝回包至根操作终结后，不泄漏半提交快照；
/// - 通知阶段发起的新顶层请求必须等待当前根操作完整发布结果并释放串行门后才执行。
/// </summary>
[Log]
public sealed partial class RunSessionSystem : AbstractSystem
{
    private readonly RunOperationGate _gate = new();

    public bool IsInsideSerializedOperation => _gate.IsExecutingBody;

    protected override void OnInit()
    {
    }

    protected override void OnDestroy()
    {
        _gate.Dispose();
    }

    internal Task RequestProjectionAsync<TEvent>(RequestId requestId, Func<TEvent> capture) where TEvent : class
    {
        RequireValidRequestId(requestId);
        TEvent? projection = null;
        return ExecuteRootOperationAsync(requestId, typeof(TEvent).Name, null, scope =>
        {
            scope.EnterStage("capture_projection");
            projection = capture();
            return Task.FromResult(RootExecutionResult.FromOutcome(RunOperationOutcome.Accepted(false)));
        }, CancellationToken.None, _ => this.SendEvent(projection!));
    }

    // 标题页也能删档，无需活动 RunId。与换层自动保存、结束本局共用串行门。
    internal Task ExecuteSlotDeletionAsync(RequestId requestId, Func<Task<bool>> delete,
        Action<bool> publish, CancellationToken cancellationToken)
    {
        RequireValidRequestId(requestId);
        return ExecuteRootOperationAsync(requestId, "DeleteSaveSlot", null, async scope =>
        {
            scope.EnterStage("delete_save_slot");
            return RootExecutionResult.FromOutcome(await delete().ConfigureAwait(false)
                ? RunOperationOutcome.Accepted(stateChanged: false)
                : RunOperationOutcome.Rejected(RunReasonCodes.PersistenceFailed, "Failed to clear save slot."));
        }, cancellationToken, result => publish(result.Status == RunRequestStatus.Accepted));
    }

    public Task RequestSnapshotAsync(RequestId requestId, CancellationToken cancellationToken = default)
    {
        RequireValidRequestId(requestId);

        return ExecuteRootOperationAsync(
            requestId,
            "RequestRunSnapshot",
            actionId: null,
            async scope =>
            {
                scope.EnterStage("read_run_snapshot");
                var result = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                return RootExecutionResult.AcceptedSnapshot(result);
            },
            cancellationToken);
    }

    public async Task<RunId?> BeginRunInitializationAsync(
        RequestId requestId,
        CancellationToken cancellationToken = default,
        long? rawRunSeed = null)
    {
        RequireValidRequestId(requestId);

        RunId? createdRunId = null;
        await ExecuteRootOperationAsync(
            requestId,
            "BeginRunInitialization",
            actionId: null,
            async scope =>
            {
                var model = GetRunModel();
                if (model.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot begin a new run while current lifecycle is '{model.Lifecycle}'."));
                }

                // 仅进入 Starting，不向 UI 暴露“空模型即 Active 开局成功”的入口；由后续 M2 开局协调器推进到 Active。
                var newRunId = RunId.NewId();
                var effectiveSeed = rawRunSeed ?? DeriveDefaultSeed(newRunId);

                scope.EnterStage("commit_run_initialization");
                await this.SendCommandAsync(new BeginRunModelInitializationCommand(newRunId)).ConfigureAwait(false);
                scope.MarkMutated();

                scope.EnterStage("reset_simulation_for_new_run");
                await this.SendCommandAsync(new ResetSimulationForRunCommand(newRunId)).ConfigureAwait(false);

                scope.EnterStage("reset_actor_and_random_for_new_run");
                await this.SendCommandAsync(new ResetActorModelForRunCommand(newRunId)).ConfigureAwait(false);
                await this.SendCommandAsync(new ResetRandomModelForRunCommand(newRunId, effectiveSeed)).ConfigureAwait(false);

                createdRunId = newRunId;
                return RootExecutionResult.FromOutcome(RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false));
            },
            cancellationToken).ConfigureAwait(false);

        return createdRunId;
    }

    public async Task<RunId?> ResumeRunInitializationAsync(
        RequestId requestId,
        RunId restoredRunId,
        long restoredRevision,
        FloorId? restoredFloorId = null,
        IReadOnlyList<FloorId>? visitedFloors = null,
        long nextActionSequence = 1,
        CancellationToken cancellationToken = default,
        RandomStackState? restoredRandomState = null,
        Func<RunOperationScope, Task>? restoreContents = null,
        Action<RunRequestResultEvent>? onResult = null)
    {
        RequireValidRequestId(requestId);

        RunId? resumedRunId = null;
        await ExecuteRootOperationAsync(
            requestId,
            "ResumeRunInitialization",
            actionId: null,
            async scope =>
            {
                var model = GetRunModel();
                if (model.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot resume a run while current lifecycle is '{model.Lifecycle}'."));
                }

                // 恢复进入 Starting 后须同时保留激活与终态（Ended/Faulted）版本余量，拒绝超过 MaxRestorableRevision 的值。
                if (!restoredRunId.IsValid || restoredRevision < 1 || restoredRevision > RunModel.MaxRestorableRevision || nextActionSequence < 1)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        $"Resume request requires a valid RunId, StateRevision in [1, {RunModel.MaxRestorableRevision}], and NextActionSequence >= 1."));
                }

                if (model.IsClosedRun(restoredRunId))
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.StaleRun,
                        $"Ended or faulted RunId '{restoredRunId}' cannot be resumed; start a new run with a new RunId."));
                }

                if (restoredFloorId is { } floor && !floor.IsValid)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidTarget,
                        $"Restored floor '{floor}' is invalid."));
                }

                if (visitedFloors is not null && visitedFloors.Any(v => !v.IsValid))
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidTarget,
                        "Visited floors collection contains an invalid FloorId."));
                }

                if (restoredRandomState is not null)
                {
                    try
                    {
                        _ = RandomStateCodec.Serialize(restoredRandomState);
                    }
                    catch (ArgumentException ex)
                    {
                        return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                            RunReasonCodes.InvalidRequest,
                            $"Restored random stack state is invalid: {ex.Message}"));
                    }
                }

                scope.EnterStage("commit_run_resume");
                await this.SendCommandAsync(new ResumeRunModelInitializationCommand(
                    restoredRunId,
                    restoredRevision,
                    restoredFloorId,
                    visitedFloors)).ConfigureAwait(false);
                scope.MarkMutated();

                scope.EnterStage("restore_simulation_for_run");
                await this.SendCommandAsync(new RestoreSimulationForRunCommand(
                    restoredRunId,
                    nextActionSequence)).ConfigureAwait(false);

                scope.EnterStage("restore_actor_and_random_for_run");
                await this.SendCommandAsync(new ResetActorModelForRunCommand(restoredRunId)).ConfigureAwait(false);
                if (restoredRandomState is not null)
                {
                    await this.SendCommandAsync(new RestoreRandomModelForRunCommand(restoredRunId, restoredRandomState)).ConfigureAwait(false);
                }
                else
                {
                    await this.SendCommandAsync(new ResetRandomModelForRunCommand(restoredRunId, DeriveDefaultSeed(restoredRunId))).ConfigureAwait(false);
                }

                if (restoreContents is not null)
                    await restoreContents(scope).ConfigureAwait(false);

                resumedRunId = restoredRunId;
                return RootExecutionResult.FromOutcome(RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false));
            },
            cancellationToken, onResult).ConfigureAwait(false);

        return resumedRunId;
    }

    public Task SuspendRunToMenuAsync(RunRequestContext context, CancellationToken cancellationToken = default)
    {
        return ExecuteSerializedOperationCoreAsync(
            context,
            "SuspendRunToMenu",
            async scope =>
            {
                var model = GetRunModel();
                if (model.Lifecycle != RunLifecycle.Active)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot suspend run to menu from lifecycle '{model.Lifecycle}'.");
                }

                scope.EnterStage("suspend_run_model");
                await this.SendCommandAsync(new CommitRunSuspendCommand(context.RunId)).ConfigureAwait(false);
                scope.MarkMutated();

                scope.EnterStage("clear_simulation_and_aux_for_suspend");
                await this.SendCommandAsync(new ClearSimulationForRunTerminationCommand(context.RunId, SimulationPhase.Stopped)).ConfigureAwait(false);
                await this.SendCommandAsync(new ClearRunAuxModelsForTerminationCommand(context.RunId)).ConfigureAwait(false);

                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            actionId: null,
            allowAtMaxInProgressRevision: true,
            cancellationToken: cancellationToken);
    }

    public Task EndRunAsync(RunRequestContext context, string endReasonCode, CancellationToken cancellationToken = default)
    {
        return ExecuteSerializedOperationCoreAsync(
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

                if (model.StateRevision >= RunModel.MaxTerminalRevision)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        $"StateRevision has reached {RunModel.MaxTerminalRevision} and cannot advance further.");
                }

                scope.EnterStage("commit_run_end");
                await this.SendCommandAsync(new CommitRunEndCommand(context.RunId, endReasonCode)).ConfigureAwait(false);
                scope.MarkMutated();

                scope.EnterStage("clear_simulation_for_end");
                await this.SendCommandAsync(new ClearSimulationForRunTerminationCommand(context.RunId, SimulationPhase.Stopped)).ConfigureAwait(false);
                await this.SendCommandAsync(new ClearRunAuxModelsForTerminationCommand(context.RunId)).ConfigureAwait(false);

                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            actionId: null,
            allowAtMaxInProgressRevision: true,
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

                var runModel = GetRunModel();
                if (runModel.Lifecycle != RunLifecycle.Active)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot complete action while lifecycle is '{runModel.Lifecycle}'.");
                }

                var simulation = GetSimulationModel();
                if (simulation.BoundRunId != context.RunId)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.StaleRun,
                        $"SimulationModel is not bound to RunId '{context.RunId}'.");
                }

                if (simulation.IsActionCompleted(context.ActionId))
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.DuplicateCompletion,
                        $"Action '{context.ActionId}' has already been completed.");
                }

                if (simulation.PendingActionId != context.ActionId)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.UnknownAction,
                        $"Action '{context.ActionId}' does not match the currently pending action.");
                }

                if (runModel.StateRevision >= RunModel.MaxInProgressRevision)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        $"StateRevision has reached the in-progress limit ({RunModel.MaxInProgressRevision}) and cannot accept further non-terminal writes.");
                }

                scope.EnterStage("read_pre_action_snapshot");
                _ = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);

                scope.EnterStage("commit_action_completion");
                await this.SendCommandAsync(new CommitRunActionCompletionCommand(context.RunId, context.ActionId)).ConfigureAwait(false);
                scope.MarkMutated();

                scope.EnterStage("advance_run_revision_after_action");
                await this.SendCommandAsync(new AdvanceRunRevisionCommand(context.RunId)).ConfigureAwait(false);

                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            actionId: context.ActionId,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// 在单局串行边界内执行既有局业务操作：前置校验身份、故障状态与终态版本余量、允许内部原子 Command/Query 组合、部分写入异常时转入可诊断 Faulted 状态。
    /// </summary>
    public Task ExecuteSerializedOperationAsync(
        RunRequestContext context,
        string operationName,
        Func<RunOperationScope, Task<RunOperationOutcome>> operation,
        ActionId? actionId = null,
        CancellationToken cancellationToken = default,
        Action<RunRequestResultEvent>? onResult = null) =>
        ExecuteSerializedOperationCoreAsync(
            context,
            operationName,
            operation,
            actionId,
            allowAtMaxInProgressRevision: false,
            cancellationToken, onResult);

    private Task ExecuteSerializedOperationCoreAsync(
        RunRequestContext context,
        string operationName,
        Func<RunOperationScope, Task<RunOperationOutcome>> operation,
        ActionId? actionId,
        bool allowAtMaxInProgressRevision,
        CancellationToken cancellationToken,
        Action<RunRequestResultEvent>? onResult = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(operation);
        if (string.IsNullOrWhiteSpace(operationName))
            throw new ArgumentException("Operation name must not be empty.", nameof(operationName));

        RequireValidRequestId(context.RequestId);

        return ExecuteRootOperationAsync(
            context.RequestId,
            operationName,
            actionId,
            async scope =>
            {
                var model = GetRunModel();

                if (!context.RunId.IsValid)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        "A valid RunId is required for existing-run operations."));
                }

                if (!model.HasRun || model.Lifecycle == RunLifecycle.NoRun)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.NoActiveRun,
                        "No run is currently active."));
                }

                if (model.CurrentRunId != context.RunId)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.StaleRun,
                        $"Request RunId '{context.RunId}' does not match current run '{model.CurrentRunId}'."));
                }

                if (model.Lifecycle == RunLifecycle.Faulted)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.RunFaulted,
                        $"Current run '{model.CurrentRunId}' is in Faulted state (stage='{model.FaultStage}', reason='{model.FaultReasonCode}') and cannot accept normal requests."));
                }

                if (model.Lifecycle == RunLifecycle.Ended)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Current run '{model.CurrentRunId}' has already ended and cannot accept further operations."));
                }

                // R2-02：正常请求不得在无终态余量时进入执行体，避免部分写入后无法推进版本转入 Faulted。
                if (!allowAtMaxInProgressRevision && model.StateRevision >= RunModel.MaxInProgressRevision)
                {
                    return RootExecutionResult.FromOutcome(RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidRequest,
                        $"StateRevision has reached the in-progress limit ({RunModel.MaxInProgressRevision}); only read-only queries or terminal EndRun are permitted to preserve terminal transition headroom."));
                }

                var outcome = await operation(scope).ConfigureAwait(false);
                return RootExecutionResult.FromOutcome(outcome);
            },
            cancellationToken, onResult);
    }

    private async Task ExecuteRootOperationAsync(
        RequestId requestId,
        string operationName,
        ActionId? actionId,
        Func<RunOperationScope, Task<RootExecutionResult>> executeBody,
        CancellationToken cancellationToken,
        Action<RunRequestResultEvent>? onResult = null)
    {
        // F3：禁止在未提交的根操作执行体内部嵌套外部入口（如 RequestRunSnapshotCommand），防止泄漏半提交快照且不自锁；
        // 内部组合应直接使用只读 Query 与原子 Command。此处记录拒绝并延后至根操作终结后再发布单次 Rejected 回包。
        if (_gate.TryEnqueueIfExecutingBody(() => PublishDeferredNestedRejection(requestId, operationName, actionId)))
        {
            _log.Debug($"Rejected nested external entry '{operationName}' during active root execution; rejection notice deferred until root completion. RequestId={requestId}.");
            return;
        }

        var resultEventDispatched = false;
        try
        {
            await _gate.ExecuteExclusiveRootAsync(async lease =>
            {
                var runModel = GetRunModel();
                var simModel = GetSimulationModel();
                var actorModel = this.GetModel<ActorModel>();
                var randomModel = this.GetModel<RandomModel>();
                var dungeonModel = this.GetModel<DungeonModel>();
                var baseline = CaptureBaseline(runModel, simModel, actorModel, randomModel, dungeonModel);
                var scope = new RunOperationScope();

                _log.Debug($"Starting {operationName}. RequestId={requestId}; ActionId={actionId}; RunId={baseline.RunId}; Lifecycle={baseline.Lifecycle}; BeforeRevision={baseline.StateRevision}.");

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var execution = await executeBody(scope).ConfigureAwait(false);

                    // 在切入通知阶段前固定本次提交的身份、版本与不可变事件载荷，防止通知回调期间后续请求污染回包。
                    var committedRunId = runModel.HasRun ? runModel.CurrentRunId : null;
                    var committedRevision = runModel.StateRevision;
                    var observedMutation = HasObservedMutation(scope, baseline, runModel, simModel, actorModel, randomModel, dungeonModel);
                    var stateChanged = observedMutation || execution.Outcome.StateChanged;

                    RunStateChangedEvent? stateChangedEvent = null;
                    if (stateChanged && execution.Outcome.Status == RunRequestStatus.Accepted)
                    {
                        var postSnapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                        if (postSnapshot.Header is { } header)
                        {
                            committedRunId = header.RunId;
                            committedRevision = header.StateRevision;
                            stateChangedEvent = new RunStateChangedEvent
                            {
                                RunId = header.RunId,
                                RequestId = requestId,
                                PreviousRevision = baseline.StateRevision,
                                StateRevision = header.StateRevision,
                                Snapshot = header
                            };
                        }
                    }

                    RunSnapshotReadyEvent? snapshotReadyEvent = execution.SnapshotResult is { } snapshotResult
                        ? new RunSnapshotReadyEvent
                        {
                            RequestId = requestId,
                            Result = snapshotResult
                        }
                        : null;

                    var resultEvent = new RunRequestResultEvent
                    {
                        RunId = committedRunId,
                        RequestId = requestId,
                        Status = execution.Outcome.Status,
                        ReasonCode = execution.Outcome.ReasonCode,
                        StateRevision = committedRevision,
                        StateChanged = stateChanged,
                        TimeConsumed = execution.Outcome.TimeConsumed,
                        ActionId = actionId,
                        DiagnosticMessage = execution.Outcome.DiagnosticMessage
                    };

                    // F1：进入通知阶段后仍持有串行门，任何事件订阅者发起的新顶层请求都会排队等待本操作完整发布结果并释放锁。
                    lease.EnterPublishingNotifications();

                    if (snapshotReadyEvent is not null)
                    {
                        scope.EnterStage("publish_snapshot_ready");
                        this.SendEvent(snapshotReadyEvent);
                    }

                    if (stateChangedEvent is not null)
                    {
                        scope.EnterStage("publish_state_changed");
                        this.SendEvent(stateChangedEvent);
                    }

                    scope.EnterStage("publish_request_result");
                    resultEventDispatched = true;
                    this.SendEvent(resultEvent);
                    scope.EnterStage("publish_operation_result");
                    onResult?.Invoke(resultEvent);

                    FlushDeferredPostRootActions(lease);

                    _log.Debug($"Completed {operationName}. RunId={committedRunId}; RequestId={requestId}; Status={resultEvent.Status}; ReasonCode={resultEvent.ReasonCode}; BeforeRevision={baseline.StateRevision}; AfterRevision={committedRevision}.");
                }
                catch (OperationCanceledException) when (!resultEventDispatched && !HasObservedMutation(scope, baseline, runModel, simModel, actorModel, randomModel, dungeonModel))
                {
                    lease.EnterPublishingNotifications();
                    resultEventDispatched = true;
                    var currentRunId = runModel.HasRun ? runModel.CurrentRunId : null;
                    PublishCancellationSafely(
                        currentRunId,
                        requestId,
                        runModel.StateRevision,
                        actionId,
                        $"{operationName} cancelled before state mutation at stage '{scope.CurrentStage}'.");
                    FlushDeferredPostRootActions(lease);
                    throw;
                }
                catch (Exception exception) when (resultEventDispatched)
                {
                    // RunRequestResultEvent 已派发后订阅者抛错：记录通知故障并向上抛出，绝不重复发送第二个终态结果事件。
                    var diagnostic = FormatExceptionDiagnostic(scope.CurrentStage, exception);
                    _log.Error(
                        $"Notification subscriber failed after result dispatch began for {operationName}. RequestId={requestId}; ActionId={actionId}; Detail={diagnostic}",
                        exception);
                    FlushDeferredPostRootActions(lease);
                    throw;
                }
                catch (Exception exception)
                {
                    var mutated = HasObservedMutation(scope, baseline, runModel, simModel, actorModel, randomModel, dungeonModel);
                    var stage = scope.CurrentStage;
                    var diagnostic = FormatExceptionDiagnostic(stage, exception);

                    _log.Error(
                        $"Faulted {operationName}. RunId={runModel.CurrentRunId}; RequestId={requestId}; ActionId={actionId}; Stage={stage}; Mutated={mutated}; BeforeRevision={baseline.StateRevision}; CurrentRevision={runModel.StateRevision}; Detail={diagnostic}",
                        exception);

                    string reasonCode;
                    RunStateChangedEvent? faultStateEvent = null;

                    if (mutated && runModel.CurrentRunId is { } faultRunId &&
                        runModel.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
                    {
                        reasonCode = RunReasonCodes.PartialFailure;
                        // 进行中状态保证 StateRevision <= MaxInProgressRevision，绝不跳过故障转换与挂起动作清理。
                        lease.EnterExecutingBody();
                        await this.SendCommandAsync(new CommitRunFaultCommand(
                            faultRunId,
                            RunReasonCodes.PartialFailure,
                            stage,
                            diagnostic)).ConfigureAwait(false);
                        await this.SendCommandAsync(new ClearSimulationForRunTerminationCommand(
                            faultRunId,
                            SimulationPhase.Faulted)).ConfigureAwait(false);
                        await this.SendCommandAsync(new ClearRunAuxModelsForTerminationCommand(faultRunId)).ConfigureAwait(false);

                        var faultSnapshot = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                        if (faultSnapshot.Header is { } faultHeader)
                        {
                            faultStateEvent = new RunStateChangedEvent
                            {
                                RunId = faultHeader.RunId,
                                RequestId = requestId,
                                PreviousRevision = baseline.StateRevision,
                                StateRevision = faultHeader.StateRevision,
                                Snapshot = faultHeader
                            };
                        }
                    }
                    else if (stage.StartsWith("publish_", StringComparison.Ordinal))
                    {
                        reasonCode = RunReasonCodes.NotificationFault;
                    }
                    else
                    {
                        reasonCode = mutated ? RunReasonCodes.PartialFailure : RunReasonCodes.UnexpectedFault;
                    }

                    lease.EnterPublishingNotifications();

                    if (faultStateEvent is not null)
                    {
                        TrySendSecondaryEvent(faultStateEvent, "publish_fault_state_changed", requestId);
                    }

                    var finalRunId = runModel.HasRun ? runModel.CurrentRunId : null;
                    var finalRevision = runModel.StateRevision;
                    var faultResultEvent = new RunRequestResultEvent
                    {
                        RunId = finalRunId,
                        RequestId = requestId,
                        Status = RunRequestStatus.Faulted,
                        ReasonCode = reasonCode,
                        StateRevision = finalRevision,
                        StateChanged = mutated,
                        TimeConsumed = false,
                        ActionId = actionId,
                        DiagnosticMessage = diagnostic
                    };

                    resultEventDispatched = true;
                    TrySendSecondaryEvent(faultResultEvent, "publish_fault_request_result", requestId);
                    FlushDeferredPostRootActions(lease);

                    // 故障落盘并交付单次 Faulted 结果后继续抛出原始异常，保留异常链与 InnerException。
                    throw;
                }
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!resultEventDispatched)
        {
            var runModel = GetRunModel();
            var currentRunId = runModel.HasRun ? runModel.CurrentRunId : null;
            PublishCancellationSafely(
                currentRunId,
                requestId,
                runModel.StateRevision,
                actionId,
                $"{operationName} cancelled while waiting for serial run gate.");
            throw;
        }
    }

    private void PublishDeferredNestedRejection(RequestId requestId, string operationName, ActionId? actionId)
    {
        var runModel = GetRunModel();
        var currentRunId = runModel.HasRun ? runModel.CurrentRunId : null;
        var resultEvent = new RunRequestResultEvent
        {
            RunId = currentRunId,
            RequestId = requestId,
            Status = RunRequestStatus.Rejected,
            ReasonCode = RunReasonCodes.NestedExternalRequest,
            StateRevision = runModel.StateRevision,
            StateChanged = false,
            TimeConsumed = false,
            ActionId = actionId,
            DiagnosticMessage = $"External entry '{operationName}' cannot be nested inside an uncommitted root run operation; use GetRunSnapshotQuery or atomic commands for internal composition."
        };
        TrySendSecondaryEvent(resultEvent, "publish_deferred_nested_rejection", requestId);
    }

    private void FlushDeferredPostRootActions(RunOperationGate.GateLease lease)
    {
        foreach (var action in lease.DrainDeferredPostRootActions())
        {
            try
            {
                action();
            }
            catch (Exception secondary)
            {
                _log.Error($"Deferred post-root notification failed: {secondary.Message}", secondary);
            }
        }
    }

    private void TrySendSecondaryEvent<TEvent>(TEvent message, string stage, RequestId requestId)
        where TEvent : class
    {
        try
        {
            this.SendEvent(message);
        }
        catch (Exception secondary)
        {
            _log.Error(
                $"Secondary subscriber failure at stage '{stage}' for RequestId={requestId}: {FormatExceptionDiagnostic(stage, secondary)}",
                secondary);
        }
    }

    private void PublishCancellationSafely(
        RunId? runId,
        RequestId requestId,
        long stateRevision,
        ActionId? actionId,
        string diagnosticMessage)
    {
        _log.Debug($"Cancelled run request before mutation. RunId={runId}; RequestId={requestId}; ActionId={actionId}; Revision={stateRevision}; Message={diagnosticMessage}");
        var cancelledEvent = new RunRequestResultEvent
        {
            RunId = runId,
            RequestId = requestId,
            Status = RunRequestStatus.Cancelled,
            ReasonCode = RunReasonCodes.RequestCancelled,
            StateRevision = stateRevision,
            StateChanged = false,
            TimeConsumed = false,
            ActionId = actionId,
            DiagnosticMessage = diagnosticMessage
        };
        TrySendSecondaryEvent(cancelledEvent, "publish_cancelled_request_result", requestId);
    }

    private RunModel GetRunModel() =>
        this.GetModel<RunModel>()
        ?? throw new InvalidOperationException("RunModel is not registered.");

    private SimulationModel GetSimulationModel() =>
        this.GetModel<SimulationModel>()
        ?? throw new InvalidOperationException("SimulationModel is not registered.");

    private static void RequireValidRequestId(RequestId requestId)
    {
        if (!requestId.IsValid)
            throw new ArgumentException("A non-empty RequestId is required.", nameof(requestId));
    }

    private static long DeriveDefaultSeed(RunId runId)
    {
        Span<byte> bytes = stackalloc byte[16];
        runId.Value.TryWriteBytes(bytes);
        var lo = BitConverter.ToInt64(bytes[..8]);
        var hi = BitConverter.ToInt64(bytes[8..]);
        return lo ^ hi;
    }

    private static OperationBaseline CaptureBaseline(
        RunModel runModel,
        SimulationModel simModel,
        ActorModel? actorModel,
        RandomModel? randomModel,
        DungeonModel? dungeonModel) => new(
        runModel.HasRun ? runModel.CurrentRunId : null,
        runModel.StateRevision,
        runModel.Lifecycle,
        runModel.MutationVersion,
        simModel.MutationVersion,
        actorModel?.MutationVersion ?? 0UL,
        randomModel?.MutationVersion ?? 0UL,
        dungeonModel?.MutationVersion ?? 0UL);

    private static bool HasObservedMutation(
        RunOperationScope scope,
        OperationBaseline baseline,
        RunModel runModel,
        SimulationModel simModel,
        ActorModel? actorModel,
        RandomModel? randomModel,
        DungeonModel? dungeonModel) =>
        scope.HasMutatedState
        || runModel.MutationVersion != baseline.RunMutationVersion
        || simModel.MutationVersion != baseline.SimulationMutationVersion
        || (actorModel?.MutationVersion ?? 0UL) != baseline.ActorMutationVersion
        || (randomModel?.MutationVersion ?? 0UL) != baseline.RandomMutationVersion
        || (dungeonModel?.MutationVersion ?? 0UL) != baseline.DungeonMutationVersion;

    private static string FormatExceptionDiagnostic(string stage, Exception exception)
    {
        var inner = exception.InnerException is { } innerEx
            ? $" Inner={innerEx.GetType().Name}: {innerEx.Message}"
            : string.Empty;
        return $"Stage={stage}; Exception={exception.GetType().Name}: {exception.Message}.{inner}";
    }

    private readonly record struct OperationBaseline(
        RunId? RunId,
        long StateRevision,
        RunLifecycle Lifecycle,
        ulong RunMutationVersion,
        ulong SimulationMutationVersion,
        ulong ActorMutationVersion,
        ulong RandomMutationVersion,
        ulong DungeonMutationVersion);

    private readonly record struct RootExecutionResult(
        RunOperationOutcome Outcome,
        RunSnapshotQueryResult? SnapshotResult)
    {
        public static RootExecutionResult FromOutcome(RunOperationOutcome outcome) => new(outcome, null);

        public static RootExecutionResult AcceptedSnapshot(RunSnapshotQueryResult snapshot) =>
            new(RunOperationOutcome.Accepted(stateChanged: false, timeConsumed: false), snapshot);
    }
}
