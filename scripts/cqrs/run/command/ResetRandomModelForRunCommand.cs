using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ResetRandomModelForRunCommand(RunId runId, long rawRunSeed) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public long RawRunSeed { get; } = rawRunSeed;
}

internal sealed class ResetRandomModelForRunCommandHandler(
    RandomModel randomModel,
    ILogger<ResetRandomModelForRunCommand> logger)
    : IRequestHandler<ResetRandomModelForRunCommand, Unit>
{
    public ValueTask<Unit> Handle(ResetRandomModelForRunCommand request, CancellationToken cancellationToken)
    {
        randomModel.ResetForNewRun(request.RunId, request.RawRunSeed);
        logger.LogDebug("Completed ResetRandomModelForRunCommand. RunId={RunId}; RootSeed={RawRunSeed}.",
            request.RunId, request.RawRunSeed);
        return ValueTask.FromResult(Unit.Value);
    }
}
