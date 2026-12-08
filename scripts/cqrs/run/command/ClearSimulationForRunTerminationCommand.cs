using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class ClearSimulationForRunTerminationCommand(
    RunId runId,
    SimulationPhase terminalPhase) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var simulation = this.GetModel<SimulationModel>()
            ?? throw new InvalidOperationException("SimulationModel is not registered.");

        simulation.MarkTerminated(runId, terminalPhase);
        _log.Debug($"Completed ClearSimulationForRunTerminationCommand. RunId={runId}; Phase={simulation.Phase}.");
        return Task.CompletedTask;
    }
}
