using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.application.query.result;
using MyShatteredPixelDungeon.scripts.model.application;

namespace MyShatteredPixelDungeon.scripts.cqrs.application.query;

public sealed class GetProjectStatusQuery : IRequest<ProjectStatusSnapshot>;

internal sealed class GetProjectStatusQueryHandler(ProjectModel model, ILogger<GetProjectStatusQuery> logger)
    : IRequestHandler<GetProjectStatusQuery, ProjectStatusSnapshot>
{
    public ValueTask<ProjectStatusSnapshot> Handle(GetProjectStatusQuery request, CancellationToken cancellationToken)
    {
        var snapshot = new ProjectStatusSnapshot(model.Milestone, model.GameplayAvailable, model.NextMilestone);
        logger.LogDebug("Read project status. Milestone={Milestone}; GameplayAvailable={GameplayAvailable}.",
            snapshot.Milestone, snapshot.GameplayAvailable);
        return ValueTask.FromResult(snapshot);
    }
}
