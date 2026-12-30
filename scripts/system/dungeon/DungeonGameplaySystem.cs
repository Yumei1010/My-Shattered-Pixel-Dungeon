using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.pathfinding;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// 无 Godot 依赖的核心地牢探索与回合战斗系统（M2）：
/// - 全部写入经 RunSessionSystem 串行门与故障边界保护；
/// - 整合 SewerFloorGenerator、GridPathfinder、ShadowCaster、SimulationScheduler、CombatRules 与 RandomModel；
/// - 执行结束后在串行门内发布不可变 DungeonViewSnapshot 供桌面端视图渲染。
/// </summary>
public sealed partial class DungeonGameplaySystem(
    RunSessionSystem session,
    ICqrsRuntime cqrs,
    IEventBus events,
    RunModel runModel,
    SimulationModel simModel,
    ActorModel actorModel,
    RandomModel randomModel,
    PlayerProgressModel playerProgress,
    DungeonModel dungeonModel)
{
    private static string LogSubject(MobState mob) =>
        mob.StatueArmor != null ? "ArmoredStatue" :
        mob.Variant == MobVariant.None ? mob.Kind.ToString() : mob.Variant.ToString();

    private readonly GridPathfinder _pathfinder = new();
    private readonly SimulationScheduler _scheduler = new();

    public Task EnterDungeonAsync(RunRequestContext context, string heroClassId, CancellationToken cancellationToken = default,
        StarterOptions? options = null, string? customSeed = null, bool tutorial = false) =>
        EnterDungeonCoreAsync(context, heroClassId, cancellationToken, null, options, customSeed, tutorial);

    private async Task EnterDungeonCoreAsync(RunRequestContext context, string heroClassId,
        CancellationToken cancellationToken, Func<HeroBelongingsState, int>? prepareLoadout, StarterOptions? options = null,
        string? customSeed = null, bool tutorial = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        DungeonViewSnapshot? snapshotToPublish = null;

        await session.ExecuteSerializedOperationAsync(
            context,
            "EnterDungeon",
            async scope =>
            {
                // 幂等重入：若该局已处于 Active 且地牢已生成，直接返回当前快照。
                if (runModel.Lifecycle == RunLifecycle.Active && dungeonModel.BoundRunId == context.RunId && dungeonModel.HasActiveDungeon)
                {
                    snapshotToPublish = dungeonModel.BuildViewSnapshot(simulationNow: simModel.Now);
                    return RunOperationOutcome.Accepted(stateChanged: false, timeConsumed: false);
                }

                if (runModel.Lifecycle != RunLifecycle.Starting)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"EnterDungeon requires Starting lifecycle, got '{runModel.Lifecycle}'.");
                }

                if (randomModel.BoundRunId != context.RunId || !randomModel.HasContext)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.StaleRun,
                        "RandomModel is not initialized for this RunId.");
                }

                if (!DungeonSeed.Matches(customSeed, randomModel.RootSeed!.Value))
                    return RunOperationOutcome.Rejected(RunReasonCodes.InvalidRequest, "Custom seed does not match the run.");
                scope.EnterStage("generate_sewer_depth_1");
                var profile = HeroClassProfiles.GetOrDefault(heroClassId);
                var belongings = new HeroBelongingsState();
                int firstFloorItemId = prepareLoadout?.Invoke(belongings) ?? 1;
                var data = SewerFloorGenerator.GenerateFirst(randomModel.RootSeed!.Value, belongings.Identification,
                    profile.Id, FloorTrinkets.Capture(belongings));
                // 触媒追加在开局装备之后分配 ID，避免已有快捷槽和开发重放的实例编号整体偏移。
                var catalyst = data.GroundItems.FirstOrDefault(s => s.DefinitionId == ItemDefinitionId.TrinketCatalyst);
                if (catalyst.Quantity > 0) data = data with { GroundItems = data.GroundItems.Remove(catalyst) };
                var (floor, nextStarterItemId, nextActorId) = BuildFloorRuntimeState(
                    data, simModel.Now, firstFloorItemId, actorModel.NextActorIdValue);
                if (prepareLoadout is null)
                    belongings.InitializeStarterEquipment(profile.Id, () => checked(nextStarterItemId++), options);
                if (catalyst.Quantity > 0)
                    floor.Items.Add(GroundItemState.FromItemInstance(catalyst.CreateInstance(nextStarterItemId++), catalyst.Cell));
                var hero = new HeroState
                {
                    ActorId = ActorId.Create(nextActorId),
                    Belongings = belongings,
                    HeroClassId = profile.Id,
                    CustomSeed = customSeed,
                    Quests = new() { Pages = playerProgress.Current?.Pages ?? 0 },
                    Milestones = new() { ReadPages = playerProgress.Current?.ReadPages ?? 0, TracksTotals = true },
                    Warrior = profile.Id == "warrior" ? new() { SealSeen = options?.AllowArmor ?? true, PouchGranted = true } : new(),
                    NameZh = profile.NameZh,
                    Cell = floor.EntranceCell
                };

                bool intro = tutorial && customSeed == null && profile.Id == "warrior" && (hero.Milestones.ReadPages & 1) == 0;
                PlaceDocuments(data, floor, hero.Quests.Pages, ref nextStarterItemId, intro ? hero : null);
                if (intro) BeginTutorial(data, floor, hero);
                scope.EnterStage("initialize_dungeon_model");
                dungeonModel.InitializeForRun(context.RunId, hero, floor);
                scope.MarkMutated();

                dungeonModel.AppendLog(context.RunId, "_你降入了地牢的第1层。_", new(AdventureAction.Descend, Amount: 1));

                scope.EnterStage("schedule_floor_actors_and_fov");
                RecomputeHeroFov(floor, hero);
                RebuildActorScheduleForCurrentFloor(context.RunId, simModel, actorModel, dungeonModel);

                scope.EnterStage("activate_run_model");
                await cqrs.SendAsync(new ActivateRunModelCommand(context.RunId, floor.FloorId)).ConfigureAwait(false);

                await RecordProgressAsync(context, hero).ConfigureAwait(false);
                snapshotToPublish = dungeonModel.BuildViewSnapshot(simulationNow: simModel.Now);
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            cancellationToken: cancellationToken,
            onResult: result =>
            {
                if (snapshotToPublish is not null)
                    events.Publish(new DungeonSnapshotReadyEvent(context.RequestId, context.RunId, result.StateRevision, snapshotToPublish));
            }).ConfigureAwait(false);
    }

    public Task RequestDungeonSnapshotAsync(RequestId requestId) =>
        session.RequestProjectionAsync(requestId, () =>
        {
            var snapshot = runModel.Lifecycle == RunLifecycle.Active && runModel.CurrentRunId is { } id
                           && dungeonModel.HasActiveDungeon && dungeonModel.BoundRunId == id
                ? dungeonModel.BuildViewSnapshot(simulationNow: simModel.Now)
                : null;
            return new DungeonSnapshotReadyEvent(requestId, runModel.CurrentRunId, runModel.StateRevision, snapshot);
        });

    public async Task SubmitHeroIntentAsync(RunRequestContext context, HeroIntent intent, CancellationToken cancellationToken = default, int pumpBudget = 256,
        Action<AttackCue>? presentAttack = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pumpBudget);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(intent);

        DungeonViewSnapshot? updatedSnapshot = null;

        await session.ExecuteSerializedOperationAsync(
            context,
            $"SubmitHeroIntent:{intent.Kind}",
            async scope =>
            {
                if (runModel.Lifecycle != RunLifecycle.Active)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        $"Cannot submit hero intent while lifecycle is '{runModel.Lifecycle}'.");
                }

                if (!dungeonModel.HasActiveDungeon || dungeonModel.BoundRunId != context.RunId || dungeonModel.Hero is not { } hero)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.StaleRun,
                        "No active dungeon matches this RunId.");
                }

                if (dungeonModel.IsGameOver || !hero.IsAlive)
                {
                    return RunOperationOutcome.Rejected(
                        RunReasonCodes.InvalidLifecyclePhase,
                        "Hero is already dead; restart or end run.");
                }

                if (!randomModel.HasContext || randomModel.BoundRunId != context.RunId)
                    throw new InvalidOperationException("RandomModel rule context is unavailable.");

                // 阅读和笔记不推进时间，即使英雄麻痹也不能触发战斗。
                if (intent.Kind is HeroIntentKind.WriteItemNote or HeroIntentKind.WriteJournalNote or HeroIntentKind.ReadJournalPage)
                {
                    bool read = intent.Kind == HeroIntentKind.ReadJournalPage;
                    scope.EnterStage(read ? "read_journal_page" : "write_note");
                    bool noteAccepted = intent.Kind switch
                    {
                        HeroIntentKind.ReadJournalPage => TryReadPage(hero, intent.SlotIndex),
                        HeroIntentKind.WriteJournalNote => TryWriteJournalNote(hero, intent.JournalEdit),
                        _ => TryWriteNote(hero, intent)
                    };
                    if (!noteAccepted)
                        return RunOperationOutcome.Rejected(RunReasonCodes.InvalidTarget,
                            read ? "Journal page is unavailable or already read." : "Note is invalid, stale or full.");
                    scope.MarkMutated();
                    await cqrs.SendAsync(new AdvanceRunRevisionCommand(context.RunId)).ConfigureAwait(false);
                    if (read) await RecordProgressAsync(context, hero).ConfigureAwait(false);
                    updatedSnapshot = dungeonModel.BuildViewSnapshot(simulationNow: simModel.Now);
                    return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
                }

                IRandomStream rng = new RunBoundRandomStream(randomModel, context.RunId);

                var feedback = new List<DungeonFeedbackEvent>();
                var previousBadges = hero.Milestones.Badges;
                var walks = new VisibleWalks();
                scope.EnterStage("execute_hero_intent");

                var attacks = new AttackGate(context.RunId, simModel, presentAttack, cancellationToken);
                var frozen = FrozenHourglass(hero);
                var forcedWait = !hero.PendingResurrection && BuffRules.IsParalyzed(hero.Buffs);
                var (accepted, timeCost, floorChanged, rejectReason, rejectMessage) = forcedWait
                    ? (true, 1f, false, null, null)
                    : ExecuteHeroAction(attacks, scope, context.RunId, intent, dungeonModel, actorModel, simModel,
                        randomModel, rng, feedback);

                if (!accepted)
                {
                    return RunOperationOutcome.Rejected(
                        rejectReason ?? RunReasonCodes.InvalidTarget,
                        rejectMessage ?? $"Hero intent '{intent.Kind}' could not be executed.");
                }

                scope.MarkMutated();
                if (attacks.Pending && !await attacks.CompleteAsync().ConfigureAwait(false))
                    timeCost = 0f;

                // 武器命中可能在表现回调后才触发。先完成攻击和扣费，再由同一操作切层。
                if (dungeonModel.CurrentFloor.CurseReturnDepth is { } returnDepth)
                {
                    dungeonModel.CurrentFloor.CurseReturnDepth = null;
                    if (hero.IsAlive && !hero.PendingResurrection && !dungeonModel.CurrentFloor.IsLocked)
                        floorChanged = TransitionToDepth(scope, context.RunId, returnDepth, false,
                            dungeonModel, actorModel, simModel, randomModel, feedback, teleport: true).FloorChanged;
                }
                if (hero.Quests.Amulet == AmuletStage.Choosing) timeCost = 0;
                WarriorRules.Guard(hero);
                // Hero.rest 用固定一拍。普通行动只在此处计入迟缓或寒气，沙漏与时间气泡也扣相同耗时。
                if (!floorChanged && timeCost > 0 && (forcedWait || intent.Kind is not (HeroIntentKind.RestStep or HeroIntentKind.Rest)))
                    timeCost = HeroActionCost(hero, simModel.Now, timeCost);
                if (!floorChanged)
                    SettleFreeze(context.RunId, dungeonModel, hero, actorModel, simModel, rng, feedback, frozen, ref timeCost);
                if (!floorChanged && timeCost > 0f && BuffRules.GetBuff(hero.Buffs, BuffKind.TimeBubble) is { } bubble)
                {
                    if (!BuffRules.SpendTimeBubble(bubble, timeCost))
                        EndTimeBubble(context.RunId, dungeonModel, dungeonModel.CurrentFloor, hero, actorModel, simModel, rng, feedback);
                    timeCost = 0;
                }
                if (!floorChanged && timeCost > 0f)
                {
                    scope.EnterStage("advance_hero_time_and_pump_mobs");
                    await AdvanceHeroAndPumpMobsAsync(attacks, context.RunId, pumpBudget, forcedWait,
                        intent.Kind == HeroIntentKind.Rest && !forcedWait, timeCost, dungeonModel, simModel, actorModel, rng, feedback, walks).ConfigureAwait(false);
                    if (hero.IsAlive && !hero.PendingResurrection && IsFalling(dungeonModel.CurrentFloor, hero))
                    {
                        dungeonModel.CurrentFloor.PitTriggered = false;
                        var fall = TransitionToDepth(scope, context.RunId, dungeonModel.CurrentDepth + 1, true,
                            dungeonModel, actorModel, simModel, randomModel, feedback, falling: true);
                        floorChanged = fall.FloorChanged;
                        if (!floorChanged)
                        {
                            dungeonModel.AppendLog(context.RunId, fall.RejectMessage!);
                            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Levitation, 1f);
                        }
                    }
                }
                if (floorChanged)
                {
                    scope.EnterStage("record_floor_transition");
                    await cqrs.SendAsync(new SetRunCurrentFloorCommand(context.RunId, dungeonModel.CurrentFloor.FloorId)).ConfigureAwait(false);
                }
                else
                {
                    RecomputeHeroFov(dungeonModel.CurrentFloor, hero);

                    scope.EnterStage("advance_run_revision");
                    await cqrs.SendAsync(new AdvanceRunRevisionCommand(context.RunId)).ConfigureAwait(false);
                }

                await RecordProgressAsync(context, hero, previousBadges, feedback).ConfigureAwait(false);
                updatedSnapshot = dungeonModel.BuildViewSnapshot(feedback, simModel.Now);
                if (!floorChanged) updatedSnapshot = walks.Attach(updatedSnapshot);
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: timeCost > 0f);
            },
            cancellationToken: cancellationToken,
            onResult: result =>
            {
                if (updatedSnapshot is not null)
                    events.Publish(new DungeonStateUpdatedEvent(context.RequestId, context.RunId, result.StateRevision, updatedSnapshot));
            }).ConfigureAwait(false);
    }

    private bool TryWriteJournalNote(HeroState hero, JournalNoteChange? change)
    {
        if (hero.PendingResurrection || change == null) return false;
        var notes = hero.JournalNotes;
        int index = change.Index;
        if (change.Previous is { } old)
        {
            if ((uint)index >= notes.Length || notes[index] != old) return false;
            if (change.Next is { } edited && (edited.Depth != old.Depth || edited.DefinitionId != old.DefinitionId ||
                edited.ItemsBefore != old.ItemsBefore))
                return false;
            notes = change.Next == null ? notes.RemoveAt(index) : notes.SetItem(index, change.Next);
        }
        else
        {
            if (index != -1 || change.Next is not { ItemsBefore: 0 }) return false;
            notes = notes.Add(change.Next with { ItemsBefore = hero.ItemNotes.Length });
        }
        if (!JournalNote.Valid(notes, hero.ItemNotes, runModel.CaptureVisitedFloors().Max(f => f.Depth))) return false;
        hero.JournalNotes = notes;
        return true;
    }

    private bool TryWriteNote(HeroState hero, HeroIntent intent)
    {
        if (intent.Note is not { } change || hero.PendingResurrection ||
            change.Title != null && !ItemNote.ValidText(change.Title, change.Body)) return false;
        var notes = hero.ItemNotes;
        if (change.Previous is { } original)
        {
            // 日志允许编辑已经消耗的物品。须匹配原记录，过期的编辑不能覆写新内容。
            int index = notes.IndexOf(original);
            if (intent.ItemId != original.ItemId) return false;
            if (index < 0)
            {
                // 背包中也能点开按外观建立的类别笔记，保留原来绑定的类型。
                if (original.ItemId != 0) return false;
                var linked = hero.JournalNotes.FirstOrDefault(n => n.ForItem() == original);
                if (linked == null) return false;
                int linkIndex = hero.JournalNotes.IndexOf(linked);
                return TryWriteJournalNote(hero, new(linkIndex, linked, change.Title == null
                    ? null : linked with { Title = change.Title, Body = change.Body }));
            }
            hero.ItemNotes = change.Title == null ? notes.RemoveAt(index) :
                notes.SetItem(index, original with { Title = change.Title, Body = change.Body });
            if (change.Title == null)
            {
                for (int i = 0; i < hero.JournalNotes.Length; i++)
                {
                    var entry = hero.JournalNotes[i];
                    if (entry.ItemsBefore > index)
                        hero.JournalNotes = hero.JournalNotes.SetItem(i, entry with { ItemsBefore = entry.ItemsBefore - 1 });
                }
            }
            return true;
        }
        if (change.Title == null || notes.Length + hero.JournalNotes.Length >= ItemNote.Limit ||
            intent.ItemId == HeroIntent.WaterskinQuickSlotItemId && !hero.HasWaterskin) return false;
        var id = intent.ItemId;
        var definition = id == HeroIntent.WaterskinQuickSlotItemId ? ItemDefinitionId.Waterskin :
            hero.Belongings.FindOwnedAnywhere(id)?.DefinitionId;
        if (!ItemCatalog.TryGet(definition, out var def) || notes.Any(n => n.Matches(id, def.Id)) ||
            hero.JournalNotes.Any(n => n.DefinitionId == definition)) return false;
        hero.ItemNotes = notes.Add(ItemNote.Create(id, def, change.Title, change.Body));
        return true;
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteHeroAction(
        AttackGate attacks,
        RunOperationScope scope,
        RunId runId,
        HeroIntent intent,
        DungeonModel dungeon,
        ActorModel actors,
        SimulationModel simulation,
        RandomModel randomModel,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;

        // 换层在临时对象上装配，提交前失败仍可继续原局。
        var kind = intent.Kind;
        bool alchemy = kind is HeroIntentKind.Brew or HeroIntentKind.EnergizeItem or HeroIntentKind.CancelAlchemy or HeroIntentKind.ChooseTrinket;
        if (hero.Alchemy.Choice != null && kind != HeroIntentKind.ChooseTrinket)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请先选择饰品。");
        if (!alchemy && hero.ToolkitId != 0 && (kind != HeroIntentKind.UseArtifact || intent.ItemId != hero.ToolkitId ||
            intent.Action != ArtifactAction.CloseBrew))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请先关闭炼金工具箱。");
        if (hero.PendingResurrection || kind == HeroIntentKind.Resurrect)
            return ResolveResurrection(runId, dungeon, floor, hero, actors, simulation, randomModel, intent, rng);
        if (hero.PendingScroll != null || kind == HeroIntentKind.ResolveScroll)
        {
            if (hero.PendingScroll is not { } pending || kind != HeroIntentKind.ResolveScroll || intent.ItemId != pending.ItemId)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "卷轴选择已失效或尚未完成。");
            return ResolvePendingScroll(scope, runId, dungeon, floor, hero, actors, simulation, randomModel, rng,
                pending, intent, feedback);
        }
        if (hero.PendingPotion != null || kind == HeroIntentKind.ResolvePotion)
        {
            if (hero.PendingPotion is not { } pending || kind != HeroIntentKind.ResolvePotion || intent.ItemId != pending.ItemId)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "药剂选择已失效或尚未完成。");
            return ChoosePotion(runId, dungeon, floor, hero, rng, pending.DefinitionId, intent, feedback);
        }
        if (hero.Quests.Amulet == AmuletStage.Choosing && kind is not (HeroIntentKind.EndWithAmulet or HeroIntentKind.KeepAmulet))
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请先决定是否带着护符离开。");
        if (floor.FloorId is { Branch: 1, Depth: >= 11 and <= 14 } && kind is HeroIntentKind.DropItem or HeroIntentKind.ThrowItem &&
            hero.Belongings.FindOwnedAnywhere(intent.ItemId)?.DefinitionId == ItemDefinitionId.Pickaxe)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "矿洞中不能丢下镐子。");
        if (hero.Quests.Amulet == AmuletStage.Ascending && kind is HeroIntentKind.DropItem or HeroIntentKind.ThrowItem
            && hero.Belongings.FindInBackpack(intent.ItemId)?.DefinitionId == ItemDefinitionId.Amulet)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "返程期间不能放下护符。");
        if (hero.Deposit != null && kind == HeroIntentKind.UseItem &&
            hero.Belongings.FindInBackpack(intent.ItemId)?.DefinitionId == ItemDefinitionId.ScrollPassage)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "请使用逃脱水晶离开金库。");
        if (kind == HeroIntentKind.UseItem && floor.Depth > 1 && !floor.IsLocked
            && hero.Belongings.FindInBackpack(intent.ItemId)?.DefinitionId == ItemDefinitionId.ScrollPassage
            && hero.Belongings.Artifact(ItemDefinitionId.UnstableSpellbook) is not { Cursed: true }
            && CanRead(hero) && NoScrollTarget(intent))
        {
            var result = TransitionToDepth(scope, runId, 1, true, dungeon, actors, simulation, randomModel, feedback);
            if (result.Accepted)
                FinishReading(hero, intent.ItemId, ItemDefinitionId.ScrollPassage, feedback);
            return result;
        }
        if (kind == HeroIntentKind.UseItem && intent.SlotIndex == 1 &&
            hero.Belongings.FindInBackpack(intent.ItemId) is { DefinitionId: ItemDefinitionId.BeaconOfReturning } beacon)
        {
            if (hero.Alchemy.Beacon is not { } dest || hero.MagicImmune || intent.TargetItemId != 0 ||
                intent.TargetCell != -1 || dest.Branch != floor.FloorId.Branch ||
                dest.Depth != floor.Depth && (floor.IsLocked || dest.Branch != 0) ||
                !dungeon.TryGetFloor(new model.world.FloorId(dest.Depth, dest.Branch), out var arrivalFloor) ||
                !arrivalFloor.Size.IsInteriorCell(dest.Cell) || (arrivalFloor.GetCachedFlags()[dest.Cell] & TerrainFlags.Passable) == 0 ||
                FindAliveMobAt(arrivalFloor, dest.Cell) != null)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "信标位置不可到达。");
            bool change = dest.Depth != floor.Depth;
            if (change)
            {
                var result = TransitionToDepth(scope, runId, dest.Depth, false, dungeon, actors, simulation, randomModel,
                    feedback, beaconCell: dest.Cell);
                if (!result.Accepted) return result;
            }
            hero.Cell = dest.Cell;
            if (beacon.Quantity == 1) hero.Alchemy = hero.Alchemy with { Beacon = null };
            hero.Belongings.ConsumeForConversion(beacon, 1);
            return (true, change ? 0 : 1, change, null, null);
        }
        if (kind == HeroIntentKind.MoveToCell && intent.TargetCell == hero.Cell && !floor.Plants.ContainsKey(hero.Cell))
        {
            if (hero.Cell == floor.ExitCell) kind = HeroIntentKind.DescendStairs;
            else if (hero.Cell == floor.EntranceCell && floor.Depth > 1) kind = HeroIntentKind.AscendStairs;
        }

        if (kind is HeroIntentKind.DescendStairs or HeroIntentKind.AscendStairs && BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "缠绕期间无法使用楼梯。");

        switch (kind)
        {
            case HeroIntentKind.Jump:
                if (intent.JumpFrom is not { } origin || origin.Depth != floor.Depth || origin.Cell != hero.Cell ||
                    !RequiresJump(floor, hero, simulation.Now, intent.TargetCell))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                return TransitionToDepth(scope, runId, floor.Depth + 1, true, dungeon, actors, simulation, randomModel,
                    feedback, falling: true, jumpTarget: intent.TargetCell);
            case HeroIntentKind.DescendStairs:
                if (hero.Cell != floor.ExitCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "需要站在向下楼梯上才能前往下一层。");
                if (floor.IsLocked)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，出口楼梯已被封锁！击败粘咕后方可解除。");
                return TransitionToDepth(scope, runId, floor.Depth + 1, arrivingFromAbove: true, dungeon, actors, simulation, randomModel, feedback);

            case HeroIntentKind.AscendStairs:
                if (hero.Cell != floor.EntranceCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "需要站在向上楼梯上才能返回上一层。");
                if (floor.IsLocked)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，入口楼梯已被封锁！击败粘咕后方可解除。");
                if (floor.Depth == 1 && hero.Belongings.CountByDefinition(ItemDefinitionId.Amulet) > 0)
                    return WinWithAmulet(runId, dungeon, hero);
                if (floor.Depth <= 1)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "没有拿到 _Yendor 护符_ 之前无法离开地牢。");
                return TransitionToDepth(scope, runId, floor.Depth - 1, arrivingFromAbove: false, dungeon, actors, simulation, randomModel, feedback);
        }

        // Hero、Floor 和物品集合可被规则直接修改，异常时不能依赖外层模型的版本号。
        return scope.ExecuteInPlace(() => ExecuteInPlaceIntent(attacks, runId, intent, dungeon, actors, simulation, rng, feedback));
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteInPlaceIntent(
        AttackGate attacks,
        RunId runId, HeroIntent intent, DungeonModel dungeon, ActorModel actors,
        SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;
        switch (intent.Kind)
        {
            case HeroIntentKind.Brew:
            case HeroIntentKind.EnergizeItem:
            case HeroIntentKind.CancelAlchemy:
            case HeroIntentKind.ChooseTrinket:
                return ExecuteAlchemy(runId, dungeon, hero, floor, intent, rng);
            case HeroIntentKind.RapierLunge:
                return ExecuteRapierLunge(attacks, runId, dungeon, floor, hero, actors, simulation, rng, intent, feedback);
            case HeroIntentKind.PickaxeStrike:
                if (hero.HeroClassId != "duelist" || hero.Quests.WeaponCharge < 1 ||
                    hero.EquippedWeapon is not { DefinitionId: ItemDefinitionId.Pickaxe } pick || pick.ItemId != intent.ItemId ||
                    !floor.Mobs.TryGetValue(intent.TargetActor, out var enemy) || enemy.Cell != intent.TargetCell ||
                    !IsEnemy(enemy) || !floor.Visibility.IsVisible(enemy.Cell) || !floor.Size.AreAdjacent(hero.Cell, enemy.Cell) ||
                    BuffRules.IsCharmedBy(hero.Buffs, enemy.ActorId.Value) || BuffRules.HasBuff(enemy.Buffs, BuffKind.Invisibility))
                    return (false, 0, false, RunReasonCodes.InvalidTarget, "镐击需要装备镐子、充能和相邻的可见敌人。");
                if (hero.EffectiveStrength < hero.WeaponStrReq)
                    return (false, 0, false, RunReasonCodes.InvalidTarget, "你的力量不足以使用这把武器的武技。");
                return ExecuteHeroStepIntoCell(attacks, runId, dungeon, floor, hero, actors, simulation, rng,
                    intent.TargetCell, feedback, strike: HeroIntentKind.PickaxeStrike);
            case HeroIntentKind.ClaimGhostReward:
                return ClaimGhostReward(runId, dungeon, floor, hero, actors, intent);
            case HeroIntentKind.ClaimMirror:
                if (floor.Vault is not { Mirror: int mirror } || mirror != intent.TargetCell || hero.Deposit == null ||
                    hero.Quests.MirrorUsed || !floor.Size.AreAdjacent(hero.Cell, mirror) ||
                    hero.Belongings.FindInBackpack(intent.ItemId)?.DefinitionId != ItemDefinitionId.EscapeCrystal)
                    return (false, 0, false, RunReasonCodes.InvalidTarget, "无法领取镜中奖励。");
                var gift = VaultMirrorRules.CreateReward(hero.HeroClassId, dungeon.AllocateItemId(runId), rng);
                if (!hero.Belongings.TryCollect(gift)) PlaceLooseItem(floor, gift, hero.Cell);
                hero.Quests = hero.Quests with { MirrorUsed = true };
                dungeon.AppendLog(runId, $"你从镜中取出 _{gift.Definition.NameZh}_。");
                return (true, 1, false, null, null);
            case HeroIntentKind.EscapeVault:
                return EscapeVault(runId, dungeon, hero, floor, actors, simulation, intent, feedback);
            case HeroIntentKind.GiveWandmaker:
            case HeroIntentKind.Mine:
            case HeroIntentKind.GiveSmith:
            case HeroIntentKind.OpenTokenDoor:
                return QuestAction(runId, dungeon, hero, floor, actors, intent);
            case HeroIntentKind.WearMaskRandomly:
            case HeroIntentKind.WearMask:
            case HeroIntentKind.EndWithAmulet:
            case HeroIntentKind.KeepAmulet:
            case HeroIntentKind.BeginAscent:
                return UseMilestone(runId, dungeon, hero, floor, intent, rng);
            case HeroIntentKind.TrainRandomTalent:
                if (!WarriorRules.TrainRandom(hero, intent.TalentTier, intent.ExpectedRank, intent.Quantity, rng))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);
            case HeroIntentKind.TrainTalent:
            case HeroIntentKind.DetachSeal:
            case HeroIntentKind.AffixSeal:
                if (hero.HeroClassId != "warrior")
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                var bag = hero.Belongings;
                var source = bag.FindOwnedAnywhere(intent.ItemId);
                int rank = hero.Warrior.Rank(WarriorTalent.RunicTransference);
                if (intent.Kind == HeroIntentKind.TrainTalent)
                {
                    if (!WarriorRules.Train(hero, intent.Talent, intent.ExpectedRank))
                        return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                }
                else if (intent.Kind == HeroIntentKind.DetachSeal)
                {
                    if (source == null || SealRules.Detach(source, rank) is not { } seal)
                        return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                    if (!bag.TryCollect(seal)) floor.Items.Add(GroundItemState.FromItemInstance(seal, hero.Cell));
                }
                else if (source == null || bag.FindOwnedAnywhere(intent.TargetItemId) is not { } armor
                    || !SealRules.Affix(bag, source, armor, rank, intent.GlyphChoice))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);

            case HeroIntentKind.RestStep:
            case HeroIntentKind.Rest:
                WarriorRules.Rest(hero);
                hero.JustMovedThroughDoor = false;
                return (true, 1f, false, null, null);

            case HeroIntentKind.Attack:
                if (!floor.Mobs.TryGetValue(intent.TargetActor, out var target) || !target.IsAlive
                    || target.Cell != intent.TargetCell || !floor.Visibility.IsVisible(target.Cell)
                    || BuffRules.IsCharmedBy(hero.Buffs, target.ActorId.Value)
                    || BuffRules.HasBuff(target.Buffs, BuffKind.Invisibility))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                goto case HeroIntentKind.MoveToCell;

            case HeroIntentKind.OpenHeap:
            {
                // SPD 4.0.3 Hero.actOpenChest。相邻即可打开，内容物留在原格供下一次选择。
                int cell = intent.TargetCell;
                if (intent.Heap is not { } expectedHeap || expectedHeap.Depth != floor.Depth ||
                    !floor.Size.ContainsCell(cell) ||
                    cell != hero.Cell && !floor.Size.AreAdjacent(hero.Cell, cell) ||
                    !floor.Visibility.IsVisible(cell) && !floor.Visibility.IsVisited(cell) && !floor.Visibility.IsMapped(cell) ||
                    !floor.Heaps.TryGetValue(cell, out var heap) || heap.Kind != expectedHeap.Kind ||
                    FindAliveMobAt(floor, cell) != null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                if (ChestInterference(hero, floor, cell, rng)) return (true, 2f, false, null, null);
                bool opened = TryOpenHeapAtCell(runId, dungeon, floor, hero, actors, simulation, cell, rng, feedback);
                if (opened) hero.JustMovedThroughDoor = false;
                return (true, opened ? 1f : 0f, false, null, null);
            }
            case HeroIntentKind.PickUp:
            {
                // 与投影的堆顶顺序一致。迟到请求不得改收新掉落或下层物品。
                if (intent.TargetCell != hero.Cell || floor.Heaps.ContainsKey(hero.Cell) ||
                    floor.Items.LastOrDefault(i => i.Cell == hero.Cell && !i.Hidden) is not { } top ||
                    top.ItemId != intent.ItemId)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                TryPickupAtCell(runId, dungeon, floor, hero, hero.Cell, feedback, selected: top);
                if (floor.Items.Contains(top)) return (true, 0f, false, null, null);
                hero.JustMovedThroughDoor = false;
                return (true, 1f, false, null, null);
            }

            case HeroIntentKind.WaitTurn:
                hero.JustMovedThroughDoor = false;
                if (ChestInterference(hero, floor, hero.Cell, rng)) return (true, 2f, false, null, null);
                TryOpenHeapAtCell(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
                TryPickupAtCell(runId, dungeon, floor, hero, hero.Cell, feedback);
                return (true, 1.0f, false, null, null);

            case HeroIntentKind.SearchAround:
                hero.JustMovedThroughDoor = false;
                PerformSearch(runId, dungeon, floor, hero, rng, feedback, intentional: true);
                return (true, 2.0f, false, null, null);

            case HeroIntentKind.UseQuickItem:
                return ExecuteUseQuickItem(runId, dungeon, floor, hero, actors, simulation, rng, intent.QuickItem, feedback);

            case HeroIntentKind.EquipItem:
                return ExecuteEquipItem(runId, dungeon, hero, intent.ItemId, feedback);

            case HeroIntentKind.UseArtifact:
            case HeroIntentKind.UnequipArtifact:
                return ExecuteArtifact(runId, dungeon, hero, floor, actors, simulation, rng, intent, feedback);

            case HeroIntentKind.UnequipWeapon:
                return ExecuteUnequip(runId, dungeon, hero, isArmor: false, feedback);

            case HeroIntentKind.UnequipArmor:
                return ExecuteUnequip(runId, dungeon, hero, isArmor: true, feedback);

            case HeroIntentKind.UnequipRing:
                return ExecuteUnequipRing(runId, dungeon, hero, intent.SlotIndex, feedback);

            case HeroIntentKind.UseItem:
                if (hero.Belongings.FindInBackpack(intent.ItemId) is { Definition.Category:
                    ItemCategory.Elixir or ItemCategory.Brew or ItemCategory.Spell or ItemCategory.AlchemyMaterial } product)
                    return UseAlchemyProduct(runId, dungeon, hero, floor, actors, simulation, rng, product, intent, feedback);
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, intent, feedback);

            case HeroIntentKind.WearCrown:
            case HeroIntentKind.WearCrownRandomly:
            case HeroIntentKind.ChooseArmorAbility:
            {
                int? crownId = intent.Kind == HeroIntentKind.ChooseArmorAbility ? null : intent.ItemId;
                bool randomChoice = intent.Kind == HeroIntentKind.WearCrownRandomly;
                if (randomChoice != (intent.Ability == null)
                    || !hero.TryChooseArmorAbility(intent.TargetItemId, crownId, intent.Ability, rng))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请确认穿戴的护甲和可选能力。");
                dungeon.AppendLog(runId, $"你为 _{hero.ArmorNameZh}_ 选择了护甲能力。");
                return (true, 1f, false, null, null);
            }

            case HeroIntentKind.TransferArmor:
                if (!hero.Belongings.TryTransferArmor(intent.ItemId, intent.TargetItemId,
                        hero.Warrior.Rank(WarriorTalent.RunicTransference)))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择另一件可用于转移属性的护甲。");
                dungeon.AppendLog(runId, "职业护甲吸收了另一件护甲的属性。");
                return (true, 1f, false, null, null);

            case HeroIntentKind.AugmentEquipment:
            {
                if (hero.MagicImmune || !hero.Belongings.TryAugment(intent.ItemId, intent.TargetItemId, intent.Augment))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择强化符石和有效的强化方向。");
                FinishInventoryStone(hero);
                dungeon.TouchMutation(runId);
                return (true, 1f, false, null, null);
            }

            case HeroIntentKind.TipDarts:
            case HeroIntentKind.CleanDarts:
                return ConvertDarts(runId, dungeon, floor, hero, intent);

            case HeroIntentKind.TransferItem:
                if (!hero.Belongings.TryTransfer(intent.ItemId, intent.TargetItemId, () => dungeon.AllocateItemId(runId)))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法移入指定容器。");
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);

            case HeroIntentKind.DropItem:
                return ExecuteDropItem(runId, dungeon, floor, hero, actors, simulation, rng, intent.ItemId, intent.Quantity, feedback);

            case HeroIntentKind.LightThrow:
            case HeroIntentKind.ThrowItem:
            case HeroIntentKind.Shoot:
                return ExecuteProjectile(runId, dungeon, floor, hero, actors, simulation, rng, intent, feedback);

            case HeroIntentKind.ZapWand:
                return ExecuteZapWand(runId, dungeon, floor, hero, actors, simulation, rng, intent.ItemId, intent.TargetCell, feedback);

            case HeroIntentKind.DismissWard:
                if (!floor.Mobs.TryGetValue(intent.TargetActor, out var ward) || ward.Kind != MobKind.Ward
                    || !ward.IsAlive || ward.Cell != intent.TargetCell || !floor.Visibility.IsVisible(ward.Cell))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "哨卫已不在这里。");
                RemoveWithoutRewards(runId, floor, actors, ward);
                dungeon.AppendLog(runId, "你遣散了哨卫。");
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);

            case HeroIntentKind.ImbueStaff:
                if (!hero.Belongings.TryImbueStaff(intent.ItemId, intent.TargetItemId, rng))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择持有的魔杖和背包中的法杖。");
                dungeon.AppendLog(runId, $"注魔完成，获得 _{hero.Belongings.FindOwnedAnywhere(intent.ItemId)!.FormatDisplayNameZh()}_。");
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);

            case HeroIntentKind.BindQuickSlot:
                return ExecuteBindQuickSlot(runId, dungeon, hero, intent.SlotIndex, intent.ItemId, feedback);

            case HeroIntentKind.ClearQuickSlot:
                return ExecuteClearQuickSlot(runId, dungeon, hero, intent.SlotIndex, feedback);

            case HeroIntentKind.StepOrAttack:
            {
                var dx = Math.Clamp(intent.DeltaX, -1, 1);
                var dy = Math.Clamp(intent.DeltaY, -1, 1);
                if (dx == 0 && dy == 0)
                    return (true, 1.0f, false, null, null);

                var pt = floor.Size.CellToPoint(hero.Cell);
                var nx = pt.X + dx;
                var ny = pt.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                var targetCell = floor.Size.PointToCell(nx, ny);
                if (RequiresJump(floor, hero, simulation.Now, targetCell))
                    return (false, 0f, false, RunReasonCodes.JumpConfirmationRequired, null);
                return ExecuteHeroStepIntoCell(attacks, runId, dungeon, floor, hero, actors, simulation, rng, targetCell, feedback);
            }

            case HeroIntentKind.WalkToCell:
            case HeroIntentKind.MoveToCell:
            {
                bool walking = intent.Kind == HeroIntentKind.WalkToCell;
                if (!floor.Size.ContainsCell(intent.TargetCell) || walking && intent.TargetCell == hero.Cell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                // 种在脚下后可主动踩踏。拾取优先，等待不会压格。
                if (intent.TargetCell == hero.Cell)
                {
                    var ground = floor.Terrain[hero.Cell];
                    if (Underfoot.CanTrample(ground, floor.Plants.ContainsKey(hero.Cell), hero.HeroClassId)
                        && !floor.Items.Any(i => i.Cell == hero.Cell))
                    {
                        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Roots) || BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                            return (false, 0f, false, RunReasonCodes.InvalidTarget, "当前无法踩踏。");
                        hero.JustMovedThroughDoor = false;
                        PressGround(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
                        return (true, HeroMovementTime(floor, hero, simulation.Now), false, null, null);
                    }
                    hero.JustMovedThroughDoor = false;
                    TryPickupAtCell(runId, dungeon, floor, hero, hero.Cell, feedback);
                    return (true, 1.0f, false, null, null);
                }

                // KindOfWeapon.canReach 允许绕过障碍，只限制最短步数。
                var rangedMob = FindAliveMobAt(floor, intent.TargetCell);
                if (rangedMob is not null
                    && floor.Visibility.IsVisible(intent.TargetCell)
                    && ChebyshevDistance(floor.Size, hero.Cell, intent.TargetCell) <= hero.WeaponReach)
                {
                    if (hero.WeaponReach == 1 || CanReach(floor, hero.Cell, intent.TargetCell, hero.WeaponReach))
                        return ExecuteHeroStepIntoCell(attacks, runId, dungeon, floor, hero, actors, simulation, rng, intent.TargetCell, feedback, walking: walking);
                }

                if (RequiresJump(floor, hero, simulation.Now, intent.TargetCell))
                    return (false, 0f, false, RunReasonCodes.JumpConfirmationRequired, null);
                // 若点击相邻格，直接走一步或攻击。
                if (IsAdjacent(floor.Size, hero.Cell, intent.TargetCell))
                    return ExecuteHeroStepIntoCell(attacks, runId, dungeon, floor, hero, actors, simulation, rng, intent.TargetCell, feedback, walking: walking);

                // 远程点击：用 GridPathfinder 沿已探索或当前可达格子走出 1 步。
                var passable = BuildHeroPassableMask(floor, intent.TargetCell, BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation));
                var nextCell = _pathfinder.GetStep(floor.Size, hero.Cell, intent.TargetCell, passable);
                if (nextCell is not { } stepCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                return ExecuteHeroStepIntoCell(attacks, runId, dungeon, floor, hero, actors, simulation, rng, stepCell, feedback, walking: walking);
            }

            default:
                return (false, 0f, false, RunReasonCodes.InvalidRequest, null);
        }
    }

    private float ArmorMovementSpeed(FloorRuntimeState floor, HeroState hero, float now)
    {
        var armor = hero.ActiveGlyphArmor;
        if (armor?.Glyph is not { } glyph) return 1f;
        var terrain = floor.Terrain[hero.Cell];
        switch (glyph.Id)
        {
            case ArmorGlyphRules.Bulk when terrain is TerrainType.Door or TerrainType.OpenDoor:
                return (1f / 3f) * WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
            case ArmorGlyphRules.Flow:
                if (terrain == TerrainType.Water)
                {
                    var duration = (armor.EquipmentLevel + 2f) / 4f * WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
                    if (duration > 0.5f) hero.FlowUntil = Math.Max(hero.FlowUntil, now + duration - 0.5f);
                    return 2f;
                }
                // 同一时刻英雄先于 FlavourBuff 行动，0 代表从未触发。
                return hero.FlowUntil > 0f && now <= hero.FlowUntil ? 2f : 1f;
            case ArmorGlyphRules.Swiftness:
                var mask = TerrainRules.BuildPassableMask(floor.GetCachedFlags());
                var distances = _pathfinder.BuildDistanceMap(floor.Size, hero.Cell, mask, limit: 3);
                if (floor.Mobs.Values.Any(mob => IsEnemy(mob)
                    && distances[mob.Cell] != GridPathfinder.UnreachableDistance))
                    return 1f;
                return (1.2f + 0.04f * armor.EquipmentLevel) * WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings);
            default:
                return 1f;
        }
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteHeroStepIntoCell(
        AttackGate attacks,
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        int targetCell,
        List<DungeonFeedbackEvent> feedback, HeroIntentKind strike = HeroIntentKind.Attack, bool walking = false)
    {
        var fromPt = floor.Size.CellToPoint(hero.Cell);
        var toPt = floor.Size.CellToPoint(targetCell);

        // 1. 目标格有存活怪物 -> 若为伪装拟态怪则触碰惊醒反击，否则近战攻击！
        var targetMob = FindAliveMobAt(floor, targetCell);
        if (targetMob?.StationarySummon == true)
            return (false, 0, false, RunReasonCodes.InvalidTarget, "这里已有固定的召唤物。");
        if (targetMob?.Kind == MobKind.Sheep)
        {
            if (!floor.Size.AreAdjacent(hero.Cell, targetCell))
                return (false, 0, false, RunReasonCodes.InvalidTarget, null);
            hero.JustMovedThroughDoor = false;
            dungeon.AppendLog(runId, "魔法绵羊：“咩！”");
            dungeon.TouchMutation(runId);
            return (true, 1, false, null, null);
        }
        if (targetMob?.IsHeroAlly == true && !floor.Size.AreAdjacent(hero.Cell, targetCell))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
        if (targetMob is not null && !targetMob.IsHeroAlly)
        {
            if (BuffRules.IsCharmedBy(hero.Buffs, targetMob.ActorId.Value)
                || BuffRules.HasBuff(targetMob.Buffs, BuffKind.Invisibility))
                return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

            if (toPt.X < fromPt.X) hero.FacingLeft = true;
            else if (toPt.X > fromPt.X) hero.FacingLeft = false;

            if (targetMob.IsHiddenMimic)
            {
                hero.JustMovedThroughDoor = false;
                InteractWithHiddenMimic(runId, dungeon, floor, hero, targetMob, actors, simulation, rng, feedback);
                return (true, 1.0f, false, null, null);
            }

            if (targetMob.Kind == MobKind.Sentry)
            {
                dungeon.AppendLog(runId, "哨卫固定在基座上。");
                return (true, 0f, false, null, null);
            }
            if (targetMob.Kind == MobKind.SadGhost)
            {
                if (!floor.Size.AreAdjacent(hero.Cell, targetCell))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);
                TalkToGhost(runId, dungeon, floor, hero, actors, simulation, rng);
                feedback.Add(new(DungeonFeedbackKind.GhostSpoke, targetCell, hero.Cell));
                return (true, 0f, false, null, null);
            }
            if (targetMob.Kind == MobKind.RatKing)
            {
                hero.JustMovedThroughDoor = false;
                if (targetMob.AiState == MobAiState.Sleeping)
                {
                    targetMob.Emote = MobEmote.Alert;
                    targetMob.AiState = MobAiState.Wandering;
                    dungeon.AppendLog(runId, "鼠王：“我没睡！……你是谁？这里全是我的宝贝！”", new(AdventureAction.RatAwake));
                }
                else
                {
                    dungeon.AppendLog(runId, "鼠王：“别碰我的宝箱！我可是这片下水道真正的王！”", new(AdventureAction.RatBusy));
                }
                // RatKing.interact 只唤醒或回答，不让英雄和周围敌人行动。
                dungeon.TouchMutation(runId);
                return (true, 0f, false, null, null);
            }

            return BeginHeroMelee(attacks, runId, dungeon, floor, hero, targetMob, actors, simulation, rng, feedback, strike);
        }

        // 2. 地形通行性校验与特殊门/路障交互（锁门、水晶门、封印出口、木质路障）
        var terrain = floor.Terrain[targetCell];
        if (terrain is TerrainType.LockedDoor or TerrainType.CrystalDoor &&
            KeyInterference(hero, floor, terrain == TerrainType.LockedDoor ? KeyKind.Iron : KeyKind.Crystal, rng))
            return (true, 2f, false, null, null);
        if (terrain == TerrainType.LockedDoor)
        {
            if (hero.KeyRing.TryConsumeKey(floor.Depth, KeyKind.Iron))
            {
                floor.SetTerrain(targetCell, TerrainType.Door);
                TrimExcessKeys(floor, hero);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, targetCell, targetCell, 0, "门已解锁"));
                dungeon.TouchMutation(runId);
                return (true, 1.0f, false, null, null);
            }
            return (false, 0f, false, RunReasonCodes.InvalidTarget, DoorRefusal.NoKey);
        }
        if (terrain == TerrainType.CrystalDoor)
        {
            if (hero.KeyRing.TryConsumeKey(floor.Depth, KeyKind.Crystal))
            {
                floor.SetTerrain(targetCell, TerrainType.Empty);
                TrimExcessKeys(floor, hero);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, targetCell, targetCell, 0, "水晶门开"));
                dungeon.TouchMutation(runId);
                return (true, 1.0f, false, null, null);
            }
            return (false, 0f, false, RunReasonCodes.InvalidTarget, DoorRefusal.NoKey);
        }
        if (terrain == TerrainType.LockedExit)
        {
            if (!floor.IsLocked && (!floor.IsBossFloor || floor.BossDefeated) && hero.KeyRing.TryConsumeKey(floor.Depth, KeyKind.Worn))
            {
                floor.SetTerrain(targetCell, TerrainType.UnlockedExit);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, targetCell, targetCell, 0, "出口解锁"));
                dungeon.TouchMutation(runId);
                return (true, 1.0f, false, null, null);
            }
            return (false, 0f, false, RunReasonCodes.InvalidTarget, floor.IsBossFloor && !floor.BossDefeated
                ? "下水道之王粘咕尚未被击败，出口通道仍被封印。"
                : "出口通道目前已被锁闭。");
        }
        if (terrain == TerrainType.Barricade)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "厚实的木质路障挡住了去路，可以用火焰或解离射线烧毁它。");

        var tFlags = floor.GetCachedFlags()[targetCell];
        var canStepOn = (tFlags & TerrainFlags.Passable) != 0
                        || ((tFlags & TerrainFlags.Avoid) != 0 && ((tFlags & TerrainFlags.Pit) == 0
                            || BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation)));
        if (!canStepOn)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "你被缠绕，无法移动。");
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Vertigo))
        {
            if (targetMob?.IsHeroAlly == true)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "眩晕期间无法与盟友交换位置。");
            if (!TryRedirectStep(floor, hero, null, rng, ref targetCell))
                return (true, HeroMovementTime(floor, hero, simulation.Now), false, null, null);
            toPt = floor.Size.CellToPoint(targetCell);
            terrain = floor.Terrain[targetCell];
        }
        if (toPt.X < fromPt.X) hero.FacingLeft = true;
        else if (toPt.X > fromPt.X) hero.FacingLeft = false;

        // 3. 移动成功：处理开门、踩高草、自动拾取与陷阱触发
        var prevCell = hero.Cell;
        if (targetMob?.IsHeroAlly == true) targetMob.Cell = prevCell;
        hero.Cell = targetCell;
        LeaveDoor(floor, hero, prevCell);
        if (targetMob is { IsHeroAlly: true, Flying: false })
        {
            TrampleGrass(runId, dungeon, floor, hero, prevCell, rng, feedback);
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, prevCell, rng, feedback);
        }
        hero.JustMovedThroughDoor = false;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, prevCell, targetCell));

        if (terrain is TerrainType.Door or TerrainType.OpenDoor)
        {
            EnterDoor(floor, hero, targetCell, feedback);
            hero.JustMovedThroughDoor = true;
        }
        // 本步掉落必须先于自动拾取。后续 PressGround 看见已处理的草格时不会再次判定。
        if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
            TrampleGrass(runId, dungeon, floor, hero, targetCell, rng, feedback);

        bool interrupted = !walking && ChestInterference(hero, floor, targetCell, rng);
        if (!walking)
        {
            if (!interrupted) TryOpenHeapAtCell(runId, dungeon, floor, hero, actors, simulation, targetCell, rng, feedback);
            TryPickupAtCell(runId, dungeon, floor, hero, targetCell, feedback);
        }
        if (!BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
        {
            PressGround(runId, dungeon, floor, hero, actors, simulation, targetCell, rng, feedback);
        }

        if (hero.IsAlive)
        {
            if (hero.Cell == targetCell && !IsFalling(floor, hero))
                PerformSearch(runId, dungeon, floor, hero, rng, feedback, intentional: false);
            if (floor.AtSewerExit(hero.Cell))
                dungeon.AppendLog(runId, "你已抵达_下水道出口_。本区域探索完成，可以原路返回。", new(AdventureAction.Exit));
            else if (targetCell == floor.ExitCell)
                dungeon.AppendLog(runId, floor.IsLocked
                    ? "Boss 战进行中，出口楼梯目前被封印，击败 _粘咕_ 即可解除。"
                    : "你来到了通往下一层的楼梯。", floor.IsLocked ? null : new(AdventureAction.HistoryOnly));
            else if (targetCell == floor.EntranceCell && floor.Depth > 1)
                dungeon.AppendLog(runId, floor.IsLocked
                    ? "Boss 战进行中，入口楼梯目前被封印！"
                    : "你来到了返回上一层的楼梯。", floor.IsLocked ? null : new(AdventureAction.HistoryOnly));
        }

        dungeon.TouchMutation(runId);
        return (true, interrupted ? 2f : HeroMovementTime(floor, hero, simulation.Now), false, null, null);
    }

    // SPD 4.0.3 (0fbf411d), Level.occupyCell, HighGrass.trample. GPL-3.0-or-later.
    // Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
    private static void TrampleGrass(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, int targetCell, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        var terrain = floor.Terrain[targetCell];
        if (terrain is not (TerrainType.HighGrass or TerrainType.FurrowedGrass)) return;
        bool byHero = hero.Cell == targetCell;
        var next = byHero && hero.HeroClassId == "huntress" ? TerrainType.FurrowedGrass : TerrainType.Grass;
        if (terrain == next) return;
        floor.SetTerrain(targetCell, next);
        if (byHero || floor.Visibility.IsVisible(targetCell))
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.GrassTrampled, targetCell, targetCell));

        // 犁草已经给过掉落。普通怪踩草不消耗英雄装备效果或触发英雄的掉落判定。
        if (!byHero || terrain != TerrainType.HighGrass) return;
        ArmorGlyphEffects.Trample(hero);
        var sandals = hero.Belongings.Artifact(ItemDefinitionId.SandalsOfNature);
        if (sandals != null || hero.Belongings.Rank(ItemDefinitionId.PetrifiedSeed) > 0)
            RollGrassLoot(runId, dungeon, floor, hero, sandals, targetCell, rng);
        else if (rng.NextInt(5) == 0)
        {
            AddToGroundHeap(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                ItemDefinitionId.Dewdrop, 1, 0, true, false), targetCell);
        }
        else if (rng.NextInt(12) == 0)
        {
            var seedKind = PlantCatalog.RollStandardPlant(rng);
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.Equipment,
                DefinitionId = PlantCatalog.ToSeedDefinitionId(seedKind),
                Quantity = 1,
                Identified = true,
                Cell = targetCell
            });
        }
    }

    private bool RequiresJump(FloorRuntimeState floor, HeroState hero, float now, int target)
    {
        if (!floor.Size.ContainsCell(target) || floor.Terrain[target] != TerrainType.Chasm ||
            !floor.Size.AreAdjacent(hero.Cell, target) || floor.Depth >= 5 || floor.FloorId.Branch != 0 ||
            floor.IsLocked || FindAliveMobAt(floor, target) != null || BuffRules.HasBuff(hero.Buffs, BuffKind.Roots))
            return false;
        if (BuffRules.GetBuff(hero.Buffs, BuffKind.Levitation) is not { } flight) return true;
        if (FrozenHourglass(hero) != null || BuffRules.HasBuff(hero.Buffs, BuffKind.TimeBubble)) return false;
        // 本项目的浮空在整刻结算。移动结束前会落地时也必须确认。
        float arrival = now + HeroActionCost(hero, now, HeroMovementTime(floor, hero, now));
        return hero.NextBuffTickTime + MathF.Ceiling(flight.Remaining) - 1f <= arrival;
    }

    private static float ActionCost(List<ActorBuffState> buffs, float sinceTick, float cost) =>
        BuffRules.HasBuff(buffs, BuffKind.Slow) ? cost * 2 : cost / BuffRules.ComputeChillSpeedMultiplier(buffs, sinceTick);

    private static float HeroActionCost(HeroState hero, float now, float cost) =>
        ActionCost(hero.Buffs, now - (hero.NextBuffTickTime - 1f), cost);

    private static float HeroAttackTime(HeroState hero, float delay)
    {
        var speed = WandAndRingRules.ComputeFurorAttackSpeedMultiplier(hero.Belongings);
        return delay * (1f / speed);
    }

    private float HeroMovementTime(FloorRuntimeState floor, HeroState hero, float now)
    {
        var armor = hero.EquippedArmor;
        float speed = BuffRules.HasBuff(hero.Buffs, BuffKind.Cripple) ? .5f : 1f;
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Stamina)) speed *= 1.5f;
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Haste)) speed *= 3f;
        speed *= ArmorMovementSpeed(floor, hero, now);
        speed *= WandAndRingRules.ComputeHasteSpeedMultiplier(hero.Belongings);
        speed = EquipmentRules.ApplyArmorSpeedPenalty(armor?.Definition, armor?.EquipmentLevel ?? 0, hero.EffectiveStrength, speed);
        return 1f / speed;
    }

    private static float WeaknessFactor(HeroState hero) =>
        BuffRules.HasBuff(hero.Buffs, BuffKind.Weakness) ? 0.67f : 1f;

    // Mob.defenseSkill 在牧师的照明目标上归零。此处只改变闪避，不额外授予突袭。
    private static bool IgnoresEvasionFromLight(HeroState hero, MobState mob) =>
        hero.HeroClassId == "cleric" && BuffRules.HasBuff(mob.Buffs, BuffKind.Illuminated);

    private static int MobDefense(HeroState hero, MobState mob, bool canWield) =>
        BuffRules.IsParalyzed(mob.Buffs) || canWield && IgnoresEvasionFromLight(hero, mob) ? 0 :
        mob.IsEnraged ? (int)(mob.DefenseSkill * 1.5f) : mob.DefenseSkill;

    private static DefenseRoll MobDefenseRoll(HeroState hero, MobState mob, float defense) =>
        new(defense, mob.DrMax, CombatMultiplier(mob.Buffs) * EvasionFactor(hero),
            WeaponDr: mob.Kind == MobKind.FetidRat ? 2 : mob.Variant == MobVariant.GnollExile ? 1 : null,
            FlatReduction: mob.Variant == MobVariant.HermitCrab ? 2 : 0);

    private static float EvasionFactor(HeroState hero) => 1 + .125f * hero.Belongings.Rank(ItemDefinitionId.FerretTuft);

    private static float CombatMultiplier(List<ActorBuffState> buffs) =>
        (BuffRules.HasBuff(buffs, BuffKind.Bless) ? 1.25f : 1f) *
        (BuffRules.HasBuff(buffs, BuffKind.Hex) ? .8f : 1f);

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) BeginHeroMelee(
        AttackGate attacks, RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, MobState targetMob,
        ActorModel actors, SimulationModel simulation, IRandomStream rng, List<DungeonFeedbackEvent> feedback, HeroIntentKind strike)
    {
        int targetCell = targetMob.Cell;
        var wasPassiveStatue = targetMob.Kind == MobKind.Statue && targetMob.IsPassiveNpc;
        if (wasPassiveStatue)
        {
            targetMob.IsPassiveNpc = false;
            targetMob.AiState = MobAiState.Hunting;
            targetMob.TargetCell = hero.Cell;
            dungeon.AppendLog(runId, "_活体雕像_ 缓缓苏醒并举起了手中武器！");
        }

        var equippedWeapon = hero.EquippedWeapon;
        var wasInvisible = HeroInvisible(hero);
        var canSurprise = EquipmentRules.CanWeaponSurpriseAttack(equippedWeapon?.Definition, equippedWeapon?.EquipmentLevel ?? 0, hero.EffectiveStrength);
        var isSurprise = canSurprise
                         && (wasInvisible
                             || wasPassiveStatue
                             || targetMob.AiState == MobAiState.Sleeping
                             || !targetMob.SawHeroLastTurn
                             || hero.JustMovedThroughDoor);
        hero.JustMovedThroughDoor = false;
        attacks.Begin(hero.ActorId, targetMob.ActorId, hero.Cell, targetCell, () =>
        {
            if (!targetMob.IsAlive || targetMob.Cell != targetCell ||
                floor.Mobs.GetValueOrDefault(targetMob.ActorId) != targetMob) return false;
            if (strike is HeroIntentKind.PickaxeStrike or HeroIntentKind.RapierLunge)
                hero.Quests = hero.Quests with { WeaponCharge = hero.Quests.WeaponCharge - 1 };
            ResolveHeroAttack(runId, dungeon, floor, hero, targetMob, actors, simulation, rng, isSurprise, wasInvisible, feedback, strike);
            DispelStealth(hero);
            EndTimeBubble(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
            return targetMob.IsAlive || !WarriorRules.Momentum(hero, rng);
        });
        var baseAttackDelay = EquipmentRules.ComputeWeaponDelayFactor(equippedWeapon?.Definition, equippedWeapon?.EquipmentLevel ?? 0,
            hero.EffectiveStrength, equippedWeapon?.Augment ?? EquipmentAugment.None);
        return (true, HeroAttackTime(hero, baseAttackDelay), false, null, null);
    }

    private void ResolveHeroAttack(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        MobState mob,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        bool isSurprise,
        bool wasInvisible,
        List<DungeonFeedbackEvent> feedback, HeroIntentKind strike)
    {
        var weapon = hero.EquippedWeapon;
        var weaponDef = weapon?.Definition;
        var weaponLvl = weapon?.EquipmentLevel ?? 0;
        float accuracy = hero.AttackSkill * WandAndRingRules.ComputeAccuracyMultiplier(hero.Belongings);
        accuracy *= EquipmentRules.ComputeWeaponAccuracyFactor(weaponDef, weaponLvl, hero.EffectiveStrength);
        accuracy *= WeaponEffects.Accuracy(hero, weapon);
        var effectiveAtk = Math.Max(1, MathF.Floor(accuracy + 0.5f));
        var excessStrMax = EquipmentRules.ComputeWeaponExcessStrBonusMax(weaponDef, weaponLvl, hero.EffectiveStrength);
        var surpriseFloor = weaponDef?.SurpriseDamageFloorRatio ?? 0f;
        var effectiveMobDef = MobDefense(hero, mob,
            EquipmentRules.ComputeWeaponEncumbrance(weaponDef, weaponLvl, hero.EffectiveStrength) == 0);

        bool parried = CrabBlocks(hero, mob, wasInvisible || isSurprise);
        if (parried) effectiveMobDef = CombatRules.InfiniteSkill;
        int bonus = 0;
        bool lunge = strike == HeroIntentKind.RapierLunge;
        if (lunge)
        {
            effectiveAtk = CombatRules.InfiniteSkill;
            bonus = EquipmentRules.AugmentedDamage(5 + (int)MathF.Floor(1.5f * weaponLvl + .5f), weapon!.Augment);
        }
        else if (strike == HeroIntentKind.PickaxeStrike)
        {
            effectiveAtk = CombatRules.InfiniteSkill;
            if (mob.Kind is MobKind.Swarm or MobKind.Bee or MobKind.Crab or MobKind.Statue or MobKind.EarthGuardian or MobKind.Wraith)
                bonus = EquipmentRules.AugmentedDamage(8 + 2 * weaponLvl, weapon!.Augment);
        }
        var outcome = CombatRules.RollAttack(rng,
            new AttackRoll(effectiveAtk, hero.WeaponMin, hero.WeaponMax, CombatMultiplier(hero.Buffs),
                Hero: true, CloverRank: hero.Belongings.Rank(ItemDefinitionId.ThirteenLeafClover), Surprise: isSurprise, Invisible: wasInvisible,
                ExcessStrength: excessStrMax, SurpriseFloor: surpriseFloor,
                DamageFactor: EquipmentRules.DamageFactor(weapon?.Augment ?? EquipmentAugment.None) * WeaknessFactor(hero),
                Force: weaponDef == null ? default : WandAndRingRules.ComputeForceArmedBonusRange(hero.Belongings, weaponDef.Tier),
                ForceFactor: EquipmentRules.DamageFactor(weapon?.Augment ?? EquipmentAugment.None)),
            MobDefenseRoll(hero, mob, effectiveMobDef),
            defenseProc: damage => DefendMob(runId, dungeon, floor, mob, actors, simulation.Now,
                    damage + bonus, rng, feedback),
            attackProc: damage => WarriorRules.Attack(hero, damage));

        if (!mob.IsAlive) return;
        if (outcome.Hit) mob.AlertToHero(hero.Cell);

        if (!outcome.Hit)
        {
            dungeon.AppendLog(runId, $"{mob.NameZh} 闪避了你的攻击。", new(AdventureAction.Miss, LogSubject(mob)));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackMiss, hero.Cell, mob.Cell, 0, "闪避")
                { IsParried = parried, IsRapierLunge = lunge });
            dungeon.TouchMutation(runId);
            return;
        }

        WarriorRules.Identify(hero, hero.EquippedWeapon, true);
        hero.Milestones = hero.Milestones.Hit(outcome.Surprise, false);
        var finalDamage = outcome.Damage;

        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Frost);
        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Terror);
        if (BuffRules.GetBuff(mob.Buffs, BuffKind.Dread) is { } dread && (dread.Remaining -= 5) <= 0)
            mob.Buffs.Remove(dread);
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Paralysis) && rng.NextInt(3) == 0)
            BuffRules.RemoveBuff(mob.Buffs, BuffKind.Paralysis);

        BuffRules.RecoverCharm(mob.Buffs);
        finalDamage = ResolveWeaponHit(runId, dungeon, floor, hero, mob, actors, simulation, weapon,
            finalDamage, rng, feedback, out _);
        if (strike == HeroIntentKind.PickaxeStrike && mob.IsAlive) BuffRules.AffectDuration(mob.Buffs, BuffKind.Vulnerable, 3);
        if (outcome.Surprise)
        {
            dungeon.AppendLog(runId, $"_突袭！_ 你对 {mob.NameZh} 造成了 _{finalDamage}_ 点伤害。",
                new(AdventureAction.Surprise, LogSubject(mob), finalDamage));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroSurpriseHit, hero.Cell, mob.Cell, finalDamage, $"突袭 -{finalDamage}!")
                { IsRapierLunge = lunge });
        }
        else
        {
            dungeon.AppendLog(runId, $"你击中了 {mob.NameZh}，造成 {finalDamage} 点伤害。",
                new(AdventureAction.Hit, LogSubject(mob), finalDamage));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, mob.Cell, finalDamage, $"-{finalDamage}")
                { IsRapierLunge = lunge });
        }

        if (!mob.IsAlive)
        {
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback, heroAttack: true);
        }

        dungeon.TouchMutation(runId);
    }

    private static int DefendMob(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, MobState mob,
        ActorModel actors, float now, int raw, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        if (mob.Kind == MobKind.FetidRat) SeedGas(floor.StenchGas, mob.Cell, 20);
        if (mob.Kind == MobKind.Swarm && mob.Hp - raw >= 2)
            TrySplitSwarm(runId, dungeon, floor, mob, actors, now, raw, rng, feedback);
        if (mob.AiState == MobAiState.Fleeing && mob.Kind == MobKind.Thief)
            PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                ItemDefinitionId.Gold, 1, 0, true, false), mob.Cell);
        return ArmorGlyphEffects.ApplyRootArmor(mob, raw, floor.Depth);
    }

    private static void TrySplitSwarm(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        MobState parent,
        ActorModel actors,
        float simNow,
        int rawDamage,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var pt = floor.Size.CellToPoint(parent.Cell);
        var candidates = new List<int>(4);
        ReadOnlySpan<(int Dx, int Dy)> orth = [(1, 0), (-1, 0), (0, 1), (0, -1)];
        var heroCell = dungeon.Hero!.Cell;
        foreach (var (dx, dy) in orth)
        {
            var nx = pt.X + dx;
            var ny = pt.Y + dy;
            if (!floor.Size.ContainsPoint(nx, ny))
                continue;
            var cell = floor.Size.PointToCell(nx, ny);
            if (cell == heroCell || FindAliveMobAt(floor, cell) is not null)
                continue;
            var flags = TerrainRules.GetBaseFlags(floor.Terrain[cell]);
            if ((flags & TerrainFlags.Solid) != 0)
                continue;
            if ((flags & (TerrainFlags.Passable | TerrainFlags.Avoid)) != 0)
                candidates.Add(cell);
        }

        if (candidates.Count == 0)
            return;

        var cloneCell = candidates[rng.NextInt(candidates.Count)];
        var cloneHp = (parent.Hp - rawDamage) / 2;
        if (cloneHp <= 0)
            return;

        parent.Hp -= cloneHp;
        var cloneId = actors.AllocateActorId(runId);
        var clone = MobState.Create(cloneId, MobKind.Swarm, cloneCell);
        clone.Hp = cloneHp;
        clone.ExpReward = 0;
        clone.SplitGeneration = parent.SplitGeneration + 1;
        clone.AiState = MobAiState.Hunting;
        clone.TargetCell = heroCell;
        clone.SawHeroLastTurn = true;
        clone.NextBuffTickTime = MathF.Floor(simNow) + 1.0f;

        // 按原版 Swarm.split 复制燃烧与部分中毒状态
        foreach (var b in parent.Buffs)
        {
            if (b.Kind == BuffKind.Burning)
                BuffRules.ApplyBurning(clone.Buffs, b.Remaining);
            else if (b.Kind == BuffKind.Poison)
                BuffRules.ApplyPoison(clone.Buffs, 3f);
        }

        floor.Mobs[cloneId] = clone;
        actors.RegisterActor(runId, cloneId, simNow, delay: 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
        dungeon.AppendLog(runId, "受到攻击的 _苍蝇群_ 分裂成了两群！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, parent.Cell, cloneCell, cloneHp, "分裂!"));
    }

    private static void HandleMobDeath(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        MobState mob,
        ActorModel actors,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool heroAttack = false)
    {
        if (mob.IsAlive || floor.Mobs.GetValueOrDefault(mob.ActorId) != mob ||
            !actors.RemoveActor(runId, mob.ActorId)) return;
        mob.ExileAlerted = false;
        mob.PotHolder = null;
        if (mob.IsGhostTarget && hero.Quests.Hunt is { Processed: false } hunt &&
            hunt.Depth == floor.Depth && hunt.ActorId == mob.ActorId.Value)
        {
            hero.Quests = hero.Quests with { Hunt = hunt with { Processed = true, Score = hunt.Score + 1000 } };
            dungeon.AppendLog(runId, "悲伤幽灵呼唤你回去领取奖励。", new(AdventureAction.GhostReward));
        }
        bool wasAlly = mob.IsHeroAlly;
        if (floor.SacrificeRemaining > 0 && floor.SacrificePrize is { } prize &&
            floor.Size.ChebyshevDistance(prize.Cell, mob.Cell) <= 1)
        {
            int offered = SewerDropRules.SacrificeValue(mob.Kind, mob.ExpReward, floor.Depth) * rng.IntRange(2, 3);
            floor.SacrificeRemaining = Math.Max(0, floor.SacrificeRemaining - offered);
            if (floor.SacrificeRemaining == 0)
            {
                CompleteSacrifice(runId, dungeon, floor, prize);
            }
            else if (offered > 0)
            {
                floor.SacrificeBonusSpawns++;
                dungeon.AppendLog(runId, "火焰吞噬了你的祭品，燃烧得愈加旺盛。", new(AdventureAction.SacrificeWorthy));
            }
            else
                dungeon.AppendLog(runId, "火焰吞噬了你的祭品，然而没有任何变化。", new(AdventureAction.SacrificeUnworthy));
            if (offered > 0)
                feedback.Add(new(DungeonFeedbackKind.Sacrifice, mob.Cell, prize.Cell, floor.SacrificeRemaining));
        }
        mob.Buffs.Clear();
        mob.PumpedUp = 0;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobDied, hero.Cell, mob.Cell, 0, mob.NameZh));

        ReleaseMobRewards(runId, dungeon, floor, hero, mob, rng, feedback, wasAlly);

        // Char.attack 在死亡与经验结算返回后报告战果，戒指自然鉴定等提示应先于击杀日志。
        if (!floor.Visibility.IsVisible(mob.Cell))
        {
            if (hero.IsAlive) dungeon.AppendLog(runId, "你依稀听到远处有什么东西死掉了。", new(AdventureAction.DistantDeath));
        }
        else if (heroAttack && !wasAlly)
            dungeon.AppendLog(runId, $"你击败了 _{mob.NameZh}_！", new(AdventureAction.Defeat, LogSubject(mob)));
        else
            dungeon.AppendLog(runId, $"_{mob.NameZh}_ 死亡。", new(AdventureAction.HistoryOnly));
    }

    private static void ReleaseMobRewards(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, MobState mob, IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool wasAlly, bool converted = false)
    {
        // 掉落所有黏附在怪物身上的投掷武器（对应原版 PinCushion.detach）。
        if (mob.StuckMissiles.Count > 0)
        {
            foreach (var stuck in mob.StuckMissiles)
                PlaceLooseItem(floor, stuck, mob.Cell);
            mob.StuckMissiles.Clear();
        }

        if (mob.Kind == MobKind.GhostHero && hero.Belongings.EnumerateAllOwned()
            .FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.DriedRose) is { } rose)
            rose.PartialCharge = 0;
        if (mob.Kind == MobKind.NewbornFireElemental && mob.ElementalSpell == null && !converted)
            PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId), ItemDefinitionId.Embers, 1, 0, true, false), mob.Cell);
        if (mob.Kind == MobKind.Thief)
        {
            ReleaseStolenPot(floor, mob, mob.Cell);
            foreach (var stolen in mob.LootItems) PlaceLooseItem(floor, stolen, mob.Cell);
            mob.LootItems.Clear();
            if (mob.AiState == MobAiState.Fleeing) mob.AiState = MobAiState.Wandering;
        }
        if (wasAlly && mob.Kind != MobKind.Statue) return;
        hero.Milestones = hero.Milestones.Kill(mob.Kind);
        // 普鼠和粘咕没有基础掉落，Mob.rollToDropLoot 仍在财富与经验结算前比较一次概率。
        bool eligible = hero.Level <= mob.MaxExpLevel + 2;
        if (mob.Kind is MobKind.Rat or MobKind.Goo && eligible && mob.Theft != 2)
        {
            if (mob.Variant == MobVariant.Albino) DropMeat(MeatSource.Albino);
            else rng.NextFloat();
        }

        void DropMeat(MeatSource source, float multiplier = 1)
        {
            if (ItemLoot.Meat(source, multiplier, rng) is { } meat)
                PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                    meat.Id, meat.Quantity, 0, true, false), mob.Cell);
        }

        if (!wasAlly && hero.Level <= mob.MaxExpLevel + 2 && WandAndRingRules.HasEquippedRing(hero.Belongings, ItemDefinitionId.RingWealth))
            hero.Wealth = WealthProgress.Advance(hero.Wealth, hero.Belongings, floor.Depth, mob.IsBoss ? 15 : mob.IsMiniboss ? 5 : 1,
                rng, () => dungeon.AllocateItemId(runId), item => PlaceLooseItem(floor, item, mob.Cell),
                dungeon.CaptureFloors().SelectMany(level => level.EnumerateArtifacts()).Select(a => a.Id));

        if (hero.Level <= mob.MaxExpLevel && mob.ExpReward > 0)
        {
            feedback.Add(new(DungeonFeedbackKind.ExperienceGained, mob.Cell, hero.Cell, mob.ExpReward));
            EarnExperience(runId, dungeon, hero, mob.ExpReward, feedback);
        }

        if (mob.IsBoss)
        {
            floor.IsLocked = false;
            floor.BossDefeated = true;
            floor.Battle ??= GooBattle.Start;
            if (floor.Depth == 5)
                hero.Milestones = hero.Milestones.Award(PlayerBadges.Goo |
                    (floor.Battle.Value.Qualified ? PlayerBadges.GooChallenge : PlayerBadges.None));
            if (floor.IsBossFloor && floor.Depth == 5)
                floor.SetTerrain(floor.EntranceCell, TerrainType.Entrance);
            dungeon.AppendLog(runId, "你击败了下水道之王粘咕！用磨损钥匙开启出口。", new(AdventureAction.GooSlain));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossSlain, hero.Cell, mob.Cell, 0, "Boss 击败！"));
            if (floor.WornKeyCount(hero.KeyRing) == 0)
                PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                    ItemDefinitionId.WornKey, 1, 0, true, false), mob.Cell);
            int count = ItemLoot.BossMaterialCount(rng);
            int width = floor.Size.Width;
            int[] offsets = [-width-1, -width, -width+1, -1, 1, width-1, width, width+1];
            bool Passable(int c) => floor.Size.IsInteriorCell(c) && (floor.GetCachedFlags()[c] & TerrainFlags.Passable) != 0;
            bool hasNeighbor = offsets.Any(o => Passable(mob.Cell + o));
            for (int i = 0; i < count; i++)
            {
                int cell = mob.Cell;
                if (hasNeighbor)
                {
                    do cell = mob.Cell + offsets[rng.NextInt(8)]; while (!Passable(cell));
                }
                PlaceLooseItem(floor, ItemInstance.Create(dungeon.AllocateItemId(runId),
                    ItemDefinitionId.GooBlob, 1, 0, true, false), cell);
            }
            return;
        }

        if (mob.Theft == 2 && mob.Variant is not (MobVariant.GnollExile or MobVariant.HermitCrab or MobVariant.CausticSlime)) return;
        if (mob.IsGhostTarget)
        {
            if (eligible && mob.Kind == MobKind.GreatCrab) DropMeat(MeatSource.GreatCrab);
            if (eligible && mob.Kind == MobKind.GnollTrickster)
                PlaceLooseItem(floor, EquipmentGenerator.TricksterDrop(dungeon.AllocateItemId(runId), rng), mob.Cell);
            return;
        }
        if (mob.Kind == MobKind.Piranha)
        {
            DropMeat(mob.Variant == MobVariant.PhantomPiranha ? MeatSource.PhantomPiranha : MeatSource.Piranha);
            return;
        }

        if (mob.Kind is MobKind.Mimic or MobKind.GoldenMimic)
        {
            foreach (var loot in mob.LootItems)
                floor.Items.Add(GroundItemState.FromItemInstance(loot, mob.Cell));
            mob.LootItems.Clear();
            return;
        }

        if (mob.Kind == MobKind.Statue)
        {
            if (converted) return;
            foreach (var loot in mob.LootItems)
            {
                loot.Identified = true;
                loot.Cursed = false;
                loot.CursedKnown = true;
                floor.Items.Add(GroundItemState.FromItemInstance(loot, mob.Cell));
            }
            mob.LootItems.Clear();
            return;
        }

        if (mob.Kind is MobKind.Wraith or MobKind.Rat)
            return;

        var wealth = WandAndRingRules.ComputeWealthDropMultiplier(hero.Belongings);
        var wealthMult = wealth + ShardBonus(hero);

        if (floor.Generation != null)
        {
            if (eligible) DropSewerRewards(runId, dungeon, floor, hero, mob, wealthMult, rng);
            return;
        }

        // 苍蝇群按代数衰减概率掉落治疗药水（1 / (6 * (generation + 1))）
        if (mob.Kind == MobKind.Swarm && rng.NextFloat() < wealthMult / (6f * (mob.SplitGeneration + 1)))
        {
            int crystals = hero.Belongings.Rank(ItemDefinitionId.ExoticCrystals);
            var potion = crystals > 0 && rng.NextFloat() < crystals * .2f
                ? PotionRules.Counterpart(ItemDefinitionId.PotionHealing) : ItemDefinitionId.PotionHealing;
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemState.InferGroundKind(potion),
                DefinitionId = potion,
                Quantity = 1,
                Identified = hero.Belongings.IsTypeIdentified(potion),
                Cell = mob.Cell
            });
        }

        if (mob.Kind == MobKind.Crab && eligible) DropMeat(MeatSource.Crab, wealthMult);

        // 概率掉落金币（受财富之戒倍率影响）
        if (mob.Kind == MobKind.Gnoll || rng.NextFloat() < MathF.Min(0.95f, wealthMult / 3f))
        {
            var goldAmt = (int)MathF.Round((rng.NextInt(5, 16) + floor.Depth * 3) * MathF.Max(1f, MathF.Sqrt(wealth)));
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.Gold,
                DefinitionId = ItemDefinitionId.Gold,
                Quantity = goldAmt,
                Identified = true,
                Cell = mob.Cell
            });
        }
    }

    private static void EarnExperience(RunId runId, DungeonModel dungeon, HeroState hero, int amount,
        List<DungeonFeedbackEvent> feedback)
    {
        int threshold = CombatRules.MaxExpForLevel(hero.Level);
        hero.Exp += amount;
        WarriorRules.GainExperience(hero.EquippedWeapon, amount / (float)threshold);
        WarriorRules.GainExperience(hero.EquippedArmor, amount / (float)threshold);
        foreach (var item in hero.Belongings.Backpack)
        {
            if (item.Definition.Category == ItemCategory.MissileWeapon)
                WarriorRules.GainExperience(item, amount / (float)threshold);
            else if (item.Definition.Category == ItemCategory.Wand)
                WandAndRingRules.GainWandExperience(item, amount / (float)threshold);
        }
        AdvanceRingPassiveIdentification(runId, dungeon, hero, amount, threshold, feedback);
        if (!hero.MagicImmune)
        {
            var chains = hero.Belongings.Artifact(ItemDefinitionId.EtherealChains);
            int level = chains?.Level ?? 0;
            ArtifactRules.GainExperience(hero.Belongings, amount / (float)threshold);
            if (chains?.Level > level)
                dungeon.AppendLog(runId, "你的锁链变得更强大了！", new(AdventureAction.ChainsStronger));
        }
        while (hero.Exp >= CombatRules.MaxExpForLevel(hero.Level))
        {
            if (hero.Level >= 30)
            {
                hero.Exp = 0;
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Bless, BuffRules.BlessDuration);
                break;
            }
            hero.Exp -= CombatRules.MaxExpForLevel(hero.Level);
            hero.Level++;
            hero.Milestones = hero.Milestones.ReachLevel(hero.Level);
            if (hero.Alchemy.MightLevels > 0) hero.Alchemy = hero.Alchemy with { MightLevels = hero.Alchemy.MightLevels - 1 };
            hero.UpdateMaxHpForRingsAndLevel(boostHp: true);
            hero.AttackSkill++;
            hero.DefenseSkill++;
            dungeon.AppendLog(runId, $"_升级！_ 你升到了第 _{hero.Level}_ 级，最大生命提升至 _{hero.MaxHp}_。",
                new(AdventureAction.LevelUp, Amount: hero.Level, Extra: hero.MaxHp));
            if (hero.HeroClassId == "warrior" && WarriorState.GainsPointAt(hero.Level))
                dungeon.AppendLog(runId, "天赋点+1！", new(AdventureAction.TalentPoint));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.LevelUp, hero.Cell, hero.Cell, hero.Level, $"LV.{hero.Level}!"));
        }
    }

    private static void PerformSearch(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback, bool intentional)
    {
        var pt = floor.Size.CellToPoint(hero.Cell);
        int foundDoors = 0, foundTraps = 0;
        int radius = hero.HeroClassId == "rogue" ? 2 : 1;
        if (intentional)
            feedback.Add(new(DungeonFeedbackKind.SearchPulse, hero.Cell, hero.Cell, radius));
        bool cursed = !hero.MagicImmune && hero.Belongings.Artifact(ItemDefinitionId.TalismanOfForesight)?.Cursed == true;
        System.Collections.Immutable.ImmutableArray<bool> sight = default;
        for (int y = pt.Y - radius; y <= pt.Y + radius; y++)
        for (int x = pt.X - radius; x <= pt.X + radius; x++)
        {
            if (!floor.Size.ContainsPoint(x, y)) continue;
            int cell = floor.Size.PointToCell(x, y);
            if (cell == hero.Cell || floor.Terrain[cell] is not (TerrainType.SecretTrap or TerrainType.SecretDoor))
                continue;
            // 移动后的视野尚未发布。只在有候选格时检查遮挡。
            if (!intentional && sight.IsDefault) sight = ComputeHeroFov(floor, hero, hero.Cell);
            if (intentional ? !floor.Visibility.IsVisible(cell) : !sight[cell]) continue;
            bool door = floor.Terrain[cell] == TerrainType.SecretDoor;
            if (door && hero.Milestones.TutorialDoors?.Contains(cell) == true) continue;
            float chance = intentional ? 1 : cursed ? 0 : door ? .2f - floor.Depth / 100f : .4f - floor.Depth / 250f;
            if (rng.NextFloat() >= chance || !RevealSecret(floor, cell)) continue;
            if (door) foundDoors++;
            else foundTraps++;
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, cell, 0,
                door ? "发现暗门!" : "发现陷阱!"));
        }

        if (foundDoors > 0 || foundTraps > 0)
        {
            var parts = new List<string>(2);
            if (foundDoors > 0) parts.Add($"_{foundDoors}_ 扇隐藏暗门");
            if (foundTraps > 0) parts.Add($"_{foundTraps}_ 处隐藏陷阱");
            dungeon.AppendLog(runId, $"你在周围仔细搜索，发现了 {string.Join("和 ", parts)}！",
                new(AdventureAction.Discover, Amount: foundDoors, Extra: foundTraps));
        }
        else if (intentional)
        {
            dungeon.AppendLog(runId, "你在周围仔细搜索，没有发现隐藏机关。", new(AdventureAction.Search));
        }

        // 原版搜索在 2 回合耗时之外额外增加 4 点饥饿度（总计 6 点）。
        if (!intentional && foundDoors + foundTraps == 0) return;
        var extra = SearchWithTalisman(hero, foundDoors, foundTraps);
        if (!intentional || floor.IsLocked) return;
        var hungerRes = BuffRules.AffectHunger(hero.Hunger, -extra, hero.MaxHp, hero.Buffs);
        ApplyHungerTickOutcome(runId, dungeon, hero, hungerRes, feedback);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUseQuickItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        QuickItemKind kind,
        List<DungeonFeedbackEvent> feedback)
    {
        switch (kind)
        {
            case QuickItemKind.Waterskin:
                if (!hero.HasWaterskin)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "水袋在遗失的背包中。");
                if (hero.DewCharges <= 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, ConsumableRefusal.EmptyWaterskin);
                hero.JustMovedThroughDoor = false;
                int usedDrops = ConsumableRules.DropsNeeded(hero.Hp, hero.MaxHp, hero.DewCharges);
                int vial = hero.Belongings.Rank(ItemDefinitionId.VialOfBlood);
                if (vial > 0 && usedDrops > 1)
                    usedDrops = Math.Clamp((int)MathF.Ceiling((hero.MaxHp - hero.Hp) * 20f / hero.MaxHp / (1 + .125f * vial) - .01f), 1, hero.DewCharges);
                int dewHeal = ConsumableRules.DewHealing(hero.Hp, hero.MaxHp, usedDrops);
                hero.DewCharges -= usedDrops;
                if (vial > 0 && usedDrops > 1)
                {
                    BuffRules.ApplyHealing(hero.Buffs, dewHeal, 0, TrinketRules.HealCap(vial, hero.MaxHp), vial);
                    dungeon.AppendLog(runId, "你饮下水袋中的露珠，凝血试管将逐步恢复生命。");
                    return (true, 1f, false, null, null);
                }
                if (dewHeal > 0)
                {
                    hero.Hp += dewHeal;
                    dungeon.AppendLog(runId, $"你饮下水袋中的露珠，恢复了 _{dewHeal}_ 点生命。",
                        new(AdventureAction.Drink, Amount: dewHeal));
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell, dewHeal, $"+{dewHeal} HP"));
                }
                return (true, 1.0f, false, null, null);

            case QuickItemKind.HealingPotion:
            {
                var pot = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.PotionHealing);
                if (pot is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有治疗药剂了。");
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, HeroIntent.UseItem(pot.ItemId), feedback);
            }

            case QuickItemKind.Ration:
            {
                var food = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.Ration);
                if (food is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有口粮了。");
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, HeroIntent.UseItem(food.ItemId), feedback);
            }

            case QuickItemKind.StrengthPotion:
            {
                var strPot = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.PotionStrength);
                if (strPot is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有力量药剂了。");
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, HeroIntent.UseItem(strPot.ItemId), feedback);
            }

            case QuickItemKind.UpgradeScroll:
            {
                var scroll = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.ScrollUpgrade);
                if (scroll is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有升级卷轴了。");
                var defaultTarget = hero.EquippedWeapon?.ItemId ?? hero.EquippedArmor?.ItemId ?? 0;
                if (defaultTarget == 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "没有可升级的武器或护甲。");
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, HeroIntent.UseItem(scroll.ItemId, defaultTarget), feedback);
            }

            case QuickItemKind.IdentifyScroll:
            {
                var scroll = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.ScrollIdentify);
                if (scroll is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有鉴定卷轴了。");
                var defaultTarget = hero.Belongings.EnumerateAllOwned().FirstOrDefault(i => IsIdentifyCandidate(i, hero.Belongings.Identification))?.ItemId ?? 0;
                if (defaultTarget == 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "当前所有随身物品均已鉴定。");
                return ExecuteUseInventoryItem(runId, dungeon, floor, hero, actors, simulation, rng, HeroIntent.UseItem(scroll.ItemId, defaultTarget), feedback);
            }

            default:
                return (false, 0f, false, RunReasonCodes.InvalidRequest, null);
        }
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteEquipItem(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int itemId,
        List<DungeonFeedbackEvent> feedback)
    {
        var hadMightRing = WandAndRingRules.HasEquippedRing(hero.Belongings, ItemDefinitionId.RingMight);
        bool hadWeapon = hero.EquippedWeapon != null;
        bool hadArmor = hero.EquippedArmor != null;
        if (!hero.Belongings.TryEquipFromBackpack(itemId, out var equipped, out var errorZh) || equipped is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, errorZh);

        hero.JustMovedThroughDoor = false;
        WarriorRules.Identify(hero, equipped, false);
        if (equipped.Definition.Category == ItemCategory.Ring && hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) == 0
            && hero.Warrior.TransformedRank("thiefs_intuition") is > 0 and var intuition)
        {
            hero.Belongings.MarkTypeIdentified(equipped.DefinitionId);
            if (intuition == 2)
            {
                equipped.Identified = true;
                equipped.UsesLeftToId = 0;
            }
        }
        var def = equipped.Definition;
        var hasMightRingNow = WandAndRingRules.HasEquippedRing(hero.Belongings, ItemDefinitionId.RingMight);
        if (hadMightRing || hasMightRingNow)
            hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

        var idTable = hero.Belongings.Identification;
        var displayName = equipped.FormatDisplayNameZh(idTable);
        // 普通穿戴不提示实际力量需求，未鉴定装备只能通过实战耗时等表现推断等级。
        if (def.Category is ItemCategory.Weapon or ItemCategory.Armor)
        {
            if (equipped.Cursed)
                dungeon.AppendLog(runId, def.Category == ItemCategory.Armor
                    ? "这件护甲生疼地勒住了你。" : "你的手不受控制地握紧了这件武器。");
        }
        else
        {
            var curseWarning = equipped.Cursed ? " 不好！它带有 _诅咒_，无法直接卸下！" : string.Empty;
            var verb = def.Category == ItemCategory.Ring ? "佩戴了" : "装备了";
            dungeon.AppendLog(runId, $"你{verb} _{displayName}_。{curseWarning}");
        }
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, displayName));
        dungeon.TouchMutation(runId);
        // 换武器和护甲时先卸后装，两次耗时都按行动开始时的寒冷状态结算。
        bool replace = (def.Category == ItemCategory.Weapon && hadWeapon)
            || (def.Category == ItemCategory.Armor && hadArmor);
        float cost = EquipmentRules.EquipTime * (replace ? 2 : 1);
        return (true, cost, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUnequip(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        bool isArmor,
        List<DungeonFeedbackEvent> feedback)
    {
        var ok = isArmor
            ? hero.Belongings.TryUnequipArmor(out var unequipped, out var errorZh)
            : hero.Belongings.TryUnequipWeapon(out unequipped, out errorZh);

        if (!ok || unequipped is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, errorZh);

        hero.JustMovedThroughDoor = false;
        var name = unequipped.FormatDisplayNameZh(hero.Belongings.Identification);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, name));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.EquipTime, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUseInventoryItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        HeroIntent intent,
        List<DungeonFeedbackEvent> feedback)
    {
        int itemId = intent.ItemId, targetItemId = intent.TargetItemId;
        var item = hero.Belongings.FindInBackpack(itemId);
        if (item is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中找不到指定物品。");

        if (item.DefinitionId == ItemDefinitionId.VaultBeacon)
        {
            int entrance = floor.EntranceCell;
            var passable = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: true);
            if (intent != HeroIntent.UseItem(itemId) || !floor.Size.IsInteriorCell(entrance) || !passable[entrance] ||
                FindAliveMobAt(floor, entrance) != null || _pathfinder.BuildDistanceMap(floor.Size, entrance, passable)[hero.Cell] == int.MaxValue ||
                !hero.Belongings.TryConsumeOneFromBackpack(itemId, out _))
                return (false, 0, false, RunReasonCodes.InvalidTarget, "无法传送至入口。");
            feedback.Add(new(DungeonFeedbackKind.HeroTeleported, hero.Cell, entrance, 0, "返回入口"));
            hero.Cell = entrance;
            PressGround(runId, dungeon, floor, hero, actors, simulation, entrance, rng, feedback);
            BuffRules.RemoveBuff(hero.Buffs, BuffKind.Roots);
            hero.JustMovedThroughDoor = false;
            dungeon.TouchMutation(runId);
            return (true, 1, false, null, null);
        }

        if (item.Definition.Category == ItemCategory.Remains)
            return UseRemains(runId, dungeon, floor, hero, item, intent, rng);

        if (item.DefinitionId == ItemDefinitionId.ShardOfOblivion)
        {
            var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
            bool intuition = target != null && (target == hero.EquippedRing1 || target == hero.EquippedRing2)
                && hero.Warrior.TransformedRank("thiefs_intuition") == 2;
            if (target is not { Identified: false, Definition.Upgradable: true } ||
                !target.IdentificationReady && !intuition)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "还没有充分掌握这件装备。");
            target.Identified = target.CursedKnown = target.CurChargeKnown = true;
            target.UsesLeftToId = target.AvailableUsesToId = 0;
            if (target.Definition.UsesAppearanceTable) hero.Belongings.MarkTypeIdentified(target.DefinitionId);
            dungeon.AppendLog(runId, "你鉴定了这个物品！", new(AdventureAction.ShardIdentified));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, target.Level));
            dungeon.TouchMutation(runId);
            return (true, 0, false, null, null);
        }

        if (item.Definition.Category == ItemCategory.Potion)
        {
            if (PotionRules.NeedsChoice(item.DefinitionId))
                return ChoosePotion(runId, dungeon, floor, hero, rng, item.DefinitionId, intent, feedback);
            if (intent.TargetItemId != 0 || intent.TargetCell != -1 || intent.TalentTier != 0 || intent.DiscardPotion)
                return (false, 0, false, RunReasonCodes.InvalidTarget, "这瓶药剂无需选择目标。");
            return ExecuteDrinkPotion(runId, dungeon, floor, hero, rng, item, feedback);
        }

        if (item.Definition.Category == ItemCategory.Scroll)
            return ExecuteReadScroll(runId, dungeon, floor, hero, actors, simulation, rng, item.DefinitionId, intent, feedback);

        if (item.Definition.Category == ItemCategory.Runestone)
            return UseInventoryStone(runId, dungeon, hero, item, intent, rng, feedback);

        if (item.Definition.Category == ItemCategory.Utility)
            return UseUtility(runId, dungeon, floor, hero, actors, simulation, item, intent, rng);

        if (item.DefinitionId == ItemDefinitionId.Stylus)
        {
            var armor = hero.Belongings.FindOwnedAnywhere(targetItemId);
            if (armor == null || armor.Definition.Category != ItemCategory.Armor || !armor.CursedKnown
                || armor.Cursed || armor.Glyph?.Grade == GlyphGrade.Curse)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择已确认无诅咒的护甲。");

            if (!hero.Belongings.TryConsumeOneFromBackpack(itemId, out _))
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中找不到奥术刻笔。");
            armor.Glyph = ArmorGlyphRules.RollInscription(rng, armor.Glyph);
            dungeon.AppendLog(runId, "你用刻笔雕刻了盔甲。", new(AdventureAction.Inscribe));
            feedback.Add(new(DungeonFeedbackKind.ArmorInscribed, hero.Cell, hero.Cell));
            dungeon.TouchMutation(runId);
            return (true, 2f, false, null, null);
        }

        if (item.Definition.Category == ItemCategory.Food)
            return ExecuteEat(runId, dungeon, floor, hero, rng, item, feedback);

        if (item.Definition.Category == ItemCategory.Seed && PlantCatalog.TryFromSeedDefinitionId(item.DefinitionId, out var seedPlantKind))
        {
            if (floor.Depth >= 5 && floor.Terrain[hero.Cell] == TerrainType.Chasm)
                return (false, 0f, false, RunReasonCodes.InvalidTarget, "下方区域尚未开放。");
            hero.Belongings.TryDetachForGround(itemId, 1, () => dungeon.AllocateItemId(runId), out var plantedSeed, keepPlaceholder: true);
            if (plantedSeed is not null)
            {
                hero.JustMovedThroughDoor = false;
                LandSeed(runId, dungeon, floor, hero, actors, simulation, plantedSeed, seedPlantKind, hero.Cell, rng, feedback);
                dungeon.TouchMutation(runId);
                return (true, 1.0f, false, null, null);
            }
        }

        return (false, 0f, false, RunReasonCodes.InvalidTarget, $"{item.FormatDisplayNameZh(hero.Belongings.Identification)} 不能直接使用。");
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteDropItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors, SimulationModel simulation, IRandomStream rng,
        int itemId,
        int quantity,
        List<DungeonFeedbackEvent> feedback)
    {
        if (floor.Depth >= 5 && floor.Terrain[hero.Cell] == TerrainType.Chasm)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "下方区域尚未开放。");
        if (DetachForGround(runId, dungeon, hero, itemId, quantity, throwing: false) is not { } dropped)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法放下该物品。");

        if (dropped.DefinitionId == ItemDefinitionId.BeaconOfReturning && hero.Belongings.CountByDefinition(dropped.DefinitionId) == 0)
            hero.Alchemy = hero.Alchemy with { Beacon = null };
        if (dropped.DefinitionId == ItemDefinitionId.RingMight)
            hero.UpdateMaxHpForRingsAndLevel(boostHp: false);

        hero.JustMovedThroughDoor = false;
        if (dropped.DefinitionId == ItemDefinitionId.ShatteredPot)
            MoveBees(floor, -1, floor.Terrain[hero.Cell] == TerrainType.Chasm ? null : hero.Cell, dropped.Quantity);
        PlaceLooseItem(floor, dropped, hero.Cell);
        if (dropped.DefinitionId == ItemDefinitionId.CeremonialCandle)
            CheckCandles(runId, dungeon, floor, hero, actors, simulation, rng);
        TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
        var name = dropped.FormatDisplayNameZh(hero.Belongings.Identification);
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, dropped.Quantity, $"丢弃 {name}"));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.DropTime, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) TransitionToDepth(
        RunOperationScope scope,
        RunId runId,
        int targetDepth,
        bool arrivingFromAbove,
        DungeonModel dungeon,
        ActorModel actors,
        SimulationModel simulation,
        RandomModel randomModel,
        List<DungeonFeedbackEvent> feedback,
        bool falling = false, bool teleport = false, int? beaconCell = null, int? jumpTarget = null)
    {
        if (targetDepth < 1 || targetDepth > 5 && !(dungeon.Hero!.Quests.Amulet == AmuletStage.Ascending &&
            targetDepth == dungeon.CurrentDepth - 1 && dungeon.TryGetFloor(targetDepth, out _)))
        {
            var msg = dungeon.CurrentFloor.BossDefeated
                ? "你已抵达下水道出口。下一片区域尚未开放。"
                : "下水道 5 层更深处的区域将在后续章节解锁！";
            return (false, 0f, false, RunReasonCodes.InvalidTarget, msg);
        }

        bool creating = !dungeon.TryGetFloor(targetDepth, out var targetFloor);
        int nextItemId = dungeon.NextItemId;
        if (creating)
        {
            var previous = targetDepth > 1 && dungeon.TryGetFloor(targetDepth - 1, out var prior) ? prior.Generation : null;
            // RegularPainter 只在尚未得到搜索页时隐藏二层入口的普通门。重访沿用已探索的地图。
            bool hideDoors = RegionalLoot.Entrance(targetDepth, dungeon.Hero!.Quests.Pages, false)
                is { Id: ItemDefinitionId.GuidePage };
            var data = SewerFloorGenerator.GenerateNext(randomModel.RootSeed!.Value, targetDepth, previous,
                SewerLoot.ArtifactMask(AllocatedArtifacts(dungeon.Hero!, dungeon.CaptureFloors())),
                trinkets: FloorTrinkets.Capture(dungeon.Hero.Belongings), hideEntranceDoors: hideDoors,
                laboratoryPage: RegionalLoot.SewerLaboratoryPage(targetDepth, dungeon.Hero.Quests.Pages));
            (targetFloor, nextItemId, _) = BuildFloorRuntimeState(data, simulation.Now, nextItemId, actors.NextActorIdValue);
            PlaceDocuments(data, targetFloor, dungeon.Hero.Quests.Pages, ref nextItemId);
        }

        var hero = dungeon.Hero!;
        int arrival = beaconCell ?? (arrivingFromAbove ? targetFloor.EntranceCell : targetFloor.ExitCell);
        if (actors.BoundRunId != runId || simulation.BoundRunId != runId || simulation.Phase == SimulationPhase.Faulted)
            throw new InvalidOperationException("Floor transition requires an active simulation and actor schedule.");
        _ = checked(dungeon.NextRegistrationOrder + 1 + targetFloor.Mobs.Values.Count(m => m.IsAlive));

        var rng = new RunBoundRandomStream(randomModel, runId);
        var pending = targetDepth > 1 && dungeon.TryGetFloor(targetDepth - 1, out var above) ? above.FallingItems : null;
        var relocate = falling || teleport || FindAliveMobAt(targetFloor, arrival) != null;
        var cells = relocate || pending is { Count: > 0 } ? LandingCells(targetFloor) : null;
        if (cells is { Count: 0 })
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "目标层没有可用落点。");
        if (relocate)
        {
            var origin = dungeon.CurrentFloor.Size.CellToPoint(jumpTarget ?? hero.Cell);
            var pit = falling && dungeon.CurrentFloor.WeakFloor?.ContainsInterior(origin.X, origin.Y) == true
                ? targetFloor.PitRoom : null;
            arrival = PickLanding(targetFloor, cells!, pit, rng);
        }
        var visible = ComputeHeroFov(targetFloor, hero, arrival, enteringFloor: true);
        // 装配与视野计算全部成功后才发布。RegisterActor 在重建队列时推进 ActorId。
        scope.MarkMutated("commit_floor_transition");
        if (jumpTarget != null) BuffRules.RemoveBuff(hero.Buffs, BuffKind.Levitation);
        if (creating) dungeon.StoreGeneratedFloor(runId, targetFloor, nextItemId);
        DisarmDelayedPresses(dungeon.CurrentFloor, hero);
        dungeon.CurrentFloor.Sinkhole = null;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.ChallengeArena);
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Awareness);
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Shadows);
        foreach (var guard in dungeon.CurrentFloor.Mobs.Values.Where(m => m.IsPrismatic && m.IsAlive).ToArray())
        {
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.PrismaticGuard, guard.Hp);
            dungeon.CurrentFloor.Mobs.Remove(guard.ActorId);
        }
        // Level.beforeTransition 把英雄的半回合补到整拍。较慢的怪物保留冷却，离层期间暂停。
        var arrivalTime = ActorTimeRules.SpendToWhole(simulation.Now);
        foreach (var resident in dungeon.CurrentFloor.Mobs.Values)
            if (resident.IsAlive && actors.TryGetEntry(resident.ActorId, out var entry))
                resident.OffFloorDelay = Math.Max(0, entry.Time - arrivalTime);
        if (hero.DeferredDamage > 0) hero.DeferredAt = Math.Max(hero.DeferredAt, arrivalTime);
        simulation.SetClockAndActor(runId, arrivalTime, hero.ActorId, SimulationPhase.AwaitingInput);
        MoveGhostToFloor(dungeon.CurrentFloor, targetFloor, arrival, simulation.Now);
        // 楼梯不推进回合。立即撤销旧层目标，保留香炉冷却。
        hero.Trinkets.Pending = null;
        dungeon.SetCurrentDepth(runId, targetDepth);
        hero.RootArmor = 0;
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Sungrass);
        hero.Cell = arrival;
        hero.JustMovedThroughDoor = false;
        targetFloor.Visibility.ApplyCurrentFov(visible.AsSpan());
        UpdateTalisman(targetFloor, hero);
        RebuildActorScheduleForCurrentFloor(runId, simulation, actors, dungeon);

        if (pending is { Count: > 0 })
        {
            foreach (var item in pending)
            {
                item.FellThroughPit = false;
                item.Cell = PickLanding(targetFloor, cells!, null, rng);
                if (ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Potion)
                    ShatterPotionAtCell(runId, dungeon, targetFloor, hero, item.DefinitionId, item.Cell, rng, feedback);
                else if (PlantCatalog.TryFromSeedDefinitionId(item.DefinitionId, out var kind))
                    LandSeed(runId, dungeon, targetFloor, hero, actors, simulation, item.ToItemInstance(),
                        kind, item.Cell, rng, feedback);
                else if (item.DefinitionId == ItemDefinitionId.Honeypot)
                {
                    var pot = item.ToItemInstance();
                    ShatterHoney(runId, dungeon, targetFloor, hero, actors, simulation, pot, item.Cell, false, rng);
                    targetFloor.Items.Add(GroundItemState.FromItemInstance(pot, item.Cell));
                }
                else
                    targetFloor.Items.Add(item);
            }
            pending.Clear();
            RecomputeHeroFov(targetFloor, hero);
        }
        // GameScene 用是否下行到最深层区分“降入”和“回到”。历史记录保留到达时的楼层特征。
        bool descend = arrivingFromAbove && !dungeon.CaptureFloors().Any(f => f.Depth > targetDepth);
        string arrivalText = falling ? $"你坠入了下水道第 {targetDepth} 层。"
            : teleport ? $"失控的魔力把你送回了 _下水道第 {targetDepth} 层_。"
            : descend ? $"你顺着楼梯深入了 _下水道第 {targetDepth} 层_。"
            : $"你沿楼梯返回了 _下水道第 {targetDepth} 层_。";
        dungeon.AppendLog(runId, arrivalText, new(descend ? AdventureAction.Descend : AdventureAction.Return,
            Amount: targetDepth, Extra: (int)(targetFloor.Generation?.Feeling ?? SewerFeeling.Normal)));
        if (falling && hero.IsAlive)
        {
            ApplyFall(runId, dungeon, hero, actors, simulation, rng, feedback);
            RecomputeHeroFov(targetFloor, hero);
        }
        if (targetDepth == 5 && arrivingFromAbove && !targetFloor.BossDefeated)
            dungeon.AppendLog(runId, "空气中弥漫着刺鼻的淤泥恶臭……下水道之王 _粘咕_ 就潜伏在深处！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.FloorChanged, hero.Cell, hero.Cell, targetDepth, $"第 {targetDepth} 层")
            { DamageSource = falling ? DungeonDamageSource.Fall : default });
        return (true, 0f, true, null, null);
    }

    private async Task AdvanceHeroAndPumpMobsAsync(
        AttackGate attacks,
        RunId runId,
        int pumpBudget,
        bool forcedWait,
        bool resting,
        float heroTimeCost,
        DungeonModel dungeon,
        SimulationModel simulation,
        ActorModel actors,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        VisibleWalks walks)
    {
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;

        // 先刷新 Hero 行动后的 FOV，供本轮怪物感知判定使用。
        RecomputeHeroFov(floor, hero);

        if (!hero.IsAlive)
        {
            simulation.MarkTerminated(runId, SimulationPhase.Stopped);
            return;
        }

        if (hero.PendingResurrection) return;

        // 同一次推进复用视野缓冲。感知由怪物自己的位置和状态决定，开门后重建遮挡。
        bool[]? blocking = null;
        bool[]? sight = null;
        var terrainVersion = -1;
        // 敌意只在投掷时新增，同一轮只收集一次。行动前仍复查存活、到期和视野。
        var markedMobs = floor.Mobs.Values.Where(m => BuffRules.HasBuff(m.Buffs, BuffKind.Aggression)).ToArray();
        bool Sees(MobState observer, int cell)
        {
            var range = BuffRules.HasBuff(observer.Buffs, BuffKind.Blindness) ? 1 : observer.Kind == MobKind.Bee ? 4
                : observer.Kind == MobKind.Ward ? observer.Summon!.WardSight : CombatRules.DefaultHeroViewDistance;
            if (ChebyshevDistance(floor.Size, observer.Cell, cell) > range) return false;
            if (blocking is null || terrainVersion != floor.TerrainCacheVersion)
            {
                blocking = TerrainRules.BuildLosBlockingMask(floor.GetCachedFlags());
                terrainVersion = floor.TerrainCacheVersion;
            }
            sight ??= new bool[floor.Size.Length];
            var mask = blocking;
            if (!observer.IsHeroAlly && floor.SmokeScreen.Count > 0)
            {
                mask = (bool[])blocking.Clone();
                foreach (var smoke in floor.SmokeScreen.Keys) mask[smoke] = true;
            }
            ShadowCaster.CastShadow(floor.Size, observer.Cell, mask, range, sight);
            return sight[cell];
        }

        void SpendHeroTime(float cost)
        {
            if (!actors.TryGetEntry(hero.ActorId, out var entry) || !entry.Active)
                throw new InvalidOperationException("Active hero is missing from the schedule.");
            var next = ActorTimeRules.SpendConstant(entry.Time, cost);
            if (next <= entry.Time)
                throw new InvalidOperationException("Hero action did not advance simulation time.");
            actors.UpdateTime(runId, hero.ActorId, next);
            foreach (var sentry in floor.Mobs.Values)
                if (sentry.Kind == MobKind.Sentry && sentry.IsAlive)
                    ChargeSentry(runId, dungeon, floor, hero, sentry, cost, Sees, rng, feedback);
            dungeon.IncrementTurn(runId);
        }

        var previousHp = hero.Hp;
        int hourglassDelays = 0;
        // 原版寒气在同刻英雄之后作用。英雄恰好到整数拍时仍可先行动，跨过去则不能再延后一拍。
        float nextColdTick = MathF.Ceiling(simulation.Now);
        float nextFoliageTick = floor.Foliage.IsEmpty ? float.PositiveInfinity : nextColdTick;
        SpendHeroTime(heroTimeCost);

        while (true)
        {
            if (!hero.IsAlive)
            {
                simulation.MarkTerminated(runId, SimulationPhase.Stopped);
                return;
            }
            var outcome = _scheduler.Pump(runId, simulation, actors,
                entry =>
                {
                    // 长动作跨过整数时刻时，先结算已到期的状态，再重新核对候选。
                    if (hero.NextBuffTickTime < entry.Time || (hero.DeferredDamage > 0 && hero.DeferredAt < entry.Time))
                    {
                        PumpBuffsAndHungerUpTo(runId, dungeon, floor, hero, actors, simulation,
                            MathF.BitDecrement(entry.Time), rng, feedback, ref hourglassDelays, ref nextColdTick, ref nextFoliageTick);
                        if (!hero.IsAlive) return SimulationStepDirective.StopRun("hero_died");
                        if (hero.PendingResurrection || IsFalling(floor, hero)) return SimulationStepDirective.AwaitInput();
                    }
                    if (entry.ActorId == hero.ActorId) return SimulationStepDirective.AwaitInput();
                    if (!floor.Mobs.TryGetValue(entry.ActorId, out var mob) || !mob.IsAlive)
                    {
                        actors.RemoveActor(runId, entry.ActorId);
                        return SimulationStepDirective.Continue();
                    }

                    if (nextFoliageTick <= entry.Time)
                        TickFoliage(floor, hero, feedback, ref nextFoliageTick);
                    var mobCost = RunMobTurn(attacks, Sees, markedMobs, runId, dungeon, floor, hero, actors, simulation,
                        mob, entry.RegistrationOrder, rng, feedback, walks);
                    mobCost = ActionCost(mob.Buffs, simulation.Now - (mob.NextBuffTickTime - 1f), mobCost);
                    if (BuffRules.GetBuff(mob.Buffs, BuffKind.TimeBubble) is { } mobBubble)
                    {
                        if (attacks.Pending || !BuffRules.SpendTimeBubble(mobBubble, mobCost))
                            mob.Buffs.Remove(mobBubble);
                        if (!attacks.Pending) mobCost = 0;
                    }
                    if (attacks.Pending)
                    {
                        attacks.AfterHit = () =>
                        {
                            if (IsCurrentMobTurn(dungeon, floor, actors, mob, entry.RegistrationOrder))
                                actors.UpdateTime(runId, mob.ActorId, ActorTimeRules.SpendConstant(entry.Time, mobCost));
                        };
                        return SimulationStepDirective.AwaitPresentation(simulation.PendingActionId!.Value);
                    }
                    if (mob.IsAlive)
                        actors.UpdateTime(runId, mob.ActorId, ActorTimeRules.SpendConstant(entry.Time, mobCost));

                    if (!hero.IsAlive)
                        return SimulationStepDirective.StopRun("hero_died");

                    return hero.PendingResurrection ? SimulationStepDirective.AwaitInput() : SimulationStepDirective.Continue();
                },
                stepBudget: pumpBudget);

            if (outcome.Status == SimulationPumpStatus.AwaitingPresentation && attacks.Pending)
            {
                await attacks.CompleteAsync().ConfigureAwait(false);
                if (!hero.IsAlive)
                {
                    simulation.MarkTerminated(runId, SimulationPhase.Stopped);
                    return;
                }
                if (!hero.PendingResurrection) continue;
            }
            if (hero.PendingResurrection)
            {
                // 普通十字架等待玩家选择。停止在致命一击，保留同刻尚未出手的怪物及其冷却。
                actors.UpdateTime(runId, hero.ActorId, simulation.Now);
                simulation.SetClockAndActor(runId, simulation.Now, hero.ActorId, SimulationPhase.AwaitingInput);
                return;
            }
            if (outcome.Status == SimulationPumpStatus.CompletedBudget)
            {
                await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
                continue;
            }
            if (outcome.Status == SimulationPumpStatus.Stopped && !hero.IsAlive) return;
            if (outcome.Status != SimulationPumpStatus.AwaitingInput)
                throw new InvalidOperationException($"Unexpected turn boundary: {outcome.Status} ({outcome.DiagnosticReason}).");

            // 按模拟时钟结算，预算切片不能额外触发状态或饥饿。
            if (IsFalling(floor, hero)) return;
            PumpBuffsAndHungerUpTo(runId, dungeon, floor, hero, actors, simulation, simulation.Now, rng, feedback, ref hourglassDelays, ref nextColdTick, ref nextFoliageTick);
            if (IsFalling(floor, hero)) return;
            if (!hero.IsAlive)
            {
                simulation.MarkTerminated(runId, SimulationPhase.Stopped);
                return;
            }
            // 本次行动新触发的麻痹先随快照展示，下一次输入才进入强制等待。
            var paralyzed = BuffRules.IsParalyzed(hero.Buffs);
            if (hero.PendingResurrection) return;
            // 每个实际经过的逻辑拍都可触发诅咒。到英雄边界再扣时，避免在遍历调度队列时改写当前候选。
            if (hourglassDelays > 0)
            {
                hourglassDelays--;
                SpendHeroTime(HeroActionCost(hero, simulation.Now, 1f));
                continue;
            }
            if (resting)
            {
                RecomputeHeroFov(floor, hero);
                if (paralyzed || hero.Hp < previousHp || hero.Hp >= hero.MaxHp || hero.Hunger.IsStarving
                    || floor.Mobs.Values.Any(m => IsEnemy(m)
                        && floor.Visibility.IsVisible(m.Cell) && !BuffRules.HasBuff(m.Buffs, BuffKind.Invisibility)))
                    return;
                previousHp = hero.Hp;
            }
            else if (!forcedWait || !paralyzed) return;
            SpendHeroTime(resting ? 1f : HeroActionCost(hero, simulation.Now, 1f));
        }
    }

    private void PumpBuffsAndHungerUpTo(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        float simNow,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        ref int hourglassDelays,
        ref float nextColdTick,
        ref float nextFoliageTick)
    {
        // 长动作按时刻交错推进双方状态，避免先结算英雄未来的死亡。
        while (hero.IsAlive && !hero.PendingResurrection && (hero.NextBuffTickTime <= simNow
            || (hero.DeferredDamage > 0 && hero.DeferredAt <= simNow)))
        {
            // 粘稠从首次受击起每回合结算，不能提前对齐到全局整数时刻。
            if (hero.DeferredDamage > 0 && hero.DeferredAt < hero.NextBuffTickTime)
            {
                var damage = ArmorGlyphEffects.TickDeferred(hero);
                ApplyHeroDamage(hero, damage, out var damageBeat, DamageMode.Deferred);
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell,
                    damage, $"延迟伤害 -{damage}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Deferred });
                if (!hero.IsAlive)
                {
                    var cause = $"你在下水道第 {floor.Depth} 层因延迟伤害而倒下。";
                    FatalDamage(runId, dungeon, cause, hero.Cell, feedback);
                }
                continue;
            }

            var landed = false;
            var tick = hero.NextBuffTickTime;
            hero.NextBuffTickTime += 1.0f;
            if (hero.NextBuffTickTime <= tick)
                throw new InvalidOperationException("Buff clock did not advance.");

            // 没有怪物轮到行动时也要推进房间效果，长动作每跨一拍只更新一次。
            if (nextFoliageTick < tick)
                TickFoliage(floor, hero, feedback, ref nextFoliageTick);
            if (BuffRules.HasBuff(hero.Buffs, BuffKind.Foresight)) RevealNearby(floor, hero.Cell);
            if (hero.HeroClassId == "duelist" && floor.RegenOn && hero.Quests.WeaponCharge < hero.Quests.WeaponCap(hero.Level))
            {
                int cap = hero.Quests.WeaponCap(hero.Level);
                float rate = (hero.Quests.Subclass == "champion" ? 1.5f : 1f) / (60f - 1.5f * (cap - (int)hero.Quests.WeaponCharge));
                hero.Quests = hero.Quests with { WeaponCharge = Math.Min(cap, hero.Quests.WeaponCharge + rate) };
            }
            TickDust(runId, dungeon, floor, hero, actors, simulation, rng);
            TickTrinkets(runId, dungeon, floor, hero, actors, simulation, rng);
            MarkSacrifices(floor, hero, feedback);
            TickGases(runId, dungeon, floor, hero, actors, rng, feedback, tickCold: nextColdTick < tick);
            nextColdTick = tick;
            if (!hero.IsAlive) break;

            // 持续治疗 Buff（原版优先级 HERO_PRIO - 1，先于减益与饥饿生效）
            for (var index = 0; index < hero.Buffs.Count;)
            {
                var healingBuff = hero.Buffs[index++];
                if (healingBuff.Kind != BuffKind.Healing) continue;
                var hRes = BuffRules.TickBuffOneTurn(healingBuff, floor.Depth, onWater: false, rng, maxHp: hero.MaxHp);
                if (hRes.Healed > 0)
                {
                    var applied = Math.Clamp(hero.MaxHp - hero.Hp, 0, hRes.Healed);
                    hero.Hp += applied;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell, applied, $"+{hRes.Healed} HP")
                        { EffectBuff = BuffKind.Healing, Overheal = hRes.Healed - applied });
                }
                if (hRes.Expired)
                    hero.Buffs.RemoveAt(--index);
            }

            // Regeneration.act 在恢复关闭时保留小数进度，封层期间不应用盐晶立方。
            if (floor.RegenOn)
            {
                WeaponModifierRules.RepairCrystals(hero.Belongings);
                float delay = ArtifactRules.RegenerationDelay(hero.Belongings, hero.MagicImmune);
                if (!floor.IsLocked) delay /= TrinketRules.RegenFactor(hero.Belongings.Rank(ItemDefinitionId.SaltCube));
                int regen = BuffRules.TickNaturalRegenOneTurn(hero.Hunger, hero.Hp, hero.MaxHp, delay);
                if (regen > 0) hero.Hp += regen;
            }

            if (!hero.MagicImmune) TickWandRechargesOneTurn(hero, floor.RegenOn);
            TickArtifacts(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
            if (hero.Belongings.Artifact(ItemDefinitionId.TimekeepersHourglass) is { Cursed: true } && rng.NextInt(10) == 0)
                hourglassDelays++;
            TickTimeArtifacts(runId, dungeon, hero);
            TickKeyWalls(floor);

            // 饥饿度与饿晕扣血（Boss 封锁楼层期间按原版 LockedFloor 暂停饥饿消耗）
            if (!floor.IsLocked && !hero.InStasis && !BuffRules.HasBuff(hero.Buffs, BuffKind.WellFed)
                && !BuffRules.HasBuff(hero.Buffs, BuffKind.ChallengeArena))
            {
                float rate = 1 / (1 + .25f * hero.Belongings.Rank(ItemDefinitionId.SaltCube));
                if (!hero.Hunger.IsStarving && BuffRules.HasBuff(hero.Buffs, BuffKind.Shadows)) rate /= 1.5f;
                var hungerRes = BuffRules.TickHungerOneTurn(hero.Hunger, hero.MaxHp, rate);
                ApplyHungerTickOutcome(runId, dungeon, hero, hungerRes, feedback);
                if (!hero.IsAlive)
                    break;
            }

            // 流血 / 燃烧 / 中毒 / 苛性淤泥及持续状态结算（结合元素之戒抗性与踩水熄灭/清洗）
            var onWater = floor.Terrain[hero.Cell] == TerrainType.Water && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation);
            var elemResMult = WandAndRingRules.ComputeElementsPowerMultiplier(hero.Belongings);
            // 同次状态结算中新触发的战士护盾，从下一次才开始倒计时。
            bool sealReady = hero.Warrior.Cooldown == 0;
            // 受伤可能同时耗尽并移除招架盾。
            foreach (var buff in hero.Buffs.AsEnumerable().Reverse())
            {
                if (buff.Kind is BuffKind.Healing or BuffKind.GravityChaos)
                    continue;

                if (buff.Kind == BuffKind.Shadows && TouchesNonAlly(floor, hero))
                {
                    hero.Buffs.Remove(buff);
                    continue;
                }
                if (buff.Kind == BuffKind.Burning && hero.ActiveGlyphArmor?.Glyph?.Id == ArmorGlyphRules.Brimstone)
                {
                    hero.Buffs.Remove(buff);
                    continue;
                }
                if (buff.Kind == BuffKind.Blocking)
                {
                    buff.Remaining -= WarriorRules.ShieldDecayFactor(hero);
                    if (buff.IsExpired) hero.Buffs.Remove(buff);
                    continue;
                }
                if (buff.Kind == BuffKind.MagicalSleep && hero.Buffs.Contains(buff))
                {
                    if (hero.Hp < hero.MaxHp) hero.Hp++;
                    if (hero.Hp == hero.MaxHp) hero.Buffs.Remove(buff);
                    continue;
                }
                if (buff.Kind == BuffKind.AquaHealing)
                {
                    if (onWater && hero.Hp < hero.MaxHp && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                    {
                        float amount = Math.Min(buff.Remaining, Math.Min(hero.MaxHp - hero.Hp, Math.Max(1, hero.MaxHp / 50f)));
                        int healed = (int)amount + (rng.NextFloat() < amount % 1 ? 1 : 0);
                        hero.Hp += healed;
                        buff.Remaining -= healed;
                        if (buff.IsExpired) hero.Buffs.Remove(buff);
                    }
                    continue;
                }
                if (buff.Kind == BuffKind.ToxicImbue) SeedCloud(floor, floor.ToxicGas, hero.Cell, 60);
                var bRes = BuffRules.TickBuffOneTurn(buff, floor.Depth, onWater, rng, hero.MaxHp);
                if (bRes.Healed > 0 && hero.Hp < hero.MaxHp)
                {
                    int healed = Math.Min(hero.MaxHp - hero.Hp, bRes.Healed);
                    hero.Hp += healed;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell, healed, $"+{healed} HP"));
                }
                var effectiveBuffDmg = bRes.Damage;
                if (effectiveBuffDmg > 0 && buff.Kind is BuffKind.Burning or BuffKind.Poison or BuffKind.Ooze)
                    effectiveBuffDmg = Math.Max(0, (int)MathF.Round(effectiveBuffDmg * elemResMult));

                if (effectiveBuffDmg > 0)
                {
                    effectiveBuffDmg = ApplyHeroDamage(hero, effectiveBuffDmg, out var damageBeat);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, effectiveBuffDmg, $"{buff.NameZh} -{effectiveBuffDmg}") { HeroDamage = damageBeat, EffectBuff = buff.Kind });
                    if (!hero.IsAlive)
                    {
                        var cause = $"你在下水道第 {dungeon.CurrentDepth} 层因{buff.NameZh}而倒下。";
                        if (bRes.Expired) hero.Buffs.Remove(buff);
                        FatalDamage(runId, dungeon, cause, hero.Cell, feedback, fatalBuff: buff.Kind);
                        break;
                    }
                }

                if (bRes.WashedOffByWater)
                {
                    var verb = buff.Kind == BuffKind.Burning ? "身上的火焰被积水扑灭了。" : "身上的苛性淤泥被积水洗净了。";
                    dungeon.AppendLog(runId, verb);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, hero.Cell, hero.Cell, 0, buff.Kind == BuffKind.Burning ? "火焰熄灭" : "淤泥洗净"));
                }

                if (bRes.Expired)
                {
                    hero.Buffs.Remove(buff);
                    if (buff.Kind == BuffKind.MagicImmune)
                        hero.UpdateMaxHpForRingsAndLevel(boostHp: false);
                    if (buff.Kind == BuffKind.Drowsy && hero.Hp < hero.MaxHp)
                        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.MagicalSleep, 1);
                    if (buff.Kind == BuffKind.Frost && onWater)
                        BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Chill, 5);
                    if (buff.Kind == BuffKind.Levitation && !BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                        landed = true;
                }
            }
            if (landed && hero.IsAlive)
            {
                if (IsFalling(floor, hero))
                {
                    // 调度器已预选下一行动者。坠落中断长动作，成功换层与失败重试都从实际到期时刻继续。
                    actors.UpdateTime(runId, hero.ActorId, tick);
                    simulation.SetClockAndActor(runId, tick, hero.ActorId, SimulationPhase.AwaitingInput);
                    break;
                }
                PressGround(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
            }
            if (hero.IsAlive && BuffRules.GetBuff(hero.Buffs, BuffKind.PrismaticGuard) is { } guard &&
                floor.Mobs.Values.Any(m => IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)
                    && floor.Size.ChebyshevDistance(m.Cell, hero.Cell) < 5)
                && SpawnImages(runId, dungeon, floor, hero, actors, simulation, rng, feedback, 1, (int)guard.Remaining))
                hero.Buffs.Remove(guard);
            if (hero.IsAlive) ClassArmorRules.Recharge(hero.Belongings, floor.RegenOn);
            WarriorRules.Tick(hero, floor.Mobs.Values.Any(m => IsEnemy(m)
                && floor.Visibility.IsVisible(m.Cell) && !BuffRules.HasBuff(m.Buffs, BuffKind.Invisibility)),
                floor.RegenOn, sealActivated: sealReady && hero.Warrior.Cooldown > 0);
            if (floor.IsLocked) floor.Battle = floor.Battle?.Tick();
            if (hero.IsAlive && floor.ReturningBoomerangs.Count > 0)
                AdvanceBoomerangs(runId, dungeon, floor, hero, actors, simulation, tick, rng, feedback);
            if (hero.IsAlive && !hero.PendingResurrection)
                TickWildMagic(runId, dungeon, floor, hero, actors, simulation, rng, feedback);
            if (floor.PitTriggered) break;
            if (hero.IsAlive) TickBombs(runId, dungeon, floor, hero, actors, rng, feedback);
            if (hero.IsAlive) TickMobBuffs(runId, dungeon, floor, hero, actors, tick, rng, feedback);
        }

        // 分数回合已经跨过最后一个整点。只补已到期的场，避免让饥饿、火焰或持续伤害提前。
        if (hero.IsAlive && nextFoliageTick < simNow)
            TickFoliage(floor, hero, feedback, ref nextFoliageTick);
        if (hero.IsAlive && nextColdTick < simNow)
        {
            if (floor.Freezing.Count > 0) TickFreezing(runId, dungeon, floor, hero, rng, feedback);
            nextColdTick += 1f;
        }
        dungeon.TouchMutation(runId);
    }

    private static void TickMobBuffs(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        HeroState hero, ActorModel actors, float simNow, IRandomStream rng, List<DungeonFeedbackEvent> feedback)
    {
        foreach (var mob in floor.Mobs.Values.OrderBy(m => m.ActorId.Value).ToList())
        {
            if (!mob.IsAlive)
                continue;

            if (mob.Buffs.Count == 0)
            {
                mob.NextBuffTickTime = MathF.Floor(simNow) + 1.0f;
                continue;
            }

            // 外层已按当前层的每一拍调用。返层或恢复旧档时，不能把离层时间补算给怪物。
            if (mob.NextBuffTickTime <= simNow)
            {
                mob.NextBuffTickTime = simNow + 1.0f;
                var damagingTicks = 0;
                var mobOnWater = !mob.Flying && floor.Terrain[mob.Cell] == TerrainType.Water;
                // 伤害会唤醒目标并移除睡眠，不能依赖伤害前的列表下标。
                foreach (var buff in mob.Buffs.AsEnumerable().Reverse())
                {
                    if (buff.Kind == BuffKind.MagicalSleep)
                    {
                        if (mob.AiState != MobAiState.Sleeping) mob.Buffs.Remove(buff);
                        else if (mob.IsHeroAlly && mob.Buffs.Contains(buff))
                        {
                            mob.Hp = Math.Min(mob.MaxHp, mob.Hp + 1);
                            if (mob.Hp == mob.MaxHp)
                            {
                                mob.Buffs.Remove(buff);
                                mob.AiState = MobAiState.Wandering;
                            }
                        }
                        continue;
                    }
                    var bRes = BuffRules.TickBuffOneTurn(buff, floor.Depth, mobOnWater, rng, mob.MaxHp);
                    if (bRes.Healed > 0 && mob.Hp < mob.MaxHp)
                        mob.Hp = Math.Min(mob.MaxHp, mob.Hp + bRes.Healed);

                    if (bRes.Damage > 0)
                    {
                        damagingTicks++;
                        int applied = DamageMob(runId, dungeon, floor, mob, bRes.Damage, feedback, source: buff.Kind);
                        if (floor.Visibility.IsVisible(mob.Cell))
                            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, mob.Cell, mob.Cell, applied, $"{buff.NameZh} -{applied}") { EffectBuff = buff.Kind });
                        if (!mob.IsAlive)
                        {
                            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                            break;
                        }
                    }

                    if (bRes.Expired)
                    {
                        mob.Buffs.Remove(buff);
                        if (buff.Kind == BuffKind.Aggression && IsEnemy(mob))
                        {
                            foreach (var observer in floor.Mobs.Values)
                                if (IsEnemy(observer) && observer.TargetCell == mob.Cell)
                                {
                                    observer.TargetCell = -1;
                                    if (mob.TargetCell == observer.Cell) mob.TargetCell = -1;
                                }
                        }
                        if (buff.Kind == BuffKind.SheepLife)
                        {
                            actors.RemoveActor(runId, mob.ActorId);
                            floor.Mobs.Remove(mob.ActorId);
                            foreach (var missile in mob.StuckMissiles) PlaceLooseItem(floor, missile, mob.Cell);
                            mob.Buffs.Clear();
                            break;
                        }
                        if (buff.Kind == BuffKind.Drowsy && (!mob.IsHeroAlly || mob.Hp < mob.MaxHp))
                        {
                            mob.AiState = MobAiState.Sleeping;
                            mob.TargetCell = -1;
                            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.MagicalSleep, 1);
                        }
                        if (buff.Kind == BuffKind.Frost && mobOnWater)
                            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Chill, 5);
                    }
                }
                // 迭代完成后再移除魅惑，避免改变当前增益索引。
                if (damagingTicks > 0) BuffRules.RecoverCharm(mob.Buffs, damagingTicks);
            }
        }
    }

    private static void ApplyHungerTickOutcome(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        HungerTickResult res,
        List<DungeonFeedbackEvent> feedback)
    {
        if (res.BecameHungry)
        {
            dungeon.AppendLog(runId, "你感到有些 _饥饿_，记得适时食用口粮。", new(AdventureAction.Hungry));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 0, "饥饿"));
        }
        if (res.BecameStarving)
        {
            dungeon.AppendLog(runId, "_你快饿晕了！_ 饥饿状态下无法自然恢复生命并会持续扣血。", new(AdventureAction.Starving));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 0, "饿晕!"));
        }
        if (res.StarvationDamage > 0)
        {
            ApplyHeroDamage(hero, res.StarvationDamage, out var damageBeat, DamageMode.Hunger);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, res.StarvationDamage, $"饥饿 -{res.StarvationDamage}") { HeroDamage = damageBeat });
            if (!hero.IsAlive)
            {
                var cause = $"你在下水道第 {dungeon.CurrentDepth} 层因极度饥饿倒下了。";
                FatalDamage(runId, dungeon, cause, hero.Cell, feedback, starved: true);
            }
        }
    }

    // 表现等待期间，原怪物可能已退场。同一 ActorId 重新注册也不能承接旧攻击或扣时。
    private static bool IsCurrentMobTurn(DungeonModel dungeon, FloorRuntimeState floor, ActorModel actors,
        MobState mob, long registrationOrder) =>
        mob.IsAlive && ReferenceEquals(dungeon.CurrentFloor, floor)
        && ReferenceEquals(floor.Mobs.GetValueOrDefault(mob.ActorId), mob)
        && actors.TryGetEntry(mob.ActorId, out var current) && current.Active
        && current.RegistrationOrder == registrationOrder;

    private float RunMobTurn(
        AttackGate attacks,
        Func<MobState, int, bool> sees,
        MobState[] markedMobs,
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        MobState mob,
        long registrationOrder,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        VisibleWalks walks)
    {
        void Attack(bool slam)
        {
            BuffRules.RemoveBuff(mob.Buffs, BuffKind.TimeBubble);
            bool Hit()
            {
                if (!hero.IsAlive || !IsCurrentMobTurn(dungeon, floor, actors, mob, registrationOrder)) return false;
                ResolveMobAttack(runId, dungeon, hero, mob, actors, simulation, rng, feedback, slam);
                return true;
            }
            // Mob.doAttack 在攻击者或目标任一可见时等待表现。
            if (floor.Visibility.IsVisible(hero.Cell)
                || floor.Visibility.IsVisible(mob.Cell) && !BuffRules.HasBuff(mob.Buffs, BuffKind.Invisibility))
                attacks.Begin(mob.ActorId, hero.ActorId, mob.Cell, hero.Cell, Hit);
            else
                Hit();
        }

        // Mob.act 在该怪物的下一次行动开始时撤掉表情，即使这次行动因麻痹跳过。
        mob.Emote = mob.AlertOnNextAct || mob.ExileAlerted ? MobEmote.Alert : MobEmote.None;
        mob.AlertOnNextAct = false;

        if (mob.Kind == MobKind.GhostHero)
            return RunGhostTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback);
        if (mob.Summon != null)
            return RunSummon(runId, dungeon, floor, hero, mob, actors, simulation, sees, rng, feedback);

        // 伪装中的拟态怪与待机中的活体雕像保持静止，直到被英雄触碰或攻击才苏醒。
        if (mob.Kind is MobKind.Sheep or MobKind.Sentry || mob.IsHiddenMimic || (mob.Kind == MobKind.Statue && mob.IsPassiveNpc))
            return 1.0f;

        // 鼠王：友好无敌 NPC，沉睡时不动，唤醒后只在安全格内四处乱窜，绝不攻击英雄。
        if (mob.Kind is MobKind.RatKing or MobKind.SadGhost)
        {
            if (mob.AiState == MobAiState.Sleeping)
                return 1.0f;
            if (rng.NextInt(2) == 0)
            {
                var rpt = floor.Size.CellToPoint(mob.Cell);
                var rdx = rng.NextInt(-1, 2);
                var rdy = rng.NextInt(-1, 2);
                if ((rdx != 0 || rdy != 0) && floor.Size.ContainsPoint(rpt.X + rdx, rpt.Y + rdy))
                {
                    var rnext = floor.Size.PointToCell(rpt.X + rdx, rpt.Y + rdy);
                    var rTerrain = floor.Terrain[rnext];
                    if (rnext != hero.Cell
                        && (mob.Kind != MobKind.SadGhost || rnext != floor.ExitCell &&
                            !floor.Heaps.ContainsKey(rnext) && !floor.Items.Any(i => i.Cell == rnext)
                            && floor.GetCachedOpenSpace()[rnext])
                        && FindAliveMobAt(floor, rnext) is null
                        && rTerrain is not (TerrainType.Door or TerrainType.OpenDoor or TerrainType.SecretDoor)
                        && (TerrainRules.GetBaseFlags(rTerrain) & TerrainFlags.Passable) != 0)
                    {
                        FaceTowards(floor.Size, mob, rnext);
                        MoveMobThroughDoor(floor, hero, mob, rnext, feedback);
                        if (!mob.Flying)
                        {
                            TrampleGrass(runId, dungeon, floor, hero, rnext, rng, feedback);
                            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, rnext, rng, feedback);
                        }
                        dungeon.TouchMutation(runId);
                    }
                }
            }
            return mob.Kind == MobKind.SadGhost ? 2f : 1f;
        }

        // 原版 Piranha.act：离水或浮空立即暴毙并掉落神秘生肉。
        if (mob.Kind == MobKind.Piranha && (floor.Terrain[mob.Cell] != TerrainType.Water || mob.Flying))
        {
            mob.Hp = 0;
            dungeon.AppendLog(runId, "_深水食人鱼_ 脱离水面挣扎片刻后死去了！");
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
            return 1.0f;
        }

        // Goo.act 的水疗与封层先于 Mob.act 的麻痹检查。
        if (mob.Kind == MobKind.Goo)
        {
            if (mob.AiState != MobAiState.Hunting) mob.PumpedUp = 0;
            if (!mob.Flying && floor.Terrain[mob.Cell] == TerrainType.Water && mob.Hp < mob.MaxHp)
            {
                mob.Hp++;
                floor.Battle = floor.Battle?.Heal();
                if (floor.Visibility.IsVisible(mob.Cell))
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobHealed, mob.Cell, mob.Cell, 1, "+1"));
                dungeon.TouchMutation(runId);
            }
            if (mob.AiState != MobAiState.Sleeping)
                EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
        }

        bool alerted = mob.ExileAlerted;
        mob.ExileAlerted = false;
        // 冰冻或麻痹状态下的怪物本回合无法行动（等待状态自然衰减或受击破冰）
        if (BuffRules.IsParalyzed(mob.Buffs))
        {
            mob.SawHeroLastTurn = false;
            return 1.0f;
        }

        if (!mob.IsBossOrMiniboss && BuffRules.HasBuff(mob.Buffs, BuffKind.Dread) && !floor.Visibility.IsVisible(mob.Cell)
            && floor.Size.ChebyshevDistance(hero.Cell, mob.Cell) >= 6)
        {
            actors.RemoveActor(runId, mob.ActorId);
            if (mob.ExpReward >= 2 && hero.Level <= mob.MaxExpLevel)
                EarnExperience(runId, dungeon, hero, mob.ExpReward / 2, feedback);
            ReleaseStolenPot(floor, mob, null);
            mob.Hp = 0;
            floor.Mobs.Remove(mob.ActorId);
            dungeon.AppendLog(runId, $"_{mob.NameZh}_ 逃离了地牢。");
            return 1;
        }
        if (mob.Kind == MobKind.Bee && mob.IsHeroAlly)
        {
            mob.PotHolder = null;
            mob.PotCell = null;
        }
        if (mob.PotHolder is { } holder && !BuffRules.HasBuff(mob.Buffs, BuffKind.Terror))
        {
            if (floor.Mobs.GetValueOrDefault(holder) is { IsAlive: true } thief)
                return RunAllyTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback, thief);
            mob.PotHolder = null;
        }
        if (mob.PotCell is int anchor && anchor >= 0 && !BuffRules.HasBuff(mob.Buffs, BuffKind.Terror))
        {
            var rival = floor.Mobs.Values.Where(m => m != mob && m.IsAlive && !m.IsPassiveNpc && !m.IsHiddenMimic
                    && floor.Size.ChebyshevDistance(m.Cell, anchor) <= 3)
                .OrderByDescending(m => BuffRules.HasBuff(m.Buffs, BuffKind.Aggression))
                .ThenBy(m => floor.Size.ChebyshevDistance(mob.Cell, m.Cell)).ThenBy(m => m.ActorId.Value).FirstOrDefault();
            if (rival != null)
            {
                mob.AiState = MobAiState.Hunting;
                mob.TargetCell = rival.Cell;
                return RunAllyTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback, rival);
            }
            if (floor.Size.ChebyshevDistance(hero.Cell, anchor) > 3)
            {
                int home = anchor;
                if (home != mob.Cell && _pathfinder.GetStep(floor.Size, mob.Cell, home,
                    BuildMobPassableMask(floor, hero.Cell, mob.Cell, home, true)) is { } step
                    && step != hero.Cell && FindAliveMobAt(floor, step) == null && TryRedirectStep(floor, hero, mob, rng, ref step))
                    MoveMobThroughDoor(floor, hero, mob, step, feedback);
                return 1;
            }
        }
        if (markedMobs.Length != 0 && AggressionTarget(markedMobs, hero, mob, sees) is { } marked)
        {
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = marked.Cell;
            return RunAllyTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback, marked);
        }
        if (mob.IsHeroAlly || BuffRules.HasBuff(mob.Buffs, BuffKind.Amok)
            && floor.Mobs.Values.Any(m => m != mob && IsEnemy(m) && floor.Visibility.IsVisible(m.Cell)))
            return RunAllyTurn(runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback);

        var heroInvisible = hero.InStasis || HeroInvisible(hero);
        var distToHero = ChebyshevDistance(floor.Size, mob.Cell, hero.Cell);
        var canSeeHero = mob.PotCell == -1 || !heroInvisible && sees(mob, hero.Cell);

        var moveTime = 1.0f / MathF.Max(0.20f, mob.MoveSpeed);
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Cripple)) moveTime *= 2f;

        if (mob.AiState == MobAiState.Hunting && mob.TargetCell >= 0 && mob.TargetCell != hero.Cell
            && RetaliationTarget(floor, mob, hero.Cell) is { } counterTarget
            && (mob.Kind != MobKind.GnollTrickster || sees(mob, counterTarget.Cell)))
        {
            if (mob.Kind == MobKind.GnollTrickster && !TricksterCanShoot(counterTarget.Cell))
                return RetreatTrickster();
            AttackRetaliationTarget(runId, dungeon, floor, hero, mob, counterTarget, actors, rng, feedback);
            return MobAttackDelay(mob);
        }

        if (mob.Kind == MobKind.Thief && mob.LootItems.Count != 0) moveTime *= 6f / 5;

        // 恐惧状态：非 Boss 怪物沿远离英雄方向逃窜
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Terror) || BuffRules.HasBuff(mob.Buffs, BuffKind.Dread))
        {
            mob.PumpedUp = 0;
            mob.SawHeroLastTurn = false;
            if (BuffRules.HasBuff(mob.Buffs, BuffKind.Dread)) moveTime *= .5f;
            var pt = floor.Size.CellToPoint(mob.Cell);
            var bestCell = -1;
            var bestDist = distToHero;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var nx = pt.X + dx;
                var ny = pt.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny)) continue;
                var cand = floor.Size.PointToCell(nx, ny);
                var cFlags = floor.GetCachedFlags()[cand];
                var allowed = mob.Kind == MobKind.Piranha
                    ? floor.Terrain[cand] == TerrainType.Water
                    : (cFlags & TerrainFlags.Passable) != 0 || (mob.Flying && (cFlags & TerrainFlags.Avoid) != 0);
                if (!allowed || cand == hero.Cell || FindAliveMobAt(floor, cand) is not null) continue;
                var d = ChebyshevDistance(floor.Size, cand, hero.Cell);
                if (d > bestDist)
                {
                    bestDist = d;
                    bestCell = cand;
                }
            }
            return bestCell >= 0 ? Move(bestCell) : 1f;
        }

        bool sewer = IsSewerHunter(mob);
        if (mob.AiState == MobAiState.Fleeing)
            return FleeWithLoot(floor, hero, mob, canSeeHero, rng, Move);

        if (mob.AiState == MobAiState.Sleeping)
        {
            mob.SawHeroLastTurn = false;
            bool wake = sewer
                ? mob.Buffs.Any(b => BuffRules.Negative(b.Kind) && b.Kind != BuffKind.MagicalSleep)
                    || canSeeHero && !(distToHero >= 2 && BuffRules.HasBuff(hero.Buffs, BuffKind.Levitation))
                    && rng.NextFloat() < ArmorGlyphEffects.DetectionChance(hero, distToHero, true)
                : canSeeHero && (hero.ActiveGlyphArmor?.Glyph?.Id == ArmorGlyphRules.Obfuscation
                    ? rng.NextFloat() < ArmorGlyphEffects.DetectionChance(hero, distToHero, true)
                    : distToHero <= 4 || mob.IsBoss || rng.NextInt(3) == 0);
            if (wake)
            {
                mob.Emote = MobEmote.Alert;
                mob.SawHeroLastTurn = canSeeHero;
                mob.AiState = canSeeHero ? MobAiState.Hunting : MobAiState.Wandering;
                mob.TargetCell = canSeeHero ? hero.Cell : HuntDestination(floor, hero, mob, rng);
                if (mob.IsBoss) EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
            }
            return 1f;
        }

        if (mob.AiState == MobAiState.Passive && mob.Buffs.Any(b => BuffRules.Negative(b.Kind)))
            mob.AiState = MobAiState.Wandering;
        if (!alerted && (mob.AiState == MobAiState.Passive || mob.AiState == MobAiState.Wandering && canSeeHero
            && (sewer || hero.ActiveGlyphArmor?.Glyph?.Id == ArmorGlyphRules.Obfuscation)
            && rng.NextFloat() >= ArmorGlyphEffects.DetectionChance(hero, distToHero, false)))
            canSeeHero = false;

        mob.SawHeroLastTurn = canSeeHero;
        if (canSeeHero)
        {
            // Wandering.noticeEnemy 与随后的追击在本实现内合并为一次行动。
            if (mob.AiState == MobAiState.Wandering) mob.Emote = MobEmote.Alert;
            if (mob.AiState == MobAiState.Wandering && mob.Kind == MobKind.Thief && mob.LootItems.Count > 0)
            {
                mob.AiState = MobAiState.Fleeing;
                return FleeWithLoot(floor, hero, mob, true, rng, Move);
            }
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }

        if (mob.AiState == MobAiState.Hunting)
        {
            var canEngage = canSeeHero && !BuffRules.IsCharmedBy(mob.Buffs, hero.ActorId.Value);
            if (mob.Kind == MobKind.Goo)
            {
                if (canEngage && CanGooAttack(floor, mob, hero.Cell))
                {
                    FaceTowards(floor.Size, mob, hero.Cell);
                    if (!ChargeGoo(runId, dungeon, mob, hero.Cell, rng, feedback))
                        Attack(slam: mob.PumpedUp == 2);
                    return 1f;
                }

                if (mob.PumpedUp > 0)
                {
                    mob.PumpedUp = 0;
                    dungeon.AppendLog(runId, "你脱离了 _粘咕_ 的蓄力猛击范围，蓄力被打断了！");
                    dungeon.TouchMutation(runId);
                }
            }
            else if (mob.Kind == MobKind.GnollTrickster && canSeeHero)
            {
                if (canEngage && TricksterCanShoot(hero.Cell))
                {
                    FaceTowards(floor.Size, mob, hero.Cell);
                    Attack(slam: false);
                    return 1f;
                }
                return RetreatTrickster();
            }
            else if (canEngage && CanMobMelee(floor, mob, hero.Cell))
            {
                FaceTowards(floor.Size, mob, hero.Cell);
                Attack(slam: false);
                return MobAttackDelay(mob);
            }

            if (mob.Kind == MobKind.GreatCrab && ++mob.CrabSteps == 3)
            {
                mob.CrabSteps = 0;
                return moveTime;
            }
            mob.TricksterCombo = 0;
            if (StepTowardsTarget() is int next) return Move(next);
            if (!canSeeHero)
            {
                mob.Emote = MobEmote.Lost;
                mob.AiState = MobAiState.Wandering;
                mob.TargetCell = sewer ? HuntDestination(floor, hero, mob, rng) : -1;
            }
            return 1f;
        }

        if (mob.AiState is MobAiState.Wandering or MobAiState.Passive)
        {
            if (StepTowardsTarget() is int next) return Move(next);
            if (sewer) mob.TargetCell = HuntDestination(floor, hero, mob, rng);
            else if (mob.TargetCell >= 0) mob.TargetCell = -1;
            else if (rng.NextInt(2) == 0)
            {
                var pt = floor.Size.CellToPoint(mob.Cell);
                int dx = rng.NextInt(-1, 2), dy = rng.NextInt(-1, 2);
                if ((dx != 0 || dy != 0) && floor.Size.ContainsPoint(pt.X + dx, pt.Y + dy))
                {
                    int cell = floor.Size.PointToCell(pt.X + dx, pt.Y + dy);
                    if (CanEnter(floor, hero, mob, cell)) return Move(cell);
                }
            }
        }
        return 1f;

        int? StepTowardsTarget()
        {
            if (mob.TargetCell < 0 || mob.TargetCell == mob.Cell) return null;
            var passable = mob.Kind == MobKind.Piranha
                ? BuildPiranhaWaterPassableMask(floor, hero.Cell, mob.Cell, mob.TargetCell)
                : BuildMobPassableMask(floor, hero.Cell, mob.Cell, mob.TargetCell, mob.Flying);
            if (hero.Cell != mob.TargetCell) passable[hero.Cell] = false;
            return _pathfinder.GetStep(floor.Size, mob.Cell, mob.TargetCell, passable) is int step
                && CanEnter(floor, hero, mob, step) ? step : null;
        }

        // GnollTrickster.canAttack / getCloser 同样约束反击守罐蜂和镜像的行为。
        bool TricksterCanShoot(int target) => !floor.Size.AreAdjacent(mob.Cell, target)
            && TraceProjectile(floor, BuildOccupiedMobMask(floor), mob.Cell, target, BallisticaFlags.Projectile).CollisionPos == target;

        float RetreatTrickster()
        {
            mob.TricksterCombo = 0;
            int retreat = RetreatStep(floor, hero, mob);
            return retreat < 0 ? 1f : Move(retreat);
        }

        float Move(int step)
        {
            if (!TryRedirectStep(floor, hero, mob, rng, ref step)) return 1f;
            FaceTowards(floor.Size, mob, step);
            walks.Record(floor, mob, step);
            MoveMobThroughDoor(floor, hero, mob, step, feedback);
            if (!mob.Flying)
            {
                TrampleGrass(runId, dungeon, floor, hero, step, rng, feedback);
                TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, step, rng, feedback);
                // Level.occupyCell：普通怪物移动只触发明雷，羊与英雄会踩中暗雷。
                if (mob.Kind == MobKind.Sheep || floor.Terrain[step] != TerrainType.SecretTrap)
                    TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, step, rng, feedback);
            }
            dungeon.TouchMutation(runId);
            return moveTime;
        }
    }

    private static DefenseRoll HeroDefense(HeroState hero)
    {
        var armor = hero.EquippedArmor;
        var armorDef = armor?.Definition;
        var armorLvl = armor?.EquipmentLevel ?? 0;
        var weaponDef = hero.EquippedWeapon?.Definition;
        var weaponLvl = hero.EquippedWeapon?.EquipmentLevel ?? 0;
        var weaponEnc = EquipmentRules.ComputeWeaponEncumbrance(weaponDef, weaponLvl, hero.EffectiveStrength);
        var weaponDefBonus = weaponDef is null ? (int?)null : EquipmentRules.ComputeWeaponDefense(weaponDef, weaponLvl);

        float evasion = hero.DefenseSkill * WandAndRingRules.ComputeEvasionMultiplier(hero.Belongings);
        if (BuffRules.IsParalyzed(hero.Buffs)) evasion *= 0.5f;
        evasion = EquipmentRules.ApplyArmorEvasionPenalty(armorDef, armorLvl, hero.EffectiveStrength, evasion);
        evasion += EquipmentRules.ArmorEvasionBonus(armorLvl, armor?.Augment ?? EquipmentAugment.None);
        var effectiveHeroDef = Math.Max(1, MathF.Floor(evasion + 0.5f));
        var armorDrPenalty = EquipmentRules.ComputeArmorDrPenalty(armorDef, armorLvl, hero.EffectiveStrength);

        return new DefenseRoll(effectiveHeroDef, hero.ArmorDrMax, CombatMultiplier(hero.Buffs) * EvasionFactor(hero),
                DrMin: hero.ArmorDrMin, ArmorPenalty: armorDrPenalty,
                WeaponDr: weaponDefBonus, WeaponPenalty: 2 * weaponEnc, Guard: WarriorRules.Guard(hero),
                HasArmor: armorDef != null, Barkskin: Math.Max(
                    (int)(BuffRules.GetBuff(hero.Buffs, BuffKind.Barkskin)?.Remaining ?? 0),
                    (int)MathF.Ceiling((BuffRules.GetBuff(hero.Buffs, BuffKind.EarthenArmor)?.Remaining ?? 0) / 50)));
    }

    private void ResolveMobAttack(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        MobState mob,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        bool isPumpedSlam = false)
    {
        if (mob.DustAttacks is int hits && hits < 3)
        {
            mob.DustAttacks = hits + 1;
            if (hits >= 1) hero.Quests = hero.Quests with { DustPenalty = hero.Quests.DustPenalty + 100 };
        }
        var floor = dungeon.CurrentFloor;
        int dmgMin = mob.DamageMin, dmgMax = mob.DamageMax;
        if (StatueWeapon(mob) is { } statueWeapon)
        {
            dmgMin = EquipmentRules.ComputeWeaponMin(statueWeapon.Definition, statueWeapon.EquipmentLevel);
            dmgMax = EquipmentRules.ComputeWeaponMax(statueWeapon.Definition, statueWeapon.EquipmentLevel);
        }
        var attack = mob.Kind == MobKind.Goo ? GooStrike(floor, mob, againstHero: true)
            : new AttackRoll(mob.AttackSkill, dmgMin, dmgMax, CombatMultiplier(mob.Buffs),
                DamageFactor: BuffRules.HasBuff(mob.Buffs, BuffKind.Weakness) ? .67f : 1);
        // Char.hit 只在判定命中时使用无限命中，磐岩减伤仍读取原始命中属性。
        if (BuffRules.HasBuff(mob.Buffs, BuffKind.Invisibility))
            attack = attack with { Invisible = true, Surprise = true };
        int push = 0;
        var outcome = ArmorGlyphEffects.RollAgainstHero(rng, hero, mob, attack,
            HeroDefense(hero), depth: floor.Depth, now: simulation.Now,
            repel: floor.Size.AreAdjacent(hero.Cell, mob.Cell) ? power => push = power : null,
            curse: id => TriggerArmorCurse(id, runId, dungeon, floor, hero, mob, actors, simulation, rng, feedback));
        BuffRules.RemoveBuff(mob.Buffs, BuffKind.Invisibility);
        if (!hero.IsAlive) return;

        if (!outcome.Hit)
        {
            dungeon.AppendLog(runId, isPumpedSlam
                ? $"你惊险闪避了 _{mob.NameZh}_ 的蓄力猛击！"
                : $"你闪避了 {mob.NameZh} 的攻击。",
                new(isPumpedSlam ? AdventureAction.GooMiss : AdventureAction.Dodge, LogSubject(mob)));
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackMiss, mob.Cell, hero.Cell, 0, "闪避")
                { IsGooSlam = isPumpedSlam, AttackEmote = mob.Emote });
            return;
        }

        // 原版 Goo.attackProc：命中时 1/3 概率附加 20 回合苛性淤泥（踩水洗净）。
        if (mob.Kind == MobKind.Goo && rng.NextInt(3) == 0 && !BuffRules.IsImmuneToElementalHazard(hero.Buffs, BuffKind.Ooze))
        {
            BuffRules.ApplyOoze(hero.Buffs);
            dungeon.AppendLog(runId, "_粘咕将苛性淤泥溅到了你身上！_ 快踩入积水中洗净！");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, hero.Cell, 0, "淤泥!")
                { EffectBuff = BuffKind.Ooze });
        }

        var tenacityMult = WandAndRingRules.ComputeTenacityDamageMultiplier(hero.Belongings, hero.Hp, hero.MaxHp);
        var finalDamage = Math.Max(0, (int)MathF.Ceiling(outcome.Damage * tenacityMult));
        BuffRules.RemoveBuff(hero.Buffs, BuffKind.Frost);

        WarriorRules.Identify(hero, hero.EquippedArmor, true);
        // attackProc 的负面状态先于伤害数字出现，已有状态续时不重复播报。
        int firstNewBuff = hero.Buffs.Count;
        QuestAttack(floor, hero, mob, rng);
        if (mob.Variant == MobVariant.Albino && finalDamage > 0 && rng.NextInt(2) == 0)
            BuffRules.SetBleeding(hero.Buffs, rng.NormalFloat(2, 3));
        if (mob.Variant == MobVariant.CausticSlime && rng.NextInt(2) == 0)
            BuffRules.ApplyOoze(hero.Buffs);
        for (int i = firstNewBuff; i < hero.Buffs.Count; i++)
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, hero.Cell)
                { EffectBuff = hero.Buffs[i].Kind });
        if (mob.Kind == MobKind.Thief && mob.IsAlive && !mob.IsHeroAlly && mob.LootItems.Count == 0
            && SewerTheft.Take(hero.Belongings, rng, () => dungeon.AllocateItemId(runId)) is { } stolen)
        {
            MobState? bee = stolen.DefinitionId switch
            {
                ItemDefinitionId.Honeypot => ShatterHoney(runId, dungeon, floor, hero, actors, simulation,
                    stolen, mob.Cell, false, rng),
                ItemDefinitionId.ShatteredPot => floor.Mobs.Values
                    .Where(b => b.Kind == MobKind.Bee && b.IsAlive && !b.IsHeroAlly && b.PotCell == -1)
                    .MinBy(b => b.ActorId.Value),
                _ => null
            };
            if (bee != null)
            {
                bee.PotCell = null;
                bee.PotHolder = mob.ActorId;
            }
            mob.LootItems.Add(stolen);
            mob.AiState = MobAiState.Fleeing;
            mob.TargetCell = hero.Cell;
            dungeon.AppendLog(runId, $"{mob.NameZh} 偷走了 _{stolen.FormatDisplayNameZh(hero.Belongings.Identification)}_！");
            if (mob.Variant == MobVariant.Bandit)
            {
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, 5);
                BuffRules.ApplyPoison(hero.Buffs, rng.IntRange(6, 7));
                BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Cripple, 5);
            }
        }
        finalDamage = ApplyHeroDamage(hero, finalDamage, out var damageBeat);
        dungeon.AppendLog(runId, isPumpedSlam
            ? $"_{mob.NameZh}释放蓄力猛击！_ 对你造成了 _{finalDamage}_ 点巨额伤害！"
            : $"{mob.NameZh} 攻击了你，造成 _{finalDamage}_ 点伤害。",
            new(isPumpedSlam ? AdventureAction.GooSlam : AdventureAction.Wounded, LogSubject(mob), finalDamage));
        feedback.Add(new DungeonFeedbackEvent(
            DungeonFeedbackKind.MobAttackHit,
            mob.Cell,
            hero.Cell,
            finalDamage,
            isPumpedSlam ? $"猛击 -{finalDamage}!" : $"-{finalDamage}") { IsGooSlam = isPumpedSlam, HeroDamage = damageBeat, AttackEmote = mob.Emote });

        if (push > 0 && hero.IsAlive)
            RepelAttacker(runId, dungeon, floor, hero, mob, actors, simulation, push, rng, feedback);
        else if (!hero.IsAlive)
        {
            var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被 {mob.NameZh} 击败了。";
            FatalDamage(runId, dungeon, cause, mob.Cell, feedback);
        }

        dungeon.TouchMutation(runId);
    }

    private void RepelAttacker(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState mob, ActorModel actors, SimulationModel simulation, int power, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool collisionDamage = true, int? from = null)
    {
        var aim = TraceProjectile(floor, [], from ?? hero.Cell, mob.Cell, BallisticaFlags.StopTarget);
        if (aim.Path.Length <= aim.Distance + 1) return;
        PushMob(runId, dungeon, floor, hero, mob, actors, simulation, power, rng, feedback,
            aim.Path[^1], collisionDamage, closeDoor: true);
    }

    private static (int Landing, int Distance, bool Collision) Knockback(FloorRuntimeState floor, HeroState hero,
        int origin, int toward, int power)
    {
        var occupied = BuildAllCharOccupiedMask(floor, hero);
        var ray = TraceProjectile(floor, occupied, origin, toward, BallisticaFlags.MagicBolt);
        int distance = Math.Min(ray.Distance, power);
        bool collision = distance == ray.Distance;
        if (distance > 0 && occupied[ray.Path[distance]])
        {
            distance--;
            collision = true;
        }
        return (ray.Path[distance], distance, collision);
    }

    private void PushMob(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState mob, ActorModel actors, SimulationModel simulation, int power, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, int toward, bool collisionDamage, bool closeDoor)
    {
        if (mob.Immovable || mob.Kind is MobKind.Sheep or MobKind.RatKing || BuffRules.HasBuff(mob.Buffs, BuffKind.Roots)) return;
        int origin = mob.Cell;
        var (landing, distance, collision) = Knockback(floor, hero, origin, toward, mob.IsBoss ? (power + 1) / 2 : power);
        if (distance <= 0) return;
        mob.Cell = landing;
        if (closeDoor) LeaveDoor(floor, hero, origin);
        if (collision && collisionDamage)
        {
            int damage = rng.NormalIntRange(distance, distance * 2);
            BuffRules.RecoverCharm(mob.Buffs);
            DamageMob(runId, dungeon, floor, mob, damage, feedback);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, origin, landing, damage, $"撞击 -{damage}") { DamageSource = DungeonDamageSource.Collision });
            if (!mob.IsAlive)
            {
                HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                return;
            }
            BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Paralysis, 1f + distance / 2f);
        }
        EnterDoor(floor, hero, landing, feedback);
        if (!mob.Flying)
        {
            if (floor.Terrain[landing] == TerrainType.Chasm)
            {
                mob.Hp = 0;
                HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                return;
            }
            TrampleGrass(runId, dungeon, floor, hero, landing, rng, feedback);
            TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, landing, rng, feedback);
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, landing, rng, feedback);
        }
    }

    private void TryPickupAtCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int cell,
        List<DungeonFeedbackEvent> feedback, bool visibleOnly = false, GroundItemState? selected = null)
    {
        int droppedDarts = 0;
        void PickedUp(GroundItemState source, int quantity, string label) =>
            feedback.Add(new(DungeonFeedbackKind.ItemPickedUp, cell, cell, quantity, label) { PickedUpItemId = source.ItemId });

        for (var i = floor.Items.Count - 1; i >= 0; i--)
        {
            var item = floor.Items[i];
            if (item.Cell != cell || visibleOnly && item.Hidden || selected != null && !ReferenceEquals(item, selected))
                continue;
            item.Hidden = false;

            if (ItemCatalog.Get(item.DefinitionId).Category == ItemCategory.Document)
            {
                ulong pages = JournalPages.Unlock(item.DefinitionId, item.Page);
                hero.Quests = hero.Quests with { Pages = hero.Quests.Pages | pages };
                var title = ItemCatalog.Get(item.DefinitionId).NameZh;
                if (item.DefinitionId != ItemDefinitionId.Guidebook) title += $"（第 {item.Page + 1} 页）";
                dungeon.AppendLog(runId, $"_【{title}】_ 已记入日志。",
                    new(AdventureAction.Journal, item.DefinitionId, item.Page + 1));
                PickedUp(item, 1, title);
                floor.Items.RemoveAt(i);
                continue;
            }
            if (item.DefinitionId == ItemDefinitionId.DwarfToken && hero.Quests.MirrorUsed)
            {
                floor.Items.RemoveAt(i);
                dungeon.AppendLog(runId, "使用镜子后，矮人徽记已失去作用。");
                continue;
            }
            if (HeroKeyRingState.TryFromDefinitionId(item.DefinitionId, out var keyKind))
            {
                if (!hero.KeyRing.AddKey(floor.Depth, keyKind, item.Quantity)) continue;
                TrimExcessKeys(floor, hero);
                var keyName = ItemCatalog.Get(item.DefinitionId).NameZh;
                PickedUp(item, item.Quantity, keyName);
                floor.Items.RemoveAt(i);
                continue;
            }

            switch (item.DefinitionId)
            {
                case ItemDefinitionId.Waterskin when item.ItemId == hero.DroppedWaterskinId:
                    hero.DroppedWaterskinId = 0;
                    floor.Items.RemoveAt(i);
                    PickedUp(item, 1, ItemCatalog.Get(item.DefinitionId).NameZh);
                    break;
                case ItemDefinitionId.RosePetal:
                case ItemDefinitionId.HourglassSandBag:
                    if (!CollectArtifactMaterial(runId, dungeon, hero, floor, item.DefinitionId)) break;
                    floor.Items.RemoveAt(i);
                    PickedUp(item, 1, ItemCatalog.Get(item.DefinitionId).NameZh);
                    break;
                case ItemDefinitionId.EnergyCrystal:
                    if (hero.AlchemyEnergy > int.MaxValue - item.Quantity) continue;
                    hero.AlchemyEnergy += item.Quantity;
                    floor.Items.RemoveAt(i);
                    PickedUp(item, item.Quantity, "能量晶体");
                    break;
                case ItemDefinitionId.Gold:
                    if (hero.Gold > int.MaxValue - item.Quantity) continue;
                    hero.CollectGold(item.Quantity);
                    dungeon.AppendLog(runId, $"拾取了 _{item.Quantity}_ 枚金币。",
                        new(AdventureAction.Gold, Amount: item.Quantity));
                    PickedUp(item, item.Quantity, $"+{item.Quantity}G");
                    floor.Items.RemoveAt(i);
                    break;
                case ItemDefinitionId.Dewdrop:
                    if (hero.HasWaterskin && hero.DewCharges < hero.MaxDewCharges)
                    {
                        hero.DewCharges = Math.Min(hero.MaxDewCharges, hero.DewCharges + item.Quantity);
                        dungeon.AppendLog(runId, "拾取了 _露珠_（水袋充能 +1）。", new(AdventureAction.Dew));
                        PickedUp(item, item.Quantity, "露珠");
                        floor.Items.RemoveAt(i);
                    }
                    else if (hero.Hp < hero.MaxHp || cell == floor.EntranceCell || cell == floor.ExitCell)
                    {
                        int dewHeal = ConsumableRules.DewHealing(hero.Hp, hero.MaxHp, 1);
                        hero.Hp = Math.Min(hero.MaxHp, hero.Hp + dewHeal);
                        dungeon.AppendLog(runId, $"水袋已满，你直接饮下露珠回复 _{dewHeal}_ 点生命。",
                            new(AdventureAction.Drink, Amount: dewHeal));
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, cell, cell, dewHeal, $"+{dewHeal} HP"));
                        floor.Items.RemoveAt(i);
                    }
                    break;
                default:
                {
                    if (item.NoiseCountdown.HasValue) continue;
                    item.FuseTurns = 0;
                    var instance = item.ToItemInstance();
                    if (instance.DefinitionId == ItemDefinitionId.DoubleBomb)
                    {
                        instance.DefinitionId = ItemDefinitionId.Bomb;
                        instance.Quantity = 2;
                    }
                    if (hero.Belongings.IsObsoleteMissile(instance))
                    {
                        floor.Items.RemoveAt(i);
                        dungeon.AppendLog(runId, $"同组投掷武器已经升级，旧的 _{instance.Definition.NameZh}_ 化为了尘埃。");
                        break;
                    }
                    if (hero.Belongings.TryCollect(instance, out _, count => droppedDarts += count))
                    {
                        if (instance.DefinitionId == ItemDefinitionId.PotionBandolier && instance.ItemId == hero.DroppedWaterskinId)
                            hero.DroppedWaterskinId = 0;
                        if (instance.DefinitionId == ItemDefinitionId.Amulet && hero.Quests.Amulet == AmuletStage.Unseen)
                            hero.Quests = hero.Quests with { Amulet = AmuletStage.Choosing };
                        if (instance.Definition.Category == ItemCategory.Ring && hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) == 0
                            && hero.Warrior.TransformedRank("thiefs_intuition") == 2)
                            hero.Belongings.MarkTypeIdentified(instance.DefinitionId);
                        if (item.DefinitionId == ItemDefinitionId.ShatteredPot) MoveBees(floor, cell, -1, item.Quantity);
                        var label = instance.FormatDisplayNameZh(hero.Belongings.Identification);
                        dungeon.AppendLog(runId, $"拾取了 _{label}_。", new(AdventureAction.PickUp, label));
                        PickedUp(item, instance.Quantity, label);
                        floor.Items.RemoveAt(i);
                    }
                    else
                    {
                        var label = instance.FormatDisplayNameZh(hero.Belongings.Identification);
                        dungeon.AppendLog(runId, $"背包已满（{HeroBelongingsState.BackpackCapacity}/{HeroBelongingsState.BackpackCapacity}），无法拾取 _{label}_。");
                    }
                    break;
                }
            }
        }
        // 拾取结束后再落到英雄脚下，避免改变遍历顺序或让旧拾取请求命中新物品。
        if (droppedDarts > 0) DropReturnedDarts(runId, dungeon, floor, hero, droppedDarts);
    }

    // 只在首次创建楼层时分配实例。读档和重访沿用地面记录的页号。
    private void PlaceDocuments(SewerFloorData data, FloorRuntimeState floor, ulong pages, ref int nextItemId,
        HeroState? tutorialHero = null)
    {
        if (data.IsBossFloor) return;
        var random = new JavaRandomStream(data.FloorSeed);
        int next = nextItemId;
        var used = floor.Items.Select(i => i.Cell).Concat(data.MobSpawns.Select(m => m.Cell)).ToHashSet();
        if (!data.HeapSpawns.IsDefault) used.UnionWith(data.HeapSpawns.Select(h => h.Cell));
        void Place(LootDrop? drop, DungeonRoom room)
        {
            if (drop == null) return;
            var cells = new List<int>();
            for (int y = room.InnerTop; y <= room.InnerBottom; y++)
            for (int x = room.InnerLeft; x <= room.InnerRight; x++)
            {
                int cell = data.Size.PointToCell(x, y);
                if (!used.Contains(cell) && data.Terrain[cell] is TerrainType.Empty or TerrainType.Grass or TerrainType.EmptySp or TerrainType.EmptyDeco)
                    cells.Add(cell);
            }
            bool guide = drop.Value.Id == ItemDefinitionId.Guidebook;
            // EntranceRoom.placeEarlyGuidePages 的搜索页也可落在水上，避开楼梯和房间最下沿。
            bool searchPage = data.Depth == 2 && drop.Value is { Id: ItemDefinitionId.GuidePage, Page: 0 };
            if (searchPage || guide && (tutorialHero != null || cells.Count == 0))
                cells = EntranceGuideCells(floor, room, used, tutorialHero);
            if (cells.Count == 0) return;
            int chosen = cells[random.NextInt(cells.Count)];
            if ((guide || searchPage) && floor.Terrain[chosen] == TerrainType.HighGrass)
                floor.SetTerrain(chosen, TerrainType.Grass);
            used.Add(chosen);
            var item = ItemInstance.Create(checked(next++), drop.Value.Id, drop.Value.Quantity, 0, true, false);
            floor.Items.Add(GroundItemState.FromItemInstance(item, chosen, drop.Value.Page));
        }

        var entrance = data.Rooms.FirstOrDefault(r => r.Kind == DungeonRoomKind.Entrance);
        Place(RegionalLoot.Entrance(data.Depth, pages, false), entrance);
        Place(RegionalLoot.Guide(data.Depth, pages, random), data.Rooms.FirstOrDefault(r => r.Kind == DungeonRoomKind.Standard));
        nextItemId = next;
    }

    private static (FloorRuntimeState Floor, int NextItemId, int NextActorId) BuildFloorRuntimeState(
        SewerFloorData data, float simNow, int nextItemId, int nextActorId)
    {
        int depth = data.Depth;
        var state = new FloorRuntimeState
        {
            FloorId = FloorId.Create(depth, branch: 0),
            Depth = depth,
            FloorSeed = data.FloorSeed,
            Generation = data.Generation, SacrificePrize = data.SacrificePrize,
            SacrificeRemaining = data.SacrificePrize.HasValue ? 6 + 4 * depth : 0,
            WeakFloor = data.WeakFloor,
            PitRoom = data.PitRoom,
            Size = data.Size,
            Terrain = [.. data.Terrain],
            TileVariance = [.. data.TileVariance],
            EntranceCell = data.EntranceCell,
            ExitCell = data.ExitCell,
            Visibility = new FloorVisibilityState(data.Size),
            IsBossFloor = data.IsBossFloor
        };

        state.BindRooms(data, restoring: false);
        if (!data.Traps.IsDefaultOrEmpty)
        {
            foreach (var trapSpec in data.Traps)
            {
                state.Traps[trapSpec.Cell] = new TrapRuntimeState
                {
                    Cell = trapSpec.Cell,
                    Kind = trapSpec.Kind,
                    Visible = trapSpec.Visible,
                    Active = trapSpec.Active
                };
            }
        }

        int AllocFloorItemId() => checked(nextItemId++);

        if (!data.PlantSpawns.IsDefaultOrEmpty)
        {
            foreach (var plantSpec in data.PlantSpawns)
            {
                state.Plants[plantSpec.Cell] = new PlantRuntimeState
                {
                    Cell = plantSpec.Cell,
                    Kind = plantSpec.Kind
                };
            }
        }

        if (!data.WellSpawns.IsDefaultOrEmpty)
        {
            foreach (var wellSpec in data.WellSpawns)
            {
                state.Wells[wellSpec.Cell] = wellSpec.Kind;
            }
        }

        if (!data.HeapSpawns.IsDefaultOrEmpty)
        {
            foreach (var heapSpec in data.HeapSpawns)
            {
                var heap = new GroundHeapState { Cell = heapSpec.Cell, Kind = heapSpec.Kind };
                if (!heapSpec.Items.IsDefaultOrEmpty)
                {
                    foreach (var itemSpec in heapSpec.Items)
                        heap.Items.Add(itemSpec.CreateInstance(AllocFloorItemId()));
                }
                state.Heaps[heapSpec.Cell] = heap;
            }
        }

        var initialBuffTick = MathF.Floor(simNow) + 1.0f;
        foreach (var mobSpec in data.MobSpawns)
        {
            var actorId = ActorId.Create(checked(nextActorId++));
            var mob = MobState.Create(actorId, mobSpec.Kind, mobSpec.Cell, mobSpec.DepthScale > 0 ? mobSpec.DepthScale : depth);
            mob.InitializeVariant(mobSpec.Variant);
            mob.ThiefArtifact = mobSpec.ThiefArtifact;
            if (mob.Kind == MobKind.Bee) mob.PotCell = mob.Cell;
            mob.IsHiddenMimic = mobSpec.HiddenMimic;
            mob.IsPassiveNpc = mobSpec.IsPassiveNpc || mob.IsPassiveNpc;
            mob.NextBuffTickTime = initialBuffTick;
            if (!mobSpec.CarriedLoot.IsDefaultOrEmpty)
            {
                foreach (var lootSpec in mobSpec.CarriedLoot)
                    mob.LootItems.Add(lootSpec.CreateInstance(AllocFloorItemId()));
                // ArmoredStatue 初始生命翻倍。读档直接恢复保存的 HP，不重复加成。
                if (mob.StatueArmor != null)
                {
                    mob.NameZh = "装甲石像";
                    mob.MaxHp *= 2;
                    mob.Hp = mob.MaxHp;
                }
            }
            state.Mobs[actorId] = mob;
        }

        foreach (var itemSpec in data.GroundItems)
        {
            var inst = itemSpec.CreateInstance(AllocFloorItemId());
            var ground = GroundItemState.FromItemInstance(inst, itemSpec.Cell, itemSpec.Page);
            ground.Hidden = itemSpec.Hidden;
            state.Items.Add(ground);
        }

        return (state, nextItemId, nextActorId);
    }

    private void RebuildActorScheduleForCurrentFloor(
        RunId runId,
        SimulationModel simulation,
        ActorModel actors,
        DungeonModel dungeon)
    {
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;

        actors.ClearForFloor(runId);
        var now = simulation.Now;
        actors.RegisterActor(runId, hero.ActorId, now, delay: 0f, ActorPriorities.Hero, dungeon.AllocateRegistrationOrder(runId));

        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive)
                continue;
            mob.ResetEmote();
            // Actor.init 同时加入英雄和常驻怪物。同刻英雄优先，首次耗时后才轮到怪物。
            actors.RegisterActor(runId, mob.ActorId, now, mob.OffFloorDelay, SummonPriority(mob.Kind), dungeon.AllocateRegistrationOrder(runId));
            mob.OffFloorDelay = 0;
            mob.NextBuffTickTime = MathF.Floor(now) + 1;
        }

        simulation.SetClockAndActor(runId, now, hero.ActorId, SimulationPhase.AwaitingInput);
    }

    // SPD 4.0.3 (0fbf411d), Level.updateFieldOfView, Light, EyeOfNewt. GPL-3.0-or-later.
    // Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
    private static int HeroBaseSightDistance(FloorRuntimeState floor, HeroState hero)
    {
        int distance = floor.Generation?.Feeling == SewerFeeling.Dark ? 5 : CombatRules.DefaultHeroViewDistance;
        return BuffRules.HasBuff(hero.Buffs, BuffKind.Light) ? Math.Max(6, distance) : distance;
    }

    private static int SightDistance(FloorRuntimeState floor, HeroState hero)
    {
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.Blindness)) return 1;
        float multiplier = 1f - .125f * hero.Belongings.Rank(ItemDefinitionId.EyeOfNewt);
        return (int)(HeroBaseSightDistance(floor, hero) * multiplier + .5f);
    }

    private static void RecomputeHeroFov(FloorRuntimeState floor, HeroState hero)
    {
        floor.Visibility.ApplyCurrentFov(ComputeHeroFov(floor, hero, hero.Cell).AsSpan());
        UpdateTalisman(floor, hero);
    }

    private static System.Collections.Immutable.ImmutableArray<bool> ComputeHeroFov(
        FloorRuntimeState floor, HeroState hero, int cell, bool enteringFloor = false)
    {
        var flags = TerrainRules.BuildFlagMap(floor.Size, floor.Terrain);
        var losBlocking = TerrainRules.BuildLosBlockingMask(flags);
        var viewDist = SightDistance(floor, hero);
        var view = HeroPerception.Combine(floor, hero, cell,
            ShadowCaster.CastShadow(floor.Size, cell, losBlocking, viewDist), enteringFloor);
        bool[]? combined = null;
        foreach (var summon in floor.Mobs.Values.Where(m => m.IsAlive && m.StationarySummon))
        {
            combined ??= view.ToArray();
            var visible = ShadowCaster.CastShadow(floor.Size, summon.Cell, losBlocking,
                summon.Kind == MobKind.Lotus ? 1 : summon.Summon!.WardSight);
            for (int c = 0; c < visible.Length; c++) combined[c] |= visible[c];
        }
        return combined == null ? view : [.. combined];
    }

    private static bool[] BuildHeroPassableMask(FloorRuntimeState floor, int targetCell, bool levitating)
    {
        var mask = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: levitating);
        // 已映射格可用于规划路径，未探索且未映射的格子不能充当捷径。
        for (var i = 0; i < mask.Length; i++)
        {
            if (i != targetCell && !floor.Visibility.IsVisible(i) && !floor.Visibility.IsVisited(i) && !floor.Visibility.IsMapped(i))
                mask[i] = false;
        }
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && mob.Cell != targetCell && floor.Visibility.IsVisible(mob.Cell))
                mask[mob.Cell] = false;
        }
        return mask;
    }

    private static bool[] BuildMobPassableMask(FloorRuntimeState floor, int heroCell, int selfCell, int targetCell, bool flying = false)
    {
        var mask = TerrainRules.BuildPassableMask(floor.GetCachedFlags(), allowAvoid: flying);
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && mob.Cell != selfCell && mob.Cell != targetCell)
                mask[mob.Cell] = false;
        }
        mask[heroCell] = true;
        return mask;
    }

    // SPD 4.0.3 (0fbf411d), Statue.canAttack/attackDelay, Thief.attackDelay, Weapon.reachFactor.
    // 雕像保管的首件掉落物是武器，披甲雕像还会携带一件护甲。
    private static ItemInstance? StatueWeapon(MobState mob) =>
        mob.Kind == MobKind.Statue && mob.LootItems is [{ Definition.Category: ItemCategory.Weapon } weapon, ..]
            ? weapon : null;

    private static float MobAttackDelay(MobState mob) =>
        mob.Kind == MobKind.Thief ? .5f : StatueWeapon(mob) is { } weapon
            ? EquipmentRules.WeaponBaseDelay(weapon.Definition, weapon.Augment) : 1f;

    private static int MobMeleeReach(MobState mob)
    {
        if (mob.Variant == MobVariant.GnollExile) return 2;
        if (StatueWeapon(mob) is not { } weapon) return 1;
        return weapon.Definition.Reach + (weapon.Modifier?.Id == WeaponModifierRules.Projecting
            && !BuffRules.HasBuff(mob.Buffs, BuffKind.MagicImmune) ? 1 : 0);
    }

    private bool CanMobMelee(FloorRuntimeState floor, MobState mob, int target, int heroCell = -1)
    {
        if (floor.Size.AreAdjacent(mob.Cell, target)) return true;
        int reach = MobMeleeReach(mob);
        return reach > 1 && floor.Size.ChebyshevDistance(mob.Cell, target) <= reach
            && CanReach(floor, mob.Cell, target, reach, heroCell);
    }

    private bool CanReach(FloorRuntimeState floor, int from, int target, int reach, int heroCell = -1)
    {
        var passable = BuildOccupiedMobMask(floor);
        if (heroCell >= 0 && heroCell != target) passable[heroCell] = true;
        for (var i = 0; i < passable.Length; i++)
            passable[i] = !passable[i] && (TerrainRules.GetBaseFlags(floor.Terrain[i]) & TerrainFlags.Solid) == 0;
        passable[from] = true;
        return _pathfinder.BuildDistanceMap(floor.Size, target, passable, reach)[from] <= reach;
    }

    private static bool[] BuildOccupiedMobMask(FloorRuntimeState floor)
    {
        var mask = new bool[floor.Size.Length];
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && floor.Size.ContainsCell(mob.Cell))
                mask[mob.Cell] = true;
        }
        return mask;
    }

    private static MobState? FindAliveMobAt(FloorRuntimeState floor, int cell)
    {
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && mob.Cell == cell)
                return mob;
        }
        return null;
    }

    private static bool IsAdjacent(GridSize size, int a, int b)
    {
        if (a == b)
            return false;
        var pa = size.CellToPoint(a);
        var pb = size.CellToPoint(b);
        return Math.Abs(pa.X - pb.X) <= 1 && Math.Abs(pa.Y - pb.Y) <= 1;
    }

    private static int ChebyshevDistance(GridSize size, int a, int b)
    {
        var pa = size.CellToPoint(a);
        var pb = size.CellToPoint(b);
        return Math.Max(Math.Abs(pa.X - pb.X), Math.Abs(pa.Y - pb.Y));
    }

    private static void FaceTowards(GridSize size, MobState mob, int targetCell)
    {
        var from = size.CellToPoint(mob.Cell);
        var to = size.CellToPoint(targetCell);
        if (to.X < from.X) mob.FacingLeft = true;
        else if (to.X > from.X) mob.FacingLeft = false;
    }

    /// <summary>
    /// 绑定当前 RunId 的 RandomModel 适配流，确保每次规则随机采样都通过权威 RandomModel 并登记写入版本。
    /// </summary>
    private sealed class RunBoundRandomStream(RandomModel model, RunId runId) : IRandomStream
    {
        public int NextInt() => model.NextInt(runId);
        public int NextInt(int exclusiveMax) => model.NextInt(runId, exclusiveMax);
        public int NextInt(int min, int exclusiveMax) => model.NextInt(runId, min, exclusiveMax);
        public int IntRange(int min, int inclusiveMax) => model.IntRange(runId, min, inclusiveMax);
        public int NormalIntRange(int min, int inclusiveMax) => model.NormalIntRange(runId, min, inclusiveMax);
        public long NextLong() => model.NextLong(runId);
        public float NextFloat() => model.NextFloat(runId);
        public float NextFloat(float max) => model.NextFloat(runId, max);
        public float NextFloat(float min, float max) => model.NextFloat(runId, min, max);
        public float NormalFloat(float min, float max) => model.NormalFloat(runId, min, max);
    }
}
