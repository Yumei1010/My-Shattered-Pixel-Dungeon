using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ResumeRunModelInitializationCommand(
    RunId restoredRunId,
    long restoredRevision,
    FloorId? restoredFloorId = null,
    IReadOnlyList<FloorId>? visitedFloors = null,
    long nextActionSequence = 1) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        _log.Debug($"Executing ResumeRunModelInitializationCommand. RunId={restoredRunId}; BeforeRevision={beforeRevision}.");
        model.BeginResumeRun(restoredRunId, restoredRevision, restoredFloorId, visitedFloors, nextActionSequence);
        _log.Debug($"Completed ResumeRunModelInitializationCommand. RunId={restoredRunId}; AfterRevision={model.StateRevision}; Lifecycle={model.Lifecycle}.");
        return Task.CompletedTask;
    }
}
