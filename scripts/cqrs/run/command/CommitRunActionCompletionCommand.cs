using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class CommitRunActionCompletionCommand(RunId runId, ActionId actionId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        _log.Debug($"Executing CommitRunActionCompletionCommand. RunId={runId}; ActionId={actionId}; BeforeRevision={beforeRevision}.");
        model.CompleteAction(runId, actionId);
        _log.Debug($"Completed CommitRunActionCompletionCommand. RunId={runId}; ActionId={actionId}; AfterRevision={model.StateRevision}.");
        return Task.CompletedTask;
    }
}
