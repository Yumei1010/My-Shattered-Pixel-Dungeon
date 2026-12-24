using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class CompleteRunActionCommand(
    RunActionRequestContext context,
    CancellationToken cancellationToken = default) : IRequest<Unit>
{
    public RunActionRequestContext Context { get; } = context;
    public CancellationToken CancellationToken { get; } = cancellationToken;
}

internal sealed class CompleteRunActionCommandHandler(
    RunSessionSystem system,
    ILogger<CompleteRunActionCommand> logger)
    : IRequestHandler<CompleteRunActionCommand, Unit>
{
    public async ValueTask<Unit> Handle(CompleteRunActionCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching CompleteRunActionCommand. RunId={RunId}; RequestId={RequestId}; ActionId={ActionId}.",
            request.Context?.RunId, request.Context?.RequestId, request.Context?.ActionId);
        await system.CompleteActionAsync(request.Context!, request.CancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}
