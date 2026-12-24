using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed class SaveActiveRunCommand(
    RunRequestContext context,
    string slotId = SaveFormatConstants.DefaultSlotId) : IRequest<Unit>
{
    public RunRequestContext Context { get; } = context ?? throw new ArgumentNullException(nameof(context));
    public string SlotId { get; } = slotId;
}

internal sealed class SaveActiveRunCommandHandler(
    RunPersistenceSystem persistence,
    ILogger<SaveActiveRunCommand> logger)
    : IRequestHandler<SaveActiveRunCommand, Unit>
{
    public async ValueTask<Unit> Handle(SaveActiveRunCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching SaveActiveRunCommand. RunId={RunId}; RequestId={RequestId}; SlotId={SlotId}.",
            request.Context.RunId, request.Context.RequestId, request.SlotId);
        await persistence.SaveActiveRunAsync(request.Context, request.SlotId).ConfigureAwait(false);
        return Unit.Value;
    }
}
