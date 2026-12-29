using System.Text.Json;
using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.persistence;

public sealed partial class SewerCheckpointTests(ITestOutputHelper output)
{
    // 只在分叉处落盘。其余输入借用正式保存命令取完整 DTO，不向生产系统增加测试入口。
    private sealed class Probe(AtomicFileRunSaveStore disk) : IRunSaveStore, IAsyncDisposable
    {
        private RunTestArchitecture? _host;
        public RunTestArchitecture Host => _host ??= RunTestArchitecture.CreateWithProductionModule(this);
        public DungeonModel Dungeon => Host.Context.GetModel<DungeonModel>()!;
        public RunRequestContext Request => RunRequestContext.Create(Host.Context.GetModel<RunModel>()!.CurrentRunId!.Value, RequestId.NewId());
        private RunSaveDocument? _sample;

        public async Task Start(long seed)
        {
            await Host.InitializeAsync();
            await Begin(seed);
        }

        // Probe 拦截逐步快照，没有玩家档案目录。先用正式文件存储生成出生档，再从该存档连续复跑两遍。
        public async Task StartRoute(long seed)
        {
            _host = RunTestArchitecture.CreateWithProductionModule(disk);
            await Host.InitializeAsync();
            await SewerTestProfile.LoadKnownSearch(Host, disk.RootDirectory, laboratory: seed == 295);
            await Begin(seed);
            await Host.Context.SendCommandAsync(new SaveActiveRunCommand(Request));
            await Load();
            Assert.NotEqual(0UL, Dungeon.Hero!.Quests.Pages & JournalPages.Unlock(ItemDefinitionId.GuidePage, 0));
        }

