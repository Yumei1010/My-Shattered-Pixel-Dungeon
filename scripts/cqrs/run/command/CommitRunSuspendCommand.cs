using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class CommitRunSuspendCommand(RunId runId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var runModel = this.GetModel<RunModel>()
                       ?? throw new InvalidOperationException("RunModel is not registered.");
        runModel.SuspendToMenu(runId);
        _log.Debug($"Completed CommitRunSuspendCommand. RunId={runId}.");
        return Task.CompletedTask;
    }
}
