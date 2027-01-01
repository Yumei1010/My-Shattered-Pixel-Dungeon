// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     并行任务：一次 Tick 内驱动该帧全部尚需推进的孩子（未开始或 Running 的），
///     再按策略判定整体结果；整体终结后中止仍在 Running 的孩子。
/// </summary>
/// <remarks>
///     <para>判定策略：<see cref="ParallelPolicy.RequireAll" />（默认）全部成功才成功、任一失败即整体失败；
///     <see cref="ParallelPolicy.RequireOne" /> 任一成功即整体成功、全部失败才失败。
///     空集合按当前约定保留默认成功，两种策略一致。</para>
///     <para>每个孩子的终态由孩子自身缓存；已终结的孩子不再被推进（无重复副作用）。
///     整体终结时仍在 Running 的孩子被中止（清理回调恰好一次），
///     已终结孩子在父任务 Reset 时一并重置，不会重新触发副作用。</para>
/// </remarks>
public sealed class ParallelTask : CompositeTask
{
    private readonly ParallelPolicy _policy;

    /// <summary>整体成功判定策略。</summary>
    public ParallelPolicy SuccessPolicy => _policy;

    /// <summary>创建并行任务。</summary>
    /// <param name="policy">成功判定策略；非法枚举值在构造时拒绝。</param>
    /// <exception cref="ArgumentOutOfRangeException">策略不是已定义的 <see cref="ParallelPolicy" /> 值。</exception>
    public ParallelTask(ParallelPolicy policy = ParallelPolicy.RequireAll)
    {
        if (policy is not (ParallelPolicy.RequireAll or ParallelPolicy.RequireOne))
            throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown parallel success policy.");

        _policy = policy;
    }

    /// <summary>推进一步：驱动全部尚需推进的孩子，再判定整体结果。</summary>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var children = Children;
        if (children.Count == 0)
            return NodeStatus.Success;   // 记录约定：空集合成功，两种策略一致

        foreach (var child in children)
        {
            // 已终结的孩子返回缓存终态，不重复执行副作用
            if (child.LastStatus is NodeStatus.Success or NodeStatus.Failure)
                continue;

            child.Execute(context);
            if (context.StopRequested)
                return NodeStatus.Running;
        }

        var anySuccess = false;
        var anyFailure = false;
        var anyRunning = false;
        foreach (var child in children)
        {
            switch (child.LastStatus)
            {
                case NodeStatus.Success:
                    anySuccess = true;
                    break;
                case NodeStatus.Failure:
                    anyFailure = true;
                    break;
                case NodeStatus.Running:
                    anyRunning = true;
                    break;
            }
        }

        if (_policy == ParallelPolicy.RequireAll)
        {
            if (anyFailure)
                return FinishEarly(NodeStatus.Failure, context);

            return anyRunning ? NodeStatus.Running : NodeStatus.Success;
        }

        if (anySuccess)
            return FinishEarly(NodeStatus.Success, context);

        return anyRunning ? NodeStatus.Running : NodeStatus.Failure;
    }

    /// <summary>整体终结：中止仍在 Running 的孩子（清理回调恰好一次），已终结孩子留待父任务 Reset。</summary>
    private NodeStatus FinishEarly(NodeStatus overall, BehaviorContext context)
    {
        List<Exception>? errors = null;
        foreach (var child in Children)
        {
            if (child.LastStatus != NodeStatus.Running)
                continue;

            try
            {
                child.Abort(context);
            }
            catch (Exception error)
            {
                (errors ??= new List<Exception>()).Add(error);
            }
        }

        ThrowCleanupErrors(errors ?? new List<Exception>());
        return overall;
    }
}
