using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed record ReadLibraryPageCommand(RequestId RequestId, int Index) : IRequest<Unit>;

internal sealed class ReadLibraryPageCommandHandler(RunPersistenceSystem persistence)
    : IRequestHandler<ReadLibraryPageCommand, Unit>
{
    public async ValueTask<Unit> Handle(ReadLibraryPageCommand request, CancellationToken cancellationToken)
    {
        await persistence.ReadLibraryPageAsync(request.RequestId, request.Index, cancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}
