using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class AdvanceRunRevisionCommand(RunId runId) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
}

internal sealed class AdvanceRunRevisionCommandHandler(RunModel model, ILogger<AdvanceRunRevisionCommand> logger)
    : IRequestHandler<AdvanceRunRevisionCommand, Unit>
{
    public ValueTask<Unit> Handle(AdvanceRunRevisionCommand request, CancellationToken cancellationToken)
    {
        var beforeRevision = model.StateRevision;
        model.AdvanceRevision(request.RunId);
        logger.LogDebug("Completed AdvanceRunRevisionCommand. RunId={RunId}; BeforeRevision={BeforeRevision}; AfterRevision={StateRevision}.",
            request.RunId, beforeRevision, model.StateRevision);
        return ValueTask.FromResult(Unit.Value);
    }
}
