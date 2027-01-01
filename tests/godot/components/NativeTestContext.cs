// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;

namespace MyShatteredPixelDungeon.GodotTests;

/// <summary>
///     原生测试执行上下文：帧等待、时间等待、节点登记清理与断言辅助。
/// </summary>
/// <remarks>
///     <para>等待机制使用 <c>process_frame</c> 信号与场景树计时器，不把被测对象的
///     完成信号当超时兜底；每个用例另有独立看门狗（见 <see cref="ComponentTestRunner" />）。</para>
///     <para>计时断言应使用帧数或显式等待时间，并允许合理帧误差。</para>
/// </remarks>
public sealed class NativeTestContext
{
    private readonly Node _runner;
    private readonly List<Node> _trackedNodes = [];

    /// <summary>创建执行上下文。</summary>
    /// <param name="runner">宿主根节点（用例创建的节点默认挂到它下面）。</param>
    public NativeTestContext(Node runner)
    {
        _runner = runner;
    }

    /// <summary>宿主根节点（用例创建的节点默认挂到它下面）。</summary>
    public Node Runner => _runner;

    /// <summary>当前场景树。</summary>
    public SceneTree Tree => _runner.GetTree();

    /// <summary>登记需要清理的节点；宿主在用例结束后统一释放。</summary>
    /// <returns>登记的节点（便于链式使用）。</returns>
    public T AddNode<T>(T node) where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        _trackedNodes.Add(node);
        return node;
    }

    /// <summary>等待若干个 process 帧。</summary>
    public async Task WaitFrames(int count)
    {
        for (var i = 0; i < count; i++)
            await Runner.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>等待若干秒（按引擎处理时间，不受 timescale 影响的墙钟等待另用 <see cref="WaitWallSeconds" />）。</summary>
    public async Task WaitSeconds(double seconds)
    {
        var timer = Tree.CreateTimer(seconds, processAlways: false, processInPhysics: false, ignoreTimeScale: false);
        await Runner.ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
    }

    /// <summary>等待若干秒（墙钟时间，不受 timescale 影响）。</summary>
    public async Task WaitWallSeconds(double seconds)
    {
        var timer = Tree.CreateTimer(seconds, processAlways: false, processInPhysics: false, ignoreTimeScale: true);
        await Runner.ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
    }

    /// <summary>断言相等；失败时消息包含用例语境、期望与实际。</summary>
    public void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"[{what}] expected: {expected}, actual: {actual}");
    }

    /// <summary>断言条件成立；失败时消息包含用例语境与说明。</summary>
    public void True(bool condition, string what, string detail = "")
    {
        if (!condition)
            throw new InvalidOperationException($"[{what}] expected true, actual false{(detail.Length > 0 ? $" ({detail})" : string.Empty)}");
    }

    /// <summary>断言条件不成立；失败时消息包含用例语境与说明。</summary>
    public void False(bool condition, string what, string detail = "")
        => True(!condition, what, detail);

    /// <summary>断言抛出指定类型的异常。</summary>
    public void Throws<TException>(Action action, string what) where TException : Exception
        => Throws<TException>(() =>
        {
            action();
            return (object?)null;
        }, what);

    /// <summary>断言抛出指定类型的异常并返回该异常（供进一步检查消息）。</summary>
    public TException Throws<TException>(Func<object?> action, string what) where TException : Exception
    {
        try
        {
            _ = action();
        }
        catch (Exception error) when (error is TException expected)
        {
            return expected;
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                $"[{what}] expected {typeof(TException).Name}, actual {error.GetType().Name}: {error.Message}");
        }

        throw new InvalidOperationException($"[{what}] expected {typeof(TException).Name}, but no exception was thrown");
    }

    /// <summary>释放本用例登记的全部节点（幂等）。</summary>
    internal void Cleanup()
    {
        foreach (var node in _trackedNodes)
        {
            if (GodotObject.IsInstanceValid(node))
                node.Free();
        }

        _trackedNodes.Clear();
    }
}
