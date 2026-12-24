using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.run.command;

public sealed class CommitRunFaultCommand(
    RunId runId,
    string faultReasonCode,
    string faultStage,
    string diagnosticMessage) : IRequest<Unit>
{
    public RunId RunId { get; } = runId;
    public string FaultReasonCode { get; } = faultReasonCode;
    public string FaultStage { get; } = faultStage;
    public string DiagnosticMessage { get; } = diagnosticMessage;
}

internal sealed class CommitRunFaultCommandHandler(RunModel model, ILogger<CommitRunFaultCommand> logger)
    : IRequestHandler<CommitRunFaultCommand, Unit>
{
    public ValueTask<Unit> Handle(CommitRunFaultCommand request, CancellationToken cancellationToken)
    {
        var beforeRevision = model.StateRevision;
        logger.LogError("Executing CommitRunFaultCommand. RunId={RunId}; ReasonCode={FaultReasonCode}; Stage={FaultStage}; BeforeRevision={BeforeRevision}.",
            request.RunId, request.FaultReasonCode, request.FaultStage, beforeRevision);
        model.MarkFaulted(request.RunId, request.FaultReasonCode, request.FaultStage, request.DiagnosticMessage);
        logger.LogError("Completed CommitRunFaultCommand. RunId={RunId}; AfterRevision={StateRevision}; Lifecycle={Lifecycle}.",
            request.RunId, model.StateRevision, model.Lifecycle);
        return ValueTask.FromResult(Unit.Value);
    }
}
