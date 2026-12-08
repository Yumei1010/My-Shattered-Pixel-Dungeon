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

        // 3. 通过纯模型受控方法推进到 Active 并分配动作，随后结束旧局。
        var model = _architecture.Context.GetModel<RunModel>()!;
        model.MarkActive(firstRunId, FloorId.Create(1, 0));
        var firstAction = model.AllocateAction(firstRunId);

        var endReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(firstRunId, endReq), "hero_died"));
        var endResult = Assert.Single(results, r => r.RequestId == endReq);
        Assert.Equal(RunRequestStatus.Accepted, endResult.Status);
        Assert.Equal(RunLifecycle.Ended, model.Lifecycle);

        // 4. 尝试用旧 RunId 恢复已结束的局必须被拒绝。
        var resurrectReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(resurrectReq, firstRunId, 10));
        var resurrectResult = Assert.Single(results, r => r.RequestId == resurrectReq);
        Assert.Equal(RunRequestStatus.Rejected, resurrectResult.Status);
        Assert.Equal(RunReasonCodes.StaleRun, resurrectResult.ReasonCode);
        Assert.False(resurrectResult.StateChanged);

        // 5. 重开必须分配全新 RunId。
        var restartReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(restartReq));
        var restartResult = Assert.Single(results, r => r.RequestId == restartReq);
        Assert.Equal(RunRequestStatus.Accepted, restartResult.Status);
        var secondRunId = restartResult.RunId!.Value;
        Assert.NotEqual(firstRunId, secondRunId);

        model.MarkActive(secondRunId, FloorId.Create(1, 0));
        var secondAction = model.AllocateAction(secondRunId);
        var revisionBeforeStale = model.StateRevision;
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

        Assert.Equal(secondRunId, model.CurrentRunId);
        Assert.Equal(RunLifecycle.Active, model.Lifecycle);
        Assert.Equal(revisionBeforeStale, model.StateRevision);
        Assert.Equal(secondAction, model.PendingActionId);
        Assert.Equal(changesBeforeStale, changes.Count);
    }

    [Fact]
    public async Task CT01_ResumeFromNoRun_RestoresSavedRunIdentityAndFloors()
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

        // 建立活动局并分配动作，验证 RequestId、StateRevision 与 ActionId 各自语义。
        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq));
        var runId = results.Single(r => r.RequestId == startReq).RunId!.Value;
        var model = _architecture.Context.GetModel<RunModel>()!;
        model.MarkActive(runId, FloorId.Create(1, 0));
        var action1 = model.AllocateAction(runId);

        // 快照请求仅关联 RequestId，不增加 StateRevision，不发 RunStateChangedEvent。
        var revBeforeQuery = model.StateRevision;
        var changesBeforeQuery = changes.Count;
        var snapReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(snapReq));
        Assert.Equal(revBeforeQuery, model.StateRevision);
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
        Assert.Equal(revBeforeQuery, model.StateRevision);

        // 合法 ActionId 完成仅结算一次并推进 StateRevision。
        var completeReq1 = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, completeReq1, action1)));
        var completeRes1 = results.Single(r => r.RequestId == completeReq1);
        Assert.Equal(RunRequestStatus.Accepted, completeRes1.Status);
        Assert.Equal(action1, completeRes1.ActionId);
        Assert.True(completeRes1.StateChanged);
        Assert.Equal(revBeforeQuery + 1, completeRes1.StateRevision);

        // 同一 ActionId 重复完成被拒绝（duplicate_completion），不再次推进版本或广播变更。
        var revAfterComplete = model.StateRevision;
        var changesAfterComplete = changes.Count;
        var dupCompleteReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, dupCompleteReq, action1)));
        var dupCompleteRes = results.Single(r => r.RequestId == dupCompleteReq);
        Assert.Equal(RunRequestStatus.Rejected, dupCompleteRes.Status);
        Assert.Equal(RunReasonCodes.DuplicateCompletion, dupCompleteRes.ReasonCode);
        Assert.False(dupCompleteRes.StateChanged);
        Assert.Equal(revAfterComplete, model.StateRevision);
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
    public async Task CT04_ConcurrentTopLevelRequestsSerialize_AndNestedCommandsDoNotDeadlock()
    {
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
        var nestedSnapReqA = RequestId.NewId();
        var nestedSnapReqB = RequestId.NewId();

        var cmdA = new TestNestedSerializedCommand(
            RunRequestContext.Create(runId, reqA),
            "A",
            FloorId.Create(2, 0),
            nestedSnapReqA,
            Record,
            onEntered: () => firstEntered.TrySetResult(),
            gateToAwait: releaseFirst.Task);

        var cmdB = new TestNestedSerializedCommand(
            RunRequestContext.Create(runId, reqB),
            "B",
            FloorId.Create(3, 0),
            nestedSnapReqB,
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
            "A:NestedReentrantSnapshot",
            "A:Exit",
            "B:Enter",
            "B:NestedQuery",
            "B:NestedAtomicWrite",
            "B:NestedReentrantSnapshot",
            "B:Exit"
        };
        Assert.Equal(expectedOrder, trace);
        Assert.Equal(FloorId.Create(3, 0), model.CurrentFloorId);
        Assert.Equal<FloorId>([FloorId.Create(1, 0), FloorId.Create(2, 0), FloorId.Create(3, 0)], model.CaptureVisitedFloors());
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
        var model = _architecture.Context.GetModel<RunModel>()!;
        var runId = model.CurrentRunId!.Value;
        model.MarkActive(runId, FloorId.Create(1, 0));
        var pendingAction = model.AllocateAction(runId);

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
        var faultResults = results.Where(r => r.RequestId == faultReq).ToList();
        var faultResult = Assert.Single(faultResults);
        Assert.Equal(RunRequestStatus.Faulted, faultResult.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, faultResult.ReasonCode);
        Assert.True(faultResult.StateChanged);
        Assert.Contains("apply_secondary_rule_step", faultResult.DiagnosticMessage, StringComparison.Ordinal);
        Assert.Contains("Simulated inner I/O error", faultResult.DiagnosticMessage, StringComparison.Ordinal);

        Assert.Equal(RunLifecycle.Faulted, model.Lifecycle);
        Assert.Equal(RunReasonCodes.PartialFailure, model.FaultReasonCode);
        Assert.Equal("apply_secondary_rule_step", model.FaultStage);
        Assert.Equal(RunLifecycle.Faulted, changes[^1].Snapshot.Lifecycle);

        // 故障局后续正常输入必须被拒绝（run_faulted）且不改变状态。
        var revWhileFaulted = model.StateRevision;
        var postFaultActionReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new CompleteRunActionCommand(
            RunActionRequestContext.Create(runId, postFaultActionReq, pendingAction)));
        var postFaultActionRes = Assert.Single(results, r => r.RequestId == postFaultActionReq);
        Assert.Equal(RunRequestStatus.Rejected, postFaultActionRes.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, postFaultActionRes.ReasonCode);
        Assert.False(postFaultActionRes.StateChanged);
        Assert.Equal(revWhileFaulted, model.StateRevision);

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
        Assert.Equal(RunLifecycle.Starting, model.Lifecycle);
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
        RequestId nestedSnapshotRequestId,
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

                    // 嵌套重入另一个同样经过 RunSessionSystem 串行门的命令，验证不会自锁。
                    scope.EnterStage("nested_reentrant_snapshot");
                    await this.SendCommandAsync(new RequestRunSnapshotCommand(nestedSnapshotRequestId)).ConfigureAwait(false);
                    recordStep($"{label}:NestedReentrantSnapshot");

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
