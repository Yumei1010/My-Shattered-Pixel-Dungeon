// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     选择节点（Selector）：从左到右依次尝试子节点，找到第一个成功的执行。
///     遇到成功立即整体成功；全部失败才整体失败；遇到执行中则暂停，下一帧从该子节点继续（记忆式回退）。
///     <para>典型用法：<b>"优先做 A，不行就做 B，再不行做 C"</b>（回退/兜底逻辑）。</para>
/// </summary>
/// <remarks>
///     节点是配置投影：构建时把子节点构建成 <see cref="SelectorTask" />（允许空集合，按内核规则失败）；
///     执行状态由任务拥有。运行期增删子节点只标记图失效，停止后 Rebuild 才采用新配置。
/// </remarks>
[GlobalClass]
public partial class SelectorNode : BehaviorNode
{
    /// <summary>构建选择任务：子节点任务按场景顺序挂载。</summary>
    protected internal override BehaviorTask BuildTaskCore()
    {
        var task = new SelectorTask();
        foreach (var child in BehaviorChildren)
            task.Add(child.GetOrCreateTask());

        return task;
    }
}
