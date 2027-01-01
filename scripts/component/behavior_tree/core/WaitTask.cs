// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree.core;

/// <summary>
///     等待任务：累计显式推进的时间，达到有限非负 <see cref="Duration" /> 时成功，期间 Running。
/// </summary>
/// <remarks>
///     <para>首次 <see cref="BehaviorTask.Execute" /> 就计入该次传入的时间量；
///     <see cref="BehaviorTask.Abort" /> 和 <see cref="BehaviorTask.Reset" /> 清零计时。</para>
///     <para><see cref="Duration" /> 必须是有限非负值，非法值在赋值时立即拒绝，行为确定。</para>
/// </remarks>
public sealed class WaitTask : BehaviorTask
{
    private double _duration;
    private double _elapsed;

    /// <summary>等待时长（时间单位与驱动方传入的时间量一致）；必须是有限非负值。</summary>
    /// <exception cref="ArgumentOutOfRangeException">赋值为 NaN、无穷或负数。</exception>
    public double Duration
    {
        get => _duration;
        set
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), value,
                    "Wait duration must be a finite non-negative value.");

            _duration = value;
        }
    }

    /// <summary>创建等待任务。</summary>
    /// <param name="duration">等待时长；必须是有限非负值。</param>
    /// <exception cref="ArgumentOutOfRangeException">时长为 NaN、无穷或负数。</exception>
    public WaitTask(double duration)
    {
        Duration = duration;
    }

    /// <summary>推进一步：累加本次时间量并判定是否到达时长。</summary>
    protected override NodeStatus ExecuteStep(BehaviorContext context)
    {
        _elapsed += context.Delta;
        return _elapsed >= _duration ? NodeStatus.Success : NodeStatus.Running;
    }

    /// <summary>清零计时。</summary>
    protected override void OnReset() => _elapsed = 0;
}
