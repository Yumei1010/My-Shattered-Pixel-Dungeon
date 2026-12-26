using GFramework.Core.Abstractions.Architectures;
using GFramework.Cqrs.Abstractions.Cqrs;
using GFramework.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.query.result;
using MyShatteredPixelDungeon.scripts.cqrs.run.query;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.system.persistence;
using MyShatteredPixelDungeon.scripts.system.run;

namespace MyShatteredPixelDungeon.scripts.module;

public sealed class RunModule(IRunSaveStore? saveStore = null) : IArchitectureModule
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(saveStore ?? AtomicFileRunSaveStore.CreateDefault());
        services.AddSingleton<RunModel>();
        services.AddSingleton<PlayerProgressModel>();
        services.AddSingleton<SimulationModel>();
        services.AddSingleton<ActorModel>();
        services.AddSingleton<RandomModel>();
        services.AddSingleton<DungeonModel>();
        services.AddSingleton<RunSessionSystem>();
        services.AddSingleton<DungeonGameplaySystem>();
        services.AddSingleton<RunPersistenceSystem>();

        // 单局模块也可独立启动。显式注册各模块的请求，避免扫描到测试宿主和调试命令。
        services.AddCqrsRuntime();

        services.AddSingleton<IRequestHandler<ActivateRunModelCommand, Unit>, ActivateRunModelCommandHandler>();
        services.AddSingleton<IRequestHandler<EnterDungeonCommand, Unit>, EnterDungeonCommandHandler>();
        services.AddSingleton<IRequestHandler<RequestDungeonSnapshotCommand, Unit>, RequestDungeonSnapshotCommandHandler>();
        services.AddSingleton<IRequestHandler<SetRunCurrentFloorCommand, Unit>, SetRunCurrentFloorCommandHandler>();
        services.AddSingleton<IRequestHandler<SubmitHeroIntentCommand, Unit>, SubmitHeroIntentCommandHandler>();

        services.AddSingleton<IRequestHandler<GetAlchemyRecipesQuery, AlchemyPreview>, GetAlchemyRecipesQueryHandler>();

        services.AddSingleton<IRequestHandler<DeleteSaveSlotCommand, Unit>, DeleteSaveSlotCommandHandler>();
        services.AddSingleton<IRequestHandler<LoadSavedRunCommand, Unit>, LoadSavedRunCommandHandler>();
        services.AddSingleton<IRequestHandler<ReadLibraryPageCommand, Unit>, ReadLibraryPageCommandHandler>();
        services.AddSingleton<IRequestHandler<QueryPlayerProgressCommand, Unit>, QueryPlayerProgressCommandHandler>();
        services.AddSingleton<IRequestHandler<RecordPlayerProgressCommand, Unit>, RecordPlayerProgressCommandHandler>();
        services.AddSingleton<IRequestHandler<QuerySaveSlotSummaryCommand, Unit>, QuerySaveSlotSummaryCommandHandler>();
        services.AddSingleton<IRequestHandler<SaveActiveRunCommand, Unit>, SaveActiveRunCommandHandler>();

        services.AddSingleton<IRequestHandler<AdvanceRunRevisionCommand, Unit>, AdvanceRunRevisionCommandHandler>();
        services.AddSingleton<IRequestHandler<BeginRunInitializationCommand, Unit>, BeginRunInitializationCommandHandler>();
        services.AddSingleton<IRequestHandler<BeginRunModelInitializationCommand, Unit>, BeginRunModelInitializationCommandHandler>();
        services.AddSingleton<IRequestHandler<ClearRunAuxModelsForTerminationCommand, Unit>, ClearRunAuxModelsForTerminationCommandHandler>();
        services.AddSingleton<IRequestHandler<ClearSimulationForRunTerminationCommand, Unit>, ClearSimulationForRunTerminationCommandHandler>();
        services.AddSingleton<IRequestHandler<CommitRunActionCompletionCommand, Unit>, CommitRunActionCompletionCommandHandler>();
        services.AddSingleton<IRequestHandler<CommitRunEndCommand, Unit>, CommitRunEndCommandHandler>();
        services.AddSingleton<IRequestHandler<CommitRunFaultCommand, Unit>, CommitRunFaultCommandHandler>();
        services.AddSingleton<IRequestHandler<CommitRunSuspendCommand, Unit>, CommitRunSuspendCommandHandler>();
        services.AddSingleton<IRequestHandler<CompleteRunActionCommand, Unit>, CompleteRunActionCommandHandler>();
        services.AddSingleton<IRequestHandler<EndRunCommand, Unit>, EndRunCommandHandler>();
        services.AddSingleton<IRequestHandler<RequestRunSnapshotCommand, Unit>, RequestRunSnapshotCommandHandler>();
        services.AddSingleton<IRequestHandler<ResetActorModelForRunCommand, Unit>, ResetActorModelForRunCommandHandler>();
        services.AddSingleton<IRequestHandler<ResetRandomModelForRunCommand, Unit>, ResetRandomModelForRunCommandHandler>();
        services.AddSingleton<IRequestHandler<ResetSimulationForRunCommand, Unit>, ResetSimulationForRunCommandHandler>();
        services.AddSingleton<IRequestHandler<RestoreRandomModelForRunCommand, Unit>, RestoreRandomModelForRunCommandHandler>();
        services.AddSingleton<IRequestHandler<RestoreSimulationForRunCommand, Unit>, RestoreSimulationForRunCommandHandler>();
        services.AddSingleton<IRequestHandler<ResumeRunInitializationCommand, Unit>, ResumeRunInitializationCommandHandler>();
        services.AddSingleton<IRequestHandler<ResumeRunModelInitializationCommand, Unit>, ResumeRunModelInitializationCommandHandler>();
        services.AddSingleton<IRequestHandler<SuspendRunCommand, Unit>, SuspendRunCommandHandler>();

        services.AddSingleton<IRequestHandler<GetRunSnapshotQuery, RunSnapshotQueryResult>, GetRunSnapshotQueryHandler>();
    }
}
