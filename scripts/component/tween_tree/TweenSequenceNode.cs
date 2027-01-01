// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     顺序节点：子节点逐个执行（前一个动画完成才播下一个）。
///     内部用 <see cref="Godot.Tween.TweenSubtween" /> 把每个子节点的片段作为一步嵌入。
/// </summary>
/// <remarks>空组合按配置错误处理（构建即失败，不静默当作无动画）。</remarks>
[GlobalClass]
public partial class TweenSequenceNode : TweenNode
{
    /// <summary>构建顺序片段；创建的 Tween 记入本次播放的构建作用域。</summary>
    protected internal override Tween BuildTween(List<Tween> scope)
    {
        var children = ChildNodes;
        if (children.Count == 0)
            throw new InvalidOperationException($"Tween sequence '{Name}' has no child fragments.");

        var tween = CreateTween();
        scope.Add(tween);
        foreach (var child in children)
            tween.TweenSubtween(child.BuildTween(scope));

        return tween;
    }
}
