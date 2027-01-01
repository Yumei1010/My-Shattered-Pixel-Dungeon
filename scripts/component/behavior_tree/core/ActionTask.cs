// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     动作任务：执行注入的用户委托，是行为树的叶子节点。
/// </summary>
/// <remarks>
///     <para>支持无参与带 <see cref="BehaviorContext" /> 两种委托形态，最后一次设置生效；
///     未配置动作时 <see cref="BehaviorTask.Execute" /> 抛出 <see cref="InvalidOperationException" />（确定性失败）。</para>
///     <para>动作需要资源清理时可注入中止委托（<see cref="SetAbortHandler" />）：
///     本任务仍在 Running 时被中止会调用它恰好一次；不要求为简单条件节点引入异步取消框架。</para>
///     <para>委托抛出的异常原样向上传播，由驱动方（<see cref="BehaviorRunner" />）负责中止本树并交付原异常。</para>
/// </remarks>
public sealed class ActionTask : BehaviorTask
{
    private Func<BehaviorContext, NodeStatus>? _action;
    private Action<BehaviorContext>? _abortHandler;

    /// <summary>创建动作任务（可后续通过 <see cref="SetAction(Func&lt;NodeStatus&gt;)"/> 注入动作）。</summary>
    public ActionTask()
    {
    }

    /// <summary>创建动作任务。</summary>
    /// <param name="action">动作委托；返回执行结果。</param>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public ActionTask(Func<NodeStatus> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _action = _ => action();
    }

    /// <summary>创建动作任务（可读取上下文时间量与黑板）。</summary>
    /// <param name="action">动作委托；返回执行结果。</param>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public ActionTask(Func<BehaviorContext, NodeStatus> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _action = action;
    }

    /// <summary>注入动作委托（覆盖已有设置）。</summary>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public void SetAction(Func<NodeStatus> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _action = _ => action();
    }

    /// <summary>注入带执行上下文的动作委托（覆盖已有设置）。</summary>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public void SetAction(Func<BehaviorContext, NodeStatus> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _action = action;
    }

    /// <summary>注入中止清理委托：本任务仍在 Running 时被中止会调用它恰好一次。</summary>
    /// <exception cref="ArgumentNullException">委托为 <see langword="null" />。</exception>
    public void SetAbortHandler(Action<BehaviorContext> abortHandler)
    {
        ArgumentNullException.ThrowIfNull(abortHandler);
        _abortHandler = abortHandler;
    }

    /// <summary>推进一步：调用动作委托。</summary>
    /// <exception cref="InvalidOperationException">未配置动作委托。</exception>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var action = _action
            ?? throw new InvalidOperationException("Action task has no action delegate configured.");

        return action(context);
    }

    /// <summary>中止清理：调用用户中止委托（未注入则无操作）。</summary>
    protected override void OnAbort(BehaviorContext context) => _abortHandler?.Invoke(context);
}
