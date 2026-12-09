using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class RestoreRandomModelForRunCommand(RunId runId, RandomStackState savedState) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var randomModel = this.GetModel<RandomModel>();
        if (randomModel is null)
            return Task.CompletedTask;

        randomModel.RestoreForRun(runId, savedState);
        _log.Debug($"Completed RestoreRandomModelForRunCommand. RunId={runId}; RootSeed={randomModel.RootSeed}.");
        return Task.CompletedTask;
    }
}
