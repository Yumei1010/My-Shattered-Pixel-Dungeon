using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class CommitRunEndCommand(RunId runId, string endReasonCode) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        _log.Debug($"Executing CommitRunEndCommand. RunId={runId}; EndReason={endReasonCode}; BeforeRevision={beforeRevision}.");
        model.MarkEnded(runId, endReasonCode);
        _log.Debug($"Completed CommitRunEndCommand. RunId={runId}; AfterRevision={model.StateRevision}; Lifecycle={model.Lifecycle}.");
        return Task.CompletedTask;
    }
}
