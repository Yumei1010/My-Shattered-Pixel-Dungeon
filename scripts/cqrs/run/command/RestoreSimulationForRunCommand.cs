using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

[Log]
public sealed partial class RestoreSimulationForRunCommand(
    RunId runId,
    long nextActionSequence = 1,
    long nextRegistrationOrder = 1) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var simulation = this.GetModel<SimulationModel>()
            ?? throw new InvalidOperationException("SimulationModel is not registered.");

        simulation.RestoreForRun(runId, nextActionSequence, nextRegistrationOrder);
        _log.Debug($"Completed RestoreSimulationForRunCommand. RunId={runId}; NextActionSequence={simulation.NextActionSequence}; NextRegistrationOrder={simulation.NextRegistrationOrder}.");
        return Task.CompletedTask;
    }
}
