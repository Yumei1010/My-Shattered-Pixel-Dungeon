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
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task P402_WarriorGhostRoute(bool resume, int choice)
    {
        string dir = Path.Combine(Path.GetTempPath(), $"sewer_ghost_{Guid.NewGuid():N}");
        var store = new AtomicFileRunSaveStore(dir);
        var host = RunTestArchitecture.CreateWithProductionModule(store);
        RunRequestContext Request() => RunRequestContext.Create(
            host.Context.GetModel<RunModel>()!.CurrentRunId!.Value, RequestId.NewId());
        DungeonModel State() => host.Context.GetModel<DungeonModel>()!;
        async Task Reload()
        {
            await host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
            await host.DestroyAsync();
            host = RunTestArchitecture.CreateWithProductionModule(store);
            await host.InitializeAsync();
            await host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
        }
        try
        {
            await host.InitializeAsync();
            await host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 51));
            await host.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            Assert.Equal(20, State().Hero!.Hp);
            string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "sewer_ghost.tsv");
            int step = 0;
            foreach (string line in File.ReadLines(path).Skip(1))
            {
                step++;
                var row = line.Split('\t');
                int key = row[0][0] - '1';
                var intent = row[0] == "E" ? HeroIntent.Descend() : HeroIntent.Step(key % 3 - 1, 1 - key / 3);
                await host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
                if (resume && step is 67 or 85 or 98) await Reload();
                var state = State();
                var hero = state.Hero!;
                int stage = hero.Quests.Hunt == null ? 0 : hero.Quests.Hunt.Processed ? 2 : 1;
                float[] actual = [state.CurrentDepth, state.TurnCount, hero.Cell, hero.Hp, hero.Hunger.Level, stage];
                output.WriteLine($"step={step} input={row[0]} state={string.Join(',', actual)}");
                Assert.Equal(row.Skip(1).Select(v => (float)int.Parse(v)), actual);
            }
            Assert.Equal(98, step);
            Assert.Equal(950, State().Hero!.Quests.Hunt!.Score);
            var offers = State().BuildViewSnapshot().QuestOptions;
            Assert.Equal(2, offers.Length);
            var claim = offers[choice].Intent;
            Assert.Equal(HeroIntentKind.ClaimGhostReward, claim.Kind);
            await host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), claim));
            await Reload();
            await host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), offers[1 - choice].Intent));
            var result = State().Hero!;
            Assert.True(result.GhostQuestCompleted);
            Assert.True(result.Belongings.FindInBackpack(claim.TargetItemId)!.Identified);
            Assert.Null(result.Belongings.FindInBackpack(offers[1 - choice].Intent.TargetItemId));
            Assert.Equal(99, State().TurnCount);
        }
        finally
        {
            await host.DestroyAsync();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData(20260401, 1037)]
    [InlineData(11, 486)]
    public async Task P401_DesktopSeedThroughCombatAndResume(long seed, int startCell)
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
            await host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: seed));
            await host.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            int start = State().Hero!.Cell;
            Assert.Equal(20, State().Hero!.Hp);
            await Act(HeroIntent.Wait());
            await Act(HeroIntent.Search());
            Assert.Equal(startCell, start);
            await Act(HeroIntent.Step(1, 0));
            await Act(HeroIntent.Use(QuickItemKind.Waterskin));
            Assert.Equal(3, State().TurnCount);
            Assert.Equal(8, State().Hero!.Hunger.Level);
            await host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
            await host.DestroyAsync();
            host = RunTestArchitecture.CreateWithProductionModule(store);
            await host.InitializeAsync();
            await host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
            Assert.Equal(startCell + 1, State().Hero!.Cell);
            Assert.Equal(3, State().TurnCount);
            await Act(HeroIntent.Wait());

            if (seed == 11)
            {
                var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "sewer_return.tsv");
                foreach (string line in File.ReadLines(path).Skip(1))
                {
                    string[] row = line.Split('\t');
                    int[] values = row.Skip(1).Select(int.Parse).ToArray();
                    var state = State();
                    var hero = state.Hero!;
                    await Act(row[0] switch
                    {
                        "E" => hero.Cell == state.CurrentFloor.ExitCell ? HeroIntent.Descend() : HeroIntent.Ascend(),
                        "F" => HeroIntent.Search(),
                        _ => HeroIntent.Step((row[0][0] - '1') % 3 - 1, 1 - (row[0][0] - '1') / 3)
                    });
                    Assert.Equal(values, new[] { state.CurrentDepth, state.TurnCount, hero.Cell, hero.Hp,
                        (int)hero.Hunger.Level, hero.Exp, hero.Level });
                }
                Assert.Equal(3, State().CurrentDepth);
                Assert.Equal(105, State().TurnCount);
                Assert.True(State().TryGetFloor(4, out _));
                Assert.Equal(2, State().CaptureFloors().SelectMany(f => f.Mobs.Values).Count(m => !m.IsAlive));
                return;
            }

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
