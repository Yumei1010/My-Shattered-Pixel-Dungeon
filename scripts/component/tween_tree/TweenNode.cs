// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

using Godot;

/// <summary>
///     Tween 动画树节点抽象基类：片段配置与构建基类。
///     每个节点是一个 Godot 节点，在场景树中拼装层级即组成一条动画序列：
///     叶子节点（属性动画/延时/回调）做具体动画，组合节点（顺序/并行）编排子节点。
/// </summary>
/// <remarks>
///     <para>父节点执行时通过 <see cref="Tween.TweenSubtween" /> 嵌入子节点的片段（引擎自动接管子 Tween）。</para>
///     <para>播放只由 <see cref="TweenTree" /> 公开：基类不再提供会绕过宿主的播放方法，
///     <see cref="BuildTween" /> 也不是公开的「额外播放一套」入口；
///     同一对象经任何允许的公开入口都受同一宿主管理。
///     每个创建的 Tween 在进一步追加片段前进入本次播放的构建作用域，
///     任意一步失败都能由宿主统一 Kill 已创建资源。</para>
///     <para>运行期修改节点的导出配置只影响下一次播放（每次播放重新构建）。</para>
/// </remarks>
public abstract partial class TweenNode : Node
{
    private IReadOnlyList<TweenNode>? _children;

    /// <summary>当前节点的子动画节点；子节点增删（<see cref="Node.NotificationChildOrderChanged" />）时缓存自动失效。</summary>
    protected IReadOnlyList<TweenNode> ChildNodes =>
        _children ??= GetChildren().OfType<TweenNode>().ToList();

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == NotificationChildOrderChanged)
        {
            InvalidateChildren();
        }
    }

    /// <summary>使子节点缓存立即失效（子节点增删会自动失效，一般无需手动调用）。</summary>
    public void InvalidateChildren()
    {
        _children = null;
    }

    /// <summary>构建本节点的 Tween 片段（供父节点嵌入或根节点播放）；创建的 Tween 记入本次播放的构建作用域。</summary>
    /// <param name="scope">本次播放的构建作用域：任意一步构建失败时由宿主统一 Kill。</param>
    /// <returns>本节点的 Tween 片段</returns>
    protected internal abstract Tween BuildTween(List<Tween> scope);

    /// <summary>收集片段自身及后代，覆盖无属性片段与嵌套组合的生命周期。</summary>
    protected internal virtual void CollectTargets(List<Node> targets)
    {
        targets.Add(this);
        foreach (var child in ChildNodes)
            child.CollectTargets(targets);
    }
}
