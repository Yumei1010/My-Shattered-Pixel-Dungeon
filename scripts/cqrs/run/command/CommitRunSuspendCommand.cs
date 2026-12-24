using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class CommitRunSuspendCommand(RunId runId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
}

internal sealed class CommitRunSuspendCommandHandler(RunModel runModel, ILogger<CommitRunSuspendCommand> logger)
    : IRequestHandler<CommitRunSuspendCommand, Unit>
{
    public ValueTask<Unit> Handle(CommitRunSuspendCommand request, CancellationToken cancellationToken)
    {
        runModel.SuspendToMenu(request.RunId);
        logger.LogDebug("Completed CommitRunSuspendCommand. RunId={RunId}.",
            request.RunId);
        return ValueTask.FromResult(Unit.Value);
    }
}
