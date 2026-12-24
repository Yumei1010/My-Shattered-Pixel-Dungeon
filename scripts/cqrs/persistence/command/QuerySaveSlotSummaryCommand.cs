using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed class QuerySaveSlotSummaryCommand(
    RequestId requestId,
    string slotId = SaveFormatConstants.DefaultSlotId) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public string SlotId { get; } = slotId;
}

internal sealed class QuerySaveSlotSummaryCommandHandler(
    RunPersistenceSystem persistence,
    ILogger<QuerySaveSlotSummaryCommand> logger)
    : IRequestHandler<QuerySaveSlotSummaryCommand, Unit>
{
    public async ValueTask<Unit> Handle(QuerySaveSlotSummaryCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching QuerySaveSlotSummaryCommand. RequestId={RequestId}; SlotId={SlotId}.",
            request.RequestId, request.SlotId);
        await persistence.QuerySaveSlotSummaryAsync(request.RequestId, request.SlotId).ConfigureAwait(false);
        return Unit.Value;
    }
}
