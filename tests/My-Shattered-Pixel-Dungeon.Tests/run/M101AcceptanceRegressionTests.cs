using System.Text.Json;
using System.Text.Json.Serialization;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.run;

// Codex 独立验收用例：保留 88a88cd 的边界复现，执行者修订生产实现后应全部通过。
public sealed class M101AcceptanceRegressionTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    private void Evidence(string name, object value) => output.WriteLine(
        name + ": " + JsonSerializer.Serialize(value, new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() }
        }));

    [Fact]
    public async Task CT04_EventTriggeredNewRequestWaitsUntilEndResultAndKeepsItsRunIdentity()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var model = _architecture.Context.GetModel<RunModel>()!;
        var oldRun = model.CurrentRunId!.Value;
        model.MarkActive(oldRun, FloorId.Create(1, 0));
        var endRequest = RequestId.NewId();
        var restartRequest = RequestId.NewId();
        Task? restartTask = null;
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (e.RunId == oldRun && e.Snapshot.Lifecycle == RunLifecycle.Ended)
                restartTask = _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(restartRequest));
        });

        await _architecture.Context.SendCommandAsync(new EndRunCommand(
            RunRequestContext.Create(oldRun, endRequest), "hero_died"));
        Assert.NotNull(restartTask);
        await restartTask.WaitAsync(TimeSpan.FromSeconds(3));
        var endResult = Assert.Single(results, e => e.RequestId == endRequest);
        Evidence("event-reentrancy", new { OldRun = oldRun, NewRun = model.CurrentRunId, EndResult = endResult, Results = results });

        Assert.Equal(oldRun, endResult.RunId);
        Assert.True(results.FindIndex(e => e.RequestId == endRequest) < results.FindIndex(e => e.RequestId == restartRequest),
            "The next top-level request must not publish its result before the previous request completes.");
    }

    [Fact]
    public async Task CT05_InitializationExceptionAfterWriteDoesNotStrandStartingWithoutAResult()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        var thrownOnce = false;
        _architecture.Context.RegisterEvent<RunStateChangedEvent>(e =>
        {
            if (!thrownOnce && e.Snapshot.Lifecycle == RunLifecycle.Starting)
            {
                thrownOnce = true;
                throw new InvalidOperationException("Subscriber failed after initialization write", new IOException("Inner failure"));
            }
        });
        var request = RequestId.NewId();
        var exception = await Record.ExceptionAsync(() => _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(request)));
        var model = _architecture.Context.GetModel<RunModel>()!;
        Evidence("initialization-fault", new { Exception = exception?.ToString(), model.Lifecycle, model.StateRevision, model.FaultStage, Results = results });

        // 通知错误若被隔离，操作仍须交付一个结果；若导致操作中止，部分写入必须进入故障边界。
        if (exception is null)
        {
            var result = Assert.Single(results, e => e.RequestId == request);
            Assert.Equal(RunRequestStatus.Accepted, result.Status);
            return;
        }
        Assert.Equal(RunLifecycle.Faulted, model.Lifecycle);
        var faultResult = Assert.Single(results, e => e.RequestId == request);
        Assert.Equal(RunRequestStatus.Faulted, faultResult.Status);
    }

    [Fact]
    public async Task CT04_NestedSnapshotDoesNotPublishHalfCommittedState()
    {
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var model = _architecture.Context.GetModel<RunModel>()!;
        var runId = model.CurrentRunId!.Value;
        model.MarkActive(runId, FloorId.Create(1, 0));
        var results = new List<RunRequestResultEvent>();
        var snapshots = new List<RunSnapshotReadyEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        _architecture.Context.RegisterEvent<RunSnapshotReadyEvent>(snapshots.Add);
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;
        var nestedRequest = RequestId.NewId();
        var escapedDuringOperation = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(runId, RequestId.NewId()), "AcceptanceNestedThenFault", async scope =>
            {
                scope.EnterStage("write_primary_floor");
                model.RecordVisitedFloor(runId, FloorId.Create(2, 0));
                scope.MarkMutated();
                await _architecture.Context.SendCommandAsync(new RequestRunSnapshotCommand(nestedRequest));
                escapedDuringOperation = snapshots.Any(e => e.RequestId == nestedRequest);
                scope.EnterStage("write_secondary_failure");
                throw new InvalidOperationException("Outer operation fails after nested snapshot");
            }));

        Evidence("nested-publication", new { EscapedDuringOperation = escapedDuringOperation, Snapshots = snapshots, Results = results, FinalLifecycle = model.Lifecycle });
        Assert.False(escapedDuringOperation, "External snapshot escaped before the outer operation committed.");
    }

    [Fact]
    public void CT02_RestoredCountersRejectExhaustionBeforeMutationAndNeverWrapNegative()
    {
        var revisionRun = RunId.NewId();
        var revisionModel = new RunModel();
        var restoreRevisionError = Record.Exception(() => revisionModel.BeginResumeRun(revisionRun, long.MaxValue));
        var activationError = restoreRevisionError is null ? Record.Exception(() => revisionModel.MarkActive(revisionRun)) : null;

        var actionRun = RunId.NewId();
        var actionModel = new RunModel();
        var restoreActionError = Record.Exception(() => actionModel.BeginResumeRun(actionRun, 1, nextActionSequence: long.MaxValue));
        Exception? allocationError = null;
        if (restoreActionError is null)
        {
            actionModel.MarkActive(actionRun);
            allocationError = Record.Exception(() => actionModel.AllocateAction(actionRun));
        }
        Evidence("counter-overflow", new
        {
            RestoreRevisionError = restoreRevisionError?.Message, ActivationError = activationError?.Message, revisionModel.StateRevision,
            RestoreActionError = restoreActionError?.Message, AllocationError = allocationError?.Message, actionModel.NextActionSequence, actionModel.PendingActionId
        });

        Assert.True(revisionModel.StateRevision >= 0, "StateRevision must never wrap negative.");
        Assert.True(actionModel.NextActionSequence > 0, "NextActionSequence must never wrap negative.");
        if (restoreRevisionError is not null) Assert.Equal(RunLifecycle.NoRun, revisionModel.Lifecycle);
        if (activationError is not null) Assert.Equal(RunLifecycle.Starting, revisionModel.Lifecycle);
        if (restoreActionError is not null) Assert.Equal(RunLifecycle.NoRun, actionModel.Lifecycle);
        if (allocationError is not null) Assert.Null(actionModel.PendingActionId);
    }
}
