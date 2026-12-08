using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class CommitRunFaultCommand(
    RunId runId,
    string faultReasonCode,
    string faultStage,
    string diagnosticMessage) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        _log.Error($"Executing CommitRunFaultCommand. RunId={runId}; ReasonCode={faultReasonCode}; Stage={faultStage}; BeforeRevision={beforeRevision}.");
        model.MarkFaulted(runId, faultReasonCode, faultStage, diagnosticMessage);
        _log.Error($"Completed CommitRunFaultCommand. RunId={runId}; AfterRevision={model.StateRevision}; Lifecycle={model.Lifecycle}.");
        return Task.CompletedTask;
    }
}
