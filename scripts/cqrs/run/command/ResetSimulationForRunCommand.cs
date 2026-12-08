using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ResetSimulationForRunCommand(RunId runId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var simulation = this.GetModel<SimulationModel>()
            ?? throw new InvalidOperationException("SimulationModel is not registered.");

        simulation.ResetForNewRun(runId);
        _log.Debug($"Completed ResetSimulationForRunCommand. RunId={runId}; NextActionSequence={simulation.NextActionSequence}.");
        return Task.CompletedTask;
    }
}
