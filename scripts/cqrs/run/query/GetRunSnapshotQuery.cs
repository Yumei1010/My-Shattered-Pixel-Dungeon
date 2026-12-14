using MyShatteredPixelDungeon.scripts.model.random;
using GFramework.Core.Extensions;
using GFramework.Core.Query;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.query;

[Log]
public sealed partial class GetRunSnapshotQuery : AbstractAsyncQuery<RunSnapshotQueryResult>
{
    protected override Task<RunSnapshotQueryResult> OnDoAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        if (!model.HasRun || model.CurrentRunId is not { } runId)
        {
            _log.Debug("Read run snapshot: no active run.");
            return Task.FromResult(RunSnapshotQueryResult.None());
        }

        var random = this.GetModel<RandomModel>();
        var header = new RunSnapshotHeader
        {
            RunId = runId,
            RootSeed = random?.BoundRunId == runId ? random.RootSeed : null,
            StateRevision = model.StateRevision,
            Lifecycle = model.Lifecycle,
            CurrentFloorId = model.CurrentFloorId,
            VisitedFloors = model.CaptureVisitedFloors(),
            EndReasonCode = model.EndReasonCode,
            FaultReasonCode = model.FaultReasonCode,
            FaultStage = model.FaultStage
        };

        _log.Debug($"Read run snapshot. RunId={header.RunId}; Lifecycle={header.Lifecycle}; Revision={header.StateRevision}.");
        return Task.FromResult(RunSnapshotQueryResult.FromHeader(header));
    }
}
