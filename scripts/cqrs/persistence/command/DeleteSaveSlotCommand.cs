using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed class DeleteSaveSlotCommand(
    RequestId requestId,
    string slotId = SaveFormatConstants.DefaultSlotId) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public string SlotId { get; } = slotId;
}

internal sealed class DeleteSaveSlotCommandHandler(
    RunPersistenceSystem persistence,
    ILogger<DeleteSaveSlotCommand> logger)
    : IRequestHandler<DeleteSaveSlotCommand, Unit>
{
    public async ValueTask<Unit> Handle(DeleteSaveSlotCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching DeleteSaveSlotCommand. RequestId={RequestId}; SlotId={SlotId}.",
            request.RequestId, request.SlotId);
        await persistence.DeleteSaveSlotAsync(request.RequestId, request.SlotId).ConfigureAwait(false);
        return Unit.Value;
    }
}
