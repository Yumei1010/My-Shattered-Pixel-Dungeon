// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     Tween 动画树根节点：唯一的播放宿主，管理每次播放的独立会话与唯一终态。
/// </summary>
/// <remarks>
///     <para>目标 API：<see cref="Play" /> / <see cref="PlayAsync" /> / <see cref="Stop" /> / <see cref="Kill" /> /
///     <see cref="Pause" /> / <see cref="Resume" />。每次播放返回独立 <see cref="TweenPlayback" /> 句柄，
///     结果区分 Completed、Cancelled、Replaced、OwnerExited、Failed（Failed 才携带原始错误）。</para>
///     <para>终态规则：再次 Play 新请求开始即终止旧请求（旧 Replaced、新独立，即使新请求构建失败旧会话仍是
///     Replaced）；Stop/Kill/句柄取消/token 取消 → Cancelled（属性停在当前值）；宿主退出/释放 → OwnerExited；
///     目标失效、配置或构建失败 → Failed。Pause 不结算，Resume 恢复原会话。
///     完成与取消竞争时只有一个终态，胜负以主线程处理顺序为准：取消请求本身不等于已取消。</para>
///     <para>构建纪律：每个创建的 Tween 在进一步追加片段前进入本次播放的构建作用域，任意一步失败统一
///     Kill 已创建资源；空树/空组合/错误目标/非法参数按配置错误 Failed，不悄悄降级。</para>
///     <para>会话订阅完成信号与目标退出信号；结束时断开连接、释放取消注册、Kill 所属 Tween 并清空引用，
///     不只等待 Finished，也不遗留上一次播放的等待者。token 回调可能在线程池触发：只记录取消请求并投递
///     主线程清理，Kill/断开信号等引擎操作都在主线程；已排队的回调会校验实例与会话身份。</para>
///     <para>不默认暴露无限循环播放；本轮只验收有限动画。必须在主线程调用播放与控制方法。</para>
/// </remarks>
[GlobalClass]
public partial class TweenTree : TweenNode
{
    /// <summary>一次播放的会话状态：根 Tween、终态结算、信号订阅与取消注册。</summary>
    private sealed class Session
    {
        public required TaskCompletionSource<TweenPlaybackResult> Completion;
        public readonly List<Tween> Tweens = [];
        public Tween? Root => Tweens.FirstOrDefault();
        public readonly List<(GodotObject Source, StringName Signal, Callable Handler)> Connections = [];
        public CancellationTokenRegistration TokenRegistration;
        public bool Settled;
        public volatile bool CancelRequested;
        public bool DependencyExited;
    }

    private readonly Lock _gate = new();
    private Session? _current;

    /// <summary>是否有进行中的播放会话（含暂停，不含已结算）。</summary>
    public bool IsPlaying => _current is not null && !_current.Settled;

    /// <summary>开始播放动画树；若正在播放，旧会话结算为 Replaced。</summary>
    /// <returns>本次播放的独立句柄（完成等待 + 只针对本次的取消）。</returns>
    public TweenPlayback Play() => PlayCore(null);

    /// <summary>开始播放并等待本次播放唯一终态；<paramref name="cancellationToken" /> 只取消本次播放。</summary>
    public async Task<TweenPlaybackResult> PlayAsync(CancellationToken cancellationToken = default)
    {
        var playback = PlayCore(cancellationToken);
        return await playback.Completion;
    }

    /// <summary>停止播放：终止并保留属性当前值，会话结算为 Cancelled；无播放时无操作。</summary>
    public void Stop() => SettleCurrentAsCancelled();

    /// <summary>立即终止播放：与 <see cref="Stop" /> 同义（终止并保留当前值）；无播放时无操作。</summary>
    public void Kill() => SettleCurrentAsCancelled();

    /// <summary>暂停当前播放：不结算，暂停推进；无播放时无操作。</summary>
    public void Pause()
    {
        if (_current?.Root is { } tween && tween.IsValid())
            tween.Pause();
    }

