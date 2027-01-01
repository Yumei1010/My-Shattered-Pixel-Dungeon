// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     取反装饰器节点：把唯一子节点的成功与失败互换（执行中保持不变）。
/// </summary>
/// <remarks>
///     <para>典型用法："条件不满足才执行"——<c>InverterNode → ConditionNode(有目标?)</c>
///     会在"没有目标"时返回成功，从而作为 SequenceNode 的闸门。</para>
///     <para>节点是配置投影：构建时构建成 <see cref="InverterTask" />，要求恰好一个行为子节点
///     （构建时确定拒绝，多余或缺失的子节点不被静默容忍）。</para>
/// </remarks>
[GlobalClass]
public partial class InverterNode : BehaviorNode
{
    /// <summary>构建取反任务：要求恰好一个行为子节点。</summary>
    /// <exception cref="InvalidOperationException">行为子节点数量不是 1。</exception>
    protected internal override BehaviorTask BuildTaskCore()
    {
        var children = BehaviorChildren;
        if (children.Count != 1)
            throw new InvalidOperationException(
                $"Inverter node '{Name}' requires exactly one behavior child, but has {children.Count}.");

        var task = new InverterTask();
        task.Add(children[0].GetOrCreateTask());
        return task;
    }
}
