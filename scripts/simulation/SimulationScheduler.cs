using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.simulation;

public enum SimulationDirectiveKind
{
    Continue = 0,
    AwaitInput = 1,
    AwaitPresentation = 2,
    StopRun = 3
}

public readonly record struct SimulationStepDirective(
    SimulationDirectiveKind Kind,
    ActionId? ActionId = null,
    string? StopReasonCode = null)
{
    public static SimulationStepDirective Continue() => new(SimulationDirectiveKind.Continue);
    public static SimulationStepDirective AwaitInput() => new(SimulationDirectiveKind.AwaitInput);
    public static SimulationStepDirective AwaitPresentation(ActionId actionId)
    {
        if (!actionId.IsValid)
            throw new ArgumentException("A valid ActionId is required when awaiting presentation.", nameof(actionId));
        return new(SimulationDirectiveKind.AwaitPresentation, actionId);
    }

    public static SimulationStepDirective StopRun(string reasonCode)
    {
        if (string.IsNullOrWhiteSpace(reasonCode))
            throw new ArgumentException("A non-empty stop reason code is required.", nameof(reasonCode));
        return new(SimulationDirectiveKind.StopRun, StopReasonCode: reasonCode);
    }
}

public enum SimulationPumpStatus
{
    CompletedBudget = 0,
    AwaitingInput = 1,
    AwaitingPresentation = 2,
    Idle = 3,
    Stopped = 4,
    Faulted = 5
}

public sealed record SimulationPumpOutcome(
    SimulationPumpStatus Status,
    int ExecutedSteps,
    ActorId? LastActorId,
    ActionId? PendingActionId,
    string? DiagnosticReason = null);

/// <summary>
/// 与帧率解耦的纯逻辑时间线泵：由明确步数预算驱动，支持等待输入、等待表现、零代价动作保护与运行中增删 Actor。
/// </summary>
public sealed class SimulationScheduler
{
    public const int DefaultMaxZeroTimeSteps = 256;

    public SimulationPumpOutcome Pump(
        RunId runId,
        SimulationModel simulation,
        ActorModel actors,
        Func<ActorScheduleEntry, SimulationStepDirective> actCallback,
        int stepBudget = 64,
        int maxZeroTimeSteps = DefaultMaxZeroTimeSteps)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(actors);
        ArgumentNullException.ThrowIfNull(actCallback);

        if (!runId.IsValid)
            throw new ArgumentException("A valid RunId is required.", nameof(runId));
        if (stepBudget <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepBudget), stepBudget, "Step budget must be positive.");
        if (maxZeroTimeSteps <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxZeroTimeSteps), maxZeroTimeSteps, "MaxZeroTimeSteps must be positive.");

        if (simulation.BoundRunId != runId)
            throw new InvalidOperationException($"SimulationModel is not bound to RunId '{runId}'.");

        if (simulation.Phase == SimulationPhase.Faulted)
        {
            return new SimulationPumpOutcome(
                SimulationPumpStatus.Faulted,
                0,
                simulation.CurrentActorId,
                simulation.PendingActionId,
                "simulation_faulted");
        }

        if (simulation.PendingActionId is { } alreadyPending)
        {
            simulation.SetPhase(runId, SimulationPhase.AwaitingPresentation);
            return new SimulationPumpOutcome(
                SimulationPumpStatus.AwaitingPresentation,
                0,
                simulation.CurrentActorId,
                alreadyPending);
        }

        var executedSteps = 0;
        var zeroTimeStreak = simulation.ZeroTimeStreak;
        simulation.SetZeroTimeStreak(0);
        var lastClock = simulation.Now;
        ActorId? lastActorId = simulation.CurrentActorId;

        while (executedSteps < stepBudget)
        {
            var nextActorId = TimelineRules.SelectNext(actors.CaptureEntries());
            if (nextActorId is not { } actorId || !actors.TryGetEntry(actorId, out var entry) || !entry.Active)
            {
                simulation.SetClockAndActor(runId, simulation.Now, null, SimulationPhase.Stopped);
                return new SimulationPumpOutcome(SimulationPumpStatus.Idle, executedSteps, lastActorId, null);
            }

            if (entry.Time > lastClock)
            {
                zeroTimeStreak = 0;
                lastClock = entry.Time;
            }

            simulation.SetClockAndActor(runId, entry.Time, actorId, SimulationPhase.Running);
            lastActorId = actorId;

            var directive = actCallback(entry);
            executedSteps++;

            switch (directive.Kind)
            {
                case SimulationDirectiveKind.AwaitInput:
                    simulation.SetPhase(runId, SimulationPhase.AwaitingInput);
                    return new SimulationPumpOutcome(SimulationPumpStatus.AwaitingInput, executedSteps, actorId, null);

                case SimulationDirectiveKind.AwaitPresentation:
                    var actionId = directive.ActionId!.Value;
                    if (simulation.PendingActionId != actionId)
                    {
                        simulation.MarkTerminated(runId, SimulationPhase.Faulted);
                        return new SimulationPumpOutcome(
                            SimulationPumpStatus.Faulted,
                            executedSteps,
                            actorId,
                            null,
                            $"pending_action_mismatch:{actionId}");
                    }

                    simulation.SetPhase(runId, SimulationPhase.AwaitingPresentation);
                    return new SimulationPumpOutcome(SimulationPumpStatus.AwaitingPresentation, executedSteps, actorId, actionId);

                case SimulationDirectiveKind.StopRun:
                    simulation.MarkTerminated(runId, SimulationPhase.Stopped);
                    return new SimulationPumpOutcome(
                        SimulationPumpStatus.Stopped,
                        executedSteps,
                        actorId,
                        null,
                        directive.StopReasonCode);

                case SimulationDirectiveKind.Continue:
                    // 若当前 Actor 仍在队列且未推进时间，累计无进展保护计数；允许合法零代价序列但防止无限死循环。
                    var progressed = !actors.TryGetEntry(actorId, out var afterEntry)
                                     || !afterEntry.Active
                                     || afterEntry.Time > entry.Time;
                    if (progressed)
                    {
                        zeroTimeStreak = 0;
                    }
                    else
                    {
                        zeroTimeStreak++;
                        if (zeroTimeStreak >= maxZeroTimeSteps)
                        {
                            simulation.MarkTerminated(runId, SimulationPhase.Faulted);
                            return new SimulationPumpOutcome(
                                SimulationPumpStatus.Faulted,
                                executedSteps,
                                actorId,
                                null,
                                $"no_progress_guard_exceeded:{maxZeroTimeSteps}");
                        }
                    }
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(directive), directive.Kind, "Unknown SimulationDirectiveKind.");
            }
        }

        simulation.SetZeroTimeStreak(zeroTimeStreak);
        return new SimulationPumpOutcome(
            SimulationPumpStatus.CompletedBudget,
            executedSteps,
            lastActorId,
            simulation.PendingActionId);
    }
}
