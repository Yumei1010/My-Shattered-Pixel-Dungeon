// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     行为树节点接口契约。
///     所有行为树节点（动作、条件、顺序、选择、根）都实现此接口，
///     通过 <see cref="Execute" /> 统一驱动，复合节点递归调用子节点。
/// </summary>
/// <remarks>
///     一次执行中的终态保持不变，<see cref="Reset" /> 后才开始新一次执行；
///     <see cref="Abort" /> 负责中止仍在 Running 的子树。
/// </remarks>
public interface IBehaviorNode
{
    /// <summary>
    ///     执行本节点，返回执行结果。
    ///     <para>返回 <see cref="NodeStatus.Running"/> 表示任务需要多帧完成，下一帧会继续执行本节点。</para>
    ///     <para>上次已是终态（成功/失败）时返回缓存终态，不再执行副作用。</para>
    /// </summary>
    /// <returns>成功 / 失败 / 执行中</returns>
    NodeStatus Execute(BehaviorContext context);

    /// <summary>
    ///     中止仍在 Running 的子树并重置回未执行状态；对终态或未开始节点为无操作（不清终态）。
    /// </summary>
    /// <remarks>清理回调对有效执行对象恰好执行一次；重复调用幂等。</remarks>
    void Abort(BehaviorContext context)
    {
        // 默认无操作：批次 E 的场景投影接管前，Godot 场景节点尚无中止语义
    }

    /// <summary>
    ///     递归清除终态、游标、计时和计数，回到未执行状态。
    /// </summary>
    /// <remarks>正在 Running 时不应调用（纯内核实现会拒绝并要求先 Abort）。</remarks>
    void Reset()
    {
        // 默认无操作：批次 E 的场景投影接管前，Godot 场景节点尚无重置语义
    }
}
