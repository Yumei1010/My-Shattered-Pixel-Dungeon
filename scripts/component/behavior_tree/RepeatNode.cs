// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     重复节点：反复执行唯一子节点，直到达到指定次数。
/// </summary>
/// <remarks>
///     <para><see cref="Times" /> 大于 0 时重复该次数；小于等于 0 时无限重复。
///     子节点失败会立即使本次重复失败且不计数；执行中则原样透传。</para>
///     <para>节点是配置投影：构建时构建成 <see cref="RepeatTask" />，要求恰好一个行为子节点
///     （构建时确定拒绝，多余或缺失的子节点不被静默容忍）；执行状态由任务拥有。</para>
/// </remarks>
[GlobalClass]
public partial class RepeatNode : BehaviorNode
{
    /// <summary>重复次数；小于等于 0 表示无限重复。</summary>
    [Export]
    public int Times { get; set; } = 3;

    /// <summary>构建重复任务：要求恰好一个行为子节点。</summary>
    /// <exception cref="InvalidOperationException">行为子节点数量不是 1。</exception>
    protected internal override BehaviorTask BuildTaskCore()
    {
        var children = BehaviorChildren;
        if (children.Count != 1)
            throw new InvalidOperationException(
                $"Repeat node '{Name}' requires exactly one behavior child, but has {children.Count}.");

        var task = new RepeatTask(Times);
        task.Add(children[0].GetOrCreateTask());
        return task;
    }
}
