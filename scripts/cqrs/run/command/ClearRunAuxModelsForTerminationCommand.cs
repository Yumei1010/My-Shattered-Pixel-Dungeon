using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ClearRunAuxModelsForTerminationCommand(RunId runId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
}

internal sealed class ClearRunAuxModelsForTerminationCommandHandler(
    ActorModel actors,
    RandomModel randomModel,
    DungeonModel dungeonModel,
    ILogger<ClearRunAuxModelsForTerminationCommand> logger)
    : IRequestHandler<ClearRunAuxModelsForTerminationCommand, Unit>
{
    public ValueTask<Unit> Handle(ClearRunAuxModelsForTerminationCommand request, CancellationToken cancellationToken)
    {
        if (actors.BoundRunId == request.RunId)
            actors.ClearForFloor(request.RunId);

        randomModel.ClearForRunTermination(request.RunId);

        dungeonModel.ClearForRunTermination(request.RunId);

        logger.LogDebug("Completed ClearRunAuxModelsForTerminationCommand. RunId={RunId}.",
            request.RunId);
        return ValueTask.FromResult(Unit.Value);
    }
}
