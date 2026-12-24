using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed class LoadSavedRunCommand(
    RequestId requestId,
    string slotId = SaveFormatConstants.DefaultSlotId) : IRequest<Unit>
{
    public RequestId RequestId { get; } = requestId;
    public string SlotId { get; } = slotId;
}

internal sealed class LoadSavedRunCommandHandler(
    RunPersistenceSystem persistence,
    ILogger<LoadSavedRunCommand> logger)
    : IRequestHandler<LoadSavedRunCommand, Unit>
{
    public async ValueTask<Unit> Handle(LoadSavedRunCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching LoadSavedRunCommand. RequestId={RequestId}; SlotId={SlotId}.",
            request.RequestId, request.SlotId);
        await persistence.LoadSavedRunAsync(request.RequestId, request.SlotId).ConfigureAwait(false);
        return Unit.Value;
    }
}
