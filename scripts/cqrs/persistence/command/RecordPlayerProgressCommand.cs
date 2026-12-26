using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

internal sealed record RecordPlayerProgressCommand(RunRequestContext Context) : IRequest<Unit>;

internal sealed class RecordPlayerProgressCommandHandler(RunPersistenceSystem persistence)
    : IRequestHandler<RecordPlayerProgressCommand, Unit>
{
    public async ValueTask<Unit> Handle(RecordPlayerProgressCommand request, CancellationToken cancellationToken)
    {
        await persistence.RecordProgressAsync(request.Context).ConfigureAwait(false);
        return Unit.Value;
    }
}
