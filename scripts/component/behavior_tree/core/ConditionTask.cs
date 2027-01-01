// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     条件任务：判断注入的谓词是否成立，是行为树的叶子节点。
/// </summary>
/// <remarks>
///     <para>条件只做判断、不产生副作用，无需中止清理；未配置谓词时
///     <see cref="BehaviorTask.Execute" /> 抛出 <see cref="InvalidOperationException" />（确定性失败）。</para>
///     <para>谓词抛出的异常原样向上传播，由驱动方（<see cref="BehaviorRunner" />）负责中止本树并交付原异常。</para>
/// </remarks>
public sealed class ConditionTask : BehaviorTask
{
    private Func<BehaviorContext, bool>? _condition;

    /// <summary>创建条件任务（可后续通过 <see cref="SetCondition(Func&lt;bool&gt;)"/> 注入谓词）。</summary>
    public ConditionTask()
    {
    }

    /// <summary>创建条件任务。</summary>
    /// <param name="condition">谓词委托；返回条件是否成立。</param>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public ConditionTask(Func<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = _ => condition();
    }

    /// <summary>创建条件任务（可读取上下文时间量与黑板）。</summary>
    /// <param name="condition">谓词委托；返回条件是否成立。</param>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public ConditionTask(Func<BehaviorContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = condition;
    }

    /// <summary>注入谓词委托（覆盖已有设置）。</summary>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public void SetCondition(Func<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = _ => condition();
    }

    /// <summary>注入带执行上下文的谓词委托（覆盖已有设置）。</summary>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public void SetCondition(Func<BehaviorContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _condition = condition;
    }

    /// <summary>推进一步：调用谓词委托。</summary>
    /// <exception cref="InvalidOperationException">未配置谓词委托。</exception>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var condition = _condition
            ?? throw new InvalidOperationException("Condition task has no condition delegate configured.");

        return condition(context) ? NodeStatus.Success : NodeStatus.Failure;
    }
}
