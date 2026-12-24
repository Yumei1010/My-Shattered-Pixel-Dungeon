using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

public sealed class RequestDungeonSnapshotCommand(RequestId requestId) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
}

internal sealed class RequestDungeonSnapshotCommandHandler(
    DungeonGameplaySystem system,
    ILogger<RequestDungeonSnapshotCommand> logger)
    : IRequestHandler<RequestDungeonSnapshotCommand, Unit>
{
    public async ValueTask<Unit> Handle(RequestDungeonSnapshotCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching RequestDungeonSnapshotCommand. RequestId={RequestId}.",
            request.RequestId);
        await system.RequestDungeonSnapshotAsync(request.RequestId).ConfigureAwait(false);
        return Unit.Value;
    }
}
