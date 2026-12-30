using System.Text.Json;
using GFramework.Core.Abstractions.Events;
using GFramework.Cqrs.Abstractions.Cqrs;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;

using MyShatteredPixelDungeon.scripts.simulation.combat;

namespace MyShatteredPixelDungeon.scripts.system.persistence;

/// <summary>
/// 无 Godot 依赖的稳定边界存档与读档系统（M2-05，覆盖 SAVE-01..04）：
/// - 写盘严格运行于 RunSessionSystem 串行门内且仅允许 AwaitingInput + RandomStack 深度 1 稳定边界；
/// - 读盘先完整反序列化并校验全部引用/版本/随机/唯一性候选，通过后才原子接入全部权威 Model；
/// - 损坏、版本不支持、校验失败与 IO 故障均产出确定错误码与诊断文本，绝不伪装为“无存档”。
/// </summary>
public sealed partial class RunPersistenceSystem(
    IRunSaveStore store,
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
    private readonly IRunSaveStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public IRunSaveStore Store => _store;

    public async Task QuerySaveSlotSummaryAsync(RequestId requestId, string slotId = SaveFormatConstants.DefaultSlotId, CancellationToken cancellationToken = default)
    {
        if (!requestId.IsValid)
            throw new ArgumentException("A valid RequestId is required.", nameof(requestId));

        var result = await _store.ReadSummaryAsync(slotId, cancellationToken).ConfigureAwait(false);
        events.Publish(new SaveSlotSummaryReadyEvent(
            requestId,
            slotId,
            HasSave: result.Success && result.Value is not null,
            result.ErrorCode,
            result.Value,
            result.DiagnosticMessage));
    }

    public Task DeleteSaveSlotAsync(RequestId requestId, string slotId = SaveFormatConstants.DefaultSlotId,
        CancellationToken cancellationToken = default) =>
        session.ExecuteSlotDeletionAsync(requestId,
            () => _store.DeleteSlotAsync(slotId, cancellationToken),
            deleted => events.Publish(new SaveSlotSummaryReadyEvent(
                requestId, slotId, HasSave: false,
                deleted ? SaveErrorCode.NotFound : SaveErrorCode.IoFailure, Summary: null,
                DiagnosticMessage: deleted ? $"Save slot '{slotId}' cleared." : $"Failed to clear save slot '{slotId}'.")),
            cancellationToken);

    public async Task SaveActiveRunAsync(
        RunRequestContext context,
        string slotId = SaveFormatConstants.DefaultSlotId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        SaveWriteResult? writeResult = null;
        var saveError = SaveErrorCode.None;
        var saveDiag = string.Empty;

        await session.ExecuteSerializedOperationAsync(
            context,
            "SaveActiveRun",
            async scope =>
            {
                if (runModel.Lifecycle != RunLifecycle.Active
                    || simModel.BoundRunId != context.RunId
                    || simModel.Phase != SimulationPhase.AwaitingInput
                    || simModel.PendingActionId.HasValue
                    || !dungeonModel.HasActiveDungeon
                    || dungeonModel.BoundRunId != context.RunId
                    || dungeonModel.IsGameOver
                    || dungeonModel.Hero is not { IsAlive: true })
                {
                    saveError = SaveErrorCode.UnstableSimulationBoundary;
                    saveDiag = $"Cannot save outside stable AwaitingInput alive boundary (Lifecycle={runModel.Lifecycle}, SimPhase={simModel.Phase}, PendingAction={simModel.PendingActionId}, GameOver={dungeonModel.IsGameOver}).";
                    return RunOperationOutcome.Rejected(RunReasonCodes.InvalidLifecyclePhase, saveDiag);
                }

                if (runModel.StateRevision > RunModel.MaxRestorableRevision)
                {
                    saveError = SaveErrorCode.ValidationFailed;
                    saveDiag = $"Current StateRevision {runModel.StateRevision} exceeds MaxRestorableRevision {RunModel.MaxRestorableRevision}.";
                    return RunOperationOutcome.Rejected(RunReasonCodes.InvalidRequest, saveDiag);
                }

                if (randomModel.BoundRunId != context.RunId || !randomModel.HasContext)
                {
                    saveError = SaveErrorCode.UnstableSimulationBoundary;
                    saveDiag = "RandomModel rule context is unavailable for saving.";
                    return RunOperationOutcome.Rejected(RunReasonCodes.StaleRun, saveDiag);
                }

                if (randomModel.Depth != 1)
                {
                    saveError = SaveErrorCode.UnstableSimulationBoundary;
                    saveDiag = $"Cannot save while scoped random stack depth is {randomModel.Depth}; expected safe-point depth 1.";
                    return RunOperationOutcome.Rejected(RunReasonCodes.InvalidLifecyclePhase, saveDiag);
                }

                var randomState = randomModel.CaptureForSave(context.RunId);

                scope.EnterStage("capture_save_document");
                var (doc, summary) = BuildSaveDocument(slotId, runModel, simModel, actorModel, randomState, dungeonModel);

                scope.EnterStage("atomic_write_save_slot");
                writeResult = await _store.WriteSlotAsync(slotId, doc, summary, cancellationToken).ConfigureAwait(false);
                if (!writeResult.Success)
                {
                    saveError = writeResult.ErrorCode;
                    saveDiag = writeResult.DiagnosticMessage;
                    return RunOperationOutcome.Rejected(RunReasonCodes.InvalidRequest, writeResult.DiagnosticMessage);
                }

                return RunOperationOutcome.Accepted(stateChanged: false, timeConsumed: false);
            },
            cancellationToken: cancellationToken,
            onResult: _ => PublishSaveResult()).ConfigureAwait(false);

        void PublishSaveResult()
        {
            if (writeResult is { Success: true })
            {
                events.Publish(new RunSaveCompletedEvent(
                    context.RequestId,
                    context.RunId,
                    slotId,
                    Success: true,
                    SaveErrorCode.None,
                    writeResult.Summary,
                    string.Empty));
            }
            else
            {
                var err = writeResult?.ErrorCode ?? (saveError == SaveErrorCode.None ? SaveErrorCode.UnstableSimulationBoundary : saveError);
                var diag = writeResult?.DiagnosticMessage ?? (string.IsNullOrEmpty(saveDiag) ? "Save operation was rejected by run session." : saveDiag);
                events.Publish(new RunSaveCompletedEvent(
                    context.RequestId,
                    context.RunId,
                    slotId,
                    Success: false,
                    err,
                    Summary: null,
                    diag));
            }
        }
    }

    public async Task LoadSavedRunAsync(
        RequestId requestId,
        string slotId = SaveFormatConstants.DefaultSlotId,
        CancellationToken cancellationToken = default)
    {
        if (!requestId.IsValid)
            throw new ArgumentException("A valid RequestId is required.", nameof(requestId));

        if (runModel.Lifecycle is RunLifecycle.Starting or RunLifecycle.Active or RunLifecycle.Transitioning)
        {
            events.Publish(new RunLoadCompletedEvent(
                requestId,
                runModel.CurrentRunId,
                slotId,
                Success: false,
                SaveErrorCode.RunAlreadyActive,
                Snapshot: null,
                DiagnosticMessage: $"Cannot load save while run '{runModel.CurrentRunId}' is in lifecycle '{runModel.Lifecycle}'."));
            return;
        }

        // 先完整读取并校验候选，任何损坏/版本不兼容/引用不一致均在触碰权威 Model 前拒绝（SAVE-03 / SAVE-04）。
        var read = await _store.ReadSlotAsync(slotId, cancellationToken).ConfigureAwait(false);
        if (!read.Success || read.Value is null)
        {
            events.Publish(new RunLoadCompletedEvent(
                requestId,
                RunId: null,
                slotId,
                Success: false,
                read.ErrorCode,
                Snapshot: null,
                DiagnosticMessage: read.DiagnosticMessage));
            return;
        }

        var candidate = read.Value;
        if (runModel.IsClosedRun(candidate.RunId))
        {
            events.Publish(new RunLoadCompletedEvent(
                requestId,
                candidate.RunId,
                slotId,
                Success: false,
                SaveErrorCode.ValidationFailed,
                Snapshot: null,
                DiagnosticMessage: $"Saved RunId '{candidate.RunId}' was already closed or faulted in this process."));
            return;
        }

        DungeonViewSnapshot? restoredSnapshot = null;
        await session.ResumeRunInitializationAsync(
            requestId, candidate.RunId, candidate.StateRevision, candidate.CurrentFloorId,
            candidate.VisitedFloors, candidate.NextActionSequence, cancellationToken, candidate.RandomStackState,
            restoreContents: async scope =>
            {
                scope.EnterStage("restore_actor_schedule");
                actorModel.RestoreForRun(candidate.RunId, candidate.NextActorIdValue);
                foreach (var entry in candidate.ActorEntries)
                    actorModel.RestoreEntry(candidate.RunId, entry);

                scope.EnterStage("restore_simulation_clock");
                simModel.SetClockAndActor(
                    candidate.RunId,
                    candidate.SimulationNow,
                    candidate.CurrentActorId ?? candidate.Hero.ActorId,
                    SimulationPhase.AwaitingInput);

                scope.EnterStage("restore_dungeon_model");
                // 读回早期存档或另一个槽时，长期日志取并集。不会从另一个槽带入局内命中数。
                if (playerProgress.Current is { } progress)
                {
                    var hero = candidate.Hero;
                    hero.Quests = hero.Quests with { Pages = hero.Quests.Pages | progress.Pages };
                    hero.Milestones = hero.Milestones with { ReadPages = hero.Milestones.ReadPages | progress.ReadPages };
                    if ((hero.Milestones.ReadPages & 1) != 0 && hero.Milestones.TutorialDoors.HasValue)
                        hero.RevealTutorialDoors(candidate.Floors.Single(f => f.FloorId == candidate.CurrentFloorId));
                }
                dungeonModel.RestoreFromSave(
                    candidate.RunId,
                    candidate.Hero,
                    candidate.Floors,
                    candidate.CurrentFloorId,
                    candidate.TurnCount,
                    candidate.IsGameOver,
                    candidate.DeathCauseZh,
                    candidate.NextItemId,
                    candidate.NextRegistrationOrder,
                    candidate.Logs, candidate.LogMessages);
                scope.MarkMutated();

                scope.EnterStage("activate_restored_run");
                await cqrs.SendAsync(new ActivateRunModelCommand(candidate.RunId, candidate.CurrentFloorId)).ConfigureAwait(false);

                if (playerProgress.Current != null)
                    await RecordProgressAsync(RunRequestContext.Create(candidate.RunId, requestId)).ConfigureAwait(false);
                restoredSnapshot = dungeonModel.BuildViewSnapshot(simulationNow: simModel.Now);
            },
            onResult: result =>
            {
                if (restoredSnapshot is null)
                {
                    events.Publish(new RunLoadCompletedEvent(requestId, candidate.RunId, slotId, false,
                        SaveErrorCode.RunAlreadyActive, null, result.DiagnosticMessage));
                    return;
                }

                events.Publish(new DungeonSnapshotReadyEvent(requestId, candidate.RunId, result.StateRevision, restoredSnapshot));
                events.Publish(new RunLoadCompletedEvent(requestId, candidate.RunId, slotId, true,
                    SaveErrorCode.None, restoredSnapshot, string.Empty));
            }).ConfigureAwait(false);
    }

    private static (RunSaveDocument Document, SaveSlotSummary Summary) BuildSaveDocument(
        string slotId,
        RunModel runModel,
        SimulationModel simModel,
        ActorModel actorModel,
        RandomStackState randomState,
        DungeonModel dungeonModel)
    {
        var hero = dungeonModel.Hero!;
        var currentFloorId = dungeonModel.CurrentFloorId!.Value;
        var savedAt = DateTimeOffset.UtcNow.ToString("O");

        var randomJson = RandomStateCodec.Serialize(randomState);
        using var randomDoc = JsonDocument.Parse(randomJson);
        var randomElement = randomDoc.RootElement.Clone();

        var visitedDtos = runModel.CaptureVisitedFloors()
            .Select(f => new FloorIdSaveDto(f.Depth, f.Branch))
            .ToList();

        var actorEntries = actorModel.CaptureEntries()
            .OrderBy(e => e.RegistrationOrder)
            .Select(e => new ActorScheduleEntrySaveDto
            {
                ActorId = e.ActorId.Value,
                Time = e.Time,
                Priority = e.Priority,
                RegistrationOrder = e.RegistrationOrder,
                Active = e.Active
            })
            .ToList();

        var floorDtos = dungeonModel.CaptureFloors()
            .OrderBy(f => f.FloorId.Depth)
            .ThenBy(f => f.FloorId.Branch)
            .Select(f => new FloorSaveDto
            {
                Depth = f.FloorId.Depth,
                Branch = f.FloorId.Branch,
                FloorSeed = f.FloorSeed,
                SmithPickaxe = f.SmithPickaxe == null ? null : ItemInstanceSaveDto.FromItem(f.SmithPickaxe),
                Wandmaker = f.Wandmaker, Smith = f.Smith, Vault = f.Vault,
                KeysReplaced = f.KeysReplaced,
                KeyWalls = f.KeyWalls.Count > 0 ? new(f.KeyWalls) : null,
                FireExtinguished = f.FireExtinguished,
                HeroMarkedForSacrifice = f.FloorId == currentFloorId && f.SacrificeRemaining > 0 &&
                    f.SacrificeMarks?.Contains(hero.ActorId) == true,
                Generation = f.Generation, Drops = f.Drops, SacrificeRemaining = f.SacrificeRemaining,
                SacrificeBonusSpawns = f.SacrificeRemaining > 0 && f.SacrificeBonusSpawns != FloorRuntimeState.InitialSacrificeSpawns
                    ? f.SacrificeBonusSpawns : null,
                RespawnProgress = f.RespawnProgress,
                Width = f.Size.Width,
                Height = f.Size.Height,
                EntranceCell = f.EntranceCell,
                ExitCell = f.ExitCell,
                IsBossFloor = f.IsBossFloor,
                IsLocked = f.IsLocked,
                BossDefeated = f.BossDefeated,
                Battle = f.Battle is { } fight ? new GooBattleSaveDto
                {
                    RegenTurns = fight.RegenTurns,
                    SlamsAtHero = fight.SlamsAtHero,
                    Qualified = fight.Qualified
                } : null,
                Terrain = f.Terrain.Select(t => (int)t).ToList(),
                TileVariance = [.. f.TileVariance],
                Visible = [.. f.Visibility.CaptureVisible()],
                Visited = [.. f.Visibility.CaptureVisited()],
                Mapped = [.. f.Visibility.CaptureMapped()],
                Traps = f.Traps.Values
                    .OrderBy(tr => tr.Cell)
                    .Select(tr => new TrapSaveDto
                    {
                        Cell = tr.Cell,
                        KindId = TrapCatalog.ToKindId(tr.Kind),
                        Visible = tr.Visible,
                        Active = tr.Active
                    })
                    .ToList(),
                Plants = f.Plants.Values
                    .OrderBy(pl => pl.Cell)
                    .Select(pl => new PlantSaveDto
                    {
                        Cell = pl.Cell,
                        KindId = PlantCatalog.ToKindId(pl.Kind)
                    })
                    .ToList(),
                Heaps = f.Heaps.Values
                    .OrderBy(hp => hp.Cell)
                    .Select(hp => new GroundHeapSaveDto
                    {
                        HoldsWaterskin = ReferenceEquals(hero.WaterskinBag, hp),
                        Cell = hp.Cell,
                        KindId = GroundHeapCatalog.ToKindId(hp.Kind),
                        Items = hp.Items.Select(ItemInstanceSaveDto.FromItem).ToList()
                    })
                    .ToList(),
                Wells = f.Wells
                    .OrderBy(kv => kv.Key)
                    .Select(kv => new WellSaveDto
                    {
                        Cell = kv.Key,
                        KindId = HeroKeyRingState.ToWellKindId(kv.Value)
                    })
                    .ToList(),
                Mobs = f.Mobs.Values
                    .OrderBy(m => m.ActorId.Value)
                    .Select(m => new MobSaveDto
                    {
                        ActorId = m.ActorId.Value,
                        TricksterCombo = m.TricksterCombo,
                        CrabSteps = m.CrabSteps,
                        SentryCharge = m.SentryCharge,
                        DustAttacks = m.DustAttacks,
                        PotCell = m.PotCell,
                        PotHolderId = m.PotHolder?.Value,
                        ExileAlerted = m.ExileAlerted,
                        Summon = m.Summon,
                        KindId = RunSaveCodec.ToMobKindId(m.Kind),
                        NameZh = m.NameZh,
                        Cell = m.Cell,
                        RootArmor = m.RootArmor,
                        FacingLeft = m.FacingLeft,
                        Hp = m.Hp,
                        MaxHp = m.MaxHp,
                        AttackSkill = m.AttackSkill,
                        DefenseSkill = m.DefenseSkill,
                        DamageMin = m.DamageMin,
                        DamageMax = m.DamageMax,
                        DrMax = m.DrMax,
                        ExpReward = m.ExpReward,
                        MaxExpLevel = m.MaxExpLevel,
                        MoveSpeed = m.MoveSpeed,
                        Flying = m.NaturallyFlying,
                        IsBoss = m.IsBoss,
                        PumpedUp = m.PumpedUp,
                        SplitGeneration = m.SplitGeneration,
                        ElementalSpell = m.ElementalSpell, Variant = m.Variant, ThiefArtifact = m.ThiefArtifact, IsHiddenMimic = m.IsHiddenMimic,
                        IsPrismatic = m.IsPrismatic,
                        IsPassiveNpc = m.IsPassiveNpc,
                        AiStateId = RunSaveCodec.ToMobAiStateId(m.AiState),
                        TargetCell = m.TargetCell,
                        SawHeroLastTurn = m.SawHeroLastTurn,
                        NextBuffTickTime = m.NextBuffTickTime,
                        OffFloorDelay = m.OffFloorDelay,
                        Theft = m.Theft,
                        Detected = m.Detected,
                        Buffs = m.Buffs.Select(ToBuffDto).ToList(),
                        StuckMissiles = m.StuckMissiles.Select(ItemInstanceSaveDto.FromItem).ToList(),
                        LootItems = m.LootItems.Select(ItemInstanceSaveDto.FromItem).ToList()
                    })
                    .ToList(),
                ToxicGas = f.ToxicGas.Count == 0 ? null : new(f.ToxicGas),
                ParalyticGas = f.ParalyticGas.Count == 0 ? null : new(f.ParalyticGas),
                CorrosiveGas = f.CorrosiveGas.Count == 0 ? null : new(f.CorrosiveGas),
                CorrosiveGasStrength = f.CorrosiveGas.Count == 0 || f.CorrosiveGasStrength == 0 ? null : f.CorrosiveGasStrength,
                SmokeScreen = f.SmokeScreen.Count == 0 ? null : new(f.SmokeScreen),
                LiquidFire = f.LiquidFire.Count == 0 ? null : new(f.LiquidFire),
                Regrowth = f.Regrowth.Count == 0 ? null : new(f.Regrowth),
                Freezing = f.Freezing.Count == 0 ? null : new(f.Freezing),
                StormCloud = f.StormCloud.Count == 0 ? null : new(f.StormCloud),
                Electricity = f.Electricity.Count == 0 ? null : new(f.Electricity),
                Blizzard = f.Blizzard.Count == 0 ? null : new(f.Blizzard),
                Inferno = f.Inferno.Count == 0 ? null : new(f.Inferno),
                StenchGas = f.StenchGas.Count == 0 ? null : new(f.StenchGas),
                ConfusionGas = f.ConfusionGas.Count == 0 ? null : new(f.ConfusionGas),
                ReturningBoomerangs = f.ReturningBoomerangs.Select(b =>
                    new BoomerangSaveDto(ItemInstanceSaveDto.FromItem(b.Item), b.From, b.Destination, b.Remaining)).ToList(),
                // 同格物品的顺序决定拾取与连锁效果，不能按实例编号重排。
                Novas = f.Novas.Count > 0 ? [.. f.Novas] : null,
                Sinkhole = f.Sinkhole,
                Items = f.Items.Concat(f.FallingItems)
                    .Select(it => new GroundItemSaveDto
                    {
                        BagContents = it.BagContents?.Select(ItemInstanceSaveDto.FromItem).ToList(),
                        Page = it.Page, Aflame = it.Aflame,
                        FuseTurns = it.FuseTurns, NoiseCountdown = it.NoiseCountdown,
                        Falling = f.FallingItems.Contains(it),
                        Hidden = it.Hidden, FellThroughPit = it.FellThroughPit,
                        ItemId = it.ItemId,
                        DefinitionId = it.DefinitionId,
                        Quantity = it.Quantity,
                        Level = it.Level,
                        Identified = it.Identified,
                        Cursed = it.Cursed,
                        CursedKnown = it.CursedKnown,
                        MissileSetId = it.MissileSetId,
                        Augment = it.Augment,
                        Durability = it.Durability,
                        SpentTipDurability = it.SpentTipDurability,
                        CurCharges = it.CurCharges,
                        MaxCharges = it.MaxCharges,
                        PartialCharge = it.PartialCharge,
                        CurChargeKnown = it.CurChargeKnown,
                        ImbuedWandId = it.ImbuedWandId,
                        Regrowth = it.Regrowth,
                        ResinBonus = it.ResinBonus,
                        Artifact = it.Artifact,
                        GhostWeapon = it.GhostWeapon is { } weapon ? ItemInstanceSaveDto.FromItem(weapon) : null,
                        GhostArmor = it.GhostArmor is { } armor ? ItemInstanceSaveDto.FromItem(armor) : null,
                        ClassArmor = it.ClassArmor,
                        Bonuses = it.Bonuses,
                        Seal = it.Seal,
                        Modifier = it.Modifier,
                        Glyph = it.Glyph,
                        IdentificationReady = it.IdentificationReady,
                        AvailableUsesToId = it.AvailableUsesToId,
                        UsesLeftToId = it.UsesLeftToId,
                        Cell = it.Cell
                    })
                    .ToList()
            })
            .ToList();

        var doc = new RunSaveDocument
        {
            SchemaVersion = SaveFormatConstants.CurrentSchemaVersion,
            RuleVersion = SaveFormatConstants.RuleVersion,
            SavedAtUtc = savedAt,
            Run = new RunHeaderSaveDto
            {
                RunId = runModel.CurrentRunId!.Value.Value.ToString("D"),
                StateRevision = runModel.StateRevision,
                CurrentFloor = new FloorIdSaveDto(currentFloorId.Depth, currentFloorId.Branch),
                VisitedFloors = visitedDtos,
                NextActionSequence = simModel.NextActionSequence,
                SimulationNow = simModel.Now,
                CurrentActorId = simModel.CurrentActorId?.Value
            },
            Random = randomElement,
            Actors = new ActorScheduleSaveDto
            {
                NextActorIdValue = actorModel.NextActorIdValue,
                Entries = actorEntries
            },
            Dungeon = new DungeonSaveDto
            {
                CurrentFloor = new FloorIdSaveDto(currentFloorId.Depth, currentFloorId.Branch),
                TurnCount = dungeonModel.TurnCount,
                IsGameOver = dungeonModel.IsGameOver,
                DeathCauseZh = dungeonModel.DeathCauseZh,
                NextItemId = dungeonModel.NextItemId,
                NextRegistrationOrder = dungeonModel.NextRegistrationOrder,
                Hero = new HeroSaveDto
                {
                    ActorId = hero.ActorId.Value,
                    Deposit = hero.Deposit is { } deposit ? CaptureDeposit(deposit) : null,
                    Quests = hero.Quests,
                    ArmorAbility = hero.ArmorAbility,
                    Warrior = hero.Warrior,
                    Trinkets = TrinketTimersSaveDto.Capture(hero.Trinkets),
                    Wealth = hero.Wealth,
                    PendingPotion = hero.PendingPotion,
                    PendingScroll = hero.PendingScroll,
                    ItemNotes = hero.ItemNotes.IsEmpty ? null : hero.ItemNotes.ToArray(),
                    JournalNotes = hero.JournalNotes.IsEmpty ? null : hero.JournalNotes.ToArray(),
                    PendingResurrection = hero.PendingResurrection,
                    IntuitionUsed = hero.IntuitionUsed,
                    HeroClassId = hero.HeroClassId,
                    NameZh = hero.NameZh,
                    Cell = hero.Cell,
                    FacingLeft = hero.FacingLeft,
                    FlowUntil = hero.FlowUntil,
                    RootArmor = hero.RootArmor,
                    DeferredDamage = hero.DeferredDamage,
                    DeferredAt = hero.DeferredAt,
                    JustMovedThroughDoor = hero.JustMovedThroughDoor,
                    Hp = hero.Hp,
                    MaxHp = hero.MaxHp,
                    Level = hero.Level,
                    Exp = hero.Exp,
                    Strength = hero.Strength,
                    AttackSkill = hero.AttackSkill,
                    DefenseSkill = hero.DefenseSkill,
                    Gold = hero.Gold,
                    GoldCollected = hero.GoldCollected,
                    IncompleteGoldHistory = hero.IncompleteGoldHistory,
                    CustomSeed = hero.CustomSeed,
                    Milestones = hero.Milestones,
                    DroppedWaterskinId = hero.DroppedWaterskinId,
                    DewCharges = hero.DewCharges,
                    MaxDewCharges = hero.MaxDewCharges,
                    RegenCounter = hero.RegenCounter,
                    HungerLevel = hero.Hunger.Level,
                    HungerPartialDamage = hero.Hunger.PartialDamage,
                    HungerPartialRegen = hero.Hunger.PartialRegen,
                    BerrySeedPending = hero.Hunger.BerrySeedPending,
                    NextBuffTickTime = hero.NextBuffTickTime,
                    Buffs = hero.Buffs.Select(ToBuffDto).ToList(),
                    EquippedWeapon = hero.EquippedWeapon is { } ew ? ItemInstanceSaveDto.FromItem(ew) : null,
                    EquippedArmor = hero.EquippedArmor is { } ea ? ItemInstanceSaveDto.FromItem(ea) : null,
                    EquippedArtifact1 = hero.Belongings.EquippedArtifact1 is { } a1 ? ItemInstanceSaveDto.FromItem(a1) : null,
                    EquippedArtifact2 = hero.Belongings.EquippedArtifact2 is { } a2 ? ItemInstanceSaveDto.FromItem(a2) : null,
                    ArtifactIds = hero.Belongings.ArtifactIds.Count > 0 ? new(hero.Belongings.ArtifactIds) : null,
                    AlchemyEnergy = hero.AlchemyEnergy,
                    Alchemy = hero.Alchemy,
                    ToolkitId = hero.ToolkitId,
                    GhostQuestCompleted = hero.GhostQuestCompleted,
                    EquippedRing1 = hero.EquippedRing1 is { } er1 ? ItemInstanceSaveDto.FromItem(er1) : null,
                    EquippedRing2 = hero.EquippedRing2 is { } er2 ? ItemInstanceSaveDto.FromItem(er2) : null,
                    MissileUpgrades = new(hero.Belongings.MissileUpgrades),
                    Backpack = hero.Belongings.Backpack.Select(ItemInstanceSaveDto.FromItem).ToList(),
                    IdentifiedTypes = [.. hero.Belongings.CaptureIdentifiedTypes()],
                    Identification = new IdentificationTableSaveDto
                    {
                        PotionLabels = hero.Belongings.Identification.PotionLabels
                            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
                        ScrollLabels = hero.Belongings.Identification.ScrollLabels
                            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
                        RingLabels = hero.Belongings.Identification.RingLabels
                            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
                        KnownTypes = [.. hero.Belongings.CaptureIdentifiedTypes()]
                    },
                    QuickSlots = Enumerable.Range(0, MyShatteredPixelDungeon.scripts.world.items.HeroQuickSlotsState.SlotCount)
                        .Select(i =>
                        {
                            var b = hero.Belongings.QuickSlots.GetSlot(i);
                            return new QuickSlotSaveDto
                            {
                                SlotIndex = i,
                                KindId = RunSaveCodec.ToQuickSlotKindId(b.Kind),
                                ItemId = b.ItemId,
                                MissileSetId = b.MissileSetId,
                                DefinitionId = b.DefinitionId
                            };
                        })
                        .ToList(),
                    Keys = hero.KeyRing.EnumerateAll()
                        .Select(k => new KeyEntrySaveDto
                        {
                            Depth = k.Depth,
                            KindId = HeroKeyRingState.ToKeyKindId(k.Kind),
                            Count = k.Count
                        })
                        .ToList()
                },
                Floors = floorDtos,
                Logs = [.. dungeonModel.CaptureLogs()],
                LogMessages = dungeonModel.CaptureMessages() is { IsDefault: false } messages ? [.. messages] : null
            }
        };

        var summary = new SaveSlotSummary(
            slotId,
            runModel.CurrentRunId.Value.Value,
            hero.HeroClassId,
            hero.NameZh,
            hero.Level,
            currentFloorId.Depth,
            currentFloorId.Branch,
            dungeonModel.TurnCount,
            hero.Gold,
            hero.Hp,
            hero.MaxHp,
            runModel.StateRevision,
            savedAt,
            hero.EffectiveStrength,
            hero.Exp,
            CombatRules.MaxExpForLevel(hero.Level),
            visitedDtos.Max(f => f.Depth),
            Convert.ToInt64(randomState.RootSeedHex, 16),
            hero.Strength,
            HeroVitals.From(hero.Hp, hero.MaxHp, hero.Warrior, hero.BlockingShield).Shield,
            hero.GoldCollected, hero.IncompleteGoldHistory, hero.CustomSeed);

        return (doc, summary);
    }

    private static VaultDepositDto CaptureDeposit(VaultDeposit deposit)
    {
        var gear = deposit.Gear;
        ItemInstance?[] worn = [gear.EquippedWeapon, gear.EquippedArmor, gear.EquippedRing1, gear.EquippedRing2,
            gear.EquippedArtifact1, gear.EquippedArtifact2];
        return new(deposit.Gold, deposit.Energy, worn.Select(i => i == null ? null : ItemInstanceSaveDto.FromItem(i)).ToArray(),
            gear.Backpack.Select(ItemInstanceSaveDto.FromItem).ToList(), gear.QuickSlots.Slots.Select((slot, i) => new QuickSlotSaveDto
            {
                SlotIndex = i, KindId = RunSaveCodec.ToQuickSlotKindId(slot.Kind), ItemId = slot.ItemId,
                MissileSetId = slot.MissileSetId, DefinitionId = slot.DefinitionId
            }).ToList(), new(gear.MissileUpgrades), new(gear.ArtifactIds));
    }

    private static ActorBuffSaveDto ToBuffDto(ActorBuffState buff) => new()
    {
        KindId = BuffRules.ToBuffKindId(buff.Kind),
        Remaining = buff.Remaining,
        PercentPerTick = buff.PercentPerTick,
        SpareAllies = buff.SpareAllies,
        VialRank = buff.VialRank,
        FlatPerTick = buff.FlatPerTick,
        PartialHeal = buff.PartialHeal,
        ArenaCells = buff.ArenaCells,
        DelayedPresses = buff.DelayedPresses?.ToArray(),
        Acted = buff.Acted
    };
}
