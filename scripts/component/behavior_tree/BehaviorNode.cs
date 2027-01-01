// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;
using Godot;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     行为树节点的抽象基类：场景中的配置投影。
///     节点负责把场景配置构建成唯一的纯任务实例（core/），执行状态由任务拥有，
///     本类不再各自维护游标、计时与重复计数。
/// </summary>
/// <remarks>
///     <para>使用方式：在场景树中拖拽拼装，或代码 <c>AddChild</c> 动态组装。
///     根节点（<see cref="BehaviorTree" />）在运行开始时递归构建任务图；
///     运行期父子关系与参数冻结，停止后 <see cref="BehaviorTree.Rebuild" /> 才采用新配置。</para>
///     <para>子节点增删只沿父链标记图失效（不在通知栈里执行中止）；
///     下次推进或受控停止点中止旧图，停止自动执行并要求 Rebuild。</para>
///     <para><see cref="Execute" /> 转发到唯一任务实例，不另起第二套执行状态。</para>
/// </remarks>
public abstract partial class BehaviorNode : Node, IBehaviorNode
{
    private BehaviorTask? _task;

    /// <summary>本节点对应的唯一任务实例；未构建（或 Rebuild 后待重建）时为 <see langword="null" />。</summary>
    public BehaviorTask? Task => _task;

    /// <summary>构建本节点的任务（每次调用创建新实例；组合节点递归构建孩子的任务）。</summary>
    protected internal abstract BehaviorTask BuildTaskCore();

    /// <summary>取或建本节点的任务实例：根构建器与执行转发共用同一实例。</summary>
    internal BehaviorTask GetOrCreateTask() => _task ??= BuildTaskCore();

    internal void ResetTask() => _task = null;

    /// <summary>行为子节点列表；包含嵌套 <see cref="BehaviorTree" /> 根时直接拒绝。</summary>
    /// <remarks>嵌套根被拒绝：一棵树只允许一个运行器与一个 Godot 帧驱动者。</remarks>
    protected IReadOnlyList<BehaviorNode> BehaviorChildren
    {
        get
        {
            var children = GetChildren().OfType<BehaviorNode>().ToList();
            var nestedRoots = children.OfType<BehaviorTree>().ToList();
            if (nestedRoots.Count > 0)
                throw new InvalidOperationException(
                    $"Behavior node '{Name}' cannot contain a nested BehaviorTree root ('{nestedRoots[0].Name}').");

            return children;
        }
    }

    /// <summary>执行本节点：转发到唯一任务实例；根节点重写为严格的手动驱动。</summary>
    public virtual NodeStatus Execute(BehaviorContext context) => GetOrCreateTask().Execute(context);

    /// <summary>中止本节点仍在运行的子树；未构建任务时为无操作。</summary>
    public virtual void Abort(BehaviorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _task?.Abort(context);
    }

    /// <summary>重置本节点的执行进度；未构建任务时为无操作。</summary>
    public virtual void Reset() => _task?.Reset();

    /// <summary>Godot 对无效调用也可能返回 Nil，先校验目标与签名，再区分真正的 void。</summary>
    protected static Variant CallParameterless(Callable callable)
    {
        if (callable.Target is { } target && !GodotObject.IsInstanceValid(target))
            throw new InvalidOperationException("Behavior callable target was freed.");

        // 直接执行托管委托，让异常原样到达运行器，避免被引擎转为 Nil。
        switch (callable.Delegate)
        {
            case Action action:
                action();
                return default;
            case Func<bool> predicate:
                return predicate();
            case Func<NodeStatus> status:
                return (int)status();
            case Func<int> number:
                return number();
            case Func<long> number:
                return number();
            case Func<Variant> variant:
                return variant();
            case not null:
                throw new InvalidOperationException(
                    "Behavior callable has an unsupported return type or requires arguments.");
        }

        if (callable.Target is not { } receiver || callable.Method is not { } method ||
            !receiver.HasMethod(method) || receiver.GetMethodArgumentCount(method) != 0)
            throw new InvalidOperationException(
                $"Behavior callable requires an existing parameterless method, got '{callable.Method}'.");

        return callable.Call();
    }

    /// <summary>子节点增删/换序：只标记所属根的图失效，不在通知栈里执行用户中止。</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationChildOrderChanged)
            MarkGraphInvalid();
    }

    /// <summary>沿父链找到所属根并标记图失效。</summary>
    private void MarkGraphInvalid()
    {
        for (Node? node = this; node is not null; node = node.GetParent())
        {
            if (node is BehaviorTree tree)
            {
                tree.MarkGraphInvalid();
                return;
            }

            if (node is not BehaviorNode)
                return;
        }
    }
}
