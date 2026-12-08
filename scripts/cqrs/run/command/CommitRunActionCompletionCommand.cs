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
        var simulation = this.GetModel<SimulationModel>()
            ?? throw new InvalidOperationException("SimulationModel is not registered.");

        _log.Debug($"Executing CommitRunActionCompletionCommand. RunId={runId}; ActionId={actionId}; Phase={simulation.Phase}.");
        simulation.CompleteAction(runId, actionId);
        _log.Debug($"Completed CommitRunActionCompletionCommand. RunId={runId}; ActionId={actionId}; Phase={simulation.Phase}.");
        return Task.CompletedTask;
    }
}
