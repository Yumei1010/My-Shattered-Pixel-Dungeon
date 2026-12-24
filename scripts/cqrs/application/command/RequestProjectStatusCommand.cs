using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.application;

namespace MyShatteredPixelDungeon.scripts.cqrs.application.command;

public sealed class RequestProjectStatusCommand(Guid requestId) : IRequest<Unit>
{
    public Guid RequestId { get; } = requestId;
}

internal sealed class RequestProjectStatusCommandHandler(
    ProjectStatusSystem system,
    ILogger<RequestProjectStatusCommand> logger)
    : IRequestHandler<RequestProjectStatusCommand, Unit>
{
    public async ValueTask<Unit> Handle(RequestProjectStatusCommand request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            throw new ArgumentException("A non-empty request ID is required.", "requestId");

        logger.LogDebug("Requesting project status. RequestId={RequestId:N}.",
            request.RequestId);
        await system.PublishAsync(request.RequestId).ConfigureAwait(false);
        logger.LogDebug("Published project status. RequestId={RequestId:N}.",
            request.RequestId);
        return Unit.Value;
    }
}
