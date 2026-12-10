using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

[Log]
public sealed partial class SetRunCurrentFloorCommand(RunId runId, FloorId floorId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
                    ?? throw new InvalidOperationException("RunModel is not registered in the active architecture.");
        model.RecordVisitedFloor(runId, floorId);
        _log.Debug($"Completed SetRunCurrentFloorCommand. RunId={runId}; FloorId={floorId}; AfterRevision={model.StateRevision}.");
        return Task.CompletedTask;
    }
}
