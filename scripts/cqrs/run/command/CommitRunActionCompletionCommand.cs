using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class CommitRunActionCompletionCommand(RunId runId, ActionId actionId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public ActionId ActionId { get; } = actionId;
}

internal sealed class CommitRunActionCompletionCommandHandler(
    SimulationModel simulation,
    ILogger<CommitRunActionCompletionCommand> logger)
    : IRequestHandler<CommitRunActionCompletionCommand, Unit>
{
    public ValueTask<Unit> Handle(CommitRunActionCompletionCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Executing CommitRunActionCompletionCommand. RunId={RunId}; ActionId={ActionId}; Phase={Phase}.",
            request.RunId, request.ActionId, simulation.Phase);
        simulation.CompleteAction(request.RunId, request.ActionId);
        logger.LogDebug("Completed CommitRunActionCompletionCommand. RunId={RunId}; ActionId={ActionId}; Phase={Phase}.",
            request.RunId, request.ActionId, simulation.Phase);
        return ValueTask.FromResult(Unit.Value);
    }
}
