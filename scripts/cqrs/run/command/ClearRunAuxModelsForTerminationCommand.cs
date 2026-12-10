using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ClearRunAuxModelsForTerminationCommand(RunId runId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var actors = this.GetModel<ActorModel>();
        if (actors is not null && actors.BoundRunId == runId)
            actors.ClearForFloor(runId);

        var randomModel = this.GetModel<RandomModel>();
        randomModel?.ClearForRunTermination(runId);

        var dungeonModel = this.GetModel<DungeonModel>();
        dungeonModel?.ClearForRunTermination(runId);

        _log.Debug($"Completed ClearRunAuxModelsForTerminationCommand. RunId={runId}.");
        return Task.CompletedTask;
    }
}
