using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.persistence;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.command;

public sealed record QueryPlayerProgressCommand(RequestId RequestId) : IRequest<Unit>;

internal sealed class QueryPlayerProgressCommandHandler(RunPersistenceSystem persistence)
    : IRequestHandler<QueryPlayerProgressCommand, Unit>
{
    public async ValueTask<Unit> Handle(QueryPlayerProgressCommand request, CancellationToken cancellationToken)
    {
        await persistence.QueryProgressAsync(request.RequestId, cancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}
