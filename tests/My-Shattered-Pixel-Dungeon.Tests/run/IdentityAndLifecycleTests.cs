using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.Tests.run;

public sealed class IdentityAndLifecycleTests
{
    [Fact]
    public void IdentityDefaults_AreInvalidAndRejectedByFactories()
    {
        Assert.False(default(RunId).IsValid);
        Assert.False(default(RequestId).IsValid);
        Assert.False(default(ActorId).IsValid);
        Assert.False(default(ActionId).IsValid);
        Assert.False(default(FloorId).IsValid);

        Assert.Throws<ArgumentException>(() => RunId.Create(Guid.Empty));
        Assert.Throws<ArgumentException>(() => RequestId.Create(Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActorId.Create(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActorId.Create(-3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionId.Create(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActionId.Create(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorId.Create(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorId.Create(1, -1));

        var floorMain = FloorId.Create(1, 0);
        var floorBranch = FloorId.Create(1, 1);
        Assert.True(floorMain.IsValid);
        Assert.True(floorBranch.IsValid);
        Assert.NotEqual(floorMain, floorBranch);
        Assert.True(floorMain.CompareTo(floorBranch) < 0);

        Assert.Throws<ArgumentException>(() => RunRequestContext.Create(default, RequestId.NewId()));
        Assert.Throws<ArgumentException>(() => RunRequestContext.Create(RunId.NewId(), default));
        Assert.Throws<ArgumentException>(() => RunActionRequestContext.Create(RunId.NewId(), RequestId.NewId(), default));
    }

    [Fact]
    public void RunModel_AllowsControlledLifecycleTransitionsAndTracksRevision()
    {
        var model = new RunModel();
        Assert.False(model.HasRun);
        Assert.Equal(RunLifecycle.NoRun, model.Lifecycle);
        Assert.Null(model.CurrentRunId);
        Assert.Null(model.CurrentFloorId);
        Assert.Equal(0, model.StateRevision);

        var runId = RunId.NewId();
        model.BeginNewRun(runId);
        Assert.True(model.HasRun);
        Assert.Equal(runId, model.CurrentRunId);
        Assert.Equal(RunLifecycle.Starting, model.Lifecycle);
        Assert.Null(model.CurrentFloorId);
        Assert.Equal(1, model.StateRevision);

        var floor1 = FloorId.Create(1, 0);
        model.MarkActive(runId, floor1);
        Assert.Equal(RunLifecycle.Active, model.Lifecycle);
        Assert.Equal(floor1, model.CurrentFloorId);
        Assert.Equal<FloorId>([floor1], model.CaptureVisitedFloors());
        Assert.Equal(2, model.StateRevision);

        var floor2 = FloorId.Create(2, 0);
        model.BeginFloorTransition(runId, floor2);
        Assert.Equal(RunLifecycle.Transitioning, model.Lifecycle);
        Assert.Equal(floor2, model.PendingTargetFloorId);
        Assert.Equal(3, model.StateRevision);

        // 到达目标与待切换目标不一致时必须拒绝。
        Assert.Throws<InvalidOperationException>(() => model.CompleteFloorTransition(runId, FloorId.Create(3, 0)));
        Assert.Equal(RunLifecycle.Transitioning, model.Lifecycle);
        Assert.Equal(3, model.StateRevision);

        model.CompleteFloorTransition(runId, floor2);
        Assert.Equal(RunLifecycle.Active, model.Lifecycle);
        Assert.Equal(floor2, model.CurrentFloorId);
        Assert.Null(model.PendingTargetFloorId);
        Assert.Equal<FloorId>([floor1, floor2], model.CaptureVisitedFloors());
        Assert.Equal(4, model.StateRevision);

        model.MarkEnded(runId, "hero_died");
        Assert.Equal(RunLifecycle.Ended, model.Lifecycle);
        Assert.Equal("hero_died", model.EndReasonCode);
        Assert.True(model.IsClosedRun(runId));
        Assert.Equal(5, model.StateRevision);
    }

    [Fact]
    public void RunModel_RejectsEndedOrFaultedReactivationWithOldRunId_AndAllowsRestartWithNewRunId()
    {
        var model = new RunModel();
        var endedRunId = RunId.NewId();
        model.BeginNewRun(endedRunId);
        model.MarkActive(endedRunId);
        Assert.Null(model.CurrentFloorId);
        model.MarkEnded(endedRunId, "abandoned");

        Assert.Throws<InvalidOperationException>(() => model.MarkActive(endedRunId));
        Assert.Throws<InvalidOperationException>(() => model.BeginNewRun(endedRunId));
        Assert.Throws<InvalidOperationException>(() => model.BeginResumeRun(endedRunId, 10));

        var faultedRunId = RunId.NewId();
        model.BeginNewRun(faultedRunId);
        model.MarkActive(faultedRunId, FloorId.Create(1, 0));
        model.MarkFaulted(faultedRunId, RunReasonCodes.PartialFailure, "commit_step", "Simulated fault");

        Assert.Equal(RunLifecycle.Faulted, model.Lifecycle);
        Assert.Equal(RunReasonCodes.PartialFailure, model.FaultReasonCode);
        Assert.Equal("commit_step", model.FaultStage);
        Assert.Throws<InvalidOperationException>(() => model.MarkActive(faultedRunId));
        Assert.Throws<InvalidOperationException>(() => model.BeginNewRun(faultedRunId));
        Assert.Throws<InvalidOperationException>(() => model.BeginResumeRun(faultedRunId, 20));
        Assert.Throws<InvalidOperationException>(() => model.MarkEnded(faultedRunId, "retry"));

        var freshRunId = RunId.NewId();
        model.BeginNewRun(freshRunId);
        Assert.Equal(freshRunId, model.CurrentRunId);
        Assert.Equal(RunLifecycle.Starting, model.Lifecycle);
        Assert.Equal(1, model.StateRevision);
        Assert.Null(model.CurrentFloorId);
        Assert.Null(model.FaultReasonCode);
        Assert.Empty(model.CaptureVisitedFloors());
    }

    [Fact]
    public void RunModel_ResumePreservesIdentityAndRejectsInvalidInputsAtomically()
    {
        var model = new RunModel();
        var savedRunId = RunId.NewId();
        var floor1 = FloorId.Create(1, 0);
        var floor2 = FloorId.Create(2, 1);

        // visitedFloors 包含无效 FloorId 时不得产生半写入状态。
        Assert.Throws<ArgumentException>(() => model.BeginResumeRun(
            savedRunId,
            restoredRevision: 7,
            restoredFloorId: floor2,
            visitedFloors: [floor1, default(FloorId)],
            nextActionSequence: 5));
        Assert.Equal(RunLifecycle.NoRun, model.Lifecycle);
        Assert.Null(model.CurrentRunId);
        Assert.Equal(0, model.StateRevision);

        model.BeginResumeRun(
            savedRunId,
            restoredRevision: 7,
            restoredFloorId: floor2,
            visitedFloors: [floor1, floor2],
            nextActionSequence: 5);

        Assert.Equal(savedRunId, model.CurrentRunId);
        Assert.Equal(RunLifecycle.Starting, model.Lifecycle);
        Assert.Equal(7, model.StateRevision);
        Assert.Equal(floor2, model.CurrentFloorId);
        Assert.Equal<FloorId>([floor1, floor2], model.CaptureVisitedFloors());
        Assert.Equal(5, model.NextActionSequence);

        model.MarkActive(savedRunId);
        var action = model.AllocateAction(savedRunId);
        Assert.Equal(ActionId.Create(5), action);
        Assert.Equal(action, model.PendingActionId);
        Assert.Throws<InvalidOperationException>(() => model.AllocateAction(savedRunId));
        Assert.Throws<InvalidOperationException>(() => model.BeginFloorTransition(savedRunId, FloorId.Create(3, 0)));

        model.CompleteAction(savedRunId, action);
        Assert.Null(model.PendingActionId);
        Assert.True(model.IsActionCompleted(action));
        Assert.Throws<InvalidOperationException>(() => model.CompleteAction(savedRunId, action));

        var secondAction = model.AllocateAction(savedRunId);
        Assert.Equal(ActionId.Create(6), secondAction);
    }

    [Fact]
    public void RunModel_RejectsIllegalTransitionsFromNoRunAndStarting()
    {
        var model = new RunModel();
        var runId = RunId.NewId();

        Assert.Throws<InvalidOperationException>(() => model.MarkActive(runId));
        Assert.Throws<InvalidOperationException>(() => model.BeginFloorTransition(runId, FloorId.Create(1, 0)));
        Assert.Throws<InvalidOperationException>(() => model.CompleteFloorTransition(runId, FloorId.Create(1, 0)));
        Assert.Throws<InvalidOperationException>(() => model.MarkEnded(runId, "none"));
        Assert.Throws<InvalidOperationException>(() => model.MarkFaulted(runId, "err", "stage", "msg"));

        model.BeginNewRun(runId);
        Assert.Throws<InvalidOperationException>(() => model.BeginNewRun(RunId.NewId()));
        Assert.Throws<InvalidOperationException>(() => model.BeginFloorTransition(runId, FloorId.Create(1, 0)));
        Assert.Throws<InvalidOperationException>(() => model.AllocateAction(runId));

        // Starting 状态允许受控结束或进入故障。
        model.MarkEnded(runId, "cancelled_during_start");
        Assert.Equal(RunLifecycle.Ended, model.Lifecycle);
    }

    [Fact]
    public async Task RunModule_InstallsStandaloneWithoutApplicationModuleDependency()
    {
        var standalone = RunTestArchitecture.CreateWithRunModuleOnly();
        await standalone.InitializeAsync();
        try
        {
            var result = await standalone.Context.SendQueryAsync(new MyShatteredPixelDungeon.scripts.cqrs.run.query.GetRunSnapshotQuery());
            Assert.False(result.HasRun);
            Assert.Equal(RunLifecycle.NoRun, result.Lifecycle);
        }
        finally
        {
            await standalone.DestroyAsync();
        }
    }

    [Fact]
    public void SharedContractTypes_AreGodotFree()
    {
        var contractTypes = new[]
        {
            typeof(RunId),
            typeof(RunLifecycle),
            typeof(RunModel),
            typeof(ActorId),
            typeof(ActionId),
            typeof(SimulationPhase),
            typeof(FloorId),
            typeof(RequestId),
            typeof(RunRequestContext),
            typeof(RunActionRequestContext),
            typeof(RunRequestStatus),
            typeof(MyShatteredPixelDungeon.scripts.cqrs.run.query.result.RunSnapshotHeader),
            typeof(MyShatteredPixelDungeon.scripts.cqrs.run.query.result.RunSnapshotQueryResult),
            typeof(MyShatteredPixelDungeon.scripts.cqrs.run.events.RunRequestResultEvent),
            typeof(MyShatteredPixelDungeon.scripts.cqrs.run.events.RunStateChangedEvent),
            typeof(MyShatteredPixelDungeon.scripts.cqrs.run.events.RunSnapshotReadyEvent),
            typeof(MyShatteredPixelDungeon.scripts.system.run.RunOperationGate),
            typeof(MyShatteredPixelDungeon.scripts.system.run.RunSessionSystem),
            typeof(MyShatteredPixelDungeon.scripts.module.RunModule)
        };

        foreach (var type in contractTypes)
        {
            Assert.DoesNotContain(
                type.GetProperties(),
                p => p.PropertyType.Namespace?.StartsWith("Godot", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(
                type.GetFields(),
                f => f.FieldType.Namespace?.StartsWith("Godot", StringComparison.Ordinal) == true);
        }
    }
}
