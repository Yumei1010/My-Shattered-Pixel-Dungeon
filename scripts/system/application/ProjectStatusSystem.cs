using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.application.events;
using MyShatteredPixelDungeon.scripts.cqrs.application.query;

namespace MyShatteredPixelDungeon.scripts.system.application;

public sealed class ProjectStatusSystem(ICqrsRuntime cqrs, IEventBus events)
{
    public async Task PublishAsync(Guid requestId)
    {
        var snapshot = await cqrs.SendAsync(new GetProjectStatusQuery()).ConfigureAwait(false);
        events.Publish(new ProjectStatusReadyEvent { RequestId = requestId, Snapshot = snapshot });
    }
}
