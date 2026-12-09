using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ResetActorModelForRunCommand(RunId runId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var actors = this.GetModel<ActorModel>();
        if (actors is null)
            return Task.CompletedTask;

        actors.ResetForNewRun(runId);
        _log.Debug($"Completed ResetActorModelForRunCommand. RunId={runId}.");
        return Task.CompletedTask;
    }
}
