using GFramework.Core.Abstractions.Architectures;
using GFramework.Core.Architectures;
using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.framework.events;
using MyShatteredPixelDungeon.scripts.cqrs.application.command;
using MyShatteredPixelDungeon.scripts.cqrs.application.query.result;
using MyShatteredPixelDungeon.scripts.cqrs.application.query;
using MyShatteredPixelDungeon.scripts.model.application;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.application;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class ApplicationModule(IRunSaveStore? saveStore = null) : IArchitectureModule
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ChannelEventBus>();
        services.AddSingleton<ProjectModel>();
        services.AddSingleton<ProjectStatusSystem>();
        services.AddModule(new RunModule(saveStore));

        services.AddSingleton<IRequestHandler<RequestProjectStatusCommand, Unit>, RequestProjectStatusCommandHandler>();

        services.AddSingleton<IRequestHandler<GetProjectStatusQuery, ProjectStatusSnapshot>, GetProjectStatusQueryHandler>();
    }
}
