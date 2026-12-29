using System.Globalization;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.persistence;

public sealed partial class SewerCheckpointTests
{
    // 桌面新局从正式玩家档案进入，不能像 P4-04 那样先读档再回放，后者会额外推进一次版本。
    private sealed class DesktopRun : IAsyncDisposable
    {
        private readonly AtomicFileRunSaveStore _disk = new(Directory.CreateTempSubdirectory("desktop_").FullName);
        private readonly RunTestArchitecture _host;
        private readonly int _seed;
        public List<HeroIntentKind> Actions { get; } = [];

        public DesktopRun(int seed)
        {
            _host = RunTestArchitecture.CreateWithProductionModule(_disk);
            _seed = seed;
        }

        private RunModel Run => _host.Context.GetModel<RunModel>()!;
        private RunRequestContext Request => RunRequestContext.Create(Run.CurrentRunId!.Value, RequestId.NewId());
        public DungeonModel Dungeon => _host.Context.GetModel<DungeonModel>()!;

        public async Task Start()
        {
            // 与 profile_fixture.gd.unlocked 对齐。第 7 位为搜索页，第 14 至 17 位为炼金指南。
            ulong pages = _seed == 138 ? 0 : 1UL << 7;
            if (_seed == 295) pages |= 15UL << 14;
            var profile = new PlayerProgress { Badges = (PlayerBadges)7167, Pages = pages };
            var path = Directory.CreateDirectory(Path.Combine(_disk.RootDirectory, "profile"));
            await File.WriteAllTextAsync(Path.Combine(path.FullName, "progress.json"), JsonSerializer.Serialize(profile));
            await _host.InitializeAsync();
            await _host.Context.SendCommandAsync(new QueryPlayerProgressCommand(RequestId.NewId()));
            Assert.Equal(profile.Badges, _host.Context.GetModel<PlayerProgressModel>()!.Current!.Badges);
            await _host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: _seed));
            string customSeed = _seed.ToString(CultureInfo.InvariantCulture);
            await _host.Context.SendCommandAsync(new EnterDungeonCommand(Request, "warrior", customSeed: customSeed));
            Assert.Equal(2L, Run.StateRevision);
            Assert.Equal(pages, Dungeon.Hero!.Quests.Pages);
            Assert.Equal(customSeed, Dungeon.Hero.CustomSeed);
            Assert.Equal((1, 0, 20), (Dungeon.CurrentDepth, Dungeon.TurnCount, Dungeon.Hero.Hp));
        }

        public async ValueTask DisposeAsync()
        {
            try { await _host.DestroyAsync(); }
            finally { Directory.Delete(_disk.RootDirectory, recursive: true); }
        }

        public async Task Act(HeroIntent intent, bool rejected = false)
        {
            Actions.Add(intent.Kind);
            var request = Request;
            long before = Run.StateRevision;
            var results = new List<RunRequestResultEvent>();
            using var subscription = _host.Context.RegisterEvent<RunRequestResultEvent>(results.Add);
            await _host.Context.SendCommandAsync(new SubmitHeroIntentCommand(request, intent));
            var result = Assert.Single(results, e => e.RequestId == request.RequestId);
            Assert.Equal(request.RunId, result.RunId);
            Assert.Equal(rejected ? RunRequestStatus.Rejected : RunRequestStatus.Accepted, result.Status);
            Assert.Equal(rejected ? RunReasonCodes.InvalidTarget : RunReasonCodes.None, result.ReasonCode);
            Assert.Equal(before + (rejected ? 0 : 1), result.StateRevision);
            Assert.Equal(result.StateRevision, Run.StateRevision);
        }

        public async Task<RunSaveDocument> Capture()
        {
            var request = Request;
            RunSaveCompletedEvent? saved = null;
            using var subscription = _host.Context.RegisterEvent<RunSaveCompletedEvent>(e => saved = e);
            await _host.Context.SendCommandAsync(new SaveActiveRunCommand(request));
            Assert.NotNull(saved);
            Assert.True(saved.Success, saved.DiagnosticMessage);
            Assert.Equal(request.RequestId, saved.RequestId);
            string json = await File.ReadAllTextAsync(_disk.GetPrimaryPath(saved.SlotId));
            var candidate = RunSaveCodec.DeserializeAndValidate(json);
            Assert.True(candidate.Success, candidate.DiagnosticMessage);
            var document = JsonSerializer.Deserialize<RunSaveDocument>(json,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
            // 先证明 DTO 经正式序列化逐字节无损，再由 WriteReference 处理跨局元数据。
            Assert.Equal(json, RunSaveCodec.Serialize(document));
            Assert.Equal(request.RunId.Value, Guid.Parse(document.Run!.RunId));
            Assert.Equal(Run.StateRevision, document.Run.StateRevision);
            return document;
        }

        public async Task Play(int row, string key)
        {
            var view = Dungeon.BuildViewSnapshot();
            bool cancel = _seed == 295 && row is 42 or 74 or 138 or 197;
            Assert.Equal(cancel, key.EndsWith('!'));
            if (key == "E")
            {
                var stairs = Underfoot.StairAction(view, view.Hero.Cell);
                Assert.NotNull(stairs);
                await Act(stairs);
                return;
            }
            if (key == "F") { await Act(HeroIntent.Search()); return; }
            if (key == "5") { await Act(HeroIntent.RestStep()); return; }

            // 固定桌面回放的实际请求，行号从表首条动作起算，不含 11 的前缀。
            Assert.Equal(cancel ? 2 : 1, key.Length);
            int index = key[0] - '1';
            Assert.InRange(index, 0, 8);
            Assert.NotEqual(4, index);
            int dx = index % 3 - 1, dy = 1 - index / 3;
            var origin = view.Size.CellToPoint(view.Hero.Cell);
            int target = view.Size.PointToCell(origin.X + dx, origin.Y + dy);
            bool attack = (_seed, row) is (11, 32 or 33) or (51, 117 or 118);
            bool pickup = _seed == 295 && row is 339 or 340;
            bool walk = cancel || pickup || (_seed, row) is (295, 30 or 121 or 148 or 165 or 193)
                or (51, 34) or (11, 6 or 34 or 76 or 77 or 92 or 94 or 101) or (138, 10 or 11);
            // 方向落在物品或楼梯上才走 BeginWalk 分支。上方有敌人时改为指定目标攻击。
            Assert.Equal(walk || attack, view.KnownItems.Any(i => i.Cell == target && !i.Hidden) ||
                view.KnownHeaps.Any(h => h.Cell == target) || Underfoot.StairAction(view, target) != null);
            if (attack)
            {
                var enemy = Assert.Single(view.VisibleMobs, m => m.Cell == target);
                await Act(HeroIntent.Attack(enemy.ActorId, target));
                return;
            }
            await Act(walk ? HeroIntent.WalkTo(target) : HeroIntent.Step(dx, dy));
            if (pickup)
            {
                // 步行开始时选定物品，到达后只拾取原物品。
                var item = view.KnownItems.Last(i => i.Cell == target && !i.Hidden);
                Assert.Equal(target, Dungeon.Hero!.Cell);
                await Act(HeroIntent.PickUp(target, item.ItemId));
            }
        }
    }

    private void WriteDesktopActions(int seed, DesktopRun run, int count)
    {
        Assert.Equal(count, run.Actions.Count);
        output.WriteLine($"FAST003-ACTIONS seed={seed} intents={string.Join(',', run.Actions)}");
    }

    [Theory]
    [InlineData(295, "goo_p510", 364)]
    [InlineData(51, "ghost", 121)]
    [InlineData(11, "return", 104)]
    public async Task FAST003_DesktopRoute(int seed, string route, int count)
    {
        await using var run = new DesktopRun(seed);
        await run.Start();
        async Task Checkpoint(int step) => WriteReference(seed, step, await run.Capture(), "FAST003-DESKTOP");
        await Checkpoint(0);
        var dungeon = run.Dungeon;
        var hero = dungeon.Hero!;
        if (seed == 11)
        {
            await run.Act(HeroIntent.RestStep());
            await run.Act(HeroIntent.Search());
            await run.Act(HeroIntent.Step(1, 0));
            await run.Act(HeroIntent.Use(QuickItemKind.Waterskin), rejected: true);
            Assert.Equal((3, 487, 20), (dungeon.TurnCount, hero.Cell, hero.Hp));
            await Checkpoint(4);
            await run.Act(HeroIntent.RestStep());
            Assert.Equal((4, 487, 20), (dungeon.TurnCount, hero.Cell, hero.Hp));
            await Checkpoint(5);
        }
        string[] rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "fixtures", $"sewer_{route}.tsv"));
        Assert.Equal(count + 1, rows.Length);
        for (int i = 1; i <= count; i++)
        {
            var row = rows[i].Split('\t');
            await run.Play(i, row[0]);
            var floor = dungeon.CurrentFloor;
            var goo = floor.Mobs.Values.SingleOrDefault(m => m.IsBoss);
            int stage = hero.Quests.Hunt == null ? 0 : hero.Quests.Hunt.Processed ? 2 : 1;
            int[] extra = seed switch
            {
                295 => [hero.Exp, hero.Level, goo?.Cell ?? -1, goo?.Hp ?? -1, goo?.PumpedUp ?? 0,
                    floor.IsLocked ? 1 : 0, hero.KeyRing.GetCount(5, KeyKind.Worn)],
                51 => [stage],
                _ => [hero.Exp, hero.Level]
            };
            float[] actual = [dungeon.CurrentDepth, dungeon.TurnCount, hero.Cell, hero.Hp, hero.Hunger.Level, .. extra];
            var expected = row.Skip(1).Select(s => (float)int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            Assert.True(expected.SequenceEqual(actual),
                $"Seed {seed}, row {i}, input {row[0]} expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}].");
            if (row[0] == "E" || seed == 51 && i is 68 or 93 or 121 ||
                seed == 295 && i is 1 or 258 or 274 or 275 or 338 or 339 or 340 or 363 or 364)
                await Checkpoint(seed == 11 ? i + 5 : i);
        }
        if (seed == 295) Assert.True(dungeon.BuildViewSnapshot().AtSewerExit);
        if (seed == 51)
        {
            Assert.False(hero.GhostQuestCompleted);
            Assert.Equal(900, hero.Quests.Hunt!.Score);
            Assert.Equal(2, dungeon.BuildViewSnapshot().QuestOptions.Length);
        }
        WriteDesktopActions(seed, run, count + (seed switch { 295 => 2, 11 => 5, _ => 0 }));
    }

    [Fact]
    public async Task FAST003_DesktopFall()
    {
        const int seed = 138;
        await using var run = new DesktopRun(seed);
        await run.Start();
        async Task Checkpoint(int step) => WriteReference(seed, step, await run.Capture(), "FAST003-DESKTOP");
        await Checkpoint(0);
        var dungeon = run.Dungeon;
        var hero = dungeon.Hero!;
        const string walk = "21221221412";
        int[] cells = [432, 453, 475, 497, 518, 540, 562, 583, 582, 603, 625];
        for (int i = 0; i < walk.Length; i++)
        {
            await run.Play(i + 1, walk[i].ToString());
            Assert.Equal((1, i + 1, cells[i], 20), (dungeon.CurrentDepth, dungeon.TurnCount, hero.Cell, hero.Hp));
            Assert.Equal(i + 1, hero.Hunger.Level);
        }
        // 有敌人在场，经过口粮与药剂时均不自动拾取。C 只拾取脚下的药剂。
        var potion = Assert.Single(dungeon.CurrentFloor.Items,
            item => item.Cell == hero.Cell && item.DefinitionId == ItemDefinitionId.PotionLevitation);
        Assert.Equal(4, potion.ItemId);
        Assert.Contains(dungeon.CurrentFloor.Items, item => item.Cell == 603 && item.DefinitionId == ItemDefinitionId.Ration);
        Assert.Null(hero.Belongings.FindInBackpack(potion.ItemId));
        await Checkpoint(11);
        await run.Act(HeroIntent.PickUp(hero.Cell, potion.ItemId));
        Assert.Equal(ItemDefinitionId.PotionLevitation, hero.Belongings.FindInBackpack(potion.ItemId)!.DefinitionId);
        Assert.Equal((12, 625, 20), (dungeon.TurnCount, hero.Cell, hero.Hp));
        await Checkpoint(12);
        await run.Act(HeroIntent.UseItem(potion.ItemId));
        Assert.Equal((13, 625, 20), (dungeon.TurnCount, hero.Cell, hero.Hp));
        await run.Act(HeroIntent.Step(0, 1));
        Assert.Equal((14, 647, 20), (dungeon.TurnCount, hero.Cell, hero.Hp));
        Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
        Assert.Equal(TerrainType.Chasm, dungeon.CurrentFloor.Terrain[hero.Cell]);
        await Checkpoint(14);
        for (int turn = 15; turn <= 32; turn++)
        {
            Assert.Equal((1, 647), (dungeon.CurrentDepth, hero.Cell));
            await run.Act(HeroIntent.RestStep());
            Assert.Equal(turn, dungeon.TurnCount);
            Assert.Equal(turn, hero.Hunger.Level);
        }
        Assert.Equal((2, 321, 4), (dungeon.CurrentDepth, hero.Cell, hero.Hp));
        Assert.True(hero.IsAlive);
        Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
        Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Cripple));
        Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Bleeding));
        await Checkpoint(32);
        WriteDesktopActions(seed, run, 32);
    }
}
