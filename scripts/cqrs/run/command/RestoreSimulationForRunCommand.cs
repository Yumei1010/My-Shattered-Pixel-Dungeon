using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class RestoreSimulationForRunCommand(
    RunId runId,
    long nextActionSequence = 1,
    long nextRegistrationOrder = 1) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public long NextActionSequence { get; } = nextActionSequence;
    public long NextRegistrationOrder { get; } = nextRegistrationOrder;
}

internal sealed class RestoreSimulationForRunCommandHandler(
    SimulationModel simulation,
    ILogger<RestoreSimulationForRunCommand> logger)
    : IRequestHandler<RestoreSimulationForRunCommand, Unit>
{
    public ValueTask<Unit> Handle(RestoreSimulationForRunCommand request, CancellationToken cancellationToken)
    {
        simulation.RestoreForRun(request.RunId, request.NextActionSequence, request.NextRegistrationOrder);
        logger.LogDebug("Completed RestoreSimulationForRunCommand. RunId={RunId}; NextActionSequence={NextActionSequence}; NextRegistrationOrder={NextRegistrationOrder}.",
            request.RunId, simulation.NextActionSequence, simulation.NextRegistrationOrder);
        return ValueTask.FromResult(Unit.Value);
    }
}
