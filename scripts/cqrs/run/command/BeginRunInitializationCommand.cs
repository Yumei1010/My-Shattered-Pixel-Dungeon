using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class BeginRunInitializationCommand(
    RequestId requestId,
    CancellationToken cancellationToken = default,
    long? rawRunSeed = null) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public CancellationToken CancellationToken { get; } = cancellationToken;
    public long? RawRunSeed { get; } = rawRunSeed;
}

internal sealed class BeginRunInitializationCommandHandler(
    RunSessionSystem system,
    ILogger<BeginRunInitializationCommand> logger)
    : IRequestHandler<BeginRunInitializationCommand, Unit>
{
    public async ValueTask<Unit> Handle(BeginRunInitializationCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching BeginRunInitializationCommand. RequestId={RequestId}.",
            request.RequestId);
        await system.BeginRunInitializationAsync(request.RequestId, request.CancellationToken, request.RawRunSeed).ConfigureAwait(false);
        return Unit.Value;
    }
}
