using GFramework.Core.Command;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.run;

namespace MyShatteredPixelDungeon.Tests.random;

public sealed class RandomSessionIntegrationTests : IAsyncLifetime
{
    private readonly RunTestArchitecture _architecture = RunTestArchitecture.CreateWithProductionModule();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    [Fact]
    public async Task M102B_RandomModelBindsToRunSavesAtSafepointResumesAndIsolatesCosmeticNoise()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);

        var startReq = RequestId.NewId();
        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(startReq, rawRunSeed: 20250101L));
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var randomModel = _architecture.Context.GetModel<RandomModel>()!;
        var runId = runModel.CurrentRunId!.Value;
        runModel.MarkActive(runId, FloorId.Create(1, 0));

        Assert.Equal(runId, randomModel.BoundRunId);
        Assert.Equal(20250101L, randomModel.RootSeed);

        // 消费若干规则随机后抓取安全点快照，同时穿插非规则音画随机不得影响规则状态。
        var cosmetic = new CosmeticRandomProvider(99);
        _ = cosmetic.NextFloat();
        _ = cosmetic.NextRange(0.8f, 1.2f);
        _ = randomModel.NextInt(runId, 100);
        _ = randomModel.NextLong(runId);
        var savedStack = randomModel.CaptureForSave(runId);
        var savedJson = RandomStateCodec.Serialize(savedStack);

        var expectedNext1 = randomModel.NextLong(runId);
        _ = cosmetic.NextInt(100);
        var expectedNext2 = randomModel.NextInt(runId, 1073741825);
        Assert.Equal(1, randomModel.Depth);

        // 结束当前局后，随机模型应释放当前局绑定；用全新 RunId 恢复安全点快照继续产生完全相同序列。
        await _architecture.Context.SendCommandAsync(new EndRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "saved_and_quit"));
        Assert.False(randomModel.HasContext);

        var resumedRunId = RunId.NewId();
        var resumeReq = RequestId.NewId();
        var deserialized = RandomStateCodec.Deserialize(savedJson);
        await _architecture.Context.SendCommandAsync(new ResumeRunInitializationCommand(
            resumeReq,
            resumedRunId,
            restoredRevision: 5,
            restoredFloorId: FloorId.Create(1, 0),
            restoredRandomState: deserialized));

        Assert.Equal(RunRequestStatus.Accepted, Assert.Single(results, r => r.RequestId == resumeReq).Status);
        Assert.Equal(expectedNext1, randomModel.NextLong(resumedRunId));
        Assert.Equal(expectedNext2, randomModel.NextInt(resumedRunId, 1073741825));
    }

    [Fact]
    public async Task M102B_RandomWriteInsideFailingAtomicCommandIsObservedAndFaultsRun()
    {
        var results = new List<RunRequestResultEvent>();
        _architecture.Context.RegisterEvent<RunRequestResultEvent>(results.Add);

        await _architecture.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 777L));
        var runModel = _architecture.Context.GetModel<RunModel>()!;
        var simModel = _architecture.Context.GetModel<SimulationModel>()!;
        var randomModel = _architecture.Context.GetModel<RandomModel>()!;
        var system = _architecture.Context.GetSystem<RunSessionSystem>()!;
        var runId = runModel.CurrentRunId!.Value;
        runModel.MarkActive(runId, FloorId.Create(1, 0));

        var req = RequestId.NewId();
        await Assert.ThrowsAsync<InvalidOperationException>(() => system.ExecuteSerializedOperationAsync(
            RunRequestContext.Create(runId, req),
            "RandomPartialWriteThenThrow",
            async scope =>
            {
                scope.EnterStage("consume_random_then_fail");
                await _architecture.Context.SendCommandAsync(new DrawRandomThenFailCommand(runId));
                scope.MarkMutated();
                return RunOperationOutcome.Accepted(stateChanged: true);
            }));

        Assert.Equal(RunLifecycle.Faulted, runModel.Lifecycle);
        Assert.Equal(SimulationPhase.Faulted, simModel.Phase);
        Assert.False(randomModel.HasContext);
        var result = Assert.Single(results, r => r.RequestId == req);
        Assert.Equal(RunRequestStatus.Faulted, result.Status);
        Assert.Equal(RunReasonCodes.PartialFailure, result.ReasonCode);
        Assert.True(result.StateChanged);
    }

    private sealed class DrawRandomThenFailCommand(RunId runId) : AbstractAsyncCommand
    {
        protected override Task OnExecuteAsync()
        {
            var randomModel = this.GetModel<RandomModel>()!;
            _ = randomModel.NextInt(runId, 100);
            throw new InvalidOperationException("Failed after consuming rule random.", new IOException("Inner step failure"));
        }
    }
}
