using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ClearSimulationForRunTerminationCommand(
    RunId runId,
    SimulationPhase terminalPhase) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public SimulationPhase TerminalPhase { get; } = terminalPhase;
}

internal sealed class ClearSimulationForRunTerminationCommandHandler(
    SimulationModel simulation,
    ILogger<ClearSimulationForRunTerminationCommand> logger)
    : IRequestHandler<ClearSimulationForRunTerminationCommand, Unit>
{
    public ValueTask<Unit> Handle(ClearSimulationForRunTerminationCommand request, CancellationToken cancellationToken)
    {
        simulation.MarkTerminated(request.RunId, request.TerminalPhase);
        logger.LogDebug("Completed ClearSimulationForRunTerminationCommand. RunId={RunId}; Phase={Phase}.",
            request.RunId, simulation.Phase);
        return ValueTask.FromResult(Unit.Value);
    }
}
