using System.Text.Json;
using System.Text.Json.Serialization;
using GFramework.Core.Command;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.run;

// Codex R1 复验：覆盖新增模拟状态以及版本耗尽时的部分写入故障。
public sealed class M101R1AcceptanceRegressionTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();
    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    private void Evidence(string name, object value) => output.WriteLine(name + ": " + JsonSerializer.Serialize(value,
        new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } }));

    [Fact]
    public async Task CT05_RegistrationWriteInsideFailingAtomicCommandIsObservedAndFaultsRun()
    {
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId()));
        var run = _architecture.Context.GetModel<RunModel>()!;
        var simulation = _architecture.Context.GetModel<SimulationModel>()!;
        var runId = run.CurrentRunId!.Value;
        run.MarkActive(runId, FloorId.Create(1, 0));
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        var request = RequestId.NewId();
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;

        await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(runId, request), "AcceptanceRegistrationPartialFailure", async scope =>
            {
                scope.EnterStage("allocate_registration_then_fail");
                await _architecture.Context.SendCommandAsync(new PartiallyFailingSimulationCommand(runId, allocateAction: false));
                scope.MarkMutated(); // 原子命令在写入后抛错，调用者无法执行到这一步。
                return RunOperationOutcome.Accepted();
            }));

        var result = Assert.Single(results, e => e.RequestId == request);
        Evidence("registration-partial-failure", new { run.Lifecycle, run.FaultStage, simulation.Phase, simulation.NextRegistrationOrder, Result = result });
        Assert.Equal(RunLifecycle.Faulted, run.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simulation.Phase);
        Assert.True(result.StateChanged);
        Assert.Equal(RunReasonCodes.PartialFailure, result.ReasonCode);
    }

    [Fact]
    public async Task CT05_ExhaustedRevisionCannotLeavePartiallyMutatedRunAcceptingRequests()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
        var run = _architecture.Context.GetModel<RunModel>()!;
        var simulation = _architecture.Context.GetModel<SimulationModel>()!;
        var runId = RunId.NewId();
        var restoreRequest = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            restoreRequest, runId, long.MaxValue - 1, FloorId.Create(1, 0)));

        var restoreResult = Assert.Single(results, e => e.RequestId == restoreRequest);
        // 耗尽策略可以提前拒绝恢复，但拒绝必须无写入。
        if (restoreResult.Status == RunRequestStatus.Rejected)
        {
            Assert.False(restoreResult.StateChanged);
            Assert.Equal(RunLifecycle.NoRun, run.Lifecycle);
            return;
        }
        Assert.Equal(RunRequestStatus.Accepted, restoreResult.Status);
        var activateError = Record.Exception(() => run.MarkActive(runId));
        if (activateError is not null)
        {
            Assert.IsType<OverflowException>(activateError);
            Assert.Equal(RunLifecycle.Starting, run.Lifecycle);
            Assert.Equal(long.MaxValue - 1, run.StateRevision);
            return;
        }

        var request = RequestId.NewId();
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;
        var enteredBody = false;
        var error = await Record.ExceptionAsync(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(runId, request), "AcceptanceExhaustedRevisionFailure", async scope =>
            {
                enteredBody = true;
                scope.EnterStage("allocate_action_then_fail_at_revision_limit");
                await _architecture.Context.SendCommandAsync(new PartiallyFailingSimulationCommand(runId, allocateAction: true));
                scope.MarkMutated();
                return RunOperationOutcome.Accepted();
            }));
        var failedResult = Assert.Single(results, e => e.RequestId == request);
        if (!enteredBody)
        {
            Assert.Null(error);
            Assert.Equal(RunRequestStatus.Rejected, failedResult.Status);
            Assert.False(failedResult.StateChanged);
            Assert.Null(simulation.PendingActionId);
            return;
        }
        Assert.IsType<InvalidOperationException>(error);

        var followingRequest = RequestId.NewId();
        await system.ExecuteSerializedOperationAsync(RunRequestContext.Create(runId, followingRequest),
            "AcceptanceRequestAfterPartialFailure", _ => Task.FromResult(RunOperationOutcome.Accepted(stateChanged: false)));
        var followingResult = Assert.Single(results, e => e.RequestId == followingRequest);
        Evidence("exhausted-revision-partial-failure", new
        {
            run.Lifecycle, run.StateRevision, run.FaultStage, simulation.Phase, simulation.PendingActionId,
            FailedResult = failedResult, FollowingResult = followingResult
        });
        Assert.Equal(RunLifecycle.Faulted, run.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simulation.Phase);
        Assert.Null(simulation.PendingActionId);
        Assert.Equal(RunRequestStatus.Rejected, followingResult.Status);
        Assert.Equal(RunReasonCodes.RunFaulted, followingResult.ReasonCode);
    }

    private sealed class PartiallyFailingSimulationCommand(RunId runId, bool allocateAction) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var simulation = this.GetModel<SimulationModel>()!;
            if (allocateAction) simulation.AllocateAction(runId);
            else simulation.AllocateRegistrationOrder(runId);
            throw new InvalidOperationException("Atomic simulation step failed after its first write.", new IOException("Secondary step failed."));
        }
    }
}
