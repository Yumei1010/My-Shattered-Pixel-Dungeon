using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class SewerExplorationTests(ITestOutputHelper output)
{
    [Fact]
    public async Task P401_A_DesktopSeedThroughFirstVictory()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"sewer_explore_{Guid.NewGuid():N}");
        var store = new AtomicFileRunSaveStore(dir);
        var host = RunTestArchitecture.CreateWithProductionModule(store);
        RunRequestContext Request() => RunRequestContext.Create(
            host.Context.GetModel<RunModel>()!.CurrentRunId!.Value, RequestId.NewId());
        DungeonModel State() => host.Context.GetModel<DungeonModel>()!;
        async Task Act(HeroIntent intent)
        {
            await host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            var state = State();
            var hero = state.Hero!;
            output.WriteLine($"turn={state.TurnCount} action={intent.Kind} target={intent.TargetCell} " +
                $"cell={hero.Cell} hp={hero.Hp} hunger={hero.Hunger.Level} xp={hero.Exp} " +
                $"visible={state.CurrentFloor.Visibility.CaptureVisible().Count(v => v)}");
            Assert.True(hero.IsAlive);
        }
        try
        {
            await host.InitializeAsync();
            await host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 20260401));
            await host.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            int start = State().Hero!.Cell;
            Assert.Equal(20, State().Hero!.Hp);
            await Act(HeroIntent.Wait());
            await Act(HeroIntent.Search());
            Assert.Equal(1037, start);
            await Act(HeroIntent.Step(1, 0));
            await Act(HeroIntent.Use(QuickItemKind.Waterskin));
            Assert.Equal(3, State().TurnCount);
            Assert.Equal(8, State().Hero!.Hunger.Level);
            await host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
            await host.DestroyAsync();
            host = RunTestArchitecture.CreateWithProductionModule(store);
            await host.InitializeAsync();
            await host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
            Assert.Equal(1038, State().Hero!.Cell);
            Assert.Equal(3, State().TurnCount);
            await Act(HeroIntent.Wait());

            // 固定桌面冒烟续局后的输入，最后靠近可见的老鼠并近战。
            int[] targets = [874, 874, 874, 874, 874, 967, 967, 967, 967, 967, 967, 866, 866, 866, 866];
            int[] cells = [1005, 972, 939, 906, 874, 906, 905, 904, 903, 935, 967, 933, 900, 900, 900];
            for (int i = 0; i < targets.Length; i++)
            {
                Assert.True(State().CurrentFloor.Visibility.IsVisited(targets[i]));
                await Act(HeroIntent.MoveTo(targets[i]));
                Assert.Equal(cells[i], State().Hero!.Cell);
                Assert.Equal(5 + i, State().TurnCount);
            }
            Assert.Equal(19, State().Hero!.Hp);
            Assert.Equal(24, State().Hero!.Hunger.Level);
            Assert.Equal(1, State().Hero!.Exp);
            Assert.Contains(State().CurrentFloor.Mobs.Values, m => !m.IsAlive && m.Cell == 866);
        }
        finally
        {
            await host.DestroyAsync();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