        public async Task Begin(long seed)
        {
            await Host.Context.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: seed));
            await Host.Context.SendCommandAsync(new EnterDungeonCommand(Request, "warrior"));
        }

        public Task Act(HeroIntent intent) => Host.Context.SendCommandAsync(new SubmitHeroIntentCommand(Request, intent));

        public async Task<RunSaveDocument> Capture(bool write)
        {
            _sample = null;
            await Host.Context.SendCommandAsync(new SaveActiveRunCommand(Request, write ? "slot_1" : "probe"));
            return Assert.IsType<RunSaveDocument>(_sample);
        }

        public async Task Load()
        {
            await DisposeAsync();
            await Host.InitializeAsync();
            RunLoadCompletedEvent? result = null;
            Host.Context.RegisterEvent<RunLoadCompletedEvent>(e => result = e);
            await Host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "slot_1"));
            Assert.True(result?.Success, result?.DiagnosticMessage);
        }

        public long NextLong()
        {
            var copy = new RuleRandomContext(0);
            copy.RestoreStack(Host.Context.GetModel<RandomModel>()!.CaptureForSave(Request.RunId));
            return copy.NextLong();
        }

        public async Task<SaveWriteResult> WriteSlotAsync(string slotId, RunSaveDocument document, SaveSlotSummary summary, CancellationToken token)
        {
            var result = slotId == "probe" ? SaveWriteResult.Ok(summary) :
                await disk.WriteSlotAsync(slotId, document, summary, token);
            Assert.True(result.Success, result.DiagnosticMessage);
            _sample = document;
            return result;
        }

        public Task<SaveReadResult<ValidatedRunSaveCandidate>> ReadSlotAsync(string slotId, CancellationToken token) => disk.ReadSlotAsync(slotId, token);
        public Task<SaveReadResult<SaveSlotSummary>> ReadSummaryAsync(string slotId, CancellationToken token) => disk.ReadSummaryAsync(slotId, token);
        public Task<bool> DeleteSlotAsync(string slotId, CancellationToken token) => disk.DeleteSlotAsync(slotId, token);
        public async ValueTask DisposeAsync()
        {
            if (_host != null) await _host.DestroyAsync();
            _host = null;
        }
    }

    // FAST-003 跨进程比较同种子的不同新局。保留版本、调度、随机栈和所有模拟数据。
    private void WriteReference(long seed, int step, RunSaveDocument document, string marker = "FAST003")
    {
        var normalized = document with { SavedAtUtc = "", Run = document.Run! with { RunId = "" } };
        string json = RunSaveCodec.Serialize(normalized).ReplaceLineEndings("\n");
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json));
        output.WriteLine($"{marker} seed={seed} step={step} sha256={Convert.ToHexString(hash)}");
    }

    [Fact]
    public async Task FAST003_WarriorDrinksFoundPotionAndFallsOnExpiry()
    {
        var dir = Directory.CreateTempSubdirectory("fall_route_");
        try
        {
            await using var run = new Probe(new AtomicFileRunSaveStore(dir.FullName));
            await run.Start(138);
            var dungeon = run.Dungeon;
            var hero = dungeon.Hero!;
            const string walk = "21221221412";
            WriteReference(138, 0, await run.Capture(false));
            foreach (char key in walk)
                await run.Act(HeroIntent.Step((key - '1') % 3 - 1, 1 - (key - '1') / 3));
            Assert.Equal(625, hero.Cell);
            var potion = Assert.IsType<ItemInstance>(
                hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.PotionLevitation));
            WriteReference(138, 11, await run.Capture(false));
            await run.Act(HeroIntent.UseItem(potion.ItemId));
            await run.Act(HeroIntent.Step(0, 1));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            Assert.Equal(647, hero.Cell);
            Assert.Equal(TerrainType.Chasm, dungeon.CurrentFloor.Terrain[hero.Cell]);
            WriteReference(138, 13, await run.Capture(false));
            for (int step = 14; step <= 31; step++)
            {
                Assert.Equal(1, dungeon.CurrentDepth);
                await run.Act(HeroIntent.Wait());
            }
            Assert.Equal((2, 31, 1037, 3), (dungeon.CurrentDepth, dungeon.TurnCount, hero.Cell, hero.Hp));
            Assert.True(hero.IsAlive);
            Assert.False(BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Cripple));
            Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Bleeding));
            WriteReference(138, 31, await run.Capture(false));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(11, "return", 104)]
    [InlineData(51, "ghost", 121)]
    [InlineData(295, "goo", 364)]
    public async Task P404_SameRunAtEveryInput(long seed, string route, int count)
    {
        var dir = Directory.CreateTempSubdirectory("checkpoint_");
        try
        {
            var disk = new AtomicFileRunSaveStore(dir.FullName);
            await using var run = new Probe(disk);
            await run.StartRoute(seed);
            var trace = new List<(HeroIntent Intent, bool Save, long Next, string State)>();
            static string Fingerprint(RunSaveDocument doc, int loads)
            {
                // 每次恢复激活单独增加一次版本，写盘时间不参与模拟。
                var normal = doc with { SavedAtUtc = "", Run = doc.Run! with
                    { StateRevision = doc.Run.StateRevision - loads } };
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(normal)));
            }

            async Task Record(HeroIntent intent, bool save)
            {
                await run.Act(intent);
                var next = run.NextLong();
                var document = await run.Capture(false);
                trace.Add((intent, save, next, Fingerprint(document, 0)));
                if (save || trace.Count == 1 || seed == 295 && trace.Count == 258)
                    WriteReference(seed, trace.Count, document);
            }

            var start = await run.Capture(true);
            var initial = Fingerprint(start, 0);
            WriteReference(seed, 0, start);
            if (seed == 11)
            {
                await Record(HeroIntent.Wait(), false);
                await Record(HeroIntent.Search(), false);
                await Record(HeroIntent.Step(1, 0), false);
                await Record(HeroIntent.Use(QuickItemKind.Waterskin), true);
                await Record(HeroIntent.Wait(), false);
            }
            string[] rows = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "fixtures", $"sewer_{route}.tsv"));
            Assert.Equal(count + 1, rows.Length);
            for (int i = 1; i <= count; i++)
            {
                var row = rows[i].Split('\t');
                int key = row[0][0] - '1';
                var intent = row[0] switch
                {
                    "E" => run.Dungeon.Hero!.Cell == run.Dungeon.CurrentFloor.ExitCell ? HeroIntent.Descend() : HeroIntent.Ascend(),
                    "F" => HeroIntent.Search(),
                    "5" => HeroIntent.Wait(),
                    _ => HeroIntent.Step(key % 3 - 1, 1 - key / 3)
                };
                bool stairs = row[0] == "E" || i < count && rows[i + 1][0] == 'E';
                await Record(intent, stairs || i == 10 || seed == 51 && i is 68 or 93 or 121
                    || seed == 295 && i is 274 or 275 or 337 or 338 or 339 or 363 or 364);
                Assert.Equal(int.Parse(row[1]), run.Dungeon.CurrentDepth);
                Assert.Equal(int.Parse(row[2]), run.Dungeon.TurnCount);
                Assert.Equal(int.Parse(row[3]), run.Dungeon.Hero!.Cell);
            }
            if (seed == 51)
            {
                await Record(run.Dungeon.BuildViewSnapshot().QuestOptions.First().Intent, true);
                Assert.True(run.Dungeon.Hero!.GhostQuestCompleted);
            }

            // GFramework 同一时刻只能有一个活动宿主。回放沿用原命令，禁止按读档后的状态重选。
            await run.Load();
            int loads = 1;
            Assert.Equal(initial, Fingerprint(await run.Capture(false), loads));
            foreach (var (index, step) in trace.Index())
            {
                await run.Act(step.Intent);
                if (step.Save)
                {
                    Assert.Equal(step.State, Fingerprint(await run.Capture(true), loads));
                    await run.Load();
                    loads++;
                }
                var state = Fingerprint(await run.Capture(false), loads);
                var next = run.NextLong();
                output.WriteLine($"seed={seed} step={index + 1} input={step.Intent.Kind} reload={step.Save} next={next} state={state}");
                Assert.Equal(step.Next, next);
                Assert.Equal(step.State, state);
            }
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData("terminal")]
    [InlineData("deathCause")]
    [InlineData("missingVisit")]
    [InlineData("duplicateVisit")]
    [InlineData("phantomVisit")]
    [InlineData("lostReturn")]
    [InlineData("reorderedReturn")]
    [InlineData("heroPriority")]
    [InlineData("mobPriority")]
    [InlineData("registration")]
    [InlineData("action")]
    [InlineData("actor")]
    [InlineData("item")]
    [InlineData("clock")]
    [InlineData("turn")]
    [InlineData("heroTick")]
    [InlineData("mobTick")]
    [InlineData("mobTime")]
    [InlineData("heroBorder")]
    [InlineData("mobBorder")]
    [InlineData("stairsOverlap")]
    [InlineData("missingExit")]
    [InlineData("awayEntrance")]
    [InlineData("damageCarry")]
    [InlineData("regenCarry")]
    [InlineData("delayedTick")]
    public async Task P404_InvalidBoundaryNeverActivates(string fault)
    {
        var dir = Directory.CreateTempSubdirectory("invalid_checkpoint_");
        try
        {
            var disk = new AtomicFileRunSaveStore(dir.FullName);
            await using var run = new Probe(disk);
            await run.Start(11);
            if (fault is "lostReturn" or "reorderedReturn" or "awayEntrance")
            {
                run.Dungeon.Hero!.Cell = run.Dungeon.CurrentFloor.ExitCell;
                await run.Act(HeroIntent.Descend());
                await run.Act(HeroIntent.Ascend());
                Assert.Equal(1, run.Dungeon.CurrentDepth);
                Assert.Equal(2, run.Dungeon.CaptureFloors().Length);
            }
            var saved = await run.Capture(true);
            await run.Host.Context.SendCommandAsync(new SuspendRunCommand(run.Request));
            var bad = JsonNode.Parse(RunSaveCodec.Serialize(saved))!;
            var dungeon = bad["dungeon"]!;
            var header = bad["run"]!;
            var visits = header["visitedFloors"]!.AsArray();
            var actors = bad["actors"]!;
            var entries = actors["entries"]!;
            var floor = dungeon["floors"]![0]!;
            switch (fault)
            {
                case "heroBorder": dungeon["hero"]!["cell"] = 0; break;
                case "mobBorder": floor["mobs"]![0]!["cell"] = 0; break;
                case "stairsOverlap": floor["exitCell"] = floor["entranceCell"]!.GetValue<int>(); break;
                case "missingExit": floor["terrain"]![floor["exitCell"]!.GetValue<int>()] = (int)TerrainType.Wall; break;
                case "awayEntrance": dungeon["floors"]![1]!["entranceCell"] = 0; break;
                case "damageCarry": dungeon["hero"]!["hungerPartialDamage"] = 1.01f; break;
                case "regenCarry": dungeon["hero"]!["hungerPartialRegen"] = 1f; break;
                case "delayedTick": dungeon["hero"]!["nextBuffTickTime"] = 100f; break;
                case "terminal": dungeon["isGameOver"] = true; break;
                case "deathCause": dungeon["deathCauseZh"] = "defeat"; break;
                case "missingVisit": visits.Clear(); break;
                case "duplicateVisit": visits.Add(visits[0]!.DeepClone()); break;
                case "phantomVisit": visits.Add(new JsonObject { ["depth"] = 5, ["branch"] = 0 }); break;
                case "lostReturn": visits.RemoveAt(1); break;
                case "reorderedReturn":
                    visits.Insert(0, visits[1]!.DeepClone());
                    visits.RemoveAt(2);
                    break;
                case "heroPriority": entries[0]!["priority"] = -20; break;
                case "mobPriority": entries[1]!["priority"] = 100; break;
                case "registration": dungeon["nextRegistrationOrder"] = long.MaxValue; break;
                case "action": header["nextActionSequence"] = long.MaxValue; break;
                case "actor": actors["nextActorIdValue"] = int.MaxValue; break;
                case "item": dungeon["nextItemId"] = int.MaxValue; break;
                case "turn": dungeon["turnCount"] = int.MaxValue; break;
                case "heroTick": dungeon["hero"]!["nextBuffTickTime"] = 1 << 24; break;
                case "mobTick": dungeon["floors"]![0]!["mobs"]![0]!["nextBuffTickTime"] = 1 << 24; break;
                case "mobTime": entries[1]!["time"] = 1 << 24; break;
                case "clock":
                    header["simulationNow"] = float.MaxValue;
                    foreach (var e in entries.AsArray()) e!["time"] = float.MaxValue;
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
            await File.WriteAllTextAsync(disk.GetPrimaryPath("bad"), bad.ToJsonString());
            RunLoadCompletedEvent? result = null;
            run.Host.Context.RegisterEvent<RunLoadCompletedEvent>(e => result = e);
            await run.Host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "bad"));
            Assert.Equal(SaveErrorCode.ValidationFailed, result!.ErrorCode);
            Assert.False(run.Dungeon.HasActiveDungeon);
            Assert.Equal(RunLifecycle.NoRun, run.Host.Context.GetModel<RunModel>()!.Lifecycle);
            Assert.False(run.Host.Context.GetModel<RandomModel>()!.HasContext);
            await run.Host.Context.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "slot_1"));
            Assert.True(result.Success, result.DiagnosticMessage);
            Assert.Equal(saved.Run!.RunId, run.Request.RunId.Value.ToString());
            await run.Act(HeroIntent.Wait());
            Assert.Equal(1, run.Dungeon.TurnCount);
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task P404_ReturningMobDoesNotSpendBuffTimeOnAnotherFloor(bool reload)
    {
        var dir = Directory.CreateTempSubdirectory("return_clock_");
        try
        {
            await using var run = new Probe(new AtomicFileRunSaveStore(dir.FullName));
            await run.Start(11);
            var mob = run.Dungeon.CurrentFloor.Mobs.Values.First(m => m.IsAlive && !m.IsPassiveNpc);
            var id = mob.ActorId;
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 7);
            run.Dungeon.Hero!.Cell = run.Dungeon.CurrentFloor.ExitCell;
            await run.Act(HeroIntent.Descend());
            Assert.Equal(2, run.Dungeon.CurrentDepth);
            for (int t = 0; t < 3; t++) await run.Act(HeroIntent.Wait());
            if (reload)
            {
                await run.Capture(true);
                await run.Load();
            }
            await run.Act(HeroIntent.Ascend());
            Assert.Equal(1, run.Dungeon.CurrentDepth);
            if (reload)
            {
                await run.Capture(true);
                await run.Load();
            }
            var returned = run.Dungeon.CurrentFloor.Mobs[id];
            Assert.Equal(7, BuffRules.GetBuff(returned.Buffs, BuffKind.Paralysis)!.Remaining);
            await run.Act(HeroIntent.Wait());
            Assert.Equal(4, run.Dungeon.TurnCount);
            Assert.Equal(6, BuffRules.GetBuff(returned.Buffs, BuffKind.Paralysis)!.Remaining);

            // 一条输入仍可跨过多个本层逻辑拍。
            BuffRules.ApplyDurationBuff(run.Dungeon.Hero!.Buffs, BuffKind.Slow, 3);
            await run.Act(HeroIntent.Wait());
            Assert.Equal(6, run.Host.Context.GetModel<SimulationModel>()!.Now);
            Assert.Equal(4, BuffRules.GetBuff(returned.Buffs, BuffKind.Paralysis)!.Remaining);
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(ItemDefinitionId.Ankh)]
    [InlineData(ItemDefinitionId.BlessedAnkh)]
    public async Task P404_OnlyFullResurrectionResetsHungerAndRegeneration(string charm)
    {
        var dir = Directory.CreateTempSubdirectory("revival_");
        try
        {
            await using var run = new Probe(new AtomicFileRunSaveStore(dir.FullName));
            await run.Start(2);
            var hero = run.Dungeon.Hero!;
            hero.Hp = 1;
            hero.Warrior = hero.Warrior with { Cooldown = 100, Shield = 0, Barrier = 0 };
            hero.Hunger.Level = HeroHungerState.StarvingThreshold;
            hero.Hunger.PartialDamage = 1;
            hero.Hunger.PartialRegen = .75f;
            hero.Hunger.BerrySeedPending = true;
            Assert.True(hero.Belongings.TryCollect(ItemInstance.Create(
                run.Dungeon.AllocateItemId(run.Request.RunId), charm, 1, 0, true, false)));
            await run.Capture(true);
            await run.Load();
            await run.Act(HeroIntent.Wait());
            hero = run.Dungeon.Hero!;
            Assert.Equal(.75f, hero.Hunger.PartialRegen);
            Assert.InRange(hero.Hunger.PartialDamage, .019f, .021f);
            bool full = charm == ItemDefinitionId.Ankh;
            Assert.Equal(full, hero.PendingResurrection);
            if (full)
            {
                await run.Capture(true);
                await run.Load();
                await run.Act(HeroIntent.Resurrect());
            }
            await run.Capture(true);
            await run.Load();
            hero = run.Dungeon.Hero!;
            Assert.Equal(full ? 20 : 5, hero.Hp);
            Assert.True(hero.Hunger.BerrySeedPending);
            Assert.Equal(full ? 0 : HeroHungerState.StarvingThreshold, hero.Hunger.Level);
            Assert.Equal(full ? 0 : .75f, hero.Hunger.PartialRegen);
            Assert.Equal(full ? 0 : .02f, hero.Hunger.PartialDamage, 5);
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ItemDefinitionId.Ankh)]
    [InlineData(ItemDefinitionId.BlessedAnkh)]
    public async Task P404_FallThroughSaveAndResolveDeathOnce(string? charm)
    {
        var dir = Directory.CreateTempSubdirectory("fall_checkpoint_");
        try
        {
            var disk = new AtomicFileRunSaveStore(dir.FullName);
            await using var run = new Probe(disk);
            await run.Start(2);
            var id = run.Request.RunId;
            var hero = run.Dungeon.Hero!;
            var floor = run.Dungeon.CurrentFloor;
            hero.Cell = Enumerable.Range(0, floor.Size.Length).First(c =>
                floor.Size.IsInteriorCell(c) && floor.Terrain[c] == TerrainType.Chasm);
            hero.Hp = 1;
            hero.Warrior = hero.Warrior with { Cooldown = 100, Shield = 0, Barrier = 0 };
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 1);
            if (charm != null)
                Assert.True(hero.Belongings.TryCollect(ItemInstance.Create(run.Dungeon.AllocateItemId(id), charm, 1, 0, true, false)));
            await run.Capture(true);
            await run.Load();
            await run.Act(HeroIntent.Wait());
            Assert.Equal(2, run.Dungeon.CurrentDepth);
            hero = run.Dungeon.Hero!;
            Assert.Equal(charm == null, run.Dungeon.IsGameOver);
            Assert.Equal(charm == ItemDefinitionId.Ankh, hero.PendingResurrection);
            if (charm == null)
            {
                Assert.Equal(0, hero.Hp);
                Assert.Equal(SimulationPhase.Stopped, run.Host.Context.GetModel<SimulationModel>()!.Phase);
                await run.Act(HeroIntent.Wait());
                Assert.Equal(1, run.Dungeon.TurnCount);
                await run.Host.Context.SendCommandAsync(new DeleteSaveSlotCommand(RequestId.NewId(), "slot_1"));
                await run.Host.Context.SendCommandAsync(new EndRunCommand(run.Request, "defeat"));
                Assert.False(run.Dungeon.HasActiveDungeon);
                Assert.False(run.Host.Context.GetModel<RandomModel>()!.HasContext);
                Assert.Empty(dir.GetFiles());
                await run.Begin(2);
                Assert.NotEqual(id, run.Request.RunId);
                Assert.Single(run.Dungeon.CaptureFloors());
                Assert.False(run.Dungeon.IsGameOver);
                Assert.Null(run.Dungeon.DeathCauseZh);
                Assert.Equal(20, run.Dungeon.Hero!.Hp);
                Assert.Equal(0, run.Dungeon.TurnCount);
                return;
            }
            await run.Capture(true);
            await run.Load();
            hero = run.Dungeon.Hero!;
            if (charm == ItemDefinitionId.Ankh)
            {
                Assert.True(hero.PendingResurrection);
                await run.Act(HeroIntent.Wait());
                Assert.Equal(1, run.Dungeon.TurnCount);
                await run.Act(HeroIntent.Resurrect());
                Assert.Equal(hero.MaxHp, hero.Hp);
                Assert.Single(run.Dungeon.CurrentFloor.Heaps.Values, h => h.Kind == GroundHeapKind.LostBackpack);
            }
            else
            {
                Assert.Equal(5, hero.Hp);
                Assert.True(BuffRules.HasBuff(hero.Buffs, BuffKind.Invulnerability));
            }
            await run.Capture(true);
            await run.Load();
            var before = run.NextLong();
            await run.Act(HeroIntent.Resurrect());
            Assert.Equal(before, run.NextLong());
            Assert.Equal(id, run.Request.RunId);
            Assert.False(run.Dungeon.Hero!.PendingResurrection);
            Assert.Equal(0, run.Dungeon.Hero.Belongings.CountByDefinition(charm));
            await run.Act(HeroIntent.Wait());
            Assert.Equal(2, run.Dungeon.TurnCount);
        }
        finally { dir.Delete(true); }
    }
}
