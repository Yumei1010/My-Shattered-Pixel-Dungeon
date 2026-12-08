namespace MyShatteredPixelDungeon.scripts.system.run;

public enum RunGatePhase
{
    None = 0,
    ExecutingBody = 1,
    PublishingNotifications = 2
}

/// <summary>
/// 单局顶层操作串行门：
/// 1. 外部并发请求与通知阶段触发的新顶层请求均在 SemaphoreSlim 上 FIFO 排队，不得提前重入；
/// 2. 内部只读 Query 与原子 Command 不经过此门，可自由组合且无自锁；
/// 3. 根操作执行体期间误嵌套的外部入口由调用方识别 IsExecutingBody 后拒绝并将拒绝回包延迟至根操作终结后发送。
/// </summary>
public sealed class RunOperationGate : IDisposable
{
    public sealed class GateLease
    {
        private readonly RunOperationGate _owner;
        private readonly Queue<Action> _deferredPostRootActions = new();
        private volatile bool _isActive = true;
        private int _phase = (int)RunGatePhase.ExecutingBody;

        internal GateLease(RunOperationGate owner)
        {
            _owner = owner;
        }

        internal RunOperationGate Owner => _owner;
        internal bool IsActive => _isActive;
        public RunGatePhase Phase => (RunGatePhase)Volatile.Read(ref _phase);

        public void EnterExecutingBody() => Volatile.Write(ref _phase, (int)RunGatePhase.ExecutingBody);

        public void EnterPublishingNotifications() => Volatile.Write(ref _phase, (int)RunGatePhase.PublishingNotifications);

        internal void EnqueueDeferredPostRootAction(Action action)
        {
            lock (_deferredPostRootActions)
            {
                _deferredPostRootActions.Enqueue(action);
            }
        }

        public IReadOnlyList<Action> DrainDeferredPostRootActions()
        {
            lock (_deferredPostRootActions)
            {
                if (_deferredPostRootActions.Count == 0)
                    return Array.Empty<Action>();

                var drained = _deferredPostRootActions.ToArray();
                _deferredPostRootActions.Clear();
                return drained;
            }
        }

        internal void Deactivate() => _isActive = false;
    }

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly AsyncLocal<GateLease?> _currentLease = new();
    private int _disposed;

    public RunGatePhase CurrentPhase =>
        TryGetActiveLease(out var lease) ? lease.Phase : RunGatePhase.None;

    public bool IsExecutingBody => CurrentPhase == RunGatePhase.ExecutingBody;

    public bool IsPublishingNotifications => CurrentPhase == RunGatePhase.PublishingNotifications;

    public bool TryEnqueueIfExecutingBody(Action deferredPostRootAction)
    {
        ArgumentNullException.ThrowIfNull(deferredPostRootAction);
        if (!TryGetActiveLease(out var lease) || lease.Phase != RunGatePhase.ExecutingBody)
            return false;

        lease.EnqueueDeferredPostRootAction(deferredPostRootAction);
        return true;
    }

    /// <summary>
    /// 以全新顶层外部请求身份排队获取串行门；在通知阶段调用时会清空当前异步流的旧租约并排队等待当前根操作彻底释放锁。
    /// </summary>
    public async Task ExecuteExclusiveRootAsync(Func<GateLease, Task> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        // 若从通知回调发起新顶层请求，剥离当前异步流继承的旧租约，确保不会误判为重入。
        _currentLease.Value = null;

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        var lease = new GateLease(this);
        _currentLease.Value = lease;
        try
        {
            await operation(lease).ConfigureAwait(false);
        }
        finally
        {
            lease.Deactivate();
            _currentLease.Value = null;
            _semaphore.Release();
        }
    }

    private bool TryGetActiveLease(out GateLease lease)
    {
        var current = _currentLease.Value;
        if (current is { IsActive: true } && ReferenceEquals(current.Owner, this))
        {
            lease = current;
            return true;
        }

        lease = null!;
        return false;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _semaphore.Dispose();
    }
}
