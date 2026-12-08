using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class BeginRunModelInitializationCommand(RunId newRunId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var model = this.GetModel<RunModel>()
            ?? throw new InvalidOperationException("RunModel is not registered.");

        var beforeRevision = model.StateRevision;
        _log.Debug($"Executing BeginRunModelInitializationCommand. RunId={newRunId}; BeforeRevision={beforeRevision}.");
        model.BeginNewRun(newRunId);
        _log.Debug($"Completed BeginRunModelInitializationCommand. RunId={newRunId}; AfterRevision={model.StateRevision}; Lifecycle={model.Lifecycle}.");
        return Task.CompletedTask;
    }
}
