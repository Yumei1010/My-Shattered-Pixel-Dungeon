// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     组合任务基类：持有子任务列表，统一挂载校验与子树的中止/重置纪律。
/// </summary>
/// <remarks>
///     <para>挂载校验：null 拒绝；已开始执行后拒绝新增；同一实例已被其他父项持有（含重复添加到本任务）时拒绝；
///     拒绝把任务挂到自身或其祖先；派生类可通过 <see cref="OnValidateAdd" /> 追加约束（如恰好一个孩子）。</para>
///     <para>中止顺序：先中止仍在 Running 的孩子（清理回调恰好一次），再由基类重置整个子树（含已完成的孩子）。</para>
/// </remarks>
public abstract class CompositeTask : BehaviorTask
{
    private readonly List<BehaviorTask> _children = new();

    /// <summary>子任务列表（按添加顺序；挂载校验通过后不可变更）。</summary>
    public IReadOnlyList<BehaviorTask> Children => _children;

    /// <summary>添加子任务；通过全部挂载校验后固定归属。</summary>
    /// <exception cref="ArgumentNullException">子任务为 <see langword="null" />。</exception>
    /// <exception cref="InvalidOperationException">已开始执行、实例被共享或形成环。</exception>
    public void Add(BehaviorTask child)
    {
        ArgumentNullException.ThrowIfNull(child);

        if (LastStatus is not null)
            throw new InvalidOperationException(
                $"Cannot add a child to {GetType().Name} after execution has started; reset the task first.");

        if (child.Owner is not null)
            throw new InvalidOperationException(
                $"Behavior task {child.GetType().Name} is already attached to another parent; task instances cannot be shared.");

        if (IsOwnAncestor(child))
            throw new InvalidOperationException(
                $"Cannot attach behavior task {child.GetType().Name} to itself or one of its ancestors.");

        OnValidateAdd(child);

        child.Owner = this;
        _children.Add(child);
    }

    /// <summary>派生类的附加挂载约束（如重复/唯一孩子数量限制）。</summary>
    protected virtual void OnValidateAdd(BehaviorTask child) { }

    /// <summary>本任务是否有恰好一个孩子；不满足时给出统一错误（Execute 时确定性失败）。</summary>
    protected BehaviorTask RequireSingleChild()
    {
        if (_children.Count != 1)
            throw new InvalidOperationException(
                $"{GetType().Name} requires exactly one child task, but has {_children.Count}.");

        return _children[0];
    }

    private bool IsOwnAncestor(BehaviorTask candidate)
    {
        for (BehaviorTask? node = this; node is not null; node = node.Owner as BehaviorTask)
        {
            if (ReferenceEquals(node, candidate))
                return true;
        }

        return false;
    }

    /// <summary>中止仍在 Running 的孩子；单个清理失败不阻断其他孩子，完成后聚合上报。</summary>
    protected sealed override void OnAbort(BehaviorContext context)
    {
        List<Exception>? errors = null;
        foreach (var child in _children)
        {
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
    }

    /// <summary>先清自身进度，再递归重置全部孩子；单个重置失败不阻断其他孩子，完成后聚合上报。</summary>
    protected sealed override void OnReset()
    {
        ResetProgress();

        List<Exception>? errors = null;
        foreach (var child in _children)
        {
            try
            {
                child.Reset();
            }
            catch (Exception error)
            {
                (errors ??= new List<Exception>()).Add(error);
            }
        }

        ThrowCleanupErrors(errors ?? new List<Exception>());
    }

    /// <summary>清除自身进度（游标/计数等）；由派生类实现。</summary>
    protected virtual void ResetProgress() { }
}
