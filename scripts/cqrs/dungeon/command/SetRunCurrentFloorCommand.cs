using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

public sealed class SetRunCurrentFloorCommand(RunId runId, FloorId floorId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public FloorId FloorId { get; } = floorId;
}

internal sealed class SetRunCurrentFloorCommandHandler(RunModel model, ILogger<SetRunCurrentFloorCommand> logger)
    : IRequestHandler<SetRunCurrentFloorCommand, Unit>
{
    public ValueTask<Unit> Handle(SetRunCurrentFloorCommand request, CancellationToken cancellationToken)
    {
        model.RecordVisitedFloor(request.RunId, request.FloorId);
        logger.LogDebug("Completed SetRunCurrentFloorCommand. RunId={RunId}; FloorId={FloorId}; AfterRevision={StateRevision}.",
            request.RunId, request.FloorId, model.StateRevision);
        return ValueTask.FromResult(Unit.Value);
    }
}
