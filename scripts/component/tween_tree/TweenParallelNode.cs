// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     并行节点：所有子节点同时开始执行。
///     第一个子节点正常嵌入，后续子节点用 <c>Parallel()</c> 标记并行后嵌入。
/// </summary>
/// <remarks>空组合按配置错误处理（构建即失败，不静默当作无动画）。</remarks>
[GlobalClass]
public partial class TweenParallelNode : TweenNode
{
    /// <summary>构建并行片段；创建的 Tween 记入本次播放的构建作用域。</summary>
    protected internal override Tween BuildTween(List<Tween> scope)
    {
        var children = ChildNodes;
        if (children.Count == 0)
            throw new InvalidOperationException($"Tween parallel '{Name}' has no child fragments.");

        var tween = CreateTween();
        scope.Add(tween);
        var first = true;
        foreach (var child in children)
        {
            if (!first)
                tween.Parallel(); // 后续子节点与上一步并行

            tween.TweenSubtween(child.BuildTween(scope));
            first = false;
        }

        return tween;
    }
}
