using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class EndRunCommand(
    RunRequestContext context,
    string endReasonCode,
    CancellationToken cancellationToken = default) : IRequest<Unit>
{
    public RunRequestContext Context { get; } = context;
    public string EndReasonCode { get; } = endReasonCode;
    public CancellationToken CancellationToken { get; } = cancellationToken;
}

internal sealed class EndRunCommandHandler(RunSessionSystem system, ILogger<EndRunCommand> logger)
    : IRequestHandler<EndRunCommand, Unit>
{
    public async ValueTask<Unit> Handle(EndRunCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching EndRunCommand. RunId={RunId}; RequestId={RequestId}; EndReason={EndReasonCode}.",
            request.Context?.RunId, request.Context?.RequestId, request.EndReasonCode);
        await system.EndRunAsync(request.Context!, request.EndReasonCode, request.CancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}
