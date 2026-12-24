using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ResetSimulationForRunCommand(RunId runId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
}

internal sealed class ResetSimulationForRunCommandHandler(
    SimulationModel simulation,
    ILogger<ResetSimulationForRunCommand> logger)
    : IRequestHandler<ResetSimulationForRunCommand, Unit>
{
    public ValueTask<Unit> Handle(ResetSimulationForRunCommand request, CancellationToken cancellationToken)
    {
        simulation.ResetForNewRun(request.RunId);
        logger.LogDebug("Completed ResetSimulationForRunCommand. RunId={RunId}; NextActionSequence={NextActionSequence}.",
            request.RunId, simulation.NextActionSequence);
        return ValueTask.FromResult(Unit.Value);
    }
}
