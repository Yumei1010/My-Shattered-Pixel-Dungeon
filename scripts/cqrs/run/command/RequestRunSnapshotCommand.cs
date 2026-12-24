using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class RequestRunSnapshotCommand(
    RequestId requestId,
    CancellationToken cancellationToken = default) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public CancellationToken CancellationToken { get; } = cancellationToken;
}

internal sealed class RequestRunSnapshotCommandHandler(
    RunSessionSystem system,
    ILogger<RequestRunSnapshotCommand> logger)
    : IRequestHandler<RequestRunSnapshotCommand, Unit>
{
    public async ValueTask<Unit> Handle(RequestRunSnapshotCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching RequestRunSnapshotCommand. RequestId={RequestId}.",
            request.RequestId);
        await system.RequestSnapshotAsync(request.RequestId, request.CancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}
