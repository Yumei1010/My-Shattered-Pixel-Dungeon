using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.world;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

[Log]
public sealed partial class ActivateRunModelCommand(RunId runId, FloorId initialFloorId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
                    ?? throw new InvalidOperationException("RunModel is not registered in the active architecture.");
        model.MarkActive(runId, initialFloorId);
        _log.Debug($"Completed ActivateRunModelCommand. RunId={runId}; FloorId={initialFloorId}; AfterRevision={model.StateRevision}.");
        return Task.CompletedTask;
    }
}
