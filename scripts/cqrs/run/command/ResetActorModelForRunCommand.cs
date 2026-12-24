using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class ResetActorModelForRunCommand(RunId runId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
}

internal sealed class ResetActorModelForRunCommandHandler(
    ActorModel actors,
    ILogger<ResetActorModelForRunCommand> logger)
    : IRequestHandler<ResetActorModelForRunCommand, Unit>
{
    public ValueTask<Unit> Handle(ResetActorModelForRunCommand request, CancellationToken cancellationToken)
    {
        actors.ResetForNewRun(request.RunId);
        logger.LogDebug("Completed ResetActorModelForRunCommand. RunId={RunId}.",
            request.RunId);
        return ValueTask.FromResult(Unit.Value);
    }
}
