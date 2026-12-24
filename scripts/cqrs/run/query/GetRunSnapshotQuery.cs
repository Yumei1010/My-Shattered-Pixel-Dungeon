using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.query;

public sealed class GetRunSnapshotQuery : IRequest<RunSnapshotQueryResult>;

internal sealed class GetRunSnapshotQueryHandler(
    RunModel model,
    RandomModel random,
    ILogger<GetRunSnapshotQuery> logger)
    : IRequestHandler<GetRunSnapshotQuery, RunSnapshotQueryResult>
{
    public ValueTask<RunSnapshotQueryResult> Handle(GetRunSnapshotQuery request, CancellationToken cancellationToken)
    {
        if (!model.HasRun || model.CurrentRunId is not { } runId)
        {
            logger.LogDebug("Read run snapshot: no active run.");
            return ValueTask.FromResult(RunSnapshotQueryResult.None());
        }

        var header = new RunSnapshotHeader
        {
            RunId = runId,
            RootSeed = random.BoundRunId == runId ? random.RootSeed : null,
            StateRevision = model.StateRevision,
            Lifecycle = model.Lifecycle,
            CurrentFloorId = model.CurrentFloorId,
            VisitedFloors = model.CaptureVisitedFloors(),
            EndReasonCode = model.EndReasonCode,
            FaultReasonCode = model.FaultReasonCode,
            FaultStage = model.FaultStage
        };

        logger.LogDebug("Read run snapshot. RunId={RunId}; Lifecycle={Lifecycle}; Revision={StateRevision}.",
            header.RunId, header.Lifecycle, header.StateRevision);
        return ValueTask.FromResult(RunSnapshotQueryResult.FromHeader(header));
    }
}
