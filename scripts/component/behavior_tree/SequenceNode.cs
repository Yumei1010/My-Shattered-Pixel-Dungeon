// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     顺序节点（Sequence）：从左到右依次执行子节点。
///     遇到失败立即整体失败；全部成功才整体成功；遇到执行中则暂停，下一帧从该子节点继续（记忆式）。
///     <para>典型用法：<b>"先做 A，再做 B，最后做 C"</b>（其中一步失败则全不做）。</para>
/// </summary>
/// <remarks>
///     节点是配置投影：构建时把子节点构建成 <see cref="SequenceTask" />（允许空集合，按内核规则成功）；
///     执行状态由任务拥有。运行期增删子节点只标记图失效，停止后 Rebuild 才采用新配置。
/// </remarks>
[GlobalClass]
public partial class SequenceNode : BehaviorNode
{
    /// <summary>构建顺序任务：子节点任务按场景顺序挂载。</summary>
    protected internal override BehaviorTask BuildTaskCore()
    {
        var task = new SequenceTask();
        foreach (var child in BehaviorChildren)
            task.Add(child.GetOrCreateTask());

        return task;
    }
}
