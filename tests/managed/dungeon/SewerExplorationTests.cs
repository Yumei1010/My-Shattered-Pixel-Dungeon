using System.Text.Json;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.dungeon;

public sealed class SewerExplorationTests(ITestOutputHelper output)
{
    // 历史 11、51、295 表从普通门穿过二层入口。只预置已获得的搜索页，保留原按键、随机流和逐步断言。
    // 未持有搜索页的建层、拾取、搜索与返层见 P510_SearchPageControlsNewFloorTwoDoorsOnly。
    private static async Task LoadRouteProfile(RunTestArchitecture host, string directory)
    {
        var profile = new PlayerProgress { Pages = JournalPages.Unlock(ItemDefinitionId.GuidePage, 0) };
        var path = Directory.CreateDirectory(Path.Combine(directory, "profile"));
        await File.WriteAllTextAsync(Path.Combine(path.FullName, "progress.json"), JsonSerializer.Serialize(profile));
        await host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
        Assert.Equal(profile.Pages, host.Context.GetModel<PlayerProgressModel>()!.Current!.Pages);
    }

    [Fact]
    public async Task P403_WarriorExitContinuousAndResumedThenReturnAndRestart()
    {
        var rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "fixtures", "sewer_goo.tsv"));
        Assert.Equal(365, rows.Length);
        var baseline = new Dictionary<int, (GooBattle? Battle, RandomStackState Rng, TerrainType Exit, int Items)>();
        foreach (bool resume in new[] { false, true })
        {
            string dir = Path.Combine(Path.GetTempPath(), $"sewer_goo_{Guid.NewGuid():N}");
            var store = new AtomicFileRunSaveStore(dir);
            var host = RunTestArchitecture.CreateWithProductionModule(store);
            RunRequestContext Request() => RunRequestContext.Create(
                host.Context.GetModel<RunModel>()!.CurrentRunId!.Value, RequestId.NewId());
            DungeonModel State() => host.Context.GetModel<DungeonModel>()!;
            Task Act(HeroIntent intent) => host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request(), intent));
            async Task Start()
            {
                await host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 295));
                await host.Context.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
                Assert.Equal(20, State().Hero!.Hp);
                Assert.Single(State().CaptureFloors());
            }
            async Task Reload()
            {
                var run = Request().RunId;
                await host.Context.SendCommandAsync(new SaveActiveRunCommand(Request()));
                await host.DestroyAsync();
                host = RunTestArchitecture.CreateWithProductionModule(store);
                await host.InitializeAsync();
                await host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
                await host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId()));
                Assert.Equal(run, Request().RunId);
            }
            async Task Replay(int last, bool compare)
            {
                for (int i = 1; i <= last; i++)
                {
                    string[] row = rows[i].Split('\t');
                    int key = row[0][0] - '1';
                    await Act(row[0] switch
                    {
                        "E" => HeroIntent.Descend(),
                        "5" => HeroIntent.Wait(),
                        _ => HeroIntent.Step(key % 3 - 1, 1 - key / 3)
                    });
                    if (compare && i is 274 or 275 or 338 or 339 or 363 or 364) await Reload();
                    var d = State();
                    var h = d.Hero!;
                    var f = d.CurrentFloor;
                    var goo = f.Mobs.Values.SingleOrDefault(m => m.IsBoss);
                    Assert.Equal(row.Skip(1).Select(int.Parse), new[] { d.CurrentDepth, d.TurnCount, h.Cell,
                        h.Hp, (int)h.Hunger.Level, h.Exp, h.Level, goo?.Cell ?? -1, goo?.Hp ?? -1,
                        goo?.PumpedUp ?? 0, f.IsLocked ? 1 : 0, h.KeyRing.GetCount(5, KeyKind.Worn) });
                    if (goo == null) continue;
                    var view = d.BuildViewSnapshot();
                    Assert.Equal(f.IsLocked, view.ActiveBoss != null);
                    if (f.IsLocked)
                    {
                        Assert.Null(Underfoot.StairAction(view, f.EntranceCell));
                        Assert.Null(Underfoot.StairAction(view, f.ExitCell));
                    }
                    Assert.Equal(f.Battle, view.Battle);
                    Assert.Equal(i == 364, view.AtSewerExit);
                    Assert.Equal(i >= 338, view.BossDefeated);
                    Assert.Equal(f.IsLocked ? TerrainType.Water : TerrainType.Entrance, f.Terrain[f.EntranceCell]);
                    Assert.Equal(i >= 363 ? TerrainType.UnlockedExit : TerrainType.LockedExit, f.Terrain[f.ExitCell]);
                    Assert.Equal(i == 338 ? 1 : 0, f.Items.Count(it => it.DefinitionId == ItemDefinitionId.WornKey));
                    var actual = (f.Battle, host.Context.GetModel<RandomModel>()!.CaptureForSave(Request().RunId),
                        f.Terrain[f.ExitCell], d.NextItemId);
                    if (compare) Assert.Equal(baseline[i], actual);
                    else baseline[i] = actual;
                    if (i is 258 or 274 or 275 or 338 or 339 or 363 or 364)
                        output.WriteLine($"row={i} {rows[i]} battle={f.Battle} exit={view.AtSewerExit}");
                }
            }
            try
            {
                await host.InitializeAsync();
                await LoadRouteProfile(host, dir);
                await Start();
                await Replay(364, resume);
                var floor = State().CurrentFloor;
                var hero = State().Hero!;
                var battle = floor.Battle!.Value;
                int items = State().NextItemId;
                Assert.False(battle.Qualified);
                Assert.Equal(1000 - 100 * battle.SlamsAtHero, battle.Score(true));
                await Act(HeroIntent.Descend());
                Assert.False(State().TryGetFloor(6, out _));
                Assert.Equal(360, State().TurnCount);
                Assert.True(State().BuildViewSnapshot().AtSewerExit);
                var path = new GridPathfinder();
                var mask = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: false);
                for (int n = 0; n < mask.Length && hero.Cell != floor.EntranceCell; n++)
                {
                    int cell = path.GetStep(floor.Size, hero.Cell, floor.EntranceCell, mask)!.Value;
                    await Act(HeroIntent.MoveTo(cell));
                    Assert.Equal(cell, hero.Cell);
                }
                Assert.Equal(floor.EntranceCell, hero.Cell);
                await Act(HeroIntent.Ascend());
                Assert.Equal(4, State().CurrentDepth);
                if (resume) await Reload();
                await Act(HeroIntent.Descend());
                Assert.Equal(5, State().CurrentDepth);
                Assert.Equal(battle, State().CurrentFloor.Battle);
                Assert.Equal(items, State().NextItemId);
                Assert.True(State().CurrentFloor.BossDefeated);
                Assert.False(State().CurrentFloor.IsLocked);
                Assert.Equal(TerrainType.UnlockedExit, State().CurrentFloor.Terrain[floor.ExitCell]);
                if (!resume) continue;

                await host.Context.SendCommandAsync(new EndRunCommand(Request(), "exit_reached"));
                await Start();
                await Replay(275, true);
                var lost = Request().RunId;
                for (int i = 0; i < 40 && !State().IsGameOver; i++) await Act(HeroIntent.Wait());
                Assert.True(State().IsGameOver);
                Assert.Equal(275, State().TurnCount);
                Assert.True(State().CurrentFloor.IsLocked);
                Assert.False(State().CurrentFloor.BossDefeated);
                Assert.DoesNotContain(State().CurrentFloor.Items, it => it.DefinitionId == ItemDefinitionId.WornKey);
                await host.Context.SendCommandAsync(new EndRunCommand(Request(), "defeat"));
                await Start();
                Assert.NotEqual(lost, Request().RunId);
                await Replay(198, true);
                Assert.Null(State().CurrentFloor.Battle);
                Assert.False(State().CurrentFloor.IsLocked);
            }
            finally
            {
                await host.DestroyAsync();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }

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
            await LoadRouteProfile(host, dir);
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
                if (resume && step is 67 or 95 or 119) await Reload();
                var state = State();
                var hero = state.Hero!;
                // 旧路线此时选中火线后方的 298，六步后才首次改变英雄落点。
                if (step == 74)
                    Assert.Equal(1067, state.CurrentFloor.Mobs.Values.Single(m => m.IsGhostTarget).TargetCell);
                int stage = hero.Quests.Hunt == null ? 0 : hero.Quests.Hunt.Processed ? 2 : 1;
                float[] actual = [state.CurrentDepth, state.TurnCount, hero.Cell, hero.Hp, hero.Hunger.Level, stage];
                output.WriteLine($"step={step} input={row[0]} state={string.Join(',', actual)}");
                Assert.Equal(row.Skip(1).Select(v => (float)int.Parse(v)), actual);
            }
            Assert.Equal(119, step);
            // 894 是陆地，两次淤泥各扣 50 分。
            Assert.Equal(900, State().Hero!.Quests.Hunt!.Score);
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
            Assert.Equal(123, State().TurnCount);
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
            if (seed == 11) await LoadRouteProfile(host, dir);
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
