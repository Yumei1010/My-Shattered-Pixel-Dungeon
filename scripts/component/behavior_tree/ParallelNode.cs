// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     并行节点：同一帧内驱动**全部**尚需推进的子节点（区别于顺序/选择节点的逐个推进）。
///     判定策略由 <see cref="SuccessPolicy" /> 决定：
///     <list type="bullet">
///         <item><description><see cref="ParallelPolicy.RequireAll" />（默认）：全部成功才成功，任一失败即失败</description></item>
///         <item><description><see cref="ParallelPolicy.RequireOne" />：任一成功即成功，全部失败才失败</description></item>
///     </list>
/// </summary>
/// <remarks>
///     <para>整体终结时仍在 Running 的子节点被中止（清理回调恰好一次）；空集合按约定成功。</para>
///     <para>节点是配置投影：构建时把子节点构建成 <see cref="ParallelTask" />；
///     非法策略导出值在构建时确定拒绝，不被静默容忍。</para>
/// </remarks>
[GlobalClass]
public partial class ParallelNode : BehaviorNode
{
    /// <summary>
    ///     成功判定策略的导出值（编辑器下拉选择）。
    /// </summary>
    /// <remarks>
    ///     说明：直接 <c>[Export]</c> 自定义 C# 枚举会在 Godot 退出时留下 Variant 池残留告警，
    ///     因此这里以 <c>int + PropertyHint.Enum</c> 导出，对外仍通过 <see cref="SuccessPolicy" /> 暴露类型安全的枚举。
    ///     非法值在构建任务时确定拒绝。
    /// </remarks>
    [Export(PropertyHint.Enum, "RequireAll,RequireOne")]
    public int SuccessPolicyValue { get; set; } = (int)ParallelPolicy.RequireAll;

    /// <summary>获取成功判定策略。</summary>
    public ParallelPolicy SuccessPolicy => (ParallelPolicy)SuccessPolicyValue;

    /// <summary>构建并行任务：子节点任务按场景顺序挂载，策略取当前导出值。</summary>
    protected internal override BehaviorTask BuildTaskCore()
    {
        var task = new ParallelTask(SuccessPolicy);
        foreach (var child in BehaviorChildren)
            task.Add(child.GetOrCreateTask());

        return task;
    }
}
