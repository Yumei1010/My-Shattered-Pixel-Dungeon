using GFramework.Core.Command;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.cqrs.run.query;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.Tests.run;

public sealed class RunContractDispatcherTests : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    [Fact]
    public async Task CT01_NewResumeRestartAndStaleRunRequests_EnforceRunIdBoundaries()
    {
        var results = new List<RunRequestResultEvent>();
        var changes = new List<RunStateChangedEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e => changes.Add(e));

        // 1. 新局初始化仅进入 Starting，不向 UI 暴露空模型即 Active 的入口。
        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));

        var startResult = Assert.Single(results, r => r.RequestId == startReq);
        Assert.Equal(RunRequestStatus.Accepted, startResult.Status);
        Assert.Equal(RunReasonCodes.None, startResult.ReasonCode);
        Assert.True(startResult.StateChanged);
        Assert.True(startResult.RunId is { IsValid: true });
        var firstRunId = startResult.RunId!.Value;

        var startSnapshot = await _architecture.Context.SendQueryAsync(new GetRunSnapshotQuery());
        Assert.True(startSnapshot.HasRun);
        Assert.Equal(RunLifecycle.Starting, startSnapshot.Lifecycle);
        Assert.Equal(firstRunId, startSnapshot.Header!.RunId);
        Assert.Null(startSnapshot.Header.CurrentFloorId);
        Assert.Equal(1, startSnapshot.Header.StateRevision);

        // 2. 进行中再次发起新局初始化必须被拒绝且不触发状态变更事件。
        var duplicateStartReq = RequestId.NewId();
        var changeCountBeforeReject = changes.Count;
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(duplicateStartReq));
        var dupResult = Assert.Single(results, r => r.RequestId == duplicateStartReq);
        Assert.Equal(RunRequestStatus.Rejected, dupResult.Status);
        Assert.Equal(RunReasonCodes.InvalidLifecyclePhase, dupResult.ReasonCode);
        Assert.False(dupResult.StateChanged);
        Assert.Equal(changeCountBeforeReject, changes.Count);

        // 3. 通过纯模型受控方法推进到 Active 并在 SimulationModel 分配动作，随后结束旧局。
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        runModel.MarkActive(firstRunId, FloorId.Create(1, 0));
        var firstAction = simModel.AllocateAction(firstRunId);

        var endReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(firstRunId, endReq), "hero_died"));
        var endResult = Assert.Single(results, r => r.RequestId == endReq);
        Assert.Equal(RunRequestStatus.Accepted, endResult.Status);
        Assert.Equal(RunLifecycle.Ended, runModel.Lifecycle);
        Assert.Equal(SimulationPhase.Stopped, simModel.Phase);
        Assert.Null(simModel.PendingActionId);

        // 4. 尝试用旧 RunId 恢复已结束的局必须被拒绝。
        var resurrectReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(resurrectReq, firstRunId, 10));
        var resurrectResult = Assert.Single(results, r => r.RequestId == resurrectReq);
        Assert.Equal(RunRequestStatus.Rejected, resurrectResult.Status);
        Assert.Equal(RunReasonCodes.StaleRun, resurrectResult.ReasonCode);
        Assert.False(resurrectResult.StateChanged);

        // 5. 重开必须分配全新 RunId，并重新绑定 SimulationModel。
        var restartReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(restartReq));
        var restartResult = Assert.Single(results, r => r.RequestId == restartReq);
        Assert.Equal(RunRequestStatus.Accepted, restartResult.Status);
        var secondRunId = restartResult.RunId!.Value;
        Assert.NotEqual(firstRunId, secondRunId);
        Assert.Equal(secondRunId, simModel.BoundRunId);

        runModel.MarkActive(secondRunId, FloorId.Create(1, 0));
        var secondAction = simModel.AllocateAction(secondRunId);
        var revisionBeforeStale = runModel.StateRevision;
        var changesBeforeStale = changes.Count;

        // 6. 旧局的动作完成与结束请求不得影响新局。
        var staleActionReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(firstRunId, staleActionReq, firstAction)));
        var staleActionResult = Assert.Single(results, r => r.RequestId == staleActionReq);
        Assert.Equal(RunRequestStatus.Rejected, staleActionResult.Status);
        Assert.Equal(RunReasonCodes.StaleRun, staleActionResult.ReasonCode);
        Assert.False(staleActionResult.StateChanged);

        var staleEndReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(firstRunId, staleEndReq), "stale_quit"));
        var staleEndResult = Assert.Single(results, r => r.RequestId == staleEndReq);
        Assert.Equal(RunRequestStatus.Rejected, staleEndResult.Status);
        Assert.Equal(RunReasonCodes.StaleRun, staleEndResult.ReasonCode);

        Assert.Equal(secondRunId, runModel.CurrentRunId);
        Assert.Equal(RunLifecycle.Active, runModel.Lifecycle);
        Assert.Equal(revisionBeforeStale, runModel.StateRevision);
        Assert.Equal(secondAction, simModel.PendingActionId);
        Assert.Equal(changesBeforeStale, changes.Count);
    }

    [Fact]
    public async Task CT01_ResumeFromNoRun_RestoresSavedRunIdentityFloorsAndSimulationSequence()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));

        var savedRunId = RunId.NewId();
        var f1 = FloorId.Create(1, 0);
        var f2 = FloorId.Create(2, 0);
        var resumeReq = RequestId.NewId();

        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            resumeReq,
            savedRunId,
            restoredRevision: 12,
            restoredFloorId: f2,
            visitedFloors: [f1, f2],
            nextActionSequence: 9));

        var res = Assert.Single(results);
        Assert.Equal(RunRequestStatus.Accepted, res.Status);
        Assert.Equal(savedRunId, res.RunId);
        Assert.Equal(12, res.StateRevision);

        var snapshot = await _architecture.Context.SendQueryAsync(new GetRunSnapshotQuery());
        Assert.True(snapshot.HasRun);
        Assert.Equal(RunLifecycle.Starting, snapshot.Lifecycle);
        Assert.Equal(savedRunId, snapshot.Header!.RunId);
        Assert.Equal(f2, snapshot.Header.CurrentFloorId);
        Assert.Equal<FloorId>([f1, f2], snapshot.Header.VisitedFloors);

        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        Assert.Equal(savedRunId, simModel.BoundRunId);
        Assert.Equal(9, simModel.NextActionSequence);
    }

    [Fact]
    public async Task CT02_RequestIdRevisionAndActionId_KeepDistinctSemanticsAndRejectDuplicates()
    {
        var results = new List<RunRequestResultEvent>();
        var changes = new List<RunStateChangedEvent>();
        var readySnapshots = new List<RunSnapshotReadyEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e => changes.Add(e));
        _architecture.Context.RegisterEvent<RunSnapshotReadyEvent>(e => readySnapshots.Add(e));

        // 无局查询返回明确的无局结果，不伪造 RunId，不改变版本，不广播状态变更。
        var noRunReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(noRunReq));
        var noRunReady = Assert.Single(readySnapshots);
        Assert.Equal(noRunReq, noRunReady.RequestId);
        Assert.False(noRunReady.Result.HasRun);
        Assert.Equal(RunLifecycle.NoRun, noRunReady.Result.Lifecycle);
        Assert.Null(noRunReady.Result.Header);
        Assert.Empty(changes);

        // 空 RequestId 在边界被拒绝且不发任何事件。
        var resultCountBeforeInvalid = results.Count;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(default)));
        Assert.Equal(resultCountBeforeInvalid, results.Count);

        // 无效 RunId 请求返回 Rejected + invalid_request，且不改变状态。
        var badRunReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(
            new RunRequestContext { RunId = default, RequestId = badRunReq },
            "quit"));
        var badRunResult = Assert.Single(results, r => r.RequestId == badRunReq);
        Assert.Equal(RunRequestStatus.Rejected, badRunResult.Status);
        Assert.Equal(RunReasonCodes.InvalidRequest, badRunResult.ReasonCode);
        Assert.Null(badRunResult.RunId);
        Assert.False(badRunResult.StateChanged);

        // 建立活动局并在 SimulationModel 分配动作，验证 RequestId、StateRevision 与 ActionId 各自语义。
        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var runId = results.Single(r => r.RequestId == startReq).RunId!.Value;
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        runModel.MarkActive(runId, FloorId.Create(1, 0));
        var action1 = simModel.AllocateAction(runId);

        // 快照请求仅关联 RequestId，不增加 StateRevision，不发 RunStateChangedEvent。
        var revBeforeQuery = runModel.StateRevision;
        var changesBeforeQuery = changes.Count;
        var snapReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(snapReq));
        Assert.Equal(revBeforeQuery, runModel.StateRevision);
        Assert.Equal(changesBeforeQuery, changes.Count);
        var snapResult = results.Single(r => r.RequestId == snapReq);
        Assert.Equal(RunRequestStatus.Accepted, snapResult.Status);
        Assert.False(snapResult.StateChanged);
        Assert.Null(snapResult.ActionId);

        // 未知 ActionId 被拒绝且不递增版本。
        var unknownReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, unknownReq, ActionId.Create(999))));
        var unknownRes = results.Single(r => r.RequestId == unknownReq);
        Assert.Equal(RunRequestStatus.Rejected, unknownRes.Status);
        Assert.Equal(RunReasonCodes.UnknownAction, unknownRes.ReasonCode);
        Assert.Equal(revBeforeQuery, runModel.StateRevision);

        // 合法 ActionId 完成仅结算一次并推进 StateRevision。
        var completeReq1 = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, completeReq1, action1)));
        var completeRes1 = results.Single(r => r.RequestId == completeReq1);
        Assert.Equal(RunRequestStatus.Accepted, completeRes1.Status);
        Assert.Equal(action1, completeRes1.ActionId);
        Assert.True(completeRes1.StateChanged);
        Assert.Equal(revBeforeQuery + 1, completeRes1.StateRevision);
        Assert.Null(simModel.PendingActionId);

        // 同一 ActionId 重复完成被拒绝（duplicate_completion），不再次推进版本或广播变更。
        var revAfterComplete = runModel.StateRevision;
        var changesAfterComplete = changes.Count;
        var dupCompleteReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, dupCompleteReq, action1)));
        var dupCompleteRes = results.Single(r => r.RequestId == dupCompleteReq);
        Assert.Equal(RunRequestStatus.Rejected, dupCompleteRes.Status);
        Assert.Equal(RunReasonCodes.DuplicateCompletion, dupCompleteRes.ReasonCode);
        Assert.False(dupCompleteRes.StateChanged);
        Assert.Equal(revAfterComplete, runModel.StateRevision);
        Assert.Equal(changesAfterComplete, changes.Count);
    }

    [Fact]
    public async Task CT03_SnapshotsAreImmutableAndIsolatedAcrossSubscribersAndHistory()
    {
        var subscriberA = new List<RunSnapshotHeader>();
        var subscriberB = new List<RunSnapshotHeader>();
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e => subscriberA.Add(e.Snapshot));
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e => subscriberB.Add(e.Snapshot));

        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var model = _architecture.Context.GetModel<RunModel>()!;
        var runId = model.CurrentRunId!.Value;
        var f1 = FloorId.Create(1, 0);
        model.MarkActive(runId, f1);

        var query1 = await _architecture.Context.SendQueryAsync(new GetRunSnapshotQuery());
        var query2 = await _architecture.Context.SendQueryAsync(new GetRunSnapshotQuery());
        Assert.Equal(query1.Header, query2.Header);
        Assert.NotSame(query1.Header, query2.Header);

        // 尝试以 IList<FloorId> 篡改快照集合必须抛 NotSupportedException，不影响 Model 或其他快照。
        var header1 = query1.Header!;
        var asList = (IList<FloorId>)header1.VisitedFloors;
        Assert.Throws<NotSupportedException>(() => asList[0] = FloorId.Create(9, 0));
        Assert.Throws<NotSupportedException>(() => asList.Add(FloorId.Create(9, 0)));

        // 模型继续推进楼层并结束重开后，历史快照与两个订阅者历史记录完全不受影响。
        var f2 = FloorId.Create(2, 0);
        model.BeginFloorTransition(runId, f2);
        model.CompleteFloorTransition(runId, f2);

        var queryAfterMove = await _architecture.Context.SendQueryAsync(new GetRunSnapshotQuery());
        Assert.Equal<FloorId>([f1], header1.VisitedFloors);
        Assert.Equal(f1, header1.CurrentFloorId);
        Assert.Equal<FloorId>([f1, f2], queryAfterMove.Header!.VisitedFloors);
        Assert.Equal(f2, queryAfterMove.Header.CurrentFloorId);

        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "finished"));
        Assert.Equal(subscriberA.Count, subscriberB.Count);
        Assert.Equal(RunLifecycle.Starting, subscriberA[0].Lifecycle);
        Assert.Equal(RunLifecycle.Starting, subscriberB[0].Lifecycle);
        Assert.Equal(RunLifecycle.Ended, subscriberA[^1].Lifecycle);
        Assert.Equal(RunLifecycle.Ended, subscriberB[^1].Lifecycle);
    }

    [Fact]
    public async Task CT04_ConcurrentTopLevelRequestsSerialize_InternalComposeNoDeadlock_AndNestedExternalSnapshotRejected()
    {
        var results = new List<RunRequestResultEvent>();
        var readySnapshots = new List<RunSnapshotReadyEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        _architecture.Context.RegisterEvent<RunSnapshotReadyEvent>(readySnapshots.Add);

        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var model = _architecture.Context.GetModel<RunModel>()!;
        var runId = model.CurrentRunId!.Value;
        model.MarkActive(runId, FloorId.Create(1, 0));

        var trace = new List<string>();
        var traceLock = new object();
        void Record(string step)
        {
            lock (traceLock) trace.Add(step);
        }

        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var reqA = RequestId.NewId();
        var reqB = RequestId.NewId();
        var nestedExternalSnapReqA = RequestId.NewId();
        var nestedExternalSnapReqB = RequestId.NewId();

        var cmdA = new TestNestedSerializedCommand(
            RunRequestContext.Create(runId, reqA),
            "A",
            FloorId.Create(2, 0),
            nestedExternalSnapReqA,
            Record,
            onEntered: () => firstEntered.TrySetResult(),
            gateToAwait: releaseFirst.Task);

        var cmdB = new TestNestedSerializedCommand(
            RunRequestContext.Create(runId, reqB),
            "B",
            FloorId.Create(3, 0),
            nestedExternalSnapReqB,
            Record,
            onEntered: null,
            gateToAwait: null);

        var taskA = _architecture.Context.SendCommandAsync(cmdA);
        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // 在 A 尚持有串行门时并发发出 B；B 必须等待 A 及其全部嵌套查询/命令完成后才开始。
        var taskB = _architecture.Context.SendCommandAsync(cmdB);
        await Task.Delay(40);
        lock (traceLock)
        {
            Assert.DoesNotContain("B:Enter", trace);
        }

        releaseFirst.TrySetResult();
        await Task.WhenAll(taskA, taskB).WaitAsync(TimeSpan.FromSeconds(5));

        var expectedOrder = new[]
        {
            "A:Enter",
            "A:NestedQuery",
            "A:NestedAtomicWrite",
            "A:NestedExternalSnapshotCallReturned",
            "A:Exit",
            "B:Enter",
            "B:NestedQuery",
            "B:NestedAtomicWrite",
            "B:NestedExternalSnapshotCallReturned",
            "B:Exit"
        };
        Assert.Equal(expectedOrder, trace);
        Assert.Equal(FloorId.Create(3, 0), model.CurrentFloorId);
        Assert.Equal<FloorId>([FloorId.Create(1, 0), FloorId.Create(2, 0), FloorId.Create(3, 0)], model.CaptureVisitedFloors());

        // 内部嵌套的外部快照入口不得泄漏 RunSnapshotReadyEvent，并在根操作完成后各自返回单次 Rejected(nested_external_request)。
        Assert.Empty(readySnapshots);
        var nestedResA = Assert.Single(results, r => r.RequestId == nestedExternalSnapReqA);
        var nestedResB = Assert.Single(results, r => r.RequestId == nestedExternalSnapReqB);
        Assert.Equal(RunRequestStatus.Rejected, nestedResA.Status);
        Assert.Equal(RunReasonCodes.NestedExternalRequest, nestedResA.ReasonCode);
        Assert.Equal(RunRequestStatus.Rejected, nestedResB.Status);
        Assert.Equal(RunReasonCodes.NestedExternalRequest, nestedResB.ReasonCode);
        Assert.True(results.FindIndex(r => r.RequestId == reqA) < results.FindIndex(r => r.RequestId == nestedExternalSnapReqA));
        Assert.True(results.FindIndex(r => r.RequestId == nestedExternalSnapReqA) < results.FindIndex(r => r.RequestId == reqB));
        Assert.True(results.FindIndex(r => r.RequestId == reqB) < results.FindIndex(r => r.RequestId == nestedExternalSnapReqB));
    }

    [Fact]
    public async Task CT05_PartialMutationException_MarksRunFaultedBlocksFurtherInputAndPreservesDiagnostics()
    {
        var results = new List<RunRequestResultEvent>();
        var changes = new List<RunStateChangedEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e => changes.Add(e));

        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        runModel.MarkActive(runId, FloorId.Create(1, 0));
        var pendingAction = simModel.AllocateAction(runId);

        var faultReq = RequestId.NewId();
        var faultCommand = new TestPartialFailureCommand(
            RunRequestContext.Create(runId, faultReq),
            FloorId.Create(2, 0),
            "apply_secondary_rule_step");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _architecture.Context.SendCommandAsync(faultCommand));
        Assert.NotNull(thrown.InnerException);
        Assert.IsType<IOException>(thrown.InnerException);

        // 故障请求只发布一次 Faulted 结果，绝不发布 Accepted。
        var faultResult = Assert.Single(results, r => r.RequestId == faultReq);
        Assert.Equal(RunRequestStatus.Faulted, faultResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, faultResult.ReasonCode);
        Assert.True(faultResult.StateChanged);
        Assert.Contains("apply_secondary_rule_step", faultResult.DiagnosticMessage, StringComparison.Ordinal);
        Assert.Contains("Simulated inner I/O error", faultResult.DiagnosticMessage, StringComparison.Ordinal);

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
        Assert.Equal(RunReasonCodes.PartialFailure, runModel.FaultReasonCode);
        Assert.Equal("apply_secondary_rule_step", runModel.FaultStage);
        Assert.Equal(RunLifecycle.Faulted, changes[^1].Snapshot.Lifecycle);

        // 故障局后续正常输入必须被拒绝（run_faulted）且不改变状态。
        var revWhileFaulted = runModel.StateRevision;
        var postFaultActionReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, postFaultActionReq, pendingAction)));
        var postFaultActionRes = Assert.Single(results, r => r.RequestId == postFaultActionReq);
        Assert.Equal(RunRequestStatus.Rejected, postFaultActionRes.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, postFaultActionRes.ReasonCode);
        Assert.False(postFaultActionRes.StateChanged);
        Assert.Equal(revWhileFaulted, runModel.StateRevision);

        var postFaultEndReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, postFaultEndReq), "quit"));
        var postFaultEndRes = Assert.Single(results, r => r.RequestId == postFaultEndReq);
        Assert.Equal(RunRequestStatus.Rejected, postFaultEndRes.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, postFaultEndRes.ReasonCode);

        // 故障局旧 RunId 无法恢复，重开新局使用新 RunId 可恢复正常。
        var badResumeReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(badResumeReq, runId, 99));
        Assert.Equal(RunReasonCodes.StaleRun, results.Single(r => r.RequestId == badResumeReq).ReasonCode);

        var freshStartReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(freshStartReq));
        var freshRes = results.Single(r => r.RequestId == freshStartReq);
        Assert.Equal(RunRequestStatus.Accepted, freshRes.Status);
        Assert.NotEqual(runId, freshRes.RunId!.Value);
        Assert.Equal(RunLifecycle.Starting, runModel.Lifecycle);
    }

    [Fact]
    public async Task Rework_F2_ResumeExceptionAfterWrite_MarksFaultedAndPublishesSingleFaultedResult()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        var thrownOnce = false;
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (!thrownOnce && e.Snapshot.Lifecycle == RunLifecycle.Starting)
            {
                thrownOnce = true;
                throw new InvalidOperationException("Subscriber failed during resume", new IOException("Resume inner error"));
            }
        });

        var savedRun = RunId.NewId();
        var resumeReq = RequestId.NewId();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
                resumeReq,
                savedRun,
                restoredRevision: 5,
                restoredFloorId: FloorId.Create(2, 0),
                nextActionSequence: 4)));
        Assert.IsType<IOException>(ex.InnerException);

        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Equal("publish_state_changed", runModel.FaultStage);
        Assert.Equal(6, runModel.StateRevision);

        var faultResult = Assert.Single(results, r => r.RequestId == resumeReq);
        Assert.Equal(RunRequestStatus.Faulted, faultResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, faultResult.ReasonCode);
        Assert.Equal(savedRun, faultResult.RunId);
        Assert.True(faultResult.StateChanged);
    }

    [Fact]
    public async Task Rework_F2_PostMutationCancellation_MarksFaultedInsteadOfPreMutationCancelled()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);

        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        runModel.MarkActive(runId, FloorId.Create(1, 0));

        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;
        var cancelReq = RequestId.NewId();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(runId, cancelReq),
            "PostMutationCancel",
            async scope =>
            {
                scope.EnterStage("write_primary_floor");
                await _architecture.Context.SendCommandAsync(new TestRecordVisitedFloorCommand(runId, FloorId.Create(2, 0)));
                scope.MarkMutated();
                scope.EnterStage("post_write_cancel");
                throw new OperationCanceledException("Cancelled after primary mutation");
            }));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Equal("post_write_cancel", runModel.FaultStage);
        var result = Assert.Single(results, r => r.RequestId == cancelReq);
        Assert.Equal(RunRequestStatus.Faulted, result.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, result.ReasonCode);
        Assert.True(result.StateChanged);
    }

    [Fact]
    public async Task Rework_F2_ResultSubscriberException_DoesNotPublishSecondTerminalResultOrSwallowError()
    {
        var results = new List<RunRequestResultEvent>();
        var startReq = RequestId.NewId();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e =>
        {
            results.Add(e);
            if (e.RequestId == startReq)
                throw new InvalidOperationException("Result subscriber failed", new InvalidDataException("Bad view payload"));
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq)));
        Assert.IsType<InvalidDataException>(ex.InnerException);

        // Accepted 已派发后绝不补发第二个 Faulted 结果。
        var result = Assert.Single(results, r => r.RequestId == startReq);
        Assert.Equal(RunRequestStatus.Accepted, result.Status);
    }

    [Fact]
    public async Task Rework_F2_AlwaysThrowingStateSubscriber_StillDeliversSingleFaultedResultAndPrimaryException()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(_ =>
            throw new InvalidOperationException("Always-failing state subscriber", new IOException("Root cause")));

        var startReq = RequestId.NewId();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq)));
        Assert.IsType<IOException>(ex.InnerException);

        var runModel = _architecture.Context.GetModel<RunModel>()!;
        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        var faultResult = Assert.Single(results, r => r.RequestId == startReq);
        Assert.Equal(RunRequestStatus.Faulted, faultResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, faultResult.ReasonCode);
    }

    [Fact]
    public async Task Rework_F4_ResumeCommandAtRevisionUpperBound_RejectsMaxAndGuardsAdjacentIncrement()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;

        // long.MaxValue 与 long.MaxValue - 1 恢复请求均无写入拒绝，保障激活与终态余量。
        foreach (var rejectedRevision in new[] { long.MaxValue, long.MaxValue - 1 })
        {
            var badReq = RequestId.NewId();
            await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(badReq, RunId.NewId(), rejectedRevision));
            var badRes = Assert.Single(results, r => r.RequestId == badReq);
            Assert.Equal(RunRequestStatus.Rejected, badRes.Status);
            Assert.Equal(RunReasonCodes.InvalidRequest, badRes.ReasonCode);
            Assert.False(badRes.StateChanged);
            Assert.Equal(RunLifecycle.NoRun, runModel.Lifecycle);
            Assert.Equal(0, runModel.StateRevision);
            Assert.Null(simModel.BoundRunId);
        }

        // long.MaxValue - 2 允许恢复并激活到进行中上限 long.MaxValue - 1；
        // 达到进行中上限后普通请求与动作完成写前拒绝且不进入执行体，只读快照与终态 EndRun 仍可安全执行。
        var adjRun = RunId.NewId();
        var adjReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            adjReq,
            adjRun,
            restoredRevision: long.MaxValue - 2,
            restoredFloorId: FloorId.Create(1, 0),
            nextActionSequence: long.MaxValue - 1));
        Assert.Equal(RunRequestStatus.Accepted, results.Single(r => r.RequestId == adjReq).Status);

        runModel.MarkActive(adjRun);
        Assert.Equal(long.MaxValue - 1, runModel.StateRevision);
        var action = simModel.AllocateAction(adjRun);
        Assert.Equal(ActionId.Create(long.MaxValue - 1), action);
        Assert.Equal(long.MaxValue, simModel.NextActionSequence);

        // 普通串行操作在进入执行体前即无写入拒绝。
        var blockedOpReq = RequestId.NewId();
        var enteredBody = false;
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(adjRun, blockedOpReq),
            "BlockedAtInProgressCeiling",
            _ =>
            {
                enteredBody = true;
                return Task.FromResult(RunOperationOutcome.Accepted(stateChanged: true));
            });
        Assert.False(enteredBody);
        var blockedOpRes = Assert.Single(results, r => r.RequestId == blockedOpReq);
        Assert.Equal(RunRequestStatus.Rejected, blockedOpRes.Status);
        Assert.Equal(RunReasonCodes.InvalidRequest, blockedOpRes.ReasonCode);
        Assert.False(blockedOpRes.StateChanged);

        // CompleteRunActionCommand 同样写前拒绝且不污染 SimulationModel。
        var completeReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(adjRun, completeReq, action)));
        var completeRes = Assert.Single(results, r => r.RequestId == completeReq);
        Assert.Equal(RunRequestStatus.Rejected, completeRes.Status);
        Assert.Equal(RunReasonCodes.InvalidRequest, completeRes.ReasonCode);
        Assert.False(completeRes.StateChanged);
        Assert.Equal(action, simModel.PendingActionId);
        Assert.Equal(long.MaxValue - 1, runModel.StateRevision);

        // 只读快照在上限仍可正常读取。
        var snapReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(snapReq));
        var snapRes = Assert.Single(results, r => r.RequestId == snapReq);
        Assert.Equal(RunRequestStatus.Accepted, snapRes.Status);
        Assert.False(snapRes.StateChanged);

        // 终态 EndRun 使用预留的最后一个版本号（long.MaxValue - 1 -> long.MaxValue）并清理挂起动作。
        var endReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(adjRun, endReq), "abandoned_at_limit"));
        var endRes = Assert.Single(results, r => r.RequestId == endReq);
        Assert.Equal(RunRequestStatus.Accepted, endRes.Status);
        Assert.True(endRes.StateChanged);
        Assert.Equal(RunLifecycle.Ended, runModel.Lifecycle);
        Assert.Equal(long.MaxValue, runModel.StateRevision);
        Assert.Equal(SimulationPhase.Stopped, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
    }

    [Fact]
    public async Task Rework_R2_01_SimulationRegistrationAndTimeWritesBeforeException_FaultRunClearPendingActionAndBlockNextRequest()
    {
        var results = new List<RunRequestResultEvent>();
        var changes = new List<RunStateChangedEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(changes.Add);

        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;

        // 1. 已有挂起动作时，原子命令推进 NextRegistrationOrder 后抛异常且未到达 MarkMutated：
        //    必须观察到写入、转入 Faulted、清理 PendingActionId、发布单次 Faulted 结果并封锁后续正常请求。
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var run1 = runModel.CurrentRunId!.Value;
        runModel.MarkActive(run1, FloorId.Create(1, 0));
        var preExistingAction = simModel.AllocateAction(run1);
        Assert.Equal(preExistingAction, simModel.PendingActionId);

        var regFailReq = RequestId.NewId();
        var regEx = await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run1, regFailReq),
            "RegistrationWriteThenThrow",
            async scope =>
            {
                scope.EnterStage("sim_register_then_throw");
                await _architecture.Context.SendCommandAsync(new TestSimulationWriteThenThrowCommand(
                    run1,
                    TestSimulationMutationKind.AllocateRegistrationOrder,
                    throwCancellation: false));
                scope.MarkMutated();
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));
        Assert.IsType<IOException>(regEx.InnerException);

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal("sim_register_then_throw", runModel.FaultStage);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
        Assert.Equal(2, simModel.NextRegistrationOrder);
        Assert.Equal(RunLifecycle.Faulted, changes[^1].Snapshot.Lifecycle);

        var regFailResult = Assert.Single(results, r => r.RequestId == regFailReq);
        Assert.Equal(RunRequestStatus.Faulted, regFailResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, regFailResult.ReasonCode);
        Assert.True(regFailResult.StateChanged);

        var afterRegFaultReq = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run1, afterRegFaultReq),
            "FollowUpAfterRegFault",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        var afterRegFaultRes = Assert.Single(results, r => r.RequestId == afterRegFaultReq);
        Assert.Equal(RunRequestStatus.Rejected, afterRegFaultRes.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, afterRegFaultRes.ReasonCode);
        Assert.False(afterRegFaultRes.StateChanged);

        // 2. 仅修改 SimulationModel.Now（经现有受控入口 RestoreForRun）后抛异常且未到达 MarkMutated：
        //    即使其他模拟字段全不变，仍须识别部分写入并转入 Faulted 封锁。
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var run2 = runModel.CurrentRunId!.Value;
        runModel.MarkActive(run2, FloorId.Create(1, 0));
        Assert.Equal(0f, simModel.Now);

        var timeFailReq = RequestId.NewId();
        await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run2, timeFailReq),
            "SimulationNowWriteThenThrow",
            async scope =>
            {
                scope.EnterStage("sim_now_then_throw");
                await _architecture.Context.SendCommandAsync(new TestSimulationWriteThenThrowCommand(
                    run2,
                    TestSimulationMutationKind.UpdateNowOnly,
                    throwCancellation: false,
                    newNow: 12.5f));
                scope.MarkMutated();
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));

        Assert.Equal(12.5f, simModel.Now);
        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal("sim_now_then_throw", runModel.FaultStage);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);

        var timeFailResult = Assert.Single(results, r => r.RequestId == timeFailReq);
        Assert.Equal(RunRequestStatus.Faulted, timeFailResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, timeFailResult.ReasonCode);
        Assert.True(timeFailResult.StateChanged);

        var afterTimeFaultReq = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run2, afterTimeFaultReq),
            "FollowUpAfterTimeFault",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        var afterTimeFaultRes = Assert.Single(results, r => r.RequestId == afterTimeFaultReq);
        Assert.Equal(RunRequestStatus.Rejected, afterTimeFaultRes.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, afterTimeFaultRes.ReasonCode);
    }

    [Fact]
    public async Task Rework_R2_01_SimulationWritesBeforeCancellation_FaultRunClearPendingActionAndBlockFollowUp()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);

        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;

        var scenarios = new[]
        {
            (Kind: TestSimulationMutationKind.AllocateRegistrationOrder, Stage: "sim_register_then_cancel", Now: 0f),
            (Kind: TestSimulationMutationKind.UpdateNowOnly, Stage: "sim_now_then_cancel", Now: 7.25f),
            (Kind: TestSimulationMutationKind.AllocateAction, Stage: "sim_action_then_cancel", Now: 0f)
        };

        foreach (var scenario in scenarios)
        {
            await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
            var runId = runModel.CurrentRunId!.Value;
            runModel.MarkActive(runId, FloorId.Create(1, 0));

            var cancelReq = RequestId.NewId();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => system.ExecuteSerializedOperationAsync(
                RunRequestContext.Create(runId, cancelReq),
                $"SimWriteCancel_{scenario.Kind}",
                async scope =>
                {
                    scope.EnterStage(scenario.Stage);
                    await _architecture.Context.SendCommandAsync(new TestSimulationWriteThenThrowCommand(
                        runId,
                        scenario.Kind,
                        throwCancellation: true,
                        newNow: scenario.Now));
                    scope.MarkMutated();
                    return RunOperationOutcome.Accepted(stateChanged: true);
                }));

            // 写后取消不得误判为写前 Cancelled；须转入 Faulted、清理挂起动作、发布单次 Faulted 结果并封锁后续请求。
            Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
            Assert.Equal(scenario.Stage, runModel.FaultStage);
            Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
            Assert.Null(simModel.PendingActionId);

            var result = Assert.Single(results, r => r.RequestId == cancelReq);
            Assert.Equal(RunRequestStatus.Faulted, result.Status);
            Assert.Equal(RunReasonCodes.PartialFailure, result.ReasonCode);
            Assert.True(result.StateChanged);

            var followUpReq = RequestId.NewId();
            await system.ExecuteSerializedOperationAsync(
                RunRequestContext.Create(runId, followUpReq),
                $"FollowUpAfterCancel_{scenario.Kind}",
                _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
            var followUpRes = Assert.Single(results, r => r.RequestId == followUpReq);
            Assert.Equal(RunRequestStatus.Rejected, followUpRes.Status);
            Assert.Equal(RunReasonCodes.RunFaulted, followUpRes.ReasonCode);
            Assert.False(followUpRes.StateChanged);
        }
    }

    [Fact]
    public async Task Rework_R2_02_AdjacentRevisionsNearLimit_FaultAndCancelStillTransitionToMaxValueClearPendingActionAndBlockFollowUp()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);

        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;

        // 1. long.MaxValue - 3 恢复 -> 激活到 long.MaxValue - 2 -> 根操作内先写楼层（到达 -1）+ 分配动作，再抛普通异常：
        //    预留的 long.MaxValue 终态槽位必须使故障转换可靠落盘、清理 PendingActionId、发布单次结果并封锁后续请求。
        var run1 = RunId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            RequestId.NewId(), run1, long.MaxValue - 3, FloorId.Create(1, 0)));
        runModel.MarkActive(run1);
        Assert.Equal(long.MaxValue - 2, runModel.StateRevision);

        var req1 = RequestId.NewId();
        await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run1, req1),
            "NearLimitPartialException",
            async scope =>
            {
                scope.EnterStage("write_floor_and_action_then_throw");
                await _architecture.Context.SendCommandAsync(new TestRecordVisitedFloorCommand(run1, FloorId.Create(2, 0)));
                Assert.Equal(long.MaxValue - 1, runModel.StateRevision);
                await _architecture.Context.SendCommandAsync(new TestSimulationWriteThenThrowCommand(
                    run1, TestSimulationMutationKind.AllocateAction, throwCancellation: false));
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(long.MaxValue, runModel.StateRevision);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
        var res1 = Assert.Single(results, r => r.RequestId == req1);
        Assert.Equal(RunRequestStatus.Faulted, res1.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, res1.ReasonCode);
        Assert.True(res1.StateChanged);
        Assert.Equal(long.MaxValue, res1.StateRevision);

        var follow1 = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run1, follow1),
            "FollowUp1",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        Assert.Equal(RunReasonCodes.RunFaulted, Assert.Single(results, r => r.RequestId == follow1).ReasonCode);

        // 2. 同相邻版本（long.MaxValue - 3 恢复 -> 激活 -2 -> 写到 -1 + 分配动作），随后抛写后取消：
        //    仍必须转入 Faulted（StateRevision = long.MaxValue）、清理挂起动作并封锁后续请求。
        var run2 = RunId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            RequestId.NewId(), run2, long.MaxValue - 3, FloorId.Create(1, 0)));
        runModel.MarkActive(run2);

        var req2 = RequestId.NewId();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run2, req2),
            "NearLimitPartialCancel",
            async scope =>
            {
                scope.EnterStage("write_floor_and_action_then_cancel");
                await _architecture.Context.SendCommandAsync(new TestRecordVisitedFloorCommand(run2, FloorId.Create(2, 0)));
                await _architecture.Context.SendCommandAsync(new TestSimulationWriteThenThrowCommand(
                    run2, TestSimulationMutationKind.AllocateAction, throwCancellation: true));
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(long.MaxValue, runModel.StateRevision);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
        var res2 = Assert.Single(results, r => r.RequestId == req2);
        Assert.Equal(RunRequestStatus.Faulted, res2.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, res2.ReasonCode);
        Assert.True(res2.StateChanged);

        var follow2 = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run2, follow2),
            "FollowUp2",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        Assert.Equal(RunReasonCodes.RunFaulted, Assert.Single(results, r => r.RequestId == follow2).ReasonCode);

        // 3. 根操作内首次写入到达进行中上限（-1）并挂起动作，第二次普通写入触发 OverflowException：
        //    同样不能跳过故障转换，必须用预留终态槽位转入 Faulted（long.MaxValue）并清理挂起动作。
        var run3 = RunId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            RequestId.NewId(), run3, long.MaxValue - 3, FloorId.Create(1, 0)));
        runModel.MarkActive(run3);

        var req3 = RequestId.NewId();
        await Assert.ThrowsAsync<OverflowException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run3, req3),
            "NearLimitSecondaryOverflow",
            async scope =>
            {
                scope.EnterStage("allocate_action_and_first_floor");
                simModel.AllocateAction(run3);
                await _architecture.Context.SendCommandAsync(new TestRecordVisitedFloorCommand(run3, FloorId.Create(2, 0)));
                scope.EnterStage("second_floor_hits_in_progress_ceiling");
                await _architecture.Context.SendCommandAsync(new TestRecordVisitedFloorCommand(run3, FloorId.Create(3, 0)));
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(long.MaxValue, runModel.StateRevision);
        Assert.Equal("second_floor_hits_in_progress_ceiling", runModel.FaultStage);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.Null(simModel.PendingActionId);
        var res3 = Assert.Single(results, r => r.RequestId == req3);
        Assert.Equal(RunRequestStatus.Faulted, res3.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, res3.ReasonCode);
        Assert.True(res3.StateChanged);

        var follow3 = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run3, follow3),
            "FollowUp3",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        Assert.Equal(RunReasonCodes.RunFaulted, Assert.Single(results, r => r.RequestId == follow3).ReasonCode);

        // 4. 在最大可恢复版本（long.MaxValue - 2）恢复期间订阅者抛错：Starting -> Faulted 推进到 long.MaxValue - 1 且封锁后续请求。
        var run4 = RunId.NewId();
        var thrownOnce = false;
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (!thrownOnce && e.RunId == run4 && e.Snapshot.Lifecycle == RunLifecycle.Starting)
            {
                thrownOnce = true;
                throw new InvalidOperationException("Subscriber failed at max restorable revision");
            }
        });
        var req4 = RequestId.NewId();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _architecture.Context.SendCommandAsync(
            new ResumeRunInitializationCommand(req4, run4, long.MaxValue - 2, FloorId.Create(1, 0))));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(long.MaxValue - 1, runModel.StateRevision);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        var res4 = Assert.Single(results, r => r.RequestId == req4);
        Assert.Equal(RunRequestStatus.Faulted, res4.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, res4.ReasonCode);
        Assert.True(res4.StateChanged);

        var follow4 = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(run4, follow4),
            "FollowUp4",
            _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        Assert.Equal(RunReasonCodes.RunFaulted, Assert.Single(results, r => r.RequestId == follow4).ReasonCode);
    }

    [Fact]
    public async Task PreMutationCancellation_PublishesSingleCancelledResultAndKeepsRunHealthy()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(e => results.Add(e));

        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var model = _architecture.Context.GetModel<RunModel>()!;
        var runId = model.CurrentRunId!.Value;
        model.MarkActive(runId, FloorId.Create(1, 0));
        var revBefore = model.StateRevision;

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var cancelReq = RequestId.NewId();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _architecture.Context.SendCommandAsync(new EndRunCommand(
                RunRequestContext.Create(runId, cancelReq),
                "cancelled",
                cts.Token)));

        var cancelResult = Assert.Single(results, r => r.RequestId == cancelReq);
        Assert.Equal(RunRequestStatus.Cancelled, cancelResult.Status);
        Assert.Equal(RunReasonCodes.RequestCancelled, cancelResult.ReasonCode);
        Assert.False(cancelResult.StateChanged);
        Assert.Equal(RunLifecycle.Active, model.Lifecycle);
        Assert.Equal(revBefore, model.StateRevision);
    }

    private enum TestSimulationMutationKind
    {
        AllocateRegistrationOrder,
        UpdateNowOnly,
        AllocateAction
    }

    private sealed class TestSimulationWriteThenThrowCommand(
        RunId runId,
        TestSimulationMutationKind mutationKind,
        bool throwCancellation,
        float newNow = 0f) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var simulation = this.GetModel<SimulationModel>()!;
            switch (mutationKind)
            {
                case TestSimulationMutationKind.AllocateRegistrationOrder:
                    simulation.AllocateRegistrationOrder(runId);
                    break;
                case TestSimulationMutationKind.UpdateNowOnly:
                    simulation.RestoreForRun(
                        runId,
                        simulation.NextActionSequence,
                        simulation.NextRegistrationOrder,
                        simulation.Phase,
                        newNow);
                    break;
                case TestSimulationMutationKind.AllocateAction:
                    simulation.AllocateAction(runId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mutationKind), mutationKind, null);
            }

            if (throwCancellation)
                throw new OperationCanceledException("Cancelled immediately after simulation write.");

            throw new InvalidOperationException(
                "Simulation command failed after partial mutation.",
                new IOException("Simulated secondary step failure"));
        }
    }

    private sealed class TestRecordVisitedFloorCommand(RunId runId, FloorId floorId) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var model = this.GetModel<RunModel>()!;
            model.RecordVisitedFloor(runId, floorId);
            return Task.CompletedTask;
        }
    }

    private sealed class TestNestedSerializedCommand(
        RunRequestContext context,
        string label,
        FloorId floorToRecord,
        RequestId nestedExternalSnapshotRequestId,
        Action<string> recordStep,
        Action? onEntered,
        Task? gateToAwait) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var system = this.GetSystem<RunSessionSystem>()!;
            return system.ExecuteSerializedOperationAsync(
                context,
                $"TestNested_{label}",
                async scope =>
                {
                    recordStep($"{label}:Enter");
                    onEntered?.Invoke();
                    if (gateToAwait is not null)
                        await gateToAwait.ConfigureAwait(false);

                    scope.EnterStage("nested_query");
                    var before = await this.SendQueryAsync(new GetRunSnapshotQuery()).ConfigureAwait(false);
                    Assert.True(before.HasRun);
                    recordStep($"{label}:NestedQuery");

                    scope.EnterStage("nested_atomic_write");
                    await this.SendCommandAsync(new TestRecordVisitedFloorCommand(context.RunId, floorToRecord)).ConfigureAwait(false);
                    scope.MarkMutated();
                    recordStep($"{label}:NestedAtomicWrite");

                    // 嵌套调用外部快照发布入口不得自锁，也不得在根操作提交前发布半成品，而是延后返回拒绝。
                    scope.EnterStage("nested_external_snapshot");
                    await this.SendCommandAsync(new RequestRunSnapshotCommand(nestedExternalSnapshotRequestId)).ConfigureAwait(false);
                    recordStep($"{label}:NestedExternalSnapshotCallReturned");

                    recordStep($"{label}:Exit");
                    return RunOperationOutcome.Accepted(stateChanged: true);
                });
        }
    }

    private sealed class TestPartialFailureCommand(
        RunRequestContext context,
        FloorId partialFloor,
        string failingStage) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var system = this.GetSystem<RunSessionSystem>()!;
            return system.ExecuteSerializedOperationAsync(
                context,
                "TestPartialFailure",
                async scope =>
                {
                    scope.EnterStage("commit_primary_floor");
                    await this.SendCommandAsync(new TestRecordVisitedFloorCommand(context.RunId, partialFloor)).ConfigureAwait(false);
                    scope.MarkMutated();

                    scope.EnterStage(failingStage);
                    throw new InvalidOperationException(
                        "Secondary write failed after partial mutation.",
                        new IOException("Simulated inner I/O error"));
                });
        }
    }
}
