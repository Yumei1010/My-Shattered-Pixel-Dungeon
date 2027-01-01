// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;

namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     属性动画叶子节点：把目标节点的某个属性补间到目标值。
///     支持 position / modulate / scale / rotation 等任意属性（按 <see cref="Property" /> 名与目标值类型）。
/// </summary>
/// <remarks>
///     <para>构建前校验：目标路径可解析、属性存在、时长有限非负、目标值类型与属性当前值兼容
///     （数值型 Int/Float 互通）；校验失败构建抛错，由宿主按配置错误（Failed）处理，不悄悄降级。</para>
///     <para>目标节点在播放期间退出场景树时，宿主把本次播放结算为 Failed。</para>
/// </remarks>
[GlobalClass]
public partial class TweenPropertyNode : TweenNode
{
    /// <summary>目标节点路径（相对本节点或 % 唯一名）。留空则对本节点自身动画。</summary>
    [Export]
    public NodePath TargetNode { get; set; } = new();

    /// <summary>要补间的属性或子属性路径（如 "position"、"position:x"、"modulate:a"）。</summary>
    [Export]
    public string Property { get; set; } = "position";

    /// <summary>属性目标值（Variant：position→Vector2、modulate→Color、scale→Vector2、rotation→float 等）。</summary>
    [Export]
    public Variant TargetValue { get; set; }

    /// <summary>动画时长（秒）；必须是有限非负值（零时长合法，可自然完成）。</summary>
    [Export(PropertyHint.Range, "0,10,0.01")]
    public float Duration { get; set; } = 0.5f;

    /// <summary>过渡曲线类型。</summary>
    [Export]
    public Tween.TransitionType Trans { get; set; } = Tween.TransitionType.Quad;

    /// <summary>缓动类型。</summary>
    [Export]
    public Tween.EaseType Ease { get; set; } = Tween.EaseType.InOut;

    /// <summary>是否相对当前值（例如 position 相对位移、modulate 增量）。</summary>
    [Export]
    public bool AsRelative { get; set; }

    /// <summary>解析目标节点：优先用 <see cref="TargetNode" /> 路径；留空返回本节点；路径无效构建即失败。</summary>
    private Node ResolveTarget()
    {
        if (TargetNode.IsEmpty)
            return this;

        var target = GetNodeOrNull(TargetNode);
        if (target is null)
            throw new InvalidOperationException(
                $"Tween property node '{Name}' target path '{TargetNode}' does not resolve to a node.");

        return target;
    }

    /// <summary>构建属性补间片段；创建的 Tween 记入本次播放的构建作用域。</summary>
    protected internal override Tween BuildTween(List<Tween> scope)
    {
        if (!float.IsFinite(Duration) || Duration < 0)
            throw new InvalidOperationException(
                $"Tween property node '{Name}' has an invalid duration: {Duration}.");

        var target = ResolveTarget();
        if (TargetValue.VariantType == Variant.Type.Nil)
            throw new InvalidOperationException($"Tween property node '{Name}' has no target value.");
        if (string.IsNullOrWhiteSpace(Property) || Property.EndsWith(':') || Property.Contains("::"))
            throw new InvalidOperationException($"Tween property node '{Name}' has an invalid property path.");

        // 与 TweenProperty 使用同一路径读取末级值，子属性按分量类型校验。
        using var path = new NodePath(Property);
        using var current = target.GetIndexed(path);
        if (current.VariantType == Variant.Type.Nil)
            throw new InvalidOperationException(
                $"Tween property node '{Name}' cannot read property '{Property}' on '{target.Name}'.");

        if (current.VariantType != TargetValue.VariantType
            && !IsNumericPair(current.VariantType, TargetValue.VariantType))
        {
            throw new InvalidOperationException(
                $"Tween property node '{Name}' target value type {TargetValue.VariantType} is incompatible with property '{Property}' of type {current.VariantType}.");
        }

        var tween = CreateTween();
        scope.Add(tween);
        tween.SetTrans(Trans);
        tween.SetEase(Ease);
        var tweener = tween.TweenProperty(target, path, TargetValue, Duration)
            ?? throw new InvalidOperationException($"Tween property node '{Name}' cannot tween '{Property}'.");
        if (AsRelative)
            tweener.AsRelative();

        return tween;
    }

    /// <summary>收集本片段的目标节点（供宿主订阅退出信号）。</summary>
    protected internal override void CollectTargets(List<Node> targets)
    {
        base.CollectTargets(targets);
        targets.Add(ResolveTarget());
    }

    /// <summary>判断两个 Variant 类型是否数值互通（Int/Float 视为同一组）。</summary>
    private static bool IsNumericPair(Variant.Type left, Variant.Type right)
    {
        return IsNumeric(left) && IsNumeric(right);
    }

    private static bool IsNumeric(Variant.Type type)
    {
        return type is Variant.Type.Int or Variant.Type.Float;
    }
}
