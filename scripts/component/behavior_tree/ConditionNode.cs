// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using Godot;

namespace MyShatteredPixelDungeon.scripts.component.behavior_tree;

/// <summary>
///     条件节点：判断某个条件是否成立，是行为树的叶子节点。
///     与动作节点的区别：条件节点只做判断、不产生副作用，通常放在序列开头做"闸门"。
///     支持两种绑定方式（二选一，委托优先于 Callable）：
///     <list type="bullet">
///         <item><description>在编辑器中把 <see cref="Condition" /> 设为任意节点的某个方法（返回 bool）</description></item>
///         <item><description>通过 <see cref="SetCondition" /> 注入 C# 委托（无参与带上下文共用一个规范槽，最后一次设置生效）</description></item>
///     </list>
/// </summary>
/// <remarks>
///     节点是配置投影：构建任务时读取当前绑定；运行期修改只影响下一次 Rebuild。
///     节点被释放后不再调用其用户委托；不支持返回值不会默认为成功。
/// </remarks>
[GlobalClass]
public partial class ConditionNode : BehaviorNode
{
    private Func<BehaviorContext, bool>? _conditionSlot;

    /// <summary>
    ///     要调用的 Godot 方法（返回 bool）。
    /// </summary>
    /// <remarks>委托槽非空时优先使用委托；运行期修改只影响下一次 Rebuild。</remarks>
    [Export]
    public Callable Condition { get; set; }

    /// <summary>通过 C# 委托注入条件判断（覆盖已有委托设置）。</summary>
    public void SetCondition(Func<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _conditionSlot = _ => condition();
    }

    /// <summary>通过带执行上下文的委托注入条件判断（可读取 <see cref="BehaviorContext.Delta" /> 与黑板）。</summary>
    public void SetCondition(Func<BehaviorContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _conditionSlot = condition;
    }

    /// <summary>构建条件任务：绑定当前委托槽或 Callable，并挂失效守卫。</summary>
    protected internal override BehaviorTask BuildTaskCore()
    {
        string builtName = Name;
        var slot = _conditionSlot;
        var callable = Condition;
        var task = new ConditionTask(context =>
        {
            if (!GodotObject.IsInstanceValid(this))
                throw new InvalidOperationException($"Condition node '{builtName}' was freed during execution.");

            if (slot is not null)
                return slot(context);

            using var result = CallParameterless(callable);
            return ToBool(result);
        });

        return task;
    }

    /// <summary>
    ///     把 Godot 方法的返回值转换为条件成立与否：bool 原样；void（Nil）视为不成立；
    ///     其他类型抛出异常（不默认为成功）。
    /// </summary>
    private static bool ToBool(Variant result)
    {
        return result.VariantType switch
        {
            Variant.Type.Bool => result.AsBool(),
            Variant.Type.Nil => false,
            _ => throw new InvalidOperationException(
                $"Condition callable returned an unsupported return type: {result.VariantType}."),
        };
    }
}
