using GFramework.Core.Extensions;
using GFramework.Core.Systems;
using MyShatteredPixelDungeon.scripts.cqrs.application.events;
using MyShatteredPixelDungeon.scripts.cqrs.application.query;

namespace MyShatteredPixelDungeon.scripts.system.application;

public sealed class ProjectStatusSystem : AbstractSystem
{
    protected override void OnInit()
    {
    }

    public async Task PublishAsync(Guid requestId)
    {
        var snapshot = await this.SendQueryAsync(new GetProjectStatusQuery()).ConfigureAwait(false);
        this.SendEvent(new ProjectStatusReadyEvent { RequestId = requestId, Snapshot = snapshot });
    }
}
