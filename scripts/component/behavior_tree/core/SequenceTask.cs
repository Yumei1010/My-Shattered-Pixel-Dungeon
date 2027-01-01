// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     顺序任务（记忆式）：从左到右依次执行孩子；成功项不再执行，Running 项继续；
///     遇 Failure 立即整体失败；全部成功才整体成功；空序列成功。
/// </summary>
/// <remarks>
///     与反应式顺序的区别：本任务不会每帧重查前面的孩子（已成功项返回缓存终态）。
///     本次执行终止（成功或失败）后，游标清零，<see cref="BehaviorTask.Reset" /> 后从头开始新一次执行。
/// </remarks>
public sealed class SequenceTask : CompositeTask
{
    private int _cursor;

    /// <summary>推进一步：从上次暂停的位置继续。</summary>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        var children = Children;
        while (_cursor < children.Count)
        {
            var status = children[_cursor].Execute(context);

            if (status == NodeStatus.Running)
                return NodeStatus.Running;

            if (status == NodeStatus.Failure)
            {
                // 本次执行已终止；游标清零，Reset 后从头开始
                _cursor = 0;
                return NodeStatus.Failure;
            }

            _cursor++;
        }

        _cursor = 0;
        return NodeStatus.Success;
    }

    /// <summary>清除游标。</summary>
    protected override void ResetProgress() => _cursor = 0;
}
