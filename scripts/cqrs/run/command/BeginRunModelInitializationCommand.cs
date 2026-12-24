using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class BeginRunModelInitializationCommand(RunId newRunId) : IRequest<Unit>
{
    public RunId NewRunId { get; } = newRunId;
}

internal sealed class BeginRunModelInitializationCommandHandler(
    RunModel model,
    ILogger<BeginRunModelInitializationCommand> logger)
    : IRequestHandler<BeginRunModelInitializationCommand, Unit>
{
    public ValueTask<Unit> Handle(BeginRunModelInitializationCommand request, CancellationToken cancellationToken)
    {
        var beforeRevision = model.StateRevision;
        logger.LogDebug("Executing BeginRunModelInitializationCommand. RunId={NewRunId}; BeforeRevision={BeforeRevision}.",
            request.NewRunId, beforeRevision);
        model.BeginNewRun(request.NewRunId);
        logger.LogDebug("Completed BeginRunModelInitializationCommand. RunId={NewRunId}; AfterRevision={StateRevision}; Lifecycle={Lifecycle}.",
            request.NewRunId, model.StateRevision, model.Lifecycle);
        return ValueTask.FromResult(Unit.Value);
    }
}
