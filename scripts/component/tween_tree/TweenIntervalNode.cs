// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     延时叶子节点：在序列中插入一段停顿（如"等 0.5 秒再播下一段"）。
/// </summary>
/// <remarks>时长必须是有限非负值（零时长合法）；非法值在构建时确定拒绝。</remarks>
[GlobalClass]
public partial class TweenIntervalNode : TweenNode
{
    /// <summary>停顿时长（秒）。</summary>
    [Export(PropertyHint.Range, "0,10,0.01")]
    public float Duration { get; set; } = 0.5f;

    /// <summary>构建延时片段；创建的 Tween 记入本次播放的构建作用域。</summary>
    protected internal override Tween BuildTween(List<Tween> scope)
    {
        if (!float.IsFinite(Duration) || Duration < 0)
            throw new InvalidOperationException(
                $"Tween interval node '{Name}' has an invalid duration: {Duration}.");

        var tween = CreateTween();
        scope.Add(tween);
        tween.TweenInterval(Duration);
        return tween;
    }
}
