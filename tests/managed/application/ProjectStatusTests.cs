using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.application.command;
using MyShatteredPixelDungeon.scripts.cqrs.application.events;
using MyShatteredPixelDungeon.scripts.cqrs.application.query;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MyShatteredPixelDungeon.Tests.application;

public sealed class ProjectStatusTests : IAsyncLifetime
{
    private readonly ApplicationTestArchitecture _architecture = ApplicationTestArchitecture.Create();

    public Task InitializeAsync() => _architecture.InitializeAsync();
    public Task DisposeAsync() => _architecture.DestroyAsync().AsTask();

    [Fact]
    public async Task Request_PublishesCorrelatedSnapshotThroughProductionCqrs()
    {
        var requestId = Guid.NewGuid();
        ProjectStatusReadyEvent? received = null;
        _architecture.Context.RegisterEvent<ProjectStatusReadyEvent>(message => received = message);

        await _architecture.Context.SendCommandAsync(new RequestProjectStatusCommand(requestId));

        Assert.NotNull(received);
        Assert.Equal(requestId, received.RequestId);
        Assert.Equal("M0", received.Snapshot.Milestone);
        Assert.Equal("M1", received.Snapshot.NextMilestone);
        Assert.False(received.Snapshot.GameplayAvailable);
    }

    [Fact]
    public async Task Query_DoesNotBroadcastAViewUpdate()
    {
        var notifications = 0;
        _architecture.Context.RegisterEvent<ProjectStatusReadyEvent>(_ => notifications++);

        var first = await _architecture.Context.SendQueryAsync(new GetProjectStatusQuery());
        var second = await _architecture.Context.SendQueryAsync(new GetProjectStatusQuery());

        Assert.Equal(first, second);
        Assert.NotSame(first, second);
        Assert.Equal(0, notifications);
    }

    [Fact]
    public async Task SeparateRequests_RetainTheirOwnIdentity()
    {
        var ids = new List<Guid>();
        _architecture.Context.RegisterEvent<ProjectStatusReadyEvent>(message => ids.Add(message.RequestId));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        await _architecture.Context.SendCommandAsync(new RequestProjectStatusCommand(first));
        await _architecture.Context.SendCommandAsync(new RequestProjectStatusCommand(second));

        Assert.Equal(new[] { first, second }, ids);
    }

    [Fact]
    public async Task InvalidRequest_DoesNotPublishSuccess()
    {
        var notifications = 0;
        _architecture.Context.RegisterEvent<ProjectStatusReadyEvent>(_ => notifications++);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _architecture.Context.SendCommandAsync(new RequestProjectStatusCommand(Guid.Empty)));

        Assert.Equal(0, notifications);
    }
}
