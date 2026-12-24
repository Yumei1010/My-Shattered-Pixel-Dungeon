using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class CommitRunEndCommand(RunId runId, string endReasonCode) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public string EndReasonCode { get; } = endReasonCode;
}

internal sealed class CommitRunEndCommandHandler(RunModel model, ILogger<CommitRunEndCommand> logger)
    : IRequestHandler<CommitRunEndCommand, Unit>
{
    public ValueTask<Unit> Handle(CommitRunEndCommand request, CancellationToken cancellationToken)
    {
        var beforeRevision = model.StateRevision;
        logger.LogDebug("Executing CommitRunEndCommand. RunId={RunId}; EndReason={EndReasonCode}; BeforeRevision={BeforeRevision}.",
            request.RunId, request.EndReasonCode, beforeRevision);
        model.MarkEnded(request.RunId, request.EndReasonCode);
        logger.LogDebug("Completed CommitRunEndCommand. RunId={RunId}; AfterRevision={StateRevision}; Lifecycle={Lifecycle}.",
            request.RunId, model.StateRevision, model.Lifecycle);
        return ValueTask.FromResult(Unit.Value);
    }
}
