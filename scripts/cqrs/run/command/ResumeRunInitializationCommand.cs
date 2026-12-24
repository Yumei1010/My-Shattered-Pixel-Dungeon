using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ResumeRunInitializationCommand(
    RequestId requestId,
    RunId restoredRunId,
    long restoredRevision,
    FloorId? restoredFloorId = null,
    IReadOnlyList<FloorId>? visitedFloors = null,
    long nextActionSequence = 1,
    CancellationToken cancellationToken = default,
    RandomStackState? restoredRandomState = null) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public RunId RestoredRunId { get; } = restoredRunId;
    public long RestoredRevision { get; } = restoredRevision;
    public FloorId? RestoredFloorId { get; } = restoredFloorId;
    public IReadOnlyList<FloorId>? VisitedFloors { get; } = visitedFloors;
    public long NextActionSequence { get; } = nextActionSequence;
    public CancellationToken CancellationToken { get; } = cancellationToken;
    public RandomStackState? RestoredRandomState { get; } = restoredRandomState;
}

internal sealed class ResumeRunInitializationCommandHandler(
    RunSessionSystem system,
    ILogger<ResumeRunInitializationCommand> logger)
    : IRequestHandler<ResumeRunInitializationCommand, Unit>
{
    public async ValueTask<Unit> Handle(ResumeRunInitializationCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching ResumeRunInitializationCommand. RequestId={RequestId}; RestoredRunId={RestoredRunId}.",
            request.RequestId, request.RestoredRunId);
        await system.ResumeRunInitializationAsync(
            request.RequestId,
            request.RestoredRunId,
            request.RestoredRevision,
            request.RestoredFloorId,
            request.VisitedFloors,
            request.NextActionSequence,
            request.CancellationToken,
            request.RestoredRandomState).ConfigureAwait(false);
        return Unit.Value;
    }
}
