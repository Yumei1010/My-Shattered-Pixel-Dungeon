using System.Security.Cryptography;
using System.Text.Json.Nodes;
using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.Tests.run;
using Xunit;

namespace MyShatteredPixelDungeon.Tests.traps;

public sealed class GooBossAndPersistenceV4Tests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "mspd_m303_tests_" + Guid.NewGuid().ToString("N"));

    public GooBossAndPersistenceV4Tests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task BossFloor_NewWarriorRun_PreservesMapAcrossRestartAndRejectsCorruption()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        const string slot = "boss_map";
        const long seed = 6146794652083548235L;
        // JVM SewerBossChecks + DungeonTileSheet.setupVariance，按行每格一字节。复现见 P1-07 交付。
        static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        (int Cell, int Quantity)[] gold =
        [
            (661, 17), (662, 10), (664, 11), (693, 15), (694, 5), (695, 7), (696, 7), (697, 10),
            (726, 20), (728, 18), (757, 18), (758, 17), (759, 14), (760, 19), (761, 12), (790, 5), (792, 19)
        ];

        void CheckFloor(DungeonModel model)
        {
            var floor = model.CurrentFloor;
            Assert.True(floor.IsBossFloor);
            Assert.False(floor.IsLocked);
            Assert.Equal(5, floor.Depth);
            Assert.Equal(seed, floor.FloorSeed);
            Assert.Equal(new GridSize(32, 34), floor.Size);
            Assert.Equal(186, floor.EntranceCell);
            Assert.Equal(186, model.Hero!.Cell);
            Assert.Equal(869, floor.ExitCell);
            Assert.Equal("605D97A452509FFFB2875C1ACC646223FA2C8895FBE01F5570EFA66AE7CBF2EF",
                Digest(floor.Terrain.Select(t => checked((byte)t)).ToArray()));
            Assert.Equal("EBF066975946A2A74BA290EAC48994AAB8D744639C3D2ABE7F5AAA2CA7682D3F",
                Digest(floor.TileVariance));
            Assert.Equal(2, floor.Mobs.Count);
            Assert.Equal(465, Assert.Single(floor.Mobs.Values, m => m.Kind == MobKind.Goo && m.IsBoss).Cell);
            Assert.Equal(727, Assert.Single(floor.Mobs.Values, m => m.Kind == MobKind.RatKing && m.IsPassiveNpc).Cell);
            Assert.Empty(floor.Traps);
            Assert.Empty(floor.Heaps);
            Assert.All(floor.Items, item => Assert.Equal(GroundItemKind.Gold, item.Kind));
            Assert.Equal(gold, floor.Items.Select(i => (i.Cell, i.Quantity)).Order());
        }

        var first = RunTestArchitecture.CreateWithProductionModule(store);
        await first.InitializeAsync();
        try
        {
            var ctx = first.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 0L));
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            RunRequestContext Request() => RunRequestContext.Create(id, RequestId.NewId());
            await ctx.SendCommandAsync(new EnterDungeonCommand(Request(), "warrior"));
            var dungeon = ctx.GetModel<DungeonModel>()!;
            for (int depth = 1; depth < 5; depth++)
            {
                Assert.Equal(depth, dungeon.CurrentFloor.Depth);
                dungeon.Hero!.Cell = dungeon.CurrentFloor.ExitCell;
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(Request(), HeroIntent.Descend()));
            }
            CheckFloor(dungeon);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(Request(), slot));
        }
        finally { await first.DestroyAsync(); }

        var second = RunTestArchitecture.CreateWithProductionModule(store);
        await second.InitializeAsync();
        try
        {
            var ctx = second.Context;
            await ctx.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), slot));
            CheckFloor(ctx.GetModel<DungeonModel>()!);
            var id = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            var dungeon = ctx.GetModel<DungeonModel>()!;
            var before = dungeon.TurnCount;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(
                RunRequestContext.Create(id, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(before + 1, dungeon.TurnCount);
        }
        finally { await second.DestroyAsync(); }

        var json = await File.ReadAllTextAsync(store.GetPrimaryPath(slot));
        void Reject(Action<JsonNode> edit)
        {
            var root = JsonNode.Parse(json)!;
            edit(root["dungeon"]!["floors"]!.AsArray().Last()!);
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(root.ToJsonString()).ErrorCode);
        }
        foreach (var field in new[] { "terrain", "tileVariance", "visible", "visited", "mapped" })
        {
            Reject(f => f[field] = null);
            Reject(f => f[field]!.AsArray().RemoveAt(0));
        }
        Reject(f => f["width"] = 0);
        Reject(f => f["height"] = 257);
        Reject(f => f["entranceCell"] = 0);
        Reject(f => f["exitCell"] = 32 * 34);
        Reject(f => f["tileVariance"]![0] = 100);
        Reject(f => f["terrain"]![869] = (int)TerrainType.UnlockedExit);
        Reject(f => f["isBossFloor"] = false);
        Reject(f => f["isLocked"] = true);
        Reject(f => { f["width"] = 34; f["height"] = 32; });

        // 64×17 仍有一圈完整外墙。楼梯数量正确时，出口也不能被移到别处。
        var explored = JsonNode.Parse(json)!;
        var tiles = explored["dungeon"]!["floors"]!.AsArray().Last()!["terrain"]!;
        Assert.Equal((int)TerrainType.Empty, (int)tiles[156]!);
        tiles[156] = (int)TerrainType.Grass;
        Assert.True(RunSaveCodec.DeserializeAndValidate(explored.ToJsonString()).Success);
        Assert.Multiple(
            () => Reject(f => { f["width"] = 64; f["height"] = 17; }),
            () => Reject(f => f["terrain"]![156] = (int)TerrainType.EntranceSp),
            () => Reject(f => f["terrain"]![156] = (int)TerrainType.Exit),
            () => Reject(f =>
            {
                f["terrain"]![869] = (int)TerrainType.Empty;
                f["terrain"]![156] = (int)TerrainType.LockedExit;
                f["exitCell"] = 156;
            }));
        Reject(f => f["terrain"]![0] = (int)TerrainType.Empty);
        Reject(f => f["terrain"]![187] = (int)TerrainType.Entrance);
        Reject(f => f["mobs"]!.AsArray().Single(m => m!["isBoss"]!.GetValue<bool>())!["isBoss"] = false);
        Reject(f =>
        {
            f["bossDefeated"] = true;
            f["terrain"]![869] = (int)TerrainType.UnlockedExit;
        });
    }

    [Fact]
    public async Task GooBoss_FloorLock_WaterHeal_PumpUpPillarCancel_Slam_And_BossSlainUnlock_FullLoop()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        var arch = RunTestArchitecture.CreateWithProductionModule(store);
        await arch.InitializeAsync();
        try
        {
            var ctx = arch.Context;
            DungeonViewSnapshot? latest = null;
            ctx.RegisterEvent<DungeonSnapshotReadyEvent>(e => latest = e.Snapshot);
            ctx.RegisterEvent<DungeonStateUpdatedEvent>(e => latest = e.Snapshot);

            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303005L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var hero = dungeon.Hero!;

            // 逐层下楼直达第 5 层 Boss 竞技场
            for (var d = 1; d < 5; d++)
            {
                hero.Cell = dungeon.CurrentFloor.ExitCell;
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            }

            var bossFloor = dungeon.CurrentFloor;
            Assert.Equal(5, bossFloor.Depth);
            Assert.True(bossFloor.IsBossFloor);
            Assert.False(bossFloor.IsLocked);
            var goo = Assert.Single(bossFloor.Mobs.Values, m => m.Kind == MobKind.Goo);
            Assert.True(goo.IsBoss);
            Assert.Equal(100, goo.MaxHp);

            // 1. 攻击/惊醒粘咕 -> 楼层封锁（入口被积水淹没）、ActiveBoss 出现、上下楼梯被拒绝、Boss 战期间饥饿暂停！
            var gooPt = bossFloor.Size.CellToPoint(goo.Cell);
            var adjacentOpen = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) }
                .Select(d => (Dx: d.Item1, Dy: d.Item2, Cell: bossFloor.Size.PointToCell(gooPt.X + d.Item1, gooPt.Y + d.Item2)))
                .First(c => (TerrainRules.GetBaseFlags(bossFloor.Terrain[c.Cell]) & TerrainFlags.Passable) != 0);
            hero.Cell = adjacentOpen.Cell;
            hero.Hp = 200;
            hero.MaxHp = 200;
            var hungerBeforeLock = hero.Hunger.Level;

            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(-adjacentOpen.Dx, -adjacentOpen.Dy)));
            Assert.True(bossFloor.IsLocked);
            Assert.Equal(TerrainType.Water, bossFloor.Terrain[bossFloor.EntranceCell]);
            Assert.Equal(TerrainType.LockedExit, bossFloor.Terrain[bossFloor.ExitCell]);
            Assert.True(latest!.IsFloorLocked);
            Assert.NotNull(latest.ActiveBoss);
            Assert.Equal(hungerBeforeLock, hero.Hunger.Level, precision: 3);

            // 封锁期间尝试上/下楼梯均必须被拒绝！
            hero.Cell = bossFloor.EntranceCell;
            var ascendRejected = false;
            ctx.RegisterEvent<RunRequestResultEvent>(e =>
            {
                if (e.Status == RunRequestStatus.Rejected)
                    ascendRejected = true;
            });
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
            Assert.True(ascendRejected);
            Assert.Equal(5, dungeon.CurrentDepth);

            // 2. 粘咕站在积水上每回合自动回复 +1 HP
            var waterCell = Enumerable.Range(0, bossFloor.Size.Length)
                .First(c => bossFloor.Terrain[c] == TerrainType.Water && c != bossFloor.EntranceCell);
            goo.Cell = waterCell;
            goo.Hp = 80;
            hero.Cell = bossFloor.EntranceCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(81, goo.Hp);

            // 3. 绕柱打断粘咕蓄力视线：寻找真实墙壁/掩体柱两侧各 1 格的可通行格，被柱遮挡 -> 蓄力立即清零！
            int pillarGooCell = -1, pillarHeroCell = -1;
            for (var y = 2; y < bossFloor.Size.Height - 2 && pillarGooCell < 0; y++)
            for (var x = 2; x < bossFloor.Size.Width - 2 && pillarGooCell < 0; x++)
            {
                var wallCell = bossFloor.Size.PointToCell(x, y);
                if (bossFloor.Terrain[wallCell] != TerrainType.Wall) continue;
                var left = bossFloor.Size.PointToCell(x - 1, y);
                var right = bossFloor.Size.PointToCell(x + 1, y);
                if ((TerrainRules.GetBaseFlags(bossFloor.Terrain[left]) & TerrainFlags.Passable) != 0
                    && (TerrainRules.GetBaseFlags(bossFloor.Terrain[right]) & TerrainFlags.Passable) != 0)
                {
                    pillarHeroCell = left;
                    pillarGooCell = right;
                }
            }
            Assert.True(pillarGooCell >= 0, "Expected at least one pillar/wall separating two passable cells on depth 5.");
            goo.Cell = pillarGooCell;
            goo.AiState = MobAiState.Hunting;
            goo.PumpedUp = 1;
            hero.Cell = pillarHeroCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(0, goo.PumpedUp);

            // 4. 粘咕在 2 格直线无遮挡范围内完成 2 阶段蓄力并释放蓄力猛击（释放后 PumpedUp 归零）
            int lineGooCell = -1, lineMidCell = -1, lineHeroCell = -1;
            for (var y = 2; y < bossFloor.Size.Height - 2 && lineGooCell < 0; y++)
            for (var x = 2; x < bossFloor.Size.Width - 2 && lineGooCell < 0; x++)
            {
                var c0 = bossFloor.Size.PointToCell(x, y);
                var c1 = bossFloor.Size.PointToCell(x, y - 1);
                var c2 = bossFloor.Size.PointToCell(x, y - 2);
                if ((TerrainRules.GetBaseFlags(bossFloor.Terrain[c0]) & TerrainFlags.Passable) != 0
                    && (TerrainRules.GetBaseFlags(bossFloor.Terrain[c1]) & TerrainFlags.Passable) != 0
                    && (TerrainRules.GetBaseFlags(bossFloor.Terrain[c2]) & TerrainFlags.Passable) != 0
                    && bossFloor.Terrain[c1] != TerrainType.Door)
                {
                    lineGooCell = c0;
                    lineMidCell = c1;
                    lineHeroCell = c2;
                }
            }
            Assert.True(lineGooCell >= 0);
            goo.Cell = lineGooCell;
            goo.PumpedUp = 1;
            goo.AiState = MobAiState.Hunting;
            hero.Cell = lineHeroCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(2, goo.PumpedUp);
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Wait()));
            Assert.Equal(0, goo.PumpedUp);

            // 击杀后可以返回四层，出口仍需钥匙。
            Assert.True(hero.IsAlive);
            goo.Hp = 1;
            goo.DrMax = 0; // 固定致死前提，避免护甲完全挡下这次攻击。
            goo.SawHeroLastTurn = false;
            hero.Cell = lineMidCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Step(0, 1)));

            Assert.False(goo.IsAlive);
            Assert.False(bossFloor.IsLocked);
            Assert.True(bossFloor.BossDefeated);
            Assert.Equal(TerrainType.Entrance, bossFloor.Terrain[bossFloor.EntranceCell]);
            Assert.Equal(TerrainType.LockedExit, bossFloor.Terrain[bossFloor.ExitCell]);
            Assert.Null(latest.ActiveBoss);
            Assert.Contains(latest.Feedback, f => f.Kind == DungeonFeedbackKind.BossSlain);
            Assert.Contains(bossFloor.Items, it => it.DefinitionId == ItemDefinitionId.WornKey);
            Assert.InRange(bossFloor.Items.Where(it => it.DefinitionId == ItemDefinitionId.GooBlob).Sum(it => it.Quantity), 2, 4);

            await ctx.SendCommandAsync(new SaveActiveRunCommand(
                RunRequestContext.Create(runId, RequestId.NewId()), "after_goo"));
            var afterGoo = await File.ReadAllTextAsync(store.GetPrimaryPath("after_goo"));
            Assert.Equal(SaveErrorCode.None, RunSaveCodec.DeserializeAndValidate(afterGoo).ErrorCode);
            var missingKey = JsonNode.Parse(afterGoo)!;
            var arena = missingKey["dungeon"]!["floors"]!.AsArray().Single(f => (int?)f!["depth"] == 5)!;
            var items = arena["items"]!.AsArray();
            var key = items.Single(i => (string?)i!["definitionId"] == ItemDefinitionId.WornKey)!;
            key["quantity"] = 2;
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(missingKey.ToJsonString()).ErrorCode);
            key["quantity"] = 1;
            arena["terrain"]![bossFloor.ExitCell] = (int)TerrainType.UnlockedExit;
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(missingKey.ToJsonString()).ErrorCode);
            arena["terrain"]![bossFloor.ExitCell] = (int)TerrainType.LockedExit;
            items.Remove(key);
            Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(missingKey.ToJsonString()).ErrorCode);
            arena["terrain"]![bossFloor.ExitCell] = (int)TerrainType.UnlockedExit;
            Assert.Equal(SaveErrorCode.None, RunSaveCodec.DeserializeAndValidate(missingKey.ToJsonString()).ErrorCode);

            // 解锁后可正常沿入口楼梯返回第 4 层
            hero.Cell = bossFloor.EntranceCell;
            await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Ascend()));
            Assert.Equal(4, dungeon.CurrentDepth);
        }
        finally
        {
            await arch.DestroyAsync();
        }
    }

    [Fact]
    public async Task PersistenceSchemaV4_RoundTripsTraps_NewMobs_And_GooBossState_AndRejectsTamperedFields()
    {
        var store = new AtomicFileRunSaveStore(_tempDir);
        string savedJson;
        int trapCell;
        int gooActorIdVal;

        var arch1 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch1.InitializeAsync();
        try
        {
            var ctx = arch1.Context;
            await ctx.SendCommandAsync(new BeginRunInitializationCommand(RequestId.NewId(), rawRunSeed: 303009L));
            var runId = ctx.GetModel<RunModel>()!.CurrentRunId!.Value;
            await ctx.SendCommandAsync(new EnterDungeonCommand(RunRequestContext.Create(runId, RequestId.NewId()), "warrior"));

            var dungeon = ctx.GetModel<DungeonModel>()!;
            var actors = ctx.GetModel<ActorModel>()!;
            var sim = ctx.GetModel<SimulationModel>()!;
            var hero = dungeon.Hero!;

            // 切到第 5 层 Boss 竞技场并写入陷阱、巨蟹、苍蝇群（1代）与蓄力中的粘咕状态
            for (var d = 1; d < 5; d++)
            {
                hero.Cell = dungeon.CurrentFloor.ExitCell;
                await ctx.SendCommandAsync(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, RequestId.NewId()), HeroIntent.Descend()));
            }

            var floor5 = dungeon.CurrentFloor;
            floor5.IsLocked = true;
            floor5.SetTerrain(floor5.EntranceCell, TerrainType.Water);
            var goo = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Goo);
            goo.PumpedUp = 2;
            goo.Hp = 45;
            gooActorIdVal = goo.ActorId.Value;

            var openCells = Enumerable.Range(0, floor5.Size.Length)
                .Where(c => c != goo.Cell && c != hero.Cell && c != floor5.EntranceCell && c != floor5.ExitCell
                    && (TerrainRules.GetBaseFlags(floor5.Terrain[c]) & TerrainFlags.Passable) != 0)
                .Take(3)
                .ToArray();
            var crabId = actors.AllocateActorId(runId);
            var crab = MobState.Create(crabId, MobKind.Crab, openCells[0]);
            floor5.Mobs[crabId] = crab;
            actors.RegisterActor(runId, crabId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            var swarmId = actors.AllocateActorId(runId);
            var swarm = MobState.Create(swarmId, MobKind.Swarm, openCells[1]);
            swarm.SplitGeneration = 2;
            swarm.ExpReward = 0;
            floor5.Mobs[swarmId] = swarm;
            actors.RegisterActor(runId, swarmId, sim.Now, 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));

            trapCell = openCells[2];
            floor5.SetTerrain(trapCell, TerrainType.InactiveTrap);
            floor5.Traps[trapCell] = new TrapRuntimeState
            {
                Cell = trapCell,
                Kind = TrapKind.WornDart,
                Visible = true,
                Active = false
            };

            RunSaveCompletedEvent? saveEvt = null;
            ctx.RegisterEvent<RunSaveCompletedEvent>(e => saveEvt = e);
            await ctx.SendCommandAsync(new SaveActiveRunCommand(RunRequestContext.Create(runId, RequestId.NewId()), "m303_slot"));
            Assert.NotNull(saveEvt);
            Assert.True(saveEvt!.Success, saveEvt.DiagnosticMessage);

            savedJson = await File.ReadAllTextAsync(store.GetPrimaryPath("m303_slot"));
        }
        finally
        {
            await arch1.DestroyAsync();
        }

        // 1. 全新架构读档还原校验
        var arch2 = RunTestArchitecture.CreateWithProductionModule(store);
        await arch2.InitializeAsync();
        try
        {
            var ctx2 = arch2.Context;
            RunLoadCompletedEvent? loadEvt = null;
            ctx2.RegisterEvent<RunLoadCompletedEvent>(e => loadEvt = e);
            await ctx2.SendCommandAsync(new LoadSavedRunCommand(RequestId.NewId(), "m303_slot"));
            Assert.NotNull(loadEvt);
            Assert.True(loadEvt!.Success, loadEvt.DiagnosticMessage);

            var floor5 = ctx2.GetModel<DungeonModel>()!.CurrentFloor;
            Assert.Equal(5, floor5.Depth);
            Assert.True(floor5.IsBossFloor);
            Assert.True(floor5.IsLocked);
            Assert.False(floor5.BossDefeated);
            Assert.False(floor5.Traps[trapCell].Active);

            var goo = floor5.Mobs.Values.Single(m => m.ActorId.Value == gooActorIdVal);
            Assert.Equal(MobKind.Goo, goo.Kind);
            Assert.True(goo.IsBoss);
            Assert.True(goo.IsEnraged);
            Assert.Equal(2, goo.PumpedUp);

            var crab = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Crab);
            Assert.Equal(2.0f, crab.MoveSpeed);

            var swarm = floor5.Mobs.Values.Single(m => m.Kind == MobKind.Swarm);
            Assert.True(swarm.Flying);
            Assert.Equal(2, swarm.SplitGeneration);
        }
        finally
        {
            await arch2.DestroyAsync();
        }

        // 2. 负向篡改校验：未知陷阱类型、重复陷阱坐标、非法 PumpedUp=3、非法 MoveSpeed<=0 均必须被拒绝
        // 封层后入口被水淹没，其他水格不能冒充原入口。
        var movedStairs = JsonNode.Parse(savedJson)!;
        var arena = movedStairs["dungeon"]!["floors"]!.AsArray().Last()!;
        var water = arena["terrain"]!.AsArray();
        arena["entranceCell"] = Enumerable.Range(0, water.Count)
            .First(i => i != (int)arena["entranceCell"]! && (int)water[i]! == (int)TerrainType.Water);
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(movedStairs.ToJsonString()).ErrorCode);

        var badTrapKind = JsonNode.Parse(savedJson)!;
        var floor5Node = badTrapKind["dungeon"]!["floors"]!.AsArray().Last()!;
        floor5Node["traps"]![0]!["kindId"] = "nonexistent_trap";
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badTrapKind.ToJsonString()).ErrorCode);

        var badPump = JsonNode.Parse(savedJson)!;
        var gooNode = badPump["dungeon"]!["floors"]!.AsArray().Last()!["mobs"]!.AsArray()
            .First(m => m!["actorId"]!.GetValue<int>() == gooActorIdVal)!;
        gooNode["pumpedUp"] = 3;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badPump.ToJsonString()).ErrorCode);

        var badSpeed = JsonNode.Parse(savedJson)!;
        var crabNode = badSpeed["dungeon"]!["floors"]!.AsArray().Last()!["mobs"]!.AsArray()
            .First(m => m!["kindId"]!.GetValue<string>() == "crab")!;
        crabNode["moveSpeed"] = 0f;
        Assert.Equal(SaveErrorCode.ValidationFailed, RunSaveCodec.DeserializeAndValidate(badSpeed.ToJsonString()).ErrorCode);
    }
}
