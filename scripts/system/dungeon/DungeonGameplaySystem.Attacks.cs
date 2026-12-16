using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 表现方只解除等待。命中、耗时与后续调度始终由持有本次根操作的执行者完成。
    public sealed class AttackCue(RunId runId, ActionId actionId, ActorId attacker, ActorId target, int from, int to)
    {
        private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public RunId RunId { get; } = runId;
        public ActionId ActionId { get; } = actionId;
        public ActorId Attacker { get; } = attacker;
        public ActorId Target { get; } = target;
        public int From { get; } = from;
        public int To { get; } = to;
        internal Task Completion => _completed.Task;

        public bool TryComplete(RunId run, ActionId action) =>
            run == RunId && action == ActionId && _completed.TrySetResult();
    }

    private sealed class AttackGate(RunId run, SimulationModel simulation, Action<AttackCue>? present,
        CancellationToken cancellation)
    {
        private AttackCue? _cue;
        private Func<bool>? _hit;
        public Action? AfterHit { private get; set; }
        public bool Pending => _cue is not null;

        public void Begin(ActorId attacker, ActorId target, int from, int to, Func<bool> hit)
        {
            _cue = new AttackCue(run, simulation.AllocateAction(run), attacker, target, from, to);
            _hit = hit;
        }

        public async Task<bool> CompleteAsync()
        {
            var cue = _cue ?? throw new InvalidOperationException("No attack awaits completion.");
            // 页面取消时结束表现等待，已接受的行动仍需结算。
            using var registration = cancellation.Register(() => cue.TryComplete(run, cue.ActionId));
            if (present is null) cue.TryComplete(run, cue.ActionId);
            else if (!cue.Completion.IsCompleted) present(cue);
            await cue.Completion.ConfigureAwait(false);
            simulation.CompleteAction(run, cue.ActionId);
            var resolved = _hit!();
            AfterHit?.Invoke();
            _cue = null;
            _hit = null;
            AfterHit = null;
            return resolved;
        }
    }
}
