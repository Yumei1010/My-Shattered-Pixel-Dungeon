using GFramework.Core.Extensions;
using GFramework.Core.Query;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.application.query.result;
using MyShatteredPixelDungeon.scripts.model.application;

namespace MyShatteredPixelDungeon.scripts.cqrs.application.query;

[Log]
public sealed partial class GetProjectStatusQuery : AbstractAsyncQuery<ProjectStatusSnapshot>
{
    protected override Task<ProjectStatusSnapshot> OnDoAsync()
    {
        var model = this.GetModel<ProjectModel>()
            ?? throw new InvalidOperationException("ProjectModel is not registered.");
        var snapshot = new ProjectStatusSnapshot(model.Milestone, model.GameplayAvailable, model.NextMilestone);
        _log.Debug($"Read project status. Milestone={snapshot.Milestone}; GameplayAvailable={snapshot.GameplayAvailable}.");
        return Task.FromResult(snapshot);
    }
}
