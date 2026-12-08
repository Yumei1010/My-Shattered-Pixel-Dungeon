using MyShatteredPixelDungeon.scripts.cqrs.application.query.result;

namespace MyShatteredPixelDungeon.scripts.cqrs.application.events;

public sealed class ProjectStatusReadyEvent
{
    public required Guid RequestId { get; init; }
    public required ProjectStatusSnapshot Snapshot { get; init; }
}
