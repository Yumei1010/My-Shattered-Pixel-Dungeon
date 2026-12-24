using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class SuspendRunCommand(RunRequestContext context) : IRequest<Unit>
{
    public RunRequestContext Context { get; } = context ?? throw new ArgumentNullException(nameof(context));
}

internal sealed class SuspendRunCommandHandler(RunSessionSystem session, ILogger<SuspendRunCommand> logger)
    : IRequestHandler<SuspendRunCommand, Unit>
{
    public async ValueTask<Unit> Handle(SuspendRunCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching SuspendRunCommand. RunId={RunId}; RequestId={RequestId}.",
            request.Context.RunId, request.Context.RequestId);
        await session.SuspendRunToMenuAsync(request.Context).ConfigureAwait(false);
        return Unit.Value;
    }
}
