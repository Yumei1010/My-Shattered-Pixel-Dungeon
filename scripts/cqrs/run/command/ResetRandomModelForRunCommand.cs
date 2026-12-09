using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ResetRandomModelForRunCommand(RunId runId, long rawRunSeed) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var randomModel = this.GetModel<RandomModel>();
        if (randomModel is null)
            return Task.CompletedTask;

        randomModel.ResetForNewRun(runId, rawRunSeed);
        _log.Debug($"Completed ResetRandomModelForRunCommand. RunId={runId}; RootSeed={rawRunSeed}.");
        return Task.CompletedTask;
    }
}
