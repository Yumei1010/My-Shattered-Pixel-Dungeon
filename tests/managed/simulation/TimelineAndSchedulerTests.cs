using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;

namespace MyShatteredPixelDungeon.Tests.simulation;

public sealed class TimelineAndSchedulerTests
{
    [Fact]
    public void TURN01And02_TimelineOrdersByTimeAscPriorityDescAndStableRegistrationOrderAsc()
    {
        var hero = ActorId.Create(1);
        var blob = ActorId.Create(2);
        var mobEarly = ActorId.Create(3);
        var mobLate = ActorId.Create(4);
        var buff = ActorId.Create(5);
        var inactive = ActorId.Create(6);

        var entries = new[]
        {
            new ActorScheduleEntry(inactive, 0f, ActorPriorities.Vfx, 1, Active: false),
            new ActorScheduleEntry(buff, 2f, ActorPriorities.Buff, 2, Active: true),
            new ActorScheduleEntry(mobLate, 2f, ActorPriorities.Mob, 10, Active: true),
            new ActorScheduleEntry(mobEarly, 2f, ActorPriorities.Mob, 4, Active: true),
            new ActorScheduleEntry(blob, 2f, ActorPriorities.Blob, 5, Active: true),
            new ActorScheduleEntry(hero, 2f, ActorPriorities.Hero, 99, Active: true)
        };

        // 相同时间 t=2：Hero(0) > Blob(-10) > Mob(-20, reg=4) > Mob(-20, reg=10) > Buff(-30)。
        Assert.Equal(hero, TimelineRules.SelectNext(entries));
        Assert.Equal(blob, TimelineRules.SelectNext(entries.Where(e => e.ActorId != hero)));
        Assert.Equal(mobEarly, TimelineRules.SelectNext(entries.Where(e => e.ActorId != hero && e.ActorId != blob)));
        Assert.Equal(mobLate, TimelineRules.SelectNext(entries.Where(e => e.ActorId == mobLate || e.ActorId == buff)));
        Assert.Null(TimelineRules.SelectNext([new ActorScheduleEntry(inactive, 0f, 0, 1, Active: false)]));
    }

