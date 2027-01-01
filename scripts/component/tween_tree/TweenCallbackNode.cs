using Godot;

namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>在序列或并行片段中执行一次同步的表现层回调。每次播放开始时固定本次绑定。</summary>
[GlobalClass]
public partial class TweenCallbackNode : TweenNode
{
    /// <summary>无参 Godot 方法或 <see cref="Callable.From(Action)"/> 创建的委托。</summary>
    [Export]
    public Callable Callback { get; set; }

    /// <summary>绑定 C# 回调。回调抛出的异常由本次播放以 Failed 交付。</summary>
    public void SetCallback(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        Callback = Callable.From(callback);
    }

    protected internal override Tween BuildTween(List<Tween> scope)
    {
        var callback = Callback;
        Validate(callback);
        Node? owner = GetParent();
        while (owner is not null && owner is not TweenTree)
            owner = owner.GetParent();

        if (owner is not TweenTree tree)
            throw new InvalidOperationException($"Tween callback node '{Name}' has no playback host.");

        var tween = CreateTween();
        scope.Add(tween);
        tween.TweenCallback(tree.BindCallback(() =>
        {
            Validate(callback);
            // 托管委托直接调用，避免异常在 Godot 的 Callable 边界被日志代替。
            if (callback.Delegate is Action action)
                action();
            else
                callback.Call();
        }));
        return tween;
    }

    protected internal override void CollectTargets(List<Node> targets)
    {
        base.CollectTargets(targets);
        if (Callback.Target is Node target)
            targets.Add(target);
    }

    private static void Validate(Callable callback)
    {
        var target = callback.Target;
        if (target is not null && (!GodotObject.IsInstanceValid(target) || target.IsQueuedForDeletion()))
            throw new InvalidOperationException("Tween callback target is unavailable.");

        if (callback.Delegate is Action)
            return;

        if (callback.Delegate is not null || target is null || callback.Method is null
            || !target.HasMethod(callback.Method) || target.GetMethodArgumentCount(callback.Method) != 0)
            throw new InvalidOperationException("Tween callback requires an existing parameterless method or Action.");
    }
}