    /// <summary>恢复当前播放：回到原会话，不新建播放；无播放时无操作。</summary>
    public void Resume()
    {
        if (_current?.Root is { } tween && tween.IsValid())
            tween.Play();
    }

    /// <summary>宿主退出场景树：会话结算为 OwnerExited，由退出路径完成清理与结算。</summary>
    public override void _ExitTree()
    {
        var session = _current;
        if (session is not null && !session.Settled)
            SettleSession(session, TweenPlaybackResult.OwnerExited());
    }

    /// <summary>开始一次播放会话。</summary>
    private TweenPlayback PlayCore(CancellationToken? token)
    {
        // 新请求开始即终止旧请求：旧会话 Replaced（清理与结算先行），新会话独立
        var previous = _current;
        if (previous is not null)
            SettleSession(previous, TweenPlaybackResult.Replaced());

        var session = new Session
        {
            Completion = new TaskCompletionSource<TweenPlaybackResult>(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        _current = session;

        var playback = new TweenPlayback(session.Completion.Task, () => RequestCancel(session));
        try
        {
            if (token is { IsCancellationRequested: true })
            {
                SettleSession(session, TweenPlaybackResult.Cancelled());
                return playback;
            }

            if (!IsInsideTree() || IsQueuedForDeletion())
                throw new InvalidOperationException($"Tween tree '{Name}' must be inside the scene tree to play.");

            if (token is { CanBeCanceled: true } cancellable)
                session.TokenRegistration = cancellable.Register(() => RequestCancel(session));

            // 构建、解析依赖和挂接信号共用清理路径，包括只完成一部分订阅的情况。
            var root = BuildPlayback(session.Tweens);
            Subscribe(session, root, Tween.SignalName.Finished, Callable.From(() => OnRootFinished(session)));
            foreach (var target in CollectTargets().Distinct())
            {
                if (ReferenceEquals(target, this))
                    continue;

                if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree() || target.IsQueuedForDeletion())
                    throw new InvalidOperationException($"Tween tree '{Name}' has an unavailable target.");

                Subscribe(session, target, Node.SignalName.TreeExited, Callable.From(() => OnTargetExited(session, target)));
            }
        }
        catch (Exception error)
        {
            SettleSession(session, TweenPlaybackResult.Failed(
                $"Building the tween playback failed: {error.Message}", error));
        }

        return playback;
    }

    private static void Subscribe(Session session, GodotObject source, StringName signal, Callable handler)
    {
        var error = source.Connect(signal, handler);
        if (error != Error.Ok)
            throw new InvalidOperationException($"Connecting tween signal '{signal}' failed: {error}.");

        session.Connections.Add((source, signal, handler));
    }

    /// <summary>把回调绑定到构建时的会话。回调内部即使重播或停止，也不会结算新会话。</summary>
    internal Callable BindCallback(Action callback)
    {
        var session = _current ?? throw new InvalidOperationException("No active tween playback.");
        return Callable.From(() =>
        {
            if (!CanAdvance(session))
                return;
            try
            {
                callback();
                if (session.CancelRequested)
                    CancelSession(session);
            }
            catch (Exception error)
            {
                SettleSession(session, TweenPlaybackResult.Failed(
                    $"Tween callback failed: {error.Message}", error));
            }
        });
    }

    /// <summary>根节点不作为片段被嵌入；播放只经 Play/PlayAsync 入口。</summary>
    protected internal override Tween BuildTween(List<Tween> scope) =>
        throw new InvalidOperationException(
            $"Tween tree root '{Name}' cannot be built as a fragment; play it via Play/PlayAsync.");

    /// <summary>构建本次播放的根 Tween：顶层子节点按顺序嵌入。</summary>
    private Tween BuildPlayback(List<Tween> created)
    {
        var children = ChildNodes;
        if (children.Count == 0)
            throw new InvalidOperationException($"Tween tree '{Name}' has no fragments to play.");

        var root = CreateTween();
        created.Add(root);
        var first = true;
        foreach (var child in children)
        {
            if (!first)
                root.Chain();

            root.TweenSubtween(child.BuildTween(created));
            first = false;
        }

        return root;
    }

    /// <summary>根 Tween 自然结束：先完成清理与结算 → Completed；后续取消无操作。</summary>
    private void OnRootFinished(Session session)
    {
        if (CanAdvance(session))
            SettleSession(session, TweenPlaybackResult.Completed());
    }

    /// <summary>目标/片段退出场景树：本次播放结算为 Failed。</summary>
    private void OnTargetExited(Session session, Node target)
    {
        if (!ReferenceEquals(_current, session))
            return;

        // 子片段先于宿主退出；等待同一轮退出完成，让宿主的 OwnerExited 结果优先。
        var targetName = target.Name.ToString();
        session.DependencyExited = true;
        Callable.From(() =>
        {
            if (!ReferenceEquals(_current, session) || session.Settled)
                return;
            SettleSession(session, TweenPlaybackResult.Failed(
                $"Target '{targetName}' left the scene tree during playback."));
        }).CallDeferred();
    }

    /// <summary>请求取消一次播放（可能从线程池的 token 回调进入）：记录请求并投递主线程清理。</summary>
    private void RequestCancel(Session session)
    {
        lock (_gate)
        {
            if (session.Settled || session.CancelRequested)
                return;

            session.CancelRequested = true;
        }

        Callable.From(() => CancelSession(session)).CallDeferred();
    }

    // 同一帧的并行片段可能先于延迟取消执行。推进或完成前先消费已登记的请求。
    private bool CanAdvance(Session session)
    {
        if (!ReferenceEquals(_current, session) || session.Settled || session.DependencyExited)
            return false;
        if (!session.CancelRequested)
            return true;

        CancelSession(session);
        return false;
    }

    private void CancelSession(Session session)
    {
        if (ReferenceEquals(_current, session))
            SettleSession(session, TweenPlaybackResult.Cancelled());
    }

    /// <summary>把当前会话结算为 Cancelled（Stop/Kill 统一为终止并保留属性当前值）。</summary>
    private void SettleCurrentAsCancelled()
    {
        var session = _current;
        if (session is null || session.Settled)
            return;

        SettleSession(session, TweenPlaybackResult.Cancelled());
    }

    /// <summary>结算一次会话：断开信号 → 终止资源 → 清引用 → 交付结果（只结算一次）。</summary>
    private void SettleSession(Session session, TweenPlaybackResult result)
    {
        lock (_gate)
        {
            if (session.Settled)
                return;

            session.Settled = true;
        }

        // 单个对象的清理故障不能中断其他资源的回收，也不能覆盖原始故障。
        void Release(Action release)
        {
            try
            {
                release();
            }
            catch (Exception error)
            {
                if (result.Outcome != TweenPlaybackOutcome.Failed)
                    result = TweenPlaybackResult.Failed($"Tween cleanup failed: {error.Message}", error);
                else
                    GD.PushWarning($"Secondary tween cleanup failure: {error}");
            }
        }

        try
        {
            foreach (var (source, signal, handler) in session.Connections)
                Release(() =>
                {
                    if (GodotObject.IsInstanceValid(source) && source.IsConnected(signal, handler))
                        source.Disconnect(signal, handler);
                });

            foreach (var tween in session.Tweens)
                Release(() =>
                {
                    if (GodotObject.IsInstanceValid(tween) && tween.IsValid())
                        tween.Kill();
                });

            Release(session.TokenRegistration.Dispose);
        }
        finally
        {
            session.Connections.Clear();
            session.Tweens.Clear();
            session.TokenRegistration = default;
            if (ReferenceEquals(_current, session))
                _current = null;

            session.Completion.TrySetResult(result);
        }
    }

    /// <summary>收集本次播放涉及的全部目标节点（供宿主订阅退出信号）。</summary>
    private List<Node> CollectTargets()
    {
        var targets = new List<Node>();
        foreach (var child in ChildNodes)
            child.CollectTargets(targets);

        return targets;
    }
}
