using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using GFramework.Core.Architectures;
using GFramework.Core.Command;
using GFramework.Core.Environment;
using GFramework.Core.Extensions;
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

    private SewerLab(ArchitectureServices services, AtomicFileRunSaveStore store)
        : base(new ArchitectureConfiguration(), new DefaultEnvironment(), services,
            new ArchitectureContext(services.Container)) => _store = store;

    protected override void OnInitialize() => new ApplicationModule(_store).Install(this);

    private sealed class PrepareCommand(RunRequestContext request, SewerCase plan) : AbstractAsyncCommand
    {
        internal (int Item, int Target) Placement { get; private set; }
        protected override async Task OnExecuteAsync() =>
            Placement = await this.GetSystem<DungeonGameplaySystem>()!.PrepareSewerCaseAsync(request, plan);
    }

    public static async Task<SewerResult> ReplayAsync(SewerCase plan)
    {
        plan.Validate();
        var directory = Path.Combine(Path.GetTempPath(), "mspd-sewer-lab", Guid.NewGuid().ToString("N"));
        var lab = new SewerLab(new ArchitectureServices(), new AtomicFileRunSaveStore(directory));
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
        RunRequestResultEvent? last = null;
        RunSaveCompletedEvent? saved = null;
        Context.RegisterEvent<RunRequestResultEvent>(e => last = e);
        Context.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
        await Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: plan.Seed));
        var runId = Context.GetModel<RunModel>()!.CurrentRunId ?? throw new InvalidOperationException("Run failed.");
        RunRequestContext Request() => RunRequestContext.Create(runId, RequestId.NewId());

        var request = Request();
        var setup = new PrepareCommand(request, plan);
        await Context.SendCommandAsync(setup);
        if (last?.RequestId != request.RequestId || last.Status != RunRequestStatus.Accepted)
            throw new InvalidOperationException($"Setup failed: {last?.ReasonCode} {last?.DiagnosticMessage}");

        var (item, target) = setup.Placement;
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
            await Context.SendCommandAsync(new SubmitHeroIntentCommand(input, action));
            if (last?.RequestId != input.RequestId || last.Status != RunRequestStatus.Accepted)
                throw new InvalidOperationException($"Action failed: {last?.ReasonCode} {last?.DiagnosticMessage}");
            outcome = last;
        }

        await Context.SendCommandAsync(new SaveActiveRunCommand(Request(), "sewer"));
        if (saved?.Success != true) throw new IOException($"Save failed: {saved?.DiagnosticMessage}");
        await File.WriteAllTextAsync(Path.Combine(_store.RootDirectory, "case.json"), plan.ToJson());
        return new(_store.RootDirectory, item, target, Context.GetModel<DungeonModel>()!.BuildViewSnapshot(),
            Context.GetModel<RandomModel>()!.CaptureForSave(runId), outcome);
    }
}
