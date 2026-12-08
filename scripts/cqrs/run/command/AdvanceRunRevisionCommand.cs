using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class AdvanceRunRevisionCommand(RunId runId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        model.AdvanceRevision(runId);
        _log.Debug($"Completed AdvanceRunRevisionCommand. RunId={runId}; BeforeRevision={beforeRevision}; AfterRevision={model.StateRevision}.");
        return Task.CompletedTask;
    }
}