    [Fact]
    public void TURN03_ActorTimeRulesMatchUpstreamSnapPostponeNegativeShiftAndRejectNonFinite()
    {
        // 原版条件：abs(time % 1f) < 0.001f 才贴近整点，2.9995f 不自动进 3。
        Assert.Equal(3f, ActorTimeRules.SpendConstant(2f, 1.0004f));
        Assert.Equal(2.9995f, ActorTimeRules.SpendConstant(2f, 0.9995f));
        Assert.Equal(2.5f, ActorTimeRules.SpendConstant(3.5f, -1f)); // 允许内部负向平移/退款。

        // Postpone 仅在当前时间早于 now + delay 时推进。
        Assert.Equal(5f, ActorTimeRules.Postpone(3f, now: 2f, delay: 3.0002f));
        Assert.Equal(8f, ActorTimeRules.Postpone(8f, now: 2f, delay: 3f));

        Assert.Equal(4f, ActorTimeRules.SpendToWhole(3.1f));
        Assert.Equal(1.5f, ActorTimeRules.Cooldown(4.5f, 3f));

        Assert.Throws<ArgumentOutOfRangeException>(() => ActorTimeRules.SpendConstant(float.NaN, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActorTimeRules.SpendConstant(1f, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => ActorTimeRules.Postpone(1f, float.NegativeInfinity, 1f));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public void TURN04To09_SchedulerHandlesWaitInputWaitPresentationMidMutationFixTimeGuardAndBudgetInvariance(int budget)
    {
        var runId = RunId.NewId();
        var sim = new SimulationModel();
        var actors = new ActorModel();
        sim.ResetForNewRun(runId);
        actors.ResetForNewRun(runId);

        var hero = actors.AllocateActorId(runId);
        var mob1 = actors.AllocateActorId(runId);
        var mob2 = actors.AllocateActorId(runId);

        actors.RegisterActor(runId, hero, 0f, 0f, ActorPriorities.Hero, sim.AllocateRegistrationOrder(runId));
        actors.RegisterActor(runId, mob1, 0f, 0f, ActorPriorities.Mob, sim.AllocateRegistrationOrder(runId));
        actors.RegisterActor(runId, mob2, 0f, 1f, ActorPriorities.Mob, sim.AllocateRegistrationOrder(runId));

        // 重复注册与恢复碰撞必须拒绝。
        Assert.Throws<InvalidOperationException>(() =>
            actors.RegisterActor(runId, hero, 0f, 0f, ActorPriorities.Hero, sim.AllocateRegistrationOrder(runId)));

        var scheduler = new SimulationScheduler();
        var heroHasInput = false;
        var executedTrace = new List<(ActorId Actor, float Time)>();

        // 1. 英雄无输入时立即暂停在 AwaitingInput，不忙转。
        var waitInputOutcome = scheduler.Pump(runId, sim, actors, entry =>
        {
            executedTrace.Add((entry.ActorId, entry.Time));
            if (entry.ActorId == hero && !heroHasInput)
                return SimulationStepDirective.AwaitInput();
            return SimulationStepDirective.Continue();
        }, stepBudget: budget);
        Assert.Equal(SimulationPumpStatus.AwaitingInput, waitInputOutcome.Status);
        Assert.Equal(SimulationPhase.AwaitingInput, sim.Phase);
        Assert.Equal(1, waitInputOutcome.ExecutedSteps);

        // 2. 英雄提供输入并触发一个需要表现完成的动作（AwaitingPresentation）。
        heroHasInput = true;
        ActionId? pendingHeroAction = null;
        var waitPresentationOutcome = scheduler.Pump(runId, sim, actors, entry =>
        {
            if (entry.ActorId == hero)
            {
                actors.UpdateTime(runId, hero, ActorTimeRules.SpendConstant(entry.Time, 1f));
                pendingHeroAction = sim.AllocateAction(runId);
                return SimulationStepDirective.AwaitPresentation(pendingHeroAction.Value);
            }
            return SimulationStepDirective.Continue();
        }, stepBudget: budget);
        Assert.Equal(SimulationPumpStatus.AwaitingPresentation, waitPresentationOutcome.Status);
        Assert.Equal(pendingHeroAction, waitPresentationOutcome.PendingActionId);

        // 在表现未完成前再次 Pump，不会越过闸门执行其他 Actor。
        var stillBlocked = scheduler.Pump(runId, sim, actors, _ => throw new InvalidOperationException("Must not execute while awaiting presentation."));
        Assert.Equal(SimulationPumpStatus.AwaitingPresentation, stillBlocked.Status);
        Assert.Equal(0, stillBlocked.ExecutedSteps);

        // 表现完成一次后解锁；重复完成抛异常去重。
        sim.CompleteAction(runId, pendingHeroAction!.Value);
        Assert.Throws<InvalidOperationException>(() => sim.CompleteAction(runId, pendingHeroAction.Value));

        // 3. 运行中移除 mob2 并测试不同步数预算（budget=1 vs budget=20）产出完全一致序列（TURN-05 / TURN-09）。
        Assert.Equal(RunDeterministicScenario(stepBudget: 256), RunDeterministicScenario(budget));

        // 4. fixTime 与 ClearForFloor 不重置 NextActorIdValue（TURN-07）。
        var nextIdBeforeClear = actors.NextActorIdValue;
        actors.UpdateTime(runId, hero, 12.25f);
        actors.UpdateTime(runId, mob1, 13.5f);
        actors.UpdateTime(runId, mob2, 14.0f);
        var dec = actors.ApplyFixTime(runId);
        Assert.Equal(12f, dec);
        sim.ApplyFixTime(runId, dec);
        Assert.True(actors.TryGetEntry(hero, out var heroAfterFix));
        Assert.Equal(0.25f, heroAfterFix.Time);

        actors.ClearForFloor(runId);
        Assert.Equal(0, actors.Count);
        Assert.Equal(nextIdBeforeClear, actors.NextActorIdValue);

        // 5. 合法零代价序列允许执行，无限零代价循环触发无进展保护转入 Faulted（TURN-08）。
        var zeroRun = RunId.NewId();
        var zeroSim = new SimulationModel();
        var zeroActors = new ActorModel();
        zeroSim.ResetForNewRun(zeroRun);
        zeroActors.ResetForNewRun(zeroRun);
        var looper = zeroActors.AllocateActorId(zeroRun);
        zeroActors.RegisterActor(zeroRun, looper, 0f, 0f, ActorPriorities.Buff, zeroSim.AllocateRegistrationOrder(zeroRun));

        var guardOutcome = scheduler.Pump(zeroRun, zeroSim, zeroActors, _ => SimulationStepDirective.Continue(), stepBudget: 50, maxZeroTimeSteps: 5);
        Assert.Equal(SimulationPumpStatus.Faulted, guardOutcome.Status);
        Assert.Equal(SimulationPhase.Faulted, zeroSim.Phase);
        Assert.Contains("no_progress_guard_exceeded", guardOutcome.DiagnosticReason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(20)]
    public void Turn08_ZeroTimeGuardSpansSlicesAndResetsAtInput(int budget)
    {
        var id = RunId.NewId();
        var sim = new SimulationModel();
        var actors = new ActorModel();
        sim.ResetForNewRun(id);
        actors.ResetForNewRun(id);
        var hero = actors.AllocateActorId(id);
        actors.RegisterActor(id, hero, 0, 0, ActorPriorities.Hero, sim.AllocateRegistrationOrder(id));
        var scheduler = new SimulationScheduler();
        var calls = 0;
        for (var i = 0; i < 10; i++)
        {
            var result = scheduler.Pump(id, sim, actors, _ => ++calls == 4
                ? SimulationStepDirective.AwaitInput()
                : SimulationStepDirective.Continue(), budget, maxZeroTimeSteps: 5);
            if (result.Status == SimulationPumpStatus.CompletedBudget) continue;
            if (result.Status == SimulationPumpStatus.AwaitingInput)
            {
                Assert.Equal(4, calls);
                continue;
            }
            Assert.Equal(SimulationPumpStatus.Faulted, result.Status);
            Assert.Equal("no_progress_guard_exceeded:5", result.DiagnosticReason);
            Assert.Equal(9, calls);
            return;
        }
        Assert.Fail("Zero-time loop escaped the guard.");
    }

    private static List<string> RunDeterministicScenario(int stepBudget)
    {
        var runId = RunId.NewId();
        var sim = new SimulationModel();
        var actors = new ActorModel();
        sim.ResetForNewRun(runId);
        actors.ResetForNewRun(runId);

        var hero = actors.AllocateActorId(runId);
        var ratA = actors.AllocateActorId(runId);
        var ratB = actors.AllocateActorId(runId);

        actors.RegisterActor(runId, hero, 0f, 0f, ActorPriorities.Hero, sim.AllocateRegistrationOrder(runId));
        actors.RegisterActor(runId, ratA, 0f, 0f, ActorPriorities.Mob, sim.AllocateRegistrationOrder(runId));
        actors.RegisterActor(runId, ratB, 0f, 0f, ActorPriorities.Mob, sim.AllocateRegistrationOrder(runId));

        var scheduler = new SimulationScheduler();
        var trace = new List<string>();
        var totalTurns = 0;

        while (true)
        {
            var outcome = scheduler.Pump(runId, sim, actors, entry =>
            {
                trace.Add($"{entry.ActorId.Value}@{entry.Time:0.00}");
                totalTurns++;
                if (totalTurns == 2)
                {
                    // 行动中移除 ratB：后续不得再被调度。
                    actors.RemoveActor(runId, ratB);
                }

                actors.UpdateTime(runId, entry.ActorId, ActorTimeRules.SpendConstant(entry.Time, 1f));
                return totalTurns >= 8
                    ? SimulationStepDirective.StopRun("scenario_done")
                    : SimulationStepDirective.Continue();
            }, stepBudget: stepBudget);

            if (outcome.Status == SimulationPumpStatus.Stopped)
                break;

            Assert.Equal(SimulationPumpStatus.CompletedBudget, outcome.Status);
        }

        return trace;
    }
}
