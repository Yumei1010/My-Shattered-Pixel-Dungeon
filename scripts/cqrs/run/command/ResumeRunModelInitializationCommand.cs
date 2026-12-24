using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ResumeRunModelInitializationCommand(
    RunId restoredRunId,
    long restoredRevision,
    FloorId? restoredFloorId = null,
    IReadOnlyList<FloorId>? visitedFloors = null) : IRequest<Unit>
{
    public RunId RestoredRunId { get; } = restoredRunId;
    public long RestoredRevision { get; } = restoredRevision;
    public FloorId? RestoredFloorId { get; } = restoredFloorId;
    public IReadOnlyList<FloorId>? VisitedFloors { get; } = visitedFloors;
}

internal sealed class ResumeRunModelInitializationCommandHandler(
    RunModel model,
    ILogger<ResumeRunModelInitializationCommand> logger)
    : IRequestHandler<ResumeRunModelInitializationCommand, Unit>
{
    public ValueTask<Unit> Handle(ResumeRunModelInitializationCommand request, CancellationToken cancellationToken)
    {
        var beforeRevision = model.StateRevision;
        logger.LogDebug("Executing ResumeRunModelInitializationCommand. RunId={RestoredRunId}; BeforeRevision={BeforeRevision}.",
            request.RestoredRunId, beforeRevision);
        model.BeginResumeRun(request.RestoredRunId, request.RestoredRevision, request.RestoredFloorId, request.VisitedFloors);
        logger.LogDebug("Completed ResumeRunModelInitializationCommand. RunId={RestoredRunId}; AfterRevision={StateRevision}; Lifecycle={Lifecycle}.",
            request.RestoredRunId, model.StateRevision, model.Lifecycle);
        return ValueTask.FromResult(Unit.Value);
    }
}
