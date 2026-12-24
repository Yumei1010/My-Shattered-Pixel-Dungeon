using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class RestoreRandomModelForRunCommand(RunId runId, RandomStackState savedState) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public RandomStackState SavedState { get; } = savedState;
}

internal sealed class RestoreRandomModelForRunCommandHandler(
    RandomModel randomModel,
    ILogger<RestoreRandomModelForRunCommand> logger)
    : IRequestHandler<RestoreRandomModelForRunCommand, Unit>
{
    public ValueTask<Unit> Handle(RestoreRandomModelForRunCommand request, CancellationToken cancellationToken)
    {
        randomModel.RestoreForRun(request.RunId, request.SavedState);
        logger.LogDebug("Completed RestoreRandomModelForRunCommand. RunId={RunId}; RootSeed={RootSeed}.",
            request.RunId, randomModel.RootSeed);
        return ValueTask.FromResult(Unit.Value);
    }
}
