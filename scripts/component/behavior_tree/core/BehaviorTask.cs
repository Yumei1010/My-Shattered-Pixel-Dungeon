// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     行为树纯逻辑任务基类：一次执行中的终态保持不变，<see cref="Reset" /> 后才开始新一次执行。
/// </summary>
/// <remarks>
///     <para>执行状态（游标、计时、计数与终态缓存）全部由任务自身拥有；驱动方（<see cref="BehaviorRunner" />）只负责推进。</para>
///     <list type="bullet">
///         <item><description>首次 <see cref="Execute" />：开始本次执行并推进一步。</description></item>
///         <item><description>上次 Running 后 <see cref="Execute" />：继续本次执行，不重复已完成工作。</description></item>
///         <item><description>上次 Success/Failure 后 <see cref="Execute" />：返回缓存终态，不再执行副作用。</description></item>
///         <item><description><see cref="Abort" />：中止仍在 Running 的子树并整体重置回未执行；对终态或未开始任务为无操作（不清终态）。</description></item>
///         <item><description><see cref="Reset" />：递归清除终态、游标、计时和计数；Running 时拒绝，应先 Abort。</description></item>
///     </list>
///     <para>
///     挂载约束（B-07）：每个任务实例只能被一个执行父项（组合任务或 <see cref="BehaviorRunner" />）持有，
///     挂载后即固定，不提供解除；组合任务在已开始执行后拒绝新增子项；
///     拒绝把任务挂到自身或其祖先（防环）。
///     </para>
///     <para>
///     清理纪律：中止路径的清理异常不阻断其他分支清理，尽力完成整树重置后再向上报告；
///     多个清理错误聚合为 <see cref="AggregateException" />，不吞掉任何一处。
///     </para>
/// </remarks>
public abstract class BehaviorTask : IBehaviorNode
{
    private NodeStatus? _lastStatus;
    private bool _busy;

    /// <summary>上一次执行结果；未开始过时为 <see langword="null" />（Running 同样会记录）。</summary>
    public NodeStatus? LastStatus => _lastStatus;

    /// <summary>挂载归属（组合任务或运行器），用于拒绝同一实例被两个执行父项共享。</summary>
    internal object? Owner { get; set; }

    /// <summary>执行本任务一步；终态保持不变直到 <see cref="Reset" />。</summary>
    public NodeStatus Execute(BehaviorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        EnsureIdle();
        if (context.StopRequested)
            return NodeStatus.Running;

        // 终态缓存：Success/Failure 后不再执行副作用；Running 后由派生类的游标继续本次执行
        if (_lastStatus is NodeStatus.Success or NodeStatus.Failure)
            return _lastStatus.Value;

        // 用户代码可能在首次推进中取得资源后抛错；先标记开始，保证 Runner 能中止整棵树。
        _lastStatus = NodeStatus.Running;
        _busy = true;
        NodeStatus status;
        try
        {
            status = ExecuteStep(context);
        }
        finally
        {
            _busy = false;
        }

        // 非法状态值显式拒绝：不允许未定义枚举在不同组合节点中分别被当成成功或 Running
        if (status is not (NodeStatus.Success or NodeStatus.Failure or NodeStatus.Running))
            throw new InvalidOperationException(
                $"Behavior task {GetType().Name} returned an undefined NodeStatus value: {(int)status}.");

        // 停止请求优先于回调返回的终态，让父任务暂停，由运行器统一中止整棵树。
        if (context.StopRequested)
            return NodeStatus.Running;

        _lastStatus = status;
        return status;
    }

    /// <summary>推进一步本任务的执行；由派生类实现各自语义。</summary>
    protected abstract NodeStatus ExecuteStep(BehaviorContext context);

    /// <summary>中止仍在 Running 的本子树；对终态或未开始任务为无操作。</summary>
    public void Abort(BehaviorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // 自然完成的终态保留（例如 Stop 后仍可查询终态），下一次执行由 Restart 或显式 Reset 开始
        if (_lastStatus != NodeStatus.Running)
            return;

        EnsureIdle();
        _busy = true;
        _lastStatus = null; // 用户清理回调中再次 Abort 为无操作。
        var errors = new List<Exception>();
        try
        {
            // 先清理仍在 Running 的孩子（清理回调恰好一次），再重置整个子树（含已完成的孩子）
            OnAbort(context);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        try
        {
            OnReset();
        }
        catch (Exception error)
        {
            errors.Add(error);
        }
        finally
        {
            _busy = false;
        }

        // 尽力完成整树重置后再向上报告；多个清理错误聚合，不阻断也不吞掉
        ThrowCleanupErrors(errors);
    }

    /// <summary>递归清除终态与执行进度，回到未执行状态；Running 时拒绝，应先 Abort。</summary>
    public void Reset()
    {
        EnsureIdle();
        if (_lastStatus == NodeStatus.Running)
            throw new InvalidOperationException(
                $"Cannot reset behavior task {GetType().Name} while it is running; abort it first.");

        _lastStatus = null;
        _busy = true;
        try
        {
            OnReset();
        }
        finally
        {
            _busy = false;
        }
    }

    private void EnsureIdle()
    {
        if (_busy)
            throw new InvalidOperationException($"Cannot re-enter behavior task {GetType().Name}.");
    }

    /// <summary>中止时的清理：默认无操作；组合任务应中止仍在 Running 的孩子，叶子任务可调用用户中止委托。</summary>
    protected virtual void OnAbort(BehaviorContext context) { }

    /// <summary>重置自身进度（游标/计时/计数）；组合任务还应递归重置全部孩子。</summary>
    protected virtual void OnReset() { }

    /// <summary>清理错误统一出口：单个原样抛出，多个聚合为主错误在首位。</summary>
    protected static void ThrowCleanupErrors(List<Exception> errors)
    {
        if (errors.Count == 0)
            return;

        if (errors.Count == 1)
            throw errors[0];

        throw new AggregateException(errors);
    }
}
