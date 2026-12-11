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
    public void RunModelAndSimulationModel_ResumePreservesIdentityAndEnforcesActionOwnership()
    {
        var runModel = new RunModel();
        var simModel = new SimulationModel();
        var savedRunId = RunId.NewId();
        var floor1 = FloorId.Create(1, 0);
        var floor2 = FloorId.Create(2, 1);

        // visitedFloors 包含无效 FloorId 时不得产生半写入状态。
        Assert.Throws<ArgumentException>(() => runModel.BeginResumeRun(
            savedRunId,
            restoredRevision: 7,
            restoredFloorId: floor2,
            visitedFloors: [floor1, default(FloorId)]));
        Assert.Equal(RunLifecycle.NoRun, runModel.Lifecycle);
        Assert.Null(runModel.CurrentRunId);
        Assert.Equal(0, runModel.StateRevision);

        runModel.BeginResumeRun(
            savedRunId,
            restoredRevision: 7,
            restoredFloorId: floor2,
            visitedFloors: [floor1, floor2]);
        simModel.RestoreForRun(savedRunId, nextActionSequence: 5, nextRegistrationOrder: 3);

        Assert.Equal(savedRunId, runModel.CurrentRunId);
        Assert.Equal(RunLifecycle.Starting, runModel.Lifecycle);
        Assert.Equal(7, runModel.StateRevision);
        Assert.Equal(floor2, runModel.CurrentFloorId);
        Assert.Equal<FloorId>([floor1, floor2], runModel.CaptureVisitedFloors());

        Assert.Equal(savedRunId, simModel.BoundRunId);
        Assert.Equal(5, simModel.NextActionSequence);
        Assert.Equal(3, simModel.NextRegistrationOrder);

        runModel.MarkActive(savedRunId);
        var action = simModel.AllocateAction(savedRunId);
        Assert.Equal(ActionId.Create(5), action);
        Assert.Equal(action, simModel.PendingActionId);
        Assert.Equal(SimulationPhase.AwaitingPresentation, simModel.Phase);
        Assert.Throws<InvalidOperationException>(() => simModel.AllocateAction(savedRunId));
        Assert.Throws<InvalidOperationException>(() => simModel.AllocateAction(RunId.NewId()));

        simModel.CompleteAction(savedRunId, action);
        Assert.Null(simModel.PendingActionId);
        Assert.True(simModel.IsActionCompleted(action));
        Assert.Throws<InvalidOperationException>(() => simModel.CompleteAction(savedRunId, action));

        var secondAction = simModel.AllocateAction(savedRunId);
        Assert.Equal(ActionId.Create(6), secondAction);
    }

    [Fact]
    public void Rework_F4_CounterMaxAndAdjacentBoundaries_RejectOverflowBeforeAnyFieldMutation()
    {
        // 1. RunModel.StateRevision: long.MaxValue 与 long.MaxValue - 1 恢复均直接拒绝，不写任何字段
        //    （恢复进入 Starting 须同时保留激活与终态 Ended/Faulted 的版本余量）。
        foreach (var unresumableRevision in new[] { long.MaxValue, long.MaxValue - 1 })
        {
            var exhaustedRevModel = new RunModel();
            var runBad = RunId.NewId();
            Assert.Throws<ArgumentOutOfRangeException>(() => exhaustedRevModel.BeginResumeRun(runBad, unresumableRevision));
            Assert.Equal(RunLifecycle.NoRun, exhaustedRevModel.Lifecycle);
            Assert.Null(exhaustedRevModel.CurrentRunId);
            Assert.Equal(0, exhaustedRevModel.StateRevision);
        }

        // 2. RunModel.StateRevision: long.MaxValue - 2 允许恢复并激活到进行中上限 long.MaxValue - 1；
        //    到达进行中上限后任何普通写入均在写前抛 OverflowException，而终态 Ended / Faulted 仍可安全推进到 long.MaxValue。
        var adjacentEndModel = new RunModel();
        var runAdjEnd = RunId.NewId();
        var floor1 = FloorId.Create(1, 0);
        adjacentEndModel.BeginResumeRun(runAdjEnd, long.MaxValue - 2, floor1);
        adjacentEndModel.MarkActive(runAdjEnd);
        Assert.Equal(RunLifecycle.Active, adjacentEndModel.Lifecycle);
        Assert.Equal(long.MaxValue - 1, adjacentEndModel.StateRevision);

        Assert.Throws<OverflowException>(() => adjacentEndModel.RecordVisitedFloor(runAdjEnd, FloorId.Create(2, 0)));
        Assert.Equal(RunLifecycle.Active, adjacentEndModel.Lifecycle);
        Assert.Equal(floor1, adjacentEndModel.CurrentFloorId);
        Assert.Equal<FloorId>([floor1], adjacentEndModel.CaptureVisitedFloors());
        Assert.Equal(long.MaxValue - 1, adjacentEndModel.StateRevision);

        Assert.Throws<OverflowException>(() => adjacentEndModel.BeginFloorTransition(runAdjEnd, FloorId.Create(2, 0)));
        Assert.Equal(RunLifecycle.Active, adjacentEndModel.Lifecycle);
        Assert.Null(adjacentEndModel.PendingTargetFloorId);
        Assert.Equal(long.MaxValue - 1, adjacentEndModel.StateRevision);

        Assert.Throws<OverflowException>(() => adjacentEndModel.AdvanceRevision(runAdjEnd));
        Assert.Equal(long.MaxValue - 1, adjacentEndModel.StateRevision);

        adjacentEndModel.MarkEnded(runAdjEnd, "victory");
        Assert.Equal(RunLifecycle.Ended, adjacentEndModel.Lifecycle);
        Assert.Equal(long.MaxValue, adjacentEndModel.StateRevision);

        var adjacentFaultModel = new RunModel();
        var runAdjFault = RunId.NewId();
        adjacentFaultModel.BeginResumeRun(runAdjFault, long.MaxValue - 2, floor1);
        adjacentFaultModel.MarkActive(runAdjFault);
        adjacentFaultModel.MarkFaulted(runAdjFault, RunReasonCodes.PartialFailure, "commit_step", "Simulated fault at headroom");
        Assert.Equal(RunLifecycle.Faulted, adjacentFaultModel.Lifecycle);
        Assert.Equal(long.MaxValue, adjacentFaultModel.StateRevision);

        // 3. RunModel.StateRevision: long.MaxValue - 3 可激活（-2）、执行一次普通写入（-1）并仍保留终态转换（MaxValue）。
        var threeStepModel = new RunModel();
        var runThree = RunId.NewId();
        threeStepModel.BeginResumeRun(runThree, long.MaxValue - 3, floor1);
        threeStepModel.MarkActive(runThree);
        Assert.Equal(long.MaxValue - 2, threeStepModel.StateRevision);
        threeStepModel.RecordVisitedFloor(runThree, FloorId.Create(2, 0));
        Assert.Equal(long.MaxValue - 1, threeStepModel.StateRevision);
        Assert.Throws<OverflowException>(() => threeStepModel.RecordVisitedFloor(runThree, FloorId.Create(3, 0)));
        Assert.Equal(FloorId.Create(2, 0), threeStepModel.CurrentFloorId);
        threeStepModel.MarkFaulted(runThree, RunReasonCodes.PartialFailure, "overflow_after_write", "Exhausted after write");
        Assert.Equal(RunLifecycle.Faulted, threeStepModel.Lifecycle);
        Assert.Equal(long.MaxValue, threeStepModel.StateRevision);

        // 4. SimulationModel.NextActionSequence: long.MaxValue - 2 / -1 / Max 边界校验。
        var simModel = new SimulationModel();
        var simRun = RunId.NewId();
        simModel.RestoreForRun(simRun, nextActionSequence: long.MaxValue - 2, nextRegistrationOrder: long.MaxValue - 1);

        var a1 = simModel.AllocateAction(simRun);
        Assert.Equal(ActionId.Create(long.MaxValue - 2), a1);
        Assert.Equal(long.MaxValue - 1, simModel.NextActionSequence);
        simModel.CompleteAction(simRun, a1);

        var a2 = simModel.AllocateAction(simRun);
        Assert.Equal(ActionId.Create(long.MaxValue - 1), a2);
        Assert.Equal(long.MaxValue, simModel.NextActionSequence);
        simModel.CompleteAction(simRun, a2);

        // 耗尽后再次分配必须写前抛 OverflowException，不挂起 PendingActionId、不回绕负数。
        Assert.Throws<OverflowException>(() => simModel.AllocateAction(simRun));
        Assert.Null(simModel.PendingActionId);
        Assert.Equal(long.MaxValue, simModel.NextActionSequence);

        // 5. SimulationModel.NextRegistrationOrder: long.MaxValue - 1 -> long.MaxValue 后再分配抛溢出。
        var reg1 = simModel.AllocateRegistrationOrder(simRun);
        Assert.Equal(long.MaxValue - 1, reg1);
        Assert.Equal(long.MaxValue, simModel.NextRegistrationOrder);
        Assert.Throws<OverflowException>(() => simModel.AllocateRegistrationOrder(simRun));
        Assert.Equal(long.MaxValue, simModel.NextRegistrationOrder);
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
            Assert.NotNull(standalone.Context.GetModel<SimulationModel>());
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
            typeof(SimulationModel),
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
