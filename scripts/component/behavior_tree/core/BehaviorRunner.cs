// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     行为树运行器：驱动根任务推进、停止与重启，是纯内核对外的驱动入口。
/// </summary>
/// <remarks>
///     <para>状态语义：
///     <see cref="Tick" /> 每次推进一步根任务；<see cref="Stop" /> 对根执行 Abort（自然完成的终态保留）并停止驱动；
///     <see cref="Restart" /> 停止并重置根，之后才允许下一次 Tick；黑板默认保留，是否清除由参数决定。</para>
///     <para>失败契约：用户委托抛错时，运行器尽力 Abort 本树（清理异常不阻断其他分支，主异常排聚合首位），
///     然后向调用者交付原异常；此后运行器进入故障停止状态，再次 Tick 以
///     <see cref="InvalidOperationException" />（内含原异常）拒绝，避免逐帧反复重试同一错误。</para>
///     <para>挂载约束：根任务实例同时只能被一个运行器持有（B-07）。</para>
/// </remarks>
public sealed class BehaviorRunner
{
    private readonly BehaviorTask _root;
    private readonly BehaviorContext _context;
    private bool _stopped;
    private Exception? _fault;

    /// <summary>创建运行器并持有根任务。</summary>
    /// <param name="root">根任务；不能已被其他执行父项持有。</param>
    /// <param name="context">执行上下文；不传则新建（含独立黑板）。</param>
    /// <exception cref="ArgumentNullException">根任务为 <see langword="null" />。</exception>
    /// <exception cref="InvalidOperationException">根任务已被其他执行父项持有。</exception>
    public BehaviorRunner(BehaviorTask root, BehaviorContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (root.Owner is not null)
            throw new InvalidOperationException(
                $"Behavior task {root.GetType().Name} is already attached to another parent; task instances cannot be shared.");

        root.Owner = this;
        _root = root;
        _context = context ?? new BehaviorContext();
    }

    /// <summary>本次执行使用的黑板（同一次运行内所有任务共享）。</summary>
    public Blackboard Blackboard => _context.Blackboard;

    /// <summary>根任务的上一次执行结果；未开始时为 <see langword="null" />（Running 同样会记录）。</summary>
    public NodeStatus? LastStatus => _root.LastStatus;

    /// <summary>运行器是否处于可推进状态（未停止且未故障）。</summary>
    public bool IsActive => !_stopped && _fault is null;

    /// <summary>导致运行器故障停止的原始异常；未故障时为 <see langword="null" />。</summary>
    public Exception? Fault => _fault;

    internal bool IsBusy { get; private set; }

    /// <summary>驱动根任务推进一步。回调内 Stop 中断本帧并返回 Failure，不缓存终态。</summary>
    /// <param name="delta">距上次推进的时间量；必须是有限非负值。</param>
    /// <exception cref="ArgumentOutOfRangeException">时间量为 NaN、无穷或负数。</exception>
    /// <exception cref="InvalidOperationException">运行器已停止或处于故障状态。</exception>
    /// <exception cref="Exception">用户委托抛出的原异常（清理失败时聚合，主异常排首位）。</exception>
    public NodeStatus Tick(double delta)
    {
        if (!double.IsFinite(delta) || delta < 0)
            throw new ArgumentOutOfRangeException(nameof(delta), delta,
                "Tick delta must be a finite non-negative value.");

        if (_fault is not null)
            throw new InvalidOperationException(
                "Behavior runner has faulted and is stopped; restart it before ticking again.", _fault);

        if (_stopped)
            throw new InvalidOperationException("Behavior runner is stopped; restart it before ticking again.");

        EnsureIdle();
        if (_context.Driver is not null)
            throw new InvalidOperationException("The behavior context is already in use by another tick.");

        IsBusy = true;
        _context.Driver = this;
        _context.Delta = delta;
        try
        {
            var status = _root.Execute(_context);
            if (!_stopped)
                return status;

            // 等当前用户回调退出后统一清理，不在遍历过程中重置父节点游标。
            _root.Abort(_context);
            return NodeStatus.Failure;
        }
        catch (Exception error)
        {
            _fault = error;
            try
            {
                _root.Abort(_context);
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException(error, cleanupError);
            }

            throw;
        }
        finally
        {
            _context.Driver = null;
            IsBusy = false;
        }
    }

    /// <summary>停止驱动：对根执行 Abort；自然完成的终态保留，黑板默认保留。</summary>
    /// <remarks>重复调用幂等；回调内请求停止后不再推进其他分支，退出回调再中止。</remarks>
    public void Stop()
    {
        if (_stopped)
            return;

        _stopped = true;
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            _root.Abort(_context);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>停止并重置根任务，之后允许下一次 Tick。</summary>
    /// <param name="clearBlackboard">是否清空黑板（默认保留）。</param>
    /// <remarks>帧间可调用。执行或清理回调中不允许重入。</remarks>
    public void Restart(bool clearBlackboard = false)
    {
        EnsureIdle();
        Stop();
        IsBusy = true;
        try
        {
            _root.Reset();
            if (clearBlackboard)
                _context.Blackboard.Clear();

            _stopped = false;
            _fault = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal void EnsureIdle()
    {
        if (IsBusy)
            throw new InvalidOperationException("Cannot re-enter a behavior runner while executing or cleaning up.");
    }
}
