using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

public sealed class ActivateRunModelCommand(RunId runId, FloorId initialFloorId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public FloorId InitialFloorId { get; } = initialFloorId;
}

internal sealed class ActivateRunModelCommandHandler(RunModel model, ILogger<ActivateRunModelCommand> logger)
    : IRequestHandler<ActivateRunModelCommand, Unit>
{
    public ValueTask<Unit> Handle(ActivateRunModelCommand request, CancellationToken cancellationToken)
    {
        model.MarkActive(request.RunId, request.InitialFloorId);
        logger.LogDebug("Completed ActivateRunModelCommand. RunId={RunId}; FloorId={InitialFloorId}; AfterRevision={StateRevision}.",
            request.RunId, request.InitialFloorId, model.StateRevision);
        return ValueTask.FromResult(Unit.Value);
    }
}
