using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using GFramework.Core.Architectures;
using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.module;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.system.dungeon;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.ui.dev.sewer_lab;

public sealed record SewerResult(string Directory, int Item, int Target, DungeonViewSnapshot Snapshot,
    RandomStackState Random, RunRequestResultEvent? Action);

// 每次重放使用独立架构。命令只在此宿主内构造，不对桌面分发器开放。
public sealed class SewerLab : Architecture
{
    private readonly AtomicFileRunSaveStore _store;

    private SewerLab(AtomicFileRunSaveStore store) => _store = store;

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddModule(new ApplicationModule(_store));
        services.AddSingleton<IRequestHandler<PrepareCommand, (int, int)>, PrepareHandler>();
    }

    private sealed record PrepareCommand(RunRequestContext Context, SewerCase Plan) : IRequest<(int, int)>;

    private sealed class PrepareHandler(DungeonGameplaySystem dungeon) : IRequestHandler<PrepareCommand, (int, int)>
    {
        public async ValueTask<(int, int)> Handle(PrepareCommand request, CancellationToken cancellationToken) =>
            await dungeon.PrepareSewerCaseAsync(request.Context, request.Plan).ConfigureAwait(false);
    }

    public static async Task<SewerResult> ReplayAsync(SewerCase plan)
    {
        plan.Validate();
        var directory = Path.Combine(Path.GetTempPath(), "mspd-sewer-lab", Guid.NewGuid().ToString("N"));
        var lab = new SewerLab(new AtomicFileRunSaveStore(directory));
        await lab.InitializeAsync();
        try
        {
            return await lab.RunCaseAsync(plan);
        }
        finally
        {
            await lab.DestroyAsync();
        }
    }

    private async Task<SewerResult> RunCaseAsync(SewerCase plan)
    {
        var requests = Services.GetRequiredService<ICqrsRuntime>();
        var events = Services.GetRequiredService<IEventBus>();
        RunRequestResultEvent? last = null;
        RunSaveCompletedEvent? saved = null;
        using var results = events.Subscribe<RunRequestResultEvent>(e => last = e);
        using var saves = events.Subscribe<RunSaveCompletedEvent>(e => saved = e);
        await requests.SendAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: plan.Seed));
        var runId = Services.GetRequiredService<RunModel>().CurrentRunId ?? throw new InvalidOperationException("Run failed.");
        RunRequestContext Request() => RunRequestContext.Create(runId, RequestId.NewId());

        var request = Request();
        var setup = new PrepareCommand(request, plan);
        var (item, target) = await requests.SendAsync(setup);
        if (last?.RequestId != request.RequestId || last.Status != RunRequestStatus.Accepted)
            throw new InvalidOperationException($"Setup failed: {last?.ReasonCode} {last?.DiagnosticMessage}");

        HeroIntent? action = plan.Action switch
        {
            "move" => HeroIntent.MoveTo(target),
            "use" => HeroIntent.UseItem(item, plan.TargetItem ?? 0),
            "equip" => HeroIntent.Equip(item),
            "throw" => HeroIntent.Throw(item, target),
            "shoot" => HeroIntent.Shoot(item, target),
            "zap" => HeroIntent.Zap(item, target),
            "drop" => HeroIntent.Drop(item),
            "wait" => HeroIntent.Wait(),
            "none" => null,
            _ => throw new ArgumentException("Invalid action.")
        };
        RunRequestResultEvent? outcome = null;
        if (action is not null)
        {
            var input = Request();
            await requests.SendAsync(new SubmitHeroIntentCommand(input, action));
            if (last?.RequestId != input.RequestId || last.Status != RunRequestStatus.Accepted)
                throw new InvalidOperationException($"Action failed: {last?.ReasonCode} {last?.DiagnosticMessage}");
            outcome = last;
        }

        await requests.SendAsync(new SaveActiveRunCommand(Request(), "sewer"));
        if (saved?.Success != true) throw new IOException($"Save failed: {saved?.DiagnosticMessage}");
        await File.WriteAllTextAsync(Path.Combine(_store.RootDirectory, "case.json"), plan.ToJson());
        return new(_store.RootDirectory, item, target, Services.GetRequiredService<DungeonModel>()
            .BuildViewSnapshot(simulationNow: Services.GetRequiredService<SimulationModel>().Now),
            Services.GetRequiredService<RandomModel>().CaptureForSave(runId), outcome);
    }
}
