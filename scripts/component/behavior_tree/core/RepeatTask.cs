// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     重复任务：反复执行唯一孩子。<see cref="Times" /> &gt; 0 时重复该次数，&lt;= 0 时无限重复。
/// </summary>
/// <remarks>
///     <para>孩子 Failure 立即使本次 Repeat 失败且不计数；Running 原样透传；
///     孩子成功后 Reset 孩子再开始下一轮；每次 <see cref="BehaviorTask.Execute" /> 最多完成一次重复（不在一帧内阻塞）。</para>
///     <para>计数只属于本次执行：<see cref="BehaviorTask.Reset" />（含中止后的重置）后从零开始。</para>
/// </remarks>
public sealed class RepeatTask : CompositeTask
{
    /// <summary>重复次数；&gt; 0 重复该次数，&lt;= 0 无限重复。</summary>
    public int Times { get; }

    private int _completed;

    /// <summary>创建重复任务。</summary>
    /// <param name="times">重复次数；小于等于 0 表示无限重复。</param>
    public RepeatTask(int times = 0)
    {
        Times = times;
    }

    /// <summary>重复任务恰好一个孩子；已有孩子时拒绝再次添加。</summary>
    protected override void OnValidateAdd(BehaviorTask child)
    {
        if (Children.Count >= 1)
            throw new InvalidOperationException("Repeat task accepts exactly one child task.");
    }

    /// <summary>推进一步：至多完成一次重复。</summary>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var child = RequireSingleChild();
        var status = child.Execute(context);

        if (status == NodeStatus.Running)
            return NodeStatus.Running;

        if (status == NodeStatus.Failure)
        {
            // 失败不计数；本次 Repeat 立即失败，Reset 后从零开始
            _completed = 0;
            return NodeStatus.Failure;
        }

        _completed++;
        if (Times > 0 && _completed >= Times)
        {
            _completed = 0;
            return NodeStatus.Success;
        }

        // 成功后 Reset 孩子再开始下一轮；本次 Repeat 继续 Running
        child.Reset();
        return NodeStatus.Running;
    }

    /// <summary>清除已完成计数。</summary>
    protected override void ResetProgress() => _completed = 0;
}
