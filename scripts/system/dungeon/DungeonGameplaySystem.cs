using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.Systems;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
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
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.traps;
using MyShatteredPixelDungeon.scripts.world.visibility;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

/// <summary>
/// 无 Godot 依赖的核心地牢探索与回合战斗系统（M2）：
/// - 全部写入经 RunSessionSystem 串行门与故障边界保护；
/// - 整合 SewerFloorGenerator、GridPathfinder、ShadowCaster、SimulationScheduler、CombatRules 与 RandomModel；
/// - 执行结束后在串行门外发布不可变 DungeonViewSnapshot 供桌面端视图渲染。
/// </summary>
[Log]
public sealed partial class DungeonGameplaySystem : AbstractSystem
{
    private readonly GridPathfinder _pathfinder = new();
    private readonly SimulationScheduler _scheduler = new();

    protected override void OnInit()
    {
    }

    public async Task EnterDungeonAsync(RunRequestContext context, string heroClassId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var session = RequireSession();
        DungeonViewSnapshot? snapshotToPublish = null;
        long revisionToPublish = 0;

        await session.ExecuteSerializedOperationAsync(
            context,
            "EnterDungeon",
            async scope =>
            {
                var runModel = RequireModel<RunModel>();
                var simModel = RequireModel<SimulationModel>();
                var actorModel = RequireModel<ActorModel>();
                var randomModel = RequireModel<RandomModel>();
                var dungeonModel = RequireModel<DungeonModel>();

                // 幂等重入：若该局已处于 Active 且地牢已生成，直接返回当前快照。
                if (runModel.Lifecycle == RunLifecycle.Active && dungeonModel.BoundRunId == context.RunId && dungeonModel.HasActiveDungeon)
                {
                    snapshotToPublish = dungeonModel.BuildViewSnapshot();
                    revisionToPublish = runModel.StateRevision;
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

                scope.EnterStage("generate_sewer_depth_1");
                var floor = BuildFloorRuntimeState(context.RunId, depth: 1, simModel.Now, randomModel, dungeonModel, actorModel);
                var profile = HeroClassProfiles.GetOrDefault(heroClassId);
                var heroActorId = actorModel.AllocateActorId(context.RunId);
                var nextStarterItemId = floor.Items.Count + 1;
                var hero = new HeroState
                {
                    ActorId = heroActorId,
                    HeroClassId = profile.Id,
                    NameZh = profile.NameZh,
                    Cell = floor.EntranceCell
                };
                hero.Belongings.InitializeStarterLoadout(profile.Id, () => nextStarterItemId++);

                scope.EnterStage("initialize_dungeon_model");
                dungeonModel.InitializeForRun(context.RunId, hero, floor);
                scope.MarkMutated();

                dungeonModel.AppendLog(context.RunId, "_欢迎来到破碎的像素地牢！_");
                dungeonModel.AppendLog(context.RunId, $"_{hero.NameZh}_ 踏入了下水道第 _1_ 层（武器：{hero.WeaponNameZh}，护甲：{hero.ArmorNameZh}）。");
                dungeonModel.AppendLog(context.RunId, "点击地板移动，或按 _WASD / 方向键_ 探索，按 _I_ 打开背包换装/升级。");

                scope.EnterStage("schedule_floor_actors_and_fov");
                RecomputeHeroFov(floor, hero.Cell);
                RebuildActorScheduleForCurrentFloor(context.RunId, simModel, actorModel, dungeonModel);

                scope.EnterStage("activate_run_model");
                await this.SendCommandAsync(new ActivateRunModelCommand(context.RunId, floor.FloorId)).ConfigureAwait(false);

                snapshotToPublish = dungeonModel.BuildViewSnapshot();
                revisionToPublish = runModel.StateRevision;
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: false);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (snapshotToPublish is not null)
        {
            this.SendEvent(new DungeonSnapshotReadyEvent(context.RequestId, context.RunId, revisionToPublish, snapshotToPublish));
        }
    }

    public Task RequestDungeonSnapshotAsync(RequestId requestId)
    {
        var runModel = RequireModel<RunModel>();
        var dungeonModel = RequireModel<DungeonModel>();
        if (!runModel.HasRun || runModel.CurrentRunId is not { } runId || !dungeonModel.HasActiveDungeon || dungeonModel.BoundRunId != runId)
        {
            this.SendEvent(new DungeonSnapshotReadyEvent(requestId, runModel.CurrentRunId, runModel.StateRevision, null));
            return Task.CompletedTask;
        }

        var snapshot = dungeonModel.BuildViewSnapshot();
        this.SendEvent(new DungeonSnapshotReadyEvent(requestId, runId, runModel.StateRevision, snapshot));
        return Task.CompletedTask;
    }

    public async Task SubmitHeroIntentAsync(RunRequestContext context, HeroIntent intent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(intent);

        var session = RequireSession();
        DungeonViewSnapshot? updatedSnapshot = null;
        long updatedRevision = 0;

        await session.ExecuteSerializedOperationAsync(
            context,
            $"SubmitHeroIntent:{intent.Kind}",
            async scope =>
            {
                var runModel = RequireModel<RunModel>();
                var simModel = RequireModel<SimulationModel>();
                var actorModel = RequireModel<ActorModel>();
                var randomModel = RequireModel<RandomModel>();
                var dungeonModel = RequireModel<DungeonModel>();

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

                IRandomStream rng = new RunBoundRandomStream(randomModel, context.RunId);

                var feedback = new List<DungeonFeedbackEvent>();
                scope.EnterStage("execute_hero_intent");

                var (accepted, timeCost, floorChanged, rejectReason, rejectMessage) = ExecuteHeroAction(
                    context.RunId,
                    intent,
                    dungeonModel,
                    actorModel,
                    simModel,
                    randomModel,
                    rng,
                    feedback);

                if (!accepted)
                {
                    return RunOperationOutcome.Rejected(
                        rejectReason ?? RunReasonCodes.InvalidTarget,
                        rejectMessage ?? $"Hero intent '{intent.Kind}' could not be executed.");
                }

                scope.MarkMutated();

                if (floorChanged)
                {
                    scope.EnterStage("record_floor_transition");
                    await this.SendCommandAsync(new SetRunCurrentFloorCommand(context.RunId, dungeonModel.CurrentFloor.FloorId)).ConfigureAwait(false);
                }
                else
                {
                    if (timeCost > 0f)
                    {
                        scope.EnterStage("advance_hero_time_and_pump_mobs");
                        AdvanceHeroAndPumpMobs(context.RunId, timeCost, dungeonModel, simModel, actorModel, rng, feedback);
                    }

                    RecomputeHeroFov(dungeonModel.CurrentFloor, hero.Cell);

                    scope.EnterStage("advance_run_revision");
                    await this.SendCommandAsync(new AdvanceRunRevisionCommand(context.RunId)).ConfigureAwait(false);
                }

                updatedSnapshot = dungeonModel.BuildViewSnapshot(feedback);
                updatedRevision = runModel.StateRevision;
                return RunOperationOutcome.Accepted(stateChanged: true, timeConsumed: timeCost > 0f);
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (updatedSnapshot is not null)
        {
            this.SendEvent(new DungeonStateUpdatedEvent(context.RequestId, context.RunId, updatedRevision, updatedSnapshot));
        }
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteHeroAction(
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

        switch (intent.Kind)
        {
            case HeroIntentKind.WaitTurn:
                hero.JustMovedThroughDoor = false;
                TryPickupAtCell(runId, dungeon, floor, hero, hero.Cell, feedback);
                return (true, 1.0f, false, null, null);

            case HeroIntentKind.SearchAround:
                hero.JustMovedThroughDoor = false;
                PerformSearch(runId, dungeon, floor, hero, feedback);
                return (true, 2.0f, false, null, null);

            case HeroIntentKind.UseQuickItem:
                return ExecuteUseQuickItem(runId, dungeon, hero, intent.QuickItem, feedback);

            case HeroIntentKind.EquipItem:
                return ExecuteEquipItem(runId, dungeon, hero, intent.ItemId, feedback);

            case HeroIntentKind.UnequipWeapon:
                return ExecuteUnequip(runId, dungeon, hero, isArmor: false, feedback);

            case HeroIntentKind.UnequipArmor:
                return ExecuteUnequip(runId, dungeon, hero, isArmor: true, feedback);

            case HeroIntentKind.UseItem:
                return ExecuteUseInventoryItem(runId, dungeon, hero, intent.ItemId, intent.TargetItemId, feedback);

            case HeroIntentKind.DropItem:
                return ExecuteDropItem(runId, dungeon, floor, hero, intent.ItemId, intent.Quantity, feedback);

            case HeroIntentKind.ThrowItem:
                return ExecuteThrowItem(runId, dungeon, floor, hero, actors, simulation, rng, intent.ItemId, intent.TargetCell, feedback);

            case HeroIntentKind.DescendStairs:
                if (hero.Cell != floor.ExitCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "需要站在向下楼梯上才能前往下一层。");
                if (floor.IsLocked)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，出口楼梯已被封锁！击败粘咕后方可解除。");
                return TransitionToDepth(runId, floor.Depth + 1, arrivingFromAbove: true, dungeon, actors, simulation, randomModel, feedback);

            case HeroIntentKind.AscendStairs:
                if (hero.Cell != floor.EntranceCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "需要站在向上楼梯上才能返回上一层。");
                if (floor.IsLocked)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，入口楼梯已被封锁！击败粘咕后方可解除。");
                if (floor.Depth <= 1)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "没有拿到 _Yendor 护符_ 之前无法离开地牢。");
                return TransitionToDepth(runId, floor.Depth - 1, arrivingFromAbove: false, dungeon, actors, simulation, randomModel, feedback);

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
                return ExecuteHeroStepIntoCell(runId, dungeon, floor, hero, actors, simulation, rng, targetCell, feedback);
            }

            case HeroIntentKind.MoveToCell:
            {
                if (!floor.Size.ContainsCell(intent.TargetCell))
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                // 点击脚下楼梯直接上下楼；点击脚下其他格视为等待/拾取。
                if (intent.TargetCell == hero.Cell)
                {
                    if (hero.Cell == floor.ExitCell)
                    {
                        if (floor.IsLocked)
                            return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，出口楼梯已被封锁！击败粘咕后方可解除。");
                        return TransitionToDepth(runId, floor.Depth + 1, arrivingFromAbove: true, dungeon, actors, simulation, randomModel, feedback);
                    }
                    if (hero.Cell == floor.EntranceCell && floor.Depth > 1)
                    {
                        if (floor.IsLocked)
                            return (false, 0f, false, RunReasonCodes.InvalidTarget, "Boss 战进行中，入口楼梯已被封锁！击败粘咕后方可解除。");
                        return TransitionToDepth(runId, floor.Depth - 1, arrivingFromAbove: false, dungeon, actors, simulation, randomModel, feedback);
                    }

                    hero.JustMovedThroughDoor = false;
                    TryPickupAtCell(runId, dungeon, floor, hero, hero.Cell, feedback);
                    return (true, 1.0f, false, null, null);
                }

                // 若点击射程内的可见敌人（例如长矛 Reach=2），通过 Ballistica 校验路径无硬墙/关门阻挡后直接近战攻击！
                var rangedMob = FindAliveMobAt(floor, intent.TargetCell);
                if (rangedMob is not null
                    && floor.Visibility.IsVisible(intent.TargetCell)
                    && ChebyshevDistance(floor.Size, hero.Cell, intent.TargetCell) <= hero.WeaponReach)
                {
                    var occupied = BuildOccupiedMobMask(floor);
                    var reachTrace = Ballistica.Cast(floor.Size, floor.Terrain, occupied, hero.Cell, intent.TargetCell, BallisticaFlags.Projectile);
                    if (reachTrace.CollisionPos == intent.TargetCell)
                        return ExecuteHeroStepIntoCell(runId, dungeon, floor, hero, actors, simulation, rng, intent.TargetCell, feedback);
                }

                // 若点击相邻格，直接走一步或攻击。
                if (IsAdjacent(floor.Size, hero.Cell, intent.TargetCell))
                    return ExecuteHeroStepIntoCell(runId, dungeon, floor, hero, actors, simulation, rng, intent.TargetCell, feedback);

                // 远程点击：用 GridPathfinder 沿已探索或当前可达格子走出 1 步。
                var passable = BuildHeroPassableMask(floor, intent.TargetCell);
                var nextCell = _pathfinder.GetStep(floor.Size, hero.Cell, intent.TargetCell, passable);
                if (nextCell is not { } stepCell)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

                return ExecuteHeroStepIntoCell(runId, dungeon, floor, hero, actors, simulation, rng, stepCell, feedback);
            }

            default:
                return (false, 0f, false, RunReasonCodes.InvalidRequest, null);
        }
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteHeroStepIntoCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        int targetCell,
        List<DungeonFeedbackEvent> feedback)
    {
        var fromPt = floor.Size.CellToPoint(hero.Cell);
        var toPt = floor.Size.CellToPoint(targetCell);

        // 1. 目标格有存活怪物 -> 近战攻击（遵循武器攻速、力量需求与超重惩罚）！
        var targetMob = FindAliveMobAt(floor, targetCell);
        if (targetMob is not null)
        {
            if (toPt.X < fromPt.X) hero.FacingLeft = true;
            else if (toPt.X > fromPt.X) hero.FacingLeft = false;

            var equippedWeapon = hero.EquippedWeapon;
            var canSurprise = EquipmentRules.CanWeaponSurpriseAttack(equippedWeapon?.Definition, equippedWeapon?.Level ?? 0, hero.Strength);
            var isSurprise = canSurprise
                             && (targetMob.AiState == MobAiState.Sleeping
                                 || !targetMob.SawHeroLastTurn
                                 || hero.JustMovedThroughDoor);
            hero.JustMovedThroughDoor = false;
            ResolveHeroAttack(runId, dungeon, floor, hero, targetMob, actors, simulation, rng, isSurprise, feedback);
            var attackDelay = EquipmentRules.ComputeWeaponDelayFactor(equippedWeapon?.Definition, equippedWeapon?.Level ?? 0, hero.Strength);
            return (true, MathF.Max(0.25f, attackDelay), false, null, null);
        }

        // 2. 地形通行性校验（允许主动踩上可见陷阱，但不可踩深渊/墙）
        var terrain = floor.Terrain[targetCell];
        var tFlags = TerrainRules.GetBaseFlags(terrain);
        var canStepOn = (tFlags & TerrainFlags.Passable) != 0
                        || ((tFlags & TerrainFlags.Avoid) != 0 && (tFlags & TerrainFlags.Pit) == 0);
        if (!canStepOn)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, null);

        if (toPt.X < fromPt.X) hero.FacingLeft = true;
        else if (toPt.X > fromPt.X) hero.FacingLeft = false;

        // 3. 移动成功：处理开门、踩高草、自动拾取与陷阱触发
        var prevCell = hero.Cell;
        hero.Cell = targetCell;
        hero.JustMovedThroughDoor = false;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroMoved, prevCell, targetCell));

        if (terrain == TerrainType.Door)
        {
            floor.Terrain[targetCell] = TerrainType.OpenDoor;
            hero.JustMovedThroughDoor = true;
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, targetCell, targetCell));
        }
        else if (terrain == TerrainType.OpenDoor)
        {
            hero.JustMovedThroughDoor = true;
        }
        else if (terrain == TerrainType.HighGrass)
        {
            floor.Terrain[targetCell] = TerrainType.FurrowedGrass;
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.GrassTrampled, targetCell, targetCell));
            if (rng.NextInt(5) == 0)
            {
                if (hero.DewCharges < hero.MaxDewCharges)
                {
                    hero.DewCharges++;
                    dungeon.AppendLog(runId, "你踩过高草，收集到一滴 _露珠_（水袋 +1）。");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, targetCell, targetCell, 1, "露珠"));
                }
            }
        }

        TryPickupAtCell(runId, dungeon, floor, hero, targetCell, feedback);
        TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, targetCell, rng, feedback);

        if (hero.IsAlive)
        {
            if (targetCell == floor.ExitCell)
                dungeon.AppendLog(runId, floor.IsLocked
                    ? "Boss 战进行中，出口楼梯目前被封印，击败 _粘咕_ 即可解除。"
                    : "你来到了通往下一层的楼梯，点击脚下或按 _E_ 下楼。");
            else if (targetCell == floor.EntranceCell && floor.Depth > 1)
                dungeon.AppendLog(runId, floor.IsLocked
                    ? "Boss 战进行中，入口楼梯目前被封印！"
                    : "你来到了返回上一层的楼梯，点击脚下或按 _E_ 上楼。");
        }

        dungeon.TouchMutation(runId);
        var armor = hero.EquippedArmor;
        var moveTime = EquipmentRules.ComputeArmorMoveDelayMultiplier(armor?.Definition, armor?.Level ?? 0, hero.Strength);
        return (true, moveTime, false, null, null);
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
        List<DungeonFeedbackEvent> feedback)
    {
        var weapon = hero.EquippedWeapon;
        var weaponDef = weapon?.Definition;
        var weaponLvl = weapon?.Level ?? 0;
        var effectiveAtk = hero.AttackSkill * EquipmentRules.ComputeWeaponAccuracyFactor(weaponDef, weaponLvl, hero.Strength);
        var excessStrMax = EquipmentRules.ComputeWeaponExcessStrBonusMax(weaponDef, weaponLvl, hero.Strength);
        var surpriseFloor = weaponDef?.SurpriseDamageFloorRatio ?? 0.5f;
        var effectiveMobDef = mob.IsEnraged ? (int)(mob.DefenseSkill * 1.5f) : mob.DefenseSkill;

        var outcome = CombatRules.RollAttack(
            rng,
            effectiveAtk,
            effectiveMobDef,
            hero.WeaponMin,
            hero.WeaponMax,
            mob.DrMax,
            surpriseAttack: isSurprise,
            excessStrBonusMax: excessStrMax,
            surpriseFloorRatio: surpriseFloor);

        // 任何攻击都会惊醒沉睡怪物（若为 Boss 则立即锁定楼层）
        if (mob.AiState == MobAiState.Sleeping)
        {
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        if (mob.IsBoss)
            EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);

        if (!outcome.Hit)
        {
            dungeon.AppendLog(runId, $"{mob.NameZh} 闪避了你的攻击。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackMiss, hero.Cell, mob.Cell, 0, "闪避"));
            dungeon.TouchMutation(runId);
            return;
        }

        mob.Hp = Math.Max(0, mob.Hp - outcome.Damage);
        if (outcome.Surprise)
        {
            dungeon.AppendLog(runId, $"_突袭！_ 你对 {mob.NameZh} 造成了 _{outcome.Damage}_ 点伤害。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroSurpriseHit, hero.Cell, mob.Cell, outcome.Damage, $"突袭 -{outcome.Damage}!"));
        }
        else
        {
            dungeon.AppendLog(runId, $"你击中了 {mob.NameZh}，造成 {outcome.Damage} 点伤害。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, mob.Cell, outcome.Damage, $"-{outcome.Damage}"));
        }

        if (!mob.IsAlive)
        {
            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        }
        else if (mob.Kind == MobKind.Swarm && mob.Hp >= 2)
        {
            TrySplitSwarm(runId, dungeon, floor, mob, actors, simulation.Now, rng, feedback);
        }

        dungeon.TouchMutation(runId);
    }

    private static void TrySplitSwarm(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        MobState parent,
        ActorModel actors,
        float simNow,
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
        var cloneHp = parent.Hp / 2;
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
                BuffRules.ApplyPoison(clone.Buffs, MathF.Min(3f, b.Remaining));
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
        List<DungeonFeedbackEvent> feedback)
    {
        actors.RemoveActor(runId, mob.ActorId);
        mob.Buffs.Clear();
        mob.PumpedUp = 0;
        dungeon.AppendLog(runId, $"你击败了 _{mob.NameZh}_！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobDied, hero.Cell, mob.Cell, 0, mob.NameZh));

        // 掉落所有黏附在怪物身上的投掷武器（对应原版 PinCushion.detach）。
        if (mob.StuckMissiles.Count > 0)
        {
            foreach (var stuck in mob.StuckMissiles)
                floor.Items.Add(GroundItemState.FromItemInstance(stuck, mob.Cell));
            mob.StuckMissiles.Clear();
        }

        if (hero.Level <= mob.MaxExpLevel && mob.ExpReward > 0)
        {
            hero.Exp += mob.ExpReward;
            CheckHeroLevelUp(runId, dungeon, hero, feedback);
        }

        // Boss 粘咕阵亡：解除第 5 层封印、奖励丰厚战利品并触发 BossSlain！
        if (mob.IsBoss)
        {
            floor.IsLocked = false;
            floor.BossDefeated = true;
            dungeon.AppendLog(runId, "_你击败了下水道之王 粘咕！_ 楼梯封印已彻底解除，下水道章节征服达成！");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossSlain, hero.Cell, mob.Cell, 0, "BOSS 击败!"));

            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.UpgradeScroll,
                DefinitionId = ItemDefinitionId.ScrollUpgrade,
                Quantity = 1,
                Identified = true,
                Cell = mob.Cell
            });
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.HealingPotion,
                DefinitionId = ItemDefinitionId.PotionHealing,
                Quantity = 1,
                Identified = true,
                Cell = mob.Cell
            });
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.Gold,
                DefinitionId = ItemDefinitionId.Gold,
                Quantity = 100,
                Identified = true,
                Cell = mob.Cell
            });
            return;
        }

        // 苍蝇群按代数衰减概率掉落治疗药水（1 / (6 * (generation + 1))）
        if (mob.Kind == MobKind.Swarm && rng.NextFloat() < 1f / (6f * (mob.SplitGeneration + 1)))
        {
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.HealingPotion,
                DefinitionId = ItemDefinitionId.PotionHealing,
                Quantity = 1,
                Identified = true,
                Cell = mob.Cell
            });
        }

        // 巨蟹按原版 1/6 概率掉落食物补给
        if (mob.Kind == MobKind.Crab && hero.Level <= mob.MaxExpLevel + 2 && rng.NextInt(6) == 0)
        {
            floor.Items.Add(new GroundItemState
            {
                ItemId = dungeon.AllocateItemId(runId),
                Kind = GroundItemKind.Ration,
                DefinitionId = ItemDefinitionId.Ration,
                Quantity = 1,
                Identified = true,
                Cell = mob.Cell
            });
        }

        // 概率掉落金币
        if (mob.Kind == MobKind.Gnoll || rng.NextInt(3) == 0)
        {
            var goldAmt = rng.NextInt(5, 16) + floor.Depth * 3;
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

    private static void CheckHeroLevelUp(RunId runId, DungeonModel dungeon, HeroState hero, List<DungeonFeedbackEvent> feedback)
    {
        while (hero.Level < 30 && hero.Exp >= CombatRules.MaxExpForLevel(hero.Level))
        {
            hero.Exp -= CombatRules.MaxExpForLevel(hero.Level);
            hero.Level++;
            hero.MaxHp += 5;
            hero.Hp = Math.Min(hero.MaxHp, hero.Hp + 5);
            hero.AttackSkill++;
            hero.DefenseSkill++;
            dungeon.AppendLog(runId, $"_升级！_ 你升到了第 _{hero.Level}_ 级，最大生命提升至 _{hero.MaxHp}_。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.LevelUp, hero.Cell, hero.Cell, hero.Level, $"LV.{hero.Level}!"));
        }
    }

    private void PerformSearch(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero, List<DungeonFeedbackEvent> feedback)
    {
        var pt = floor.Size.CellToPoint(hero.Cell);
        var foundDoors = 0;
        var foundTraps = 0;

        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                var nx = pt.X + dx;
                var ny = pt.Y + dy;
                if (!floor.Size.ContainsPoint(nx, ny))
                    continue;

                var idx = floor.Size.PointToCell(nx, ny);
                if (floor.Terrain[idx] == TerrainType.SecretDoor)
                {
                    floor.Terrain[idx] = TerrainType.Door;
                    foundDoors++;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, idx, 0, "发现暗门!"));
                }
                else if (floor.Terrain[idx] == TerrainType.SecretTrap && floor.Traps.TryGetValue(idx, out var hiddenTrap))
                {
                    floor.Terrain[idx] = hiddenTrap.Active ? TerrainType.Trap : TerrainType.InactiveTrap;
                    hiddenTrap.Visible = true;
                    foundTraps++;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.SecretFound, hero.Cell, idx, 0, "发现陷阱!"));
                }
            }
        }

        if (foundDoors > 0 || foundTraps > 0)
        {
            var parts = new List<string>(2);
            if (foundDoors > 0) parts.Add($"_{foundDoors}_ 扇隐藏暗门");
            if (foundTraps > 0) parts.Add($"_{foundTraps}_ 处隐藏陷阱");
            dungeon.AppendLog(runId, $"你在周围仔细搜索，发现了 {string.Join("和 ", parts)}！");
        }
        else
        {
            dungeon.AppendLog(runId, "你在周围仔细搜索，没有发现隐藏机关。");
        }

        // 原版搜索在 2 回合耗时之外额外增加 4 点饥饿度（总计 6 点）。
        var hungerRes = BuffRules.AffectHunger(hero.Hunger, -HeroHungerState.SearchExtraHunger, hero.MaxHp);
        ApplyHungerTickOutcome(runId, dungeon, hero, hungerRes, feedback);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUseQuickItem(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        QuickItemKind kind,
        List<DungeonFeedbackEvent> feedback)
    {
        switch (kind)
        {
            case QuickItemKind.Waterskin:
                if (hero.DewCharges <= 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "水袋目前是空的。");
                if (hero.Hp >= hero.MaxHp)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "你的生命值已满，无需饮用水袋。");

                hero.JustMovedThroughDoor = false;
                var dewHeal = Math.Min(hero.MaxHp - hero.Hp, Math.Max(3, hero.DewCharges * 2));
                var usedDrops = Math.Min(hero.DewCharges, Math.Max(1, (dewHeal + 1) / 2));
                hero.DewCharges -= usedDrops;
                hero.Hp += dewHeal;
                dungeon.AppendLog(runId, $"你饮下水袋中的露珠，恢复了 _{dewHeal}_ 点生命。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell, dewHeal, $"+{dewHeal} HP"));
                return (true, 1.0f, false, null, null);

            case QuickItemKind.HealingPotion:
            {
                var pot = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.PotionHealing);
                if (pot is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有治疗药水了。");
                return ExecuteUseInventoryItem(runId, dungeon, hero, pot.ItemId, targetItemId: 0, feedback);
            }

            case QuickItemKind.Ration:
            {
                var food = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.Ration);
                if (food is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有口粮了。");
                return ExecuteUseInventoryItem(runId, dungeon, hero, food.ItemId, targetItemId: 0, feedback);
            }

            case QuickItemKind.StrengthPotion:
            {
                var strPot = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.PotionStrength);
                if (strPot is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有力量药水了。");
                return ExecuteUseInventoryItem(runId, dungeon, hero, strPot.ItemId, targetItemId: 0, feedback);
            }

            case QuickItemKind.UpgradeScroll:
            {
                var scroll = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.ScrollUpgrade);
                if (scroll is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有升级卷轴了。");
                var defaultTarget = hero.EquippedWeapon?.ItemId ?? hero.EquippedArmor?.ItemId ?? 0;
                if (defaultTarget == 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "没有可升级的武器或护甲。");
                return ExecuteUseInventoryItem(runId, dungeon, hero, scroll.ItemId, defaultTarget, feedback);
            }

            case QuickItemKind.IdentifyScroll:
            {
                var scroll = hero.Belongings.FindFirstInBackpackByDefinition(ItemDefinitionId.ScrollIdentify);
                if (scroll is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包里没有鉴定卷轴了。");
                var defaultTarget = hero.Belongings.EnumerateAllOwned().FirstOrDefault(i => !i.Identified)?.ItemId ?? 0;
                if (defaultTarget == 0)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "当前所有随身物品均已鉴定。");
                return ExecuteUseInventoryItem(runId, dungeon, hero, scroll.ItemId, defaultTarget, feedback);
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
        if (!hero.Belongings.TryEquipFromBackpack(itemId, out var equipped, out var errorZh) || equipped is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, errorZh);

        hero.JustMovedThroughDoor = false;
        var def = equipped.Definition;
        var strReq = EquipmentRules.ComputeStrReq(def, equipped.Level);
        var warning = hero.Strength < strReq ? $"（力量不足 {hero.Strength}/{strReq}，将受到超重惩罚！）" : string.Empty;
        var curseWarning = equipped.Cursed ? " 不好！它带有 _诅咒_，无法直接卸下！" : string.Empty;
        dungeon.AppendLog(runId, $"你装备了 _{equipped.FormatDisplayNameZh()}_。{warning}{curseWarning}");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, equipped.FormatDisplayNameZh()));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.EquipTime, false, null, null);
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
        dungeon.AppendLog(runId, $"你卸下了 _{unequipped.FormatDisplayNameZh()}_。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, 0, unequipped.FormatDisplayNameZh()));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.EquipTime, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteUseInventoryItem(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        int itemId,
        int targetItemId,
        List<DungeonFeedbackEvent> feedback)
    {
        var item = hero.Belongings.FindInBackpack(itemId);
        if (item is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中找不到指定物品。");

        switch (item.DefinitionId)
        {
            case ItemDefinitionId.PotionHealing:
            {
                hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
                hero.Belongings.MarkTypeIdentified(ItemDefinitionId.PotionHealing);
                hero.JustMovedThroughDoor = false;
                var curedCount = BuffRules.CureByHealingPotion(hero.Buffs);
                var healTotal = BuffRules.ComputePotionHealingTotal(hero.MaxHp);
                BuffRules.ApplyHealing(hero.Buffs, healTotal, BuffRules.PotionHealingPercentPerTick, 0);
                var cureNote = curedCount > 0 ? "并清除了流血/中毒状态，" : string.Empty;
                dungeon.AppendLog(runId, $"你喝下一瓶 _治疗药水_，{cureNote}生命开始迅速恢复（总计约 _{healTotal}_ 点）！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, healTotal, "持续治疗"));
                dungeon.TouchMutation(runId);
                return (true, EquipmentRules.PotionDrinkTime, false, null, null);
            }

            case ItemDefinitionId.PotionStrength:
            {
                hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
                hero.Belongings.MarkTypeIdentified(ItemDefinitionId.PotionStrength);
                hero.JustMovedThroughDoor = false;
                hero.Strength++;
                dungeon.AppendLog(runId, $"你饮下 _力量药水_，力量永久提升至 _{hero.Strength}_！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.StrengthIncreased, hero.Cell, hero.Cell, hero.Strength, "力量 +1!"));
                dungeon.TouchMutation(runId);
                return (true, EquipmentRules.PotionDrinkTime, false, null, null);
            }

            case ItemDefinitionId.Ration:
            {
                hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
                hero.JustMovedThroughDoor = false;
                BuffRules.AffectHunger(hero.Hunger, HeroHungerState.RationEnergy, hero.MaxHp);
                dungeon.AppendLog(runId, "你吃下一份 _口粮_（耗时 3 回合），饥饿感大大缓解。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffCleared, hero.Cell, hero.Cell, 0, "饱食恢复"));
                dungeon.TouchMutation(runId);
                return (true, EquipmentRules.FoodEatTime, false, null, null);
            }

            case ItemDefinitionId.ScrollUpgrade:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null || !target.Definition.Upgradable)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择一件可升级的武器或护甲。");

                hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
                hero.Belongings.MarkTypeIdentified(ItemDefinitionId.ScrollUpgrade);
                hero.JustMovedThroughDoor = false;

                var oldStr = EquipmentRules.ComputeStrReq(target.Definition, target.Level);
                var wasCursed = target.Cursed;
                target.Level++;
                target.Cursed = false;
                target.Identified = true;
                var newStr = EquipmentRules.ComputeStrReq(target.Definition, target.Level);
                var strNote = newStr < oldStr ? $"，力量需求降至 _{newStr}_" : string.Empty;
                var curseNote = wasCursed ? "并清除了诅咒" : string.Empty;

                dungeon.AppendLog(runId, $"_升级卷轴_ 强化了 _{target.FormatDisplayNameZh()}_{curseNote}{strNote}！");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemUpgraded, hero.Cell, hero.Cell, target.Level, $"+{target.Level}!"));
                dungeon.TouchMutation(runId);
                return (true, EquipmentRules.ScrollReadTime, false, null, null);
            }

            case ItemDefinitionId.ScrollIdentify:
            {
                var target = hero.Belongings.FindOwnedAnywhere(targetItemId);
                if (target is null)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择一件需要鉴定的物品。");
                if (target.Identified)
                    return (false, 0f, false, RunReasonCodes.InvalidTarget, $"{target.FormatDisplayNameZh()} 已经鉴定过了。");

                hero.Belongings.TryConsumeOneFromBackpack(itemId, out _);
                hero.Belongings.MarkTypeIdentified(ItemDefinitionId.ScrollIdentify);
                hero.JustMovedThroughDoor = false;

                target.Identified = true;
                if (!target.Definition.Upgradable)
                    hero.Belongings.MarkTypeIdentified(target.DefinitionId);

                dungeon.AppendLog(runId, $"_鉴定卷轴_ 揭示了 _{target.FormatDisplayNameZh()}_ 的真实属性。");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemIdentified, hero.Cell, hero.Cell, target.Level, "已鉴定"));
                dungeon.TouchMutation(runId);
                return (true, EquipmentRules.ScrollReadTime, false, null, null);
            }

            default:
                return (false, 0f, false, RunReasonCodes.InvalidTarget, $"{item.FormatDisplayNameZh()} 不能直接使用。");
        }
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteDropItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int itemId,
        int quantity,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!hero.Belongings.TrySplitOrRemoveFromBackpack(itemId, quantity, () => dungeon.AllocateItemId(runId), out var dropped) || dropped is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法丢弃指定数量的物品。");

        hero.JustMovedThroughDoor = false;
        floor.Items.Add(GroundItemState.FromItemInstance(dropped, hero.Cell));
        dungeon.AppendLog(runId, $"你将 _{dropped.FormatDisplayNameZh()}_ 放到了脚下地面。");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.EquipmentChanged, hero.Cell, hero.Cell, dropped.Quantity, $"丢弃 {dropped.FormatDisplayNameZh()}"));
        dungeon.TouchMutation(runId);
        return (true, EquipmentRules.DropTime, false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) ExecuteThrowItem(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        SimulationModel simulation,
        IRandomStream rng,
        int itemId,
        int targetCell,
        List<DungeonFeedbackEvent> feedback)
    {
        if (!floor.Size.ContainsCell(targetCell) || targetCell == hero.Cell)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "请选择英雄周围或视线内的有效投掷目标。");

        var sourceStack = hero.Belongings.FindInBackpack(itemId);
        if (sourceStack is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "背包中未找到指定的投掷物品。");

        var isMissile = sourceStack.Definition.Category == ItemCategory.MissileWeapon;
        var isStackedThrow = sourceStack.Quantity > 1;
        if (!hero.Belongings.TrySplitOrRemoveFromBackpack(itemId, 1, () => dungeon.AllocateItemId(runId), out var thrown) || thrown is null)
            return (false, 0f, false, RunReasonCodes.InvalidTarget, "无法取出投掷物品。");

        var parentStack = isStackedThrow ? sourceStack : null;
        var def = thrown.Definition;
        var occupied = BuildOccupiedMobMask(floor);
        var trace = Ballistica.Cast(floor.Size, floor.Terrain, occupied, hero.Cell, targetCell, BallisticaFlags.Projectile);
        var hitCell = trace.CollisionPos;

        var heroPt = floor.Size.CellToPoint(hero.Cell);
        var hitPt = floor.Size.CellToPoint(hitCell);
        if (hitPt.X < heroPt.X) hero.FacingLeft = true;
        else if (hitPt.X > heroPt.X) hero.FacingLeft = false;

        hero.JustMovedThroughDoor = false;
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ProjectileThrown, hero.Cell, hitCell, 0, def.Id));

        var targetMob = FindAliveMobAt(floor, hitCell);
        if (!isMissile || targetMob is null)
        {
            floor.Items.Add(GroundItemState.FromItemInstance(thrown, hitCell));
            dungeon.AppendLog(runId, $"你将 _{def.NameZh}_ 掷向了远处。");
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
            dungeon.TouchMutation(runId);
            return (true, EquipmentRules.ThrowTime, false, null, null);
        }

        // 命中判定（距离 1 为 0.5x，距离 >= 2 为 1.5x；飞刀远程突袭享受 75% 伤害下限）
        var isAdjacent = IsAdjacent(floor.Size, hero.Cell, targetMob.Cell);
        var effectiveAtk = hero.AttackSkill * EquipmentRules.ComputeMissileAccuracyFactor(def, thrown.Level, hero.Strength, isAdjacent);
        var excessStrMax = EquipmentRules.ComputeMissileExcessStrBonusMax(def, thrown.Level, hero.Strength);
        var canSurprise = EquipmentRules.CanMissileSurpriseAttack(def, thrown.Level, hero.Strength);
        var isSurprise = canSurprise && (targetMob.AiState == MobAiState.Sleeping || !targetMob.SawHeroLastTurn);
        var effectiveMobDef = targetMob.IsEnraged ? (int)(targetMob.DefenseSkill * 1.5f) : targetMob.DefenseSkill;

        var outcome = CombatRules.RollAttack(
            rng,
            effectiveAtk,
            effectiveMobDef,
            EquipmentRules.ComputeMissileMin(def, thrown.Level),
            EquipmentRules.ComputeMissileMax(def, thrown.Level),
            targetMob.DrMax,
            surpriseAttack: isSurprise,
            excessStrBonusMax: excessStrMax,
            surpriseFloorRatio: def.SurpriseDamageFloorRatio);

        if (targetMob.AiState == MobAiState.Sleeping)
        {
            targetMob.AiState = MobAiState.Hunting;
            targetMob.TargetCell = hero.Cell;
        }
        if (targetMob.IsBoss)
            EnsureBossFloorLocked(runId, dungeon, floor, targetMob, feedback);

        if (!outcome.Hit)
        {
            floor.Items.Add(GroundItemState.FromItemInstance(thrown, hitCell));
            dungeon.AppendLog(runId, $"{targetMob.NameZh} 闪开了你投出的 _{def.NameZh}_。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackMiss, hero.Cell, targetMob.Cell, 0, "闪避"));
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
            dungeon.TouchMutation(runId);
            return (true, MathF.Max(0.25f, EquipmentRules.ComputeMissileDelayFactor(def, thrown.Level, hero.Strength)), false, null, null);
        }

        targetMob.Hp = Math.Max(0, targetMob.Hp - outcome.Damage);
        if (outcome.Surprise)
        {
            dungeon.AppendLog(runId, $"_远程突袭！_ 你的 _{def.NameZh}_ 击中 {targetMob.NameZh}，造成 _{outcome.Damage}_ 点伤害。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroSurpriseHit, hero.Cell, targetMob.Cell, outcome.Damage, $"突袭 -{outcome.Damage}!"));
        }
        else
        {
            dungeon.AppendLog(runId, $"你的 _{def.NameZh}_ 击中了 {targetMob.NameZh}，造成 {outcome.Damage} 点伤害。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroAttackHit, hero.Cell, targetMob.Cell, outcome.Damage, $"-{outcome.Damage}"));
        }

        // 原版 MissileWeapon.decrementDurability：从堆叠投出时扣母堆耐久，损毁时重置母堆耐久为 100 且当前掷出物破碎。
        var durPerUse = EquipmentRules.ComputeMissileDurabilityPerUse(def, thrown.Level);
        var survived = true;
        if (durPerUse > 0f)
        {
            if (parentStack is not null)
            {
                if (parentStack.Durability <= durPerUse)
                {
                    thrown.Durability = 0f;
                    parentStack.Durability = EquipmentRules.MaxMissileDurability;
                    survived = false;
                }
                else
                {
                    parentStack.Durability -= durPerUse;
                    thrown.Durability = EquipmentRules.MaxMissileDurability;
                }
            }
            else
            {
                thrown.Durability -= durPerUse;
                if (thrown.Durability <= 0f)
                {
                    thrown.Durability = 0f;
                    survived = false;
                }
            }
        }

        if (!survived)
        {
            dungeon.AppendLog(runId, $"你投出的 _{def.NameZh}_ 因耐久耗尽而碎裂了。");
        }
        else if (def.Sticky && targetMob.IsAlive)
        {
            targetMob.StuckMissiles.Add(thrown);
        }
        else
        {
            floor.Items.Add(GroundItemState.FromItemInstance(thrown, hitCell));
            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, hitCell, rng, feedback);
        }

        if (!targetMob.IsAlive)
        {
            HandleMobDeath(runId, dungeon, floor, hero, targetMob, actors, rng, feedback);
        }
        else if (targetMob.Kind == MobKind.Swarm && targetMob.Hp >= 2)
        {
            TrySplitSwarm(runId, dungeon, floor, targetMob, actors, simulation.Now, rng, feedback);
        }

        dungeon.TouchMutation(runId);
        var delay = EquipmentRules.ComputeMissileDelayFactor(def, thrown.Level, hero.Strength);
        return (true, MathF.Max(0.25f, delay), false, null, null);
    }

    private (bool Accepted, float TimeCost, bool FloorChanged, string? RejectReason, string? RejectMessage) TransitionToDepth(
        RunId runId,
        int targetDepth,
        bool arrivingFromAbove,
        DungeonModel dungeon,
        ActorModel actors,
        SimulationModel simulation,
        RandomModel randomModel,
        List<DungeonFeedbackEvent> feedback)
    {
        if (targetDepth < 1 || targetDepth > 5)
        {
            var msg = dungeon.CurrentFloor.BossDefeated
                ? "下水道章节已征服！监狱区域（第 6 层起）将在 M4 章节开放。"
                : "下水道 5 层更深处的区域将在后续章节解锁！";
            return (false, 0f, false, RunReasonCodes.InvalidTarget, msg);
        }

        if (!dungeon.TryGetFloor(targetDepth, out var targetFloor))
        {
            targetFloor = BuildFloorRuntimeState(runId, targetDepth, simulation.Now, randomModel, dungeon, actors);
            dungeon.StoreFloor(runId, targetFloor);
        }

        var hero = dungeon.Hero!;
        dungeon.SetCurrentDepth(runId, targetDepth);
        hero.Cell = arrivingFromAbove ? targetFloor.EntranceCell : targetFloor.ExitCell;
        hero.JustMovedThroughDoor = false;

        RecomputeHeroFov(targetFloor, hero.Cell);
        RebuildActorScheduleForCurrentFloor(runId, simulation, actors, dungeon);

        dungeon.AppendLog(runId, arrivingFromAbove
            ? $"你顺着楼梯深入了 _下水道第 {targetDepth} 层_。"
            : $"你沿楼梯返回了 _下水道第 {targetDepth} 层_。");
        if (targetDepth == 5 && arrivingFromAbove && !targetFloor.BossDefeated)
            dungeon.AppendLog(runId, "空气中弥漫着刺鼻的淤泥恶臭……下水道之王 _粘咕_ 就潜伏在深处！");
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.FloorChanged, hero.Cell, hero.Cell, targetDepth, $"第 {targetDepth} 层"));
        return (true, 0f, true, null, null);
    }

    private void AdvanceHeroAndPumpMobs(
        RunId runId,
        float heroTimeCost,
        DungeonModel dungeon,
        SimulationModel simulation,
        ActorModel actors,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        var hero = dungeon.Hero!;
        var floor = dungeon.CurrentFloor;

        // 先刷新 Hero 行动后的 FOV，供本轮怪物感知判定使用。
        RecomputeHeroFov(floor, hero.Cell);

        if (!hero.IsAlive)
        {
            simulation.MarkTerminated(runId, SimulationPhase.Stopped);
            return;
        }

        if (actors.TryGetEntry(hero.ActorId, out var heroEntry))
        {
            actors.UpdateTime(runId, hero.ActorId, ActorTimeRules.SpendConstant(heroEntry.Time, heroTimeCost));
        }

        dungeon.IncrementTurn(runId);

        _scheduler.Pump(
            runId,
            simulation,
            actors,
            entry =>
            {
                if (entry.ActorId == hero.ActorId)
                    return SimulationStepDirective.AwaitInput();

                if (!floor.Mobs.TryGetValue(entry.ActorId, out var mob) || !mob.IsAlive)
                {
                    actors.RemoveActor(runId, entry.ActorId);
                    return SimulationStepDirective.Continue();
                }

                var mobCost = RunMobTurn(runId, dungeon, floor, hero, actors, mob, rng, feedback);
                if (mob.IsAlive)
                    actors.UpdateTime(runId, mob.ActorId, ActorTimeRules.SpendConstant(entry.Time, mobCost));

                if (!hero.IsAlive)
                    return SimulationStepDirective.StopRun("hero_died");

                return SimulationStepDirective.Continue();
            },
            stepBudget: 256);

        // 按权威模拟时钟整点（TICK=1f）依次推进英雄与怪物的持续治疗、自然回血、饥饿度与异常状态 Buff。
        PumpBuffsAndHungerUpTo(runId, dungeon, floor, hero, actors, simulation.Now, rng, feedback);
    }

    private void PumpBuffsAndHungerUpTo(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        float simNow,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        // 1. 英雄时间线 Buff、自然回血与饥饿度结算
        while (hero.IsAlive && hero.NextBuffTickTime <= simNow + 0.0005f)
        {
            hero.NextBuffTickTime += 1.0f;

            // 持续治疗 Buff（原版优先级 HERO_PRIO - 1，先于减益与饥饿生效）
            var healingBuff = hero.Buffs.FirstOrDefault(b => b.Kind == BuffKind.Healing);
            if (healingBuff is not null)
            {
                var hRes = BuffRules.TickBuffOneTurn(healingBuff, floor.Depth, onWater: false, rng);
                if (hRes.Healed > 0 && hero.Hp < hero.MaxHp)
                {
                    var applied = Math.Min(hero.MaxHp - hero.Hp, hRes.Healed);
                    hero.Hp += applied;
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, hero.Cell, hero.Cell, applied, $"+{applied} HP"));
                }
                if (hRes.Expired)
                    hero.Buffs.Remove(healingBuff);
            }

            // 自然生命回复（饿晕状态下停止回复）
            var regen = BuffRules.TickNaturalRegenOneTurn(hero.Hunger, hero.Hp, hero.MaxHp);
            if (regen > 0)
                hero.Hp += regen;

            // 饥饿度与饿晕扣血（Boss 封锁楼层期间按原版 LockedFloor 暂停饥饿消耗）
            if (!floor.IsLocked)
            {
                var hungerRes = BuffRules.TickHungerOneTurn(hero.Hunger, hero.MaxHp);
                ApplyHungerTickOutcome(runId, dungeon, hero, hungerRes, feedback);
                if (!hero.IsAlive)
                    break;
            }

            // 流血 / 燃烧 / 中毒 / 苛性淤泥结算（按原版检查踩水熄灭与清洗）
            var onWater = floor.Terrain[hero.Cell] == TerrainType.Water;
            for (var i = hero.Buffs.Count - 1; i >= 0; i--)
            {
                var buff = hero.Buffs[i];
                if (buff.Kind == BuffKind.Healing)
                    continue;

                var bRes = BuffRules.TickBuffOneTurn(buff, floor.Depth, onWater, rng);
                if (bRes.Damage > 0)
                {
                    hero.Hp = Math.Max(0, hero.Hp - bRes.Damage);
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, bRes.Damage, $"{buff.NameZh} -{bRes.Damage}"));
                    if (!hero.IsAlive)
                    {
                        var cause = $"你在下水道第 {dungeon.CurrentDepth} 层因{buff.NameZh}而倒下。";
                        dungeon.MarkGameOver(runId, cause);
                        dungeon.AppendLog(runId, $"_{cause}_");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, hero.Cell, hero.Cell, 0, "阵亡"));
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
                    hero.Buffs.RemoveAt(i);
            }
        }

        // 2. 当前楼层存活怪物的持续状态 Buff 结算
        foreach (var mob in floor.Mobs.Values.OrderBy(m => m.ActorId.Value).ToList())
        {
            if (!mob.IsAlive)
                continue;

            if (mob.Buffs.Count == 0)
            {
                mob.NextBuffTickTime = MathF.Floor(simNow) + 1.0f;
                continue;
            }

            while (mob.IsAlive && mob.Buffs.Count > 0 && mob.NextBuffTickTime <= simNow + 0.0005f)
            {
                mob.NextBuffTickTime += 1.0f;
                var mobOnWater = !mob.Flying && floor.Terrain[mob.Cell] == TerrainType.Water;
                for (var i = mob.Buffs.Count - 1; i >= 0; i--)
                {
                    var buff = mob.Buffs[i];
                    var bRes = BuffRules.TickBuffOneTurn(buff, floor.Depth, mobOnWater, rng);
                    if (bRes.Healed > 0 && mob.Hp < mob.MaxHp)
                        mob.Hp = Math.Min(mob.MaxHp, mob.Hp + bRes.Healed);

                    if (bRes.Damage > 0)
                    {
                        mob.Hp = Math.Max(0, mob.Hp - bRes.Damage);
                        if (floor.Visibility.IsVisible(mob.Cell))
                            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, mob.Cell, mob.Cell, bRes.Damage, $"{buff.NameZh} -{bRes.Damage}"));
                        if (!mob.IsAlive)
                        {
                            HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
                            break;
                        }
                    }

                    if (bRes.Expired)
                        mob.Buffs.RemoveAt(i);
                }
            }
        }

        dungeon.TouchMutation(runId);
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
            dungeon.AppendLog(runId, "你感到有些 _饥饿_，记得适时食用口粮。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 0, "饥饿"));
        }
        if (res.BecameStarving)
        {
            dungeon.AppendLog(runId, "_你快饿晕了！_ 饥饿状态下无法自然恢复生命并会持续扣血。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, hero.Cell, hero.Cell, 0, "饿晕!"));
        }
        if (res.StarvationDamage > 0)
        {
            hero.Hp = Math.Max(0, hero.Hp - res.StarvationDamage);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, hero.Cell, hero.Cell, res.StarvationDamage, $"饥饿 -{res.StarvationDamage}"));
            if (!hero.IsAlive)
            {
                var cause = $"你在下水道第 {dungeon.CurrentDepth} 层因极度饥饿倒下了。";
                dungeon.MarkGameOver(runId, cause);
                dungeon.AppendLog(runId, $"_{cause}_");
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, hero.Cell, hero.Cell, 0, "饿死"));
            }
        }
    }

    private float RunMobTurn(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        ActorModel actors,
        MobState mob,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback)
    {
        // 原版 Goo.act：非飞行状态下站在积水格上每回合回复 1 点生命。
        if (mob.Kind == MobKind.Goo && !mob.Flying && floor.Terrain[mob.Cell] == TerrainType.Water && mob.Hp < mob.MaxHp)
        {
            mob.Hp = Math.Min(mob.MaxHp, mob.Hp + 1);
            if (floor.Visibility.IsVisible(mob.Cell))
                feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobHealed, mob.Cell, mob.Cell, 1, "+1"));
            dungeon.TouchMutation(runId);
        }

        var canSeeHero = floor.Visibility.IsVisible(mob.Cell) && ChebyshevDistance(floor.Size, mob.Cell, hero.Cell) <= 8;

        if (mob.AiState == MobAiState.Sleeping)
        {
            if (canSeeHero && (ChebyshevDistance(floor.Size, mob.Cell, hero.Cell) <= 4 || mob.IsBoss || rng.NextInt(3) == 0))
            {
                mob.AiState = MobAiState.Hunting;
                mob.TargetCell = hero.Cell;
                mob.SawHeroLastTurn = true;
                if (mob.IsBoss)
                    EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);
            }
            return 1.0f;
        }

        if (mob.IsBoss)
            EnsureBossFloorLocked(runId, dungeon, floor, mob, feedback);

        if (canSeeHero)
        {
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
            mob.SawHeroLastTurn = true;
        }
        else
        {
            mob.SawHeroLastTurn = false;
        }

        if (mob.AiState != MobAiState.Hunting && mob.PumpedUp > 0)
            mob.PumpedUp = 0;

        var moveTime = 1.0f / MathF.Max(0.25f, mob.MoveSpeed);

        if (mob.AiState == MobAiState.Hunting)
        {
            if (mob.Kind == MobKind.Goo)
            {
                var canAttack = mob.PumpedUp > 0
                    ? CanGooPumpedAttack(floor, mob.Cell, hero.Cell)
                    : IsAdjacent(floor.Size, mob.Cell, hero.Cell);

                if (canAttack)
                {
                    FaceTowards(floor.Size, mob, hero.Cell);
                    if (mob.PumpedUp == 0)
                    {
                        if (rng.NextInt(mob.IsEnraged ? 2 : 5) == 0)
                        {
                            mob.PumpedUp = 1;
                            dungeon.AppendLog(runId, "_粘咕开始剧烈膨胀蓄力！_ 快离开它的 2 格范围或躲到石柱后打断视线！");
                            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossPumpUp, mob.Cell, mob.Cell, 1, "蓄力!!!"));
                            dungeon.TouchMutation(runId);
                            return 1.0f;
                        }

                        ResolveMobAttack(runId, dungeon, hero, mob, rng, feedback, isPumpedSlam: false);
                        return 1.0f;
                    }

                    if (mob.PumpedUp == 1)
                    {
                        mob.PumpedUp = 2;
                        dungeon.AppendLog(runId, "_粘咕蓄力已达顶点（2/2）！_ 立刻撤出 2 格或绕柱阻挡视线！");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BossPumpUp, mob.Cell, mob.Cell, 2, "即将爆发!!!"));
                        dungeon.TouchMutation(runId);
                        return 1.0f;
                    }

                    ResolveMobAttack(runId, dungeon, hero, mob, rng, feedback, isPumpedSlam: true);
                    return 1.0f;
                }

                if (mob.PumpedUp > 0)
                {
                    mob.PumpedUp = 0;
                    dungeon.AppendLog(runId, "你脱离了 _粘咕_ 的蓄力猛击范围，蓄力被打断了！");
                    dungeon.TouchMutation(runId);
                }
            }
            else if (IsAdjacent(floor.Size, mob.Cell, hero.Cell))
            {
                FaceTowards(floor.Size, mob, hero.Cell);
                ResolveMobAttack(runId, dungeon, hero, mob, rng, feedback, isPumpedSlam: false);
                return 1.0f;
            }

            if (mob.TargetCell >= 0 && mob.TargetCell != mob.Cell)
            {
                var passable = BuildMobPassableMask(floor, hero.Cell, mob.Cell, mob.TargetCell, mob.Flying);
                var nextCell = _pathfinder.GetStep(floor.Size, mob.Cell, mob.TargetCell, passable);
                if (nextCell is { } step && step != hero.Cell && FindAliveMobAt(floor, step) is null)
                {
                    FaceTowards(floor.Size, mob, step);
                    mob.Cell = step;
                    if (floor.Terrain[step] == TerrainType.Door)
                    {
                        floor.Terrain[step] = TerrainType.OpenDoor;
                        if (floor.Visibility.IsVisible(step))
                            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.DoorOpened, step, step));
                    }
                    if (!mob.Flying)
                        TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, step, rng, feedback);
                    dungeon.TouchMutation(runId);
                    return moveTime;
                }
            }

            if (!canSeeHero)
            {
                mob.AiState = MobAiState.Wandering;
                mob.TargetCell = -1;
            }
        }

        // Wandering：若被警报陷阱吸引至目标点，沿最短路靠近；否则小概率随机走 1 格
        if (mob.AiState == MobAiState.Wandering)
        {
            if (mob.TargetCell >= 0 && mob.TargetCell != mob.Cell)
            {
                var passable = BuildMobPassableMask(floor, hero.Cell, mob.Cell, mob.TargetCell, mob.Flying);
                var nextCell = _pathfinder.GetStep(floor.Size, mob.Cell, mob.TargetCell, passable);
                if (nextCell is { } step && step != hero.Cell && FindAliveMobAt(floor, step) is null)
                {
                    FaceTowards(floor.Size, mob, step);
                    mob.Cell = step;
                    if (floor.Terrain[step] == TerrainType.Door)
                        floor.Terrain[step] = TerrainType.OpenDoor;
                    if (mob.Cell == mob.TargetCell)
                        mob.TargetCell = -1;
                    if (!mob.Flying)
                        TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, step, rng, feedback);
                    dungeon.TouchMutation(runId);
                    return moveTime;
                }
                mob.TargetCell = -1;
            }
            else if (rng.NextInt(2) == 0)
            {
                var pt = floor.Size.CellToPoint(mob.Cell);
                var dx = rng.NextInt(-1, 2);
                var dy = rng.NextInt(-1, 2);
                if ((dx != 0 || dy != 0) && floor.Size.ContainsPoint(pt.X + dx, pt.Y + dy))
                {
                    var next = floor.Size.PointToCell(pt.X + dx, pt.Y + dy);
                    var nextFlags = TerrainRules.GetBaseFlags(floor.Terrain[next]);
                    var stepAllowed = (nextFlags & TerrainFlags.Passable) != 0
                                      || (mob.Flying && (nextFlags & TerrainFlags.Avoid) != 0);
                    if (next != hero.Cell && FindAliveMobAt(floor, next) is null && stepAllowed)
                    {
                        FaceTowards(floor.Size, mob, next);
                        mob.Cell = next;
                        if (floor.Terrain[next] == TerrainType.Door)
                            floor.Terrain[next] = TerrainType.OpenDoor;
                        if (!mob.Flying)
                            TryTriggerTrapAtCell(runId, dungeon, floor, hero, actors, next, rng, feedback);
                        dungeon.TouchMutation(runId);
                        return moveTime;
                    }
                }
            }
        }

        return 1.0f;
    }

    private void ResolveMobAttack(
        RunId runId,
        DungeonModel dungeon,
        HeroState hero,
        MobState mob,
        IRandomStream rng,
        List<DungeonFeedbackEvent> feedback,
        bool isPumpedSlam = false)
    {
        var armor = hero.EquippedArmor;
        var armorDef = armor?.Definition;
        var armorLvl = armor?.Level ?? 0;
        var weaponDef = hero.EquippedWeapon?.Definition;
        var weaponLvl = hero.EquippedWeapon?.Level ?? 0;
        var weaponEnc = EquipmentRules.ComputeWeaponEncumbrance(weaponDef, weaponLvl, hero.Strength);
        var weaponDefBonus = weaponDef is not null && weaponDef.DefenseBonus > 0
            ? Math.Max(0, weaponDef.DefenseBonus - 2 * weaponEnc)
            : 0;

        var effectiveHeroDef = hero.DefenseSkill * EquipmentRules.ComputeArmorEvasionMultiplier(armorDef, armorLvl, hero.Strength);
        var armorDrPenalty = EquipmentRules.ComputeArmorDrPenalty(armorDef, armorLvl, hero.Strength);

        var mobAtkSkill = mob.Kind == MobKind.Goo
            ? (mob.IsEnraged ? 15 : 10) * (isPumpedSlam ? 2 : 1)
            : mob.AttackSkill;
        var dmgMin = mob.Kind == MobKind.Goo ? 1 : mob.DamageMin;
        var dmgMax = mob.Kind == MobKind.Goo ? (mob.IsEnraged ? 12 : 8) : mob.DamageMax;
        if (isPumpedSlam)
        {
            dmgMin *= 3;
            dmgMax *= 3;
            mob.PumpedUp = 0;
        }

        var outcome = CombatRules.RollAttack(
            rng,
            mobAtkSkill,
            effectiveHeroDef,
            dmgMin,
            dmgMax,
            hero.ArmorDrMax,
            surpriseAttack: false,
            defenseDrMin: hero.ArmorDrMin,
            defenseDrPenalty: armorDrPenalty,
            weaponDefenseBonus: weaponDefBonus);

        if (!outcome.Hit)
        {
            dungeon.AppendLog(runId, isPumpedSlam
                ? $"你惊险闪避了 _{mob.NameZh}_ 的蓄力猛击！"
                : $"你闪避了 {mob.NameZh} 的攻击。");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobAttackMiss, mob.Cell, hero.Cell, 0, "闪避"));
            return;
        }

        hero.Hp = Math.Max(0, hero.Hp - outcome.Damage);
        dungeon.AppendLog(runId, isPumpedSlam
            ? $"_{mob.NameZh}释放蓄力猛击！_ 对你造成了 _{outcome.Damage}_ 点巨额伤害！"
            : $"{mob.NameZh} 攻击了你，造成 _{outcome.Damage}_ 点伤害。");
        feedback.Add(new DungeonFeedbackEvent(
            DungeonFeedbackKind.MobAttackHit,
            mob.Cell,
            hero.Cell,
            outcome.Damage,
            isPumpedSlam ? $"猛击 -{outcome.Damage}!" : $"-{outcome.Damage}"));

        // 原版 Goo.attackProc：命中时 1/3 概率附加 20 回合苛性淤泥（踩水洗净）。
        if (mob.Kind == MobKind.Goo && hero.IsAlive && rng.NextInt(3) == 0)
        {
            BuffRules.ApplyOoze(hero.Buffs);
            dungeon.AppendLog(runId, "_粘咕将苛性淤泥溅到了你身上！_ 快踩入积水中洗净！");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffApplied, mob.Cell, hero.Cell, 0, "淤泥!"));
        }

        if (!hero.IsAlive)
        {
            var cause = $"你在下水道第 {dungeon.CurrentDepth} 层被 {mob.NameZh} 击败了。";
            dungeon.MarkGameOver(runId, cause);
            dungeon.AppendLog(runId, $"_{cause}_");
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroDied, mob.Cell, hero.Cell, 0, "阵亡"));
        }

        dungeon.TouchMutation(runId);
    }

    private void TryPickupAtCell(
        RunId runId,
        DungeonModel dungeon,
        FloorRuntimeState floor,
        HeroState hero,
        int cell,
        List<DungeonFeedbackEvent> feedback)
    {
        for (var i = floor.Items.Count - 1; i >= 0; i--)
        {
            var item = floor.Items[i];
            if (item.Cell != cell)
                continue;

            switch (item.DefinitionId)
            {
                case ItemDefinitionId.Gold:
                    hero.Gold += item.Quantity;
                    dungeon.AppendLog(runId, $"拾取了 _{item.Quantity}_ 枚金币。");
                    feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, item.Quantity, $"+{item.Quantity}G"));
                    floor.Items.RemoveAt(i);
                    break;
                case ItemDefinitionId.Dewdrop:
                    if (hero.DewCharges < hero.MaxDewCharges)
                    {
                        hero.DewCharges = Math.Min(hero.MaxDewCharges, hero.DewCharges + item.Quantity);
                        dungeon.AppendLog(runId, "拾取了 _露珠_（水袋充能 +1）。");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, item.Quantity, "露珠"));
                        floor.Items.RemoveAt(i);
                    }
                    else if (hero.Hp < hero.MaxHp)
                    {
                        var dewHeal = Math.Max(1, (int)MathF.Round(hero.MaxHp * 0.05f * item.Quantity));
                        hero.Hp = Math.Min(hero.MaxHp, hero.Hp + dewHeal);
                        dungeon.AppendLog(runId, $"水袋已满，你直接饮下露珠回复 _{dewHeal}_ 点生命。");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.HeroHealed, cell, cell, dewHeal, $"+{dewHeal} HP"));
                        floor.Items.RemoveAt(i);
                    }
                    break;
                default:
                {
                    var instance = item.ToItemInstance();
                    if (hero.Belongings.TryCollect(instance))
                    {
                        var label = instance.FormatDisplayNameZh(hero.Belongings.IsTypeIdentified(instance.DefinitionId));
                        dungeon.AppendLog(runId, $"拾取了 _{label}_。");
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.ItemPickedUp, cell, cell, instance.Quantity, label));
                        floor.Items.RemoveAt(i);
                    }
                    else
                    {
                        var label = instance.FormatDisplayNameZh(hero.Belongings.IsTypeIdentified(instance.DefinitionId));
                        dungeon.AppendLog(runId, $"背包已满（{HeroBelongingsState.BackpackCapacity}/{HeroBelongingsState.BackpackCapacity}），无法拾取 _{label}_。");
                    }
                    break;
                }
            }
        }
    }

    private FloorRuntimeState BuildFloorRuntimeState(
        RunId runId,
        int depth,
        float simNow,
        RandomModel randomModel,
        DungeonModel dungeon,
        ActorModel actors)
    {
        var rootSeed = randomModel.RootSeed
                       ?? throw new InvalidOperationException("RandomModel does not have an active RootSeed.");
        var data = SewerFloorGenerator.Generate(rootSeed, depth);
        var state = new FloorRuntimeState
        {
            FloorId = FloorId.Create(depth, branch: 0),
            Depth = depth,
            FloorSeed = data.FloorSeed,
            Size = data.Size,
            Terrain = [.. data.Terrain],
            TileVariance = [.. data.TileVariance],
            EntranceCell = data.EntranceCell,
            ExitCell = data.ExitCell,
            Visibility = new FloorVisibilityState(data.Size),
            IsBossFloor = data.IsBossFloor
        };

        if (!data.Traps.IsDefaultOrEmpty)
        {
            foreach (var trapSpec in data.Traps)
            {
                state.Traps[trapSpec.Cell] = new TrapRuntimeState
                {
                    Cell = trapSpec.Cell,
                    Kind = trapSpec.Kind,
                    Visible = trapSpec.Visible,
                    Active = true
                };
            }
        }

        var initialBuffTick = MathF.Floor(simNow) + 1.0f;
        foreach (var mobSpec in data.MobSpawns)
        {
            var actorId = actors.AllocateActorId(runId);
            var mob = MobState.Create(actorId, mobSpec.Kind, mobSpec.Cell);
            mob.NextBuffTickTime = initialBuffTick;
            state.Mobs[actorId] = mob;
        }

        foreach (var itemSpec in data.GroundItems)
        {
            state.Items.Add(new GroundItemState
            {
                ItemId = dungeon.HasActiveDungeon ? dungeon.AllocateItemId(runId) : state.Items.Count + 1,
                Kind = itemSpec.Kind,
                DefinitionId = itemSpec.ResolvedDefinitionId,
                Quantity = itemSpec.Quantity,
                Level = itemSpec.Level,
                Identified = itemSpec.Identified,
                Cursed = itemSpec.Cursed,
                Cell = itemSpec.Cell
            });
        }

        return state;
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
            actors.RegisterActor(runId, mob.ActorId, now, delay: 1.0f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
        }

        simulation.SetClockAndActor(runId, now, hero.ActorId, SimulationPhase.AwaitingInput);
    }

    private static void RecomputeHeroFov(FloorRuntimeState floor, int heroCell)
    {
        var flags = TerrainRules.BuildFlagMap(floor.Terrain);
        var losBlocking = TerrainRules.BuildLosBlockingMask(flags);
        var visible = ShadowCaster.CastShadow(floor.Size, heroCell, losBlocking, CombatRules.DefaultHeroViewDistance);
        floor.Visibility.ApplyCurrentFov(visible.AsSpan());
    }

    private static bool[] BuildHeroPassableMask(FloorRuntimeState floor, int targetCell)
    {
        var flags = TerrainRules.BuildFlagMap(floor.Terrain);
        var mask = TerrainRules.BuildPassableMask(flags);
        // 仅允许沿已探索或当前可见格自动寻路，防止点击未探索黑雾泄露未知房间路径。
        for (var i = 0; i < mask.Length; i++)
        {
            if (i != targetCell && !floor.Visibility.IsVisible(i) && !floor.Visibility.IsVisited(i))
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
        var flags = TerrainRules.BuildFlagMap(floor.Terrain);
        var mask = TerrainRules.BuildPassableMask(flags, allowAvoid: flying);
        foreach (var mob in floor.Mobs.Values)
        {
            if (mob.IsAlive && mob.Cell != selfCell && mob.Cell != targetCell)
                mask[mob.Cell] = false;
        }
        mask[heroCell] = true;
        return mask;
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

    private RunSessionSystem RequireSession() =>
        this.GetSystem<RunSessionSystem>()
        ?? throw new InvalidOperationException("RunSessionSystem is not registered in the active architecture.");

    private T RequireModel<T>() where T : class, GFramework.Core.Abstractions.Model.IModel =>
        this.GetModel<T>()
        ?? throw new InvalidOperationException($"{typeof(T).Name} is not registered in the active architecture.");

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
