// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     取反任务：把唯一孩子的成功与失败互换（Running 原样透传）。
/// </summary>
public sealed class InverterTask : CompositeTask
{
    /// <summary>取反任务恰好一个孩子；已有孩子时拒绝再次添加。</summary>
    protected override void OnValidateAdd(BehaviorTask child)
    {
        if (Children.Count >= 1)
            throw new InvalidOperationException("Inverter task accepts exactly one child task.");
    }

    /// <summary>推进一步：交换孩子的成功与失败。</summary>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var child = RequireSingleChild();
        return child.Execute(context) switch
        {
            NodeStatus.Success => NodeStatus.Failure,
            NodeStatus.Failure => NodeStatus.Success,
            _ => NodeStatus.Running,
        };
    }
}
