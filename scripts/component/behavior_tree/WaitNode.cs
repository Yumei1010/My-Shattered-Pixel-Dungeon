// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     等待节点：持续 <see cref="Duration" /> 秒后返回成功，期间返回执行中。
/// </summary>
/// <remarks>
///     <para>通过 <see cref="BehaviorContext.Delta" /> 累计时间（显式非负有限值），
///     天然受游戏时间缩放/暂停影响（配合 pause 系统可整体冻结）。
///     典型用法：`Sequence(动作A, WaitNode(1.0), 动作B)` —— 动作之间插入停顿。</para>
///     <para>节点是配置投影：构建时构建成 <see cref="WaitTask" />；计时由任务拥有，
///     中止/重置清零。非法时长在构建（首次推进）时确定拒绝。</para>
/// </remarks>
[GlobalClass]
public partial class WaitNode : BehaviorNode
{
    /// <summary>等待时长（秒）。</summary>
    [Export(PropertyHint.Range, "0.01,60,0.01")]
    public float Duration { get; set; } = 1f;

    /// <summary>构建等待任务：读取当前导出时长。</summary>
    protected internal override BehaviorTask BuildTaskCore() => new WaitTask(Duration);
}
