namespace MyShatteredPixelDungeon.scripts.system.run;

/// <summary>
/// 单局顶层操作串行门：外部并发请求按序排队；同一顶层操作内的嵌套异步调用通过 AsyncLocal 重入，避免自锁。
/// </summary>
public sealed class RunOperationGate : IDisposable
{
    private sealed class ActiveScope(RunOperationGate owner)
    {
        public RunOperationGate Owner { get; } = owner;
        public volatile bool IsActive = true;
    }

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly AsyncLocal<ActiveScope?> _currentScope = new();
    private int _disposed;

    public bool IsInsideCurrentOperation =>
        _currentScope.Value is { IsActive: true } scope && ReferenceEquals(scope.Owner, this);

    public async Task ExecuteAsync(Func<Task> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (IsInsideCurrentOperation)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await operation().ConfigureAwait(false);
            return;
        }

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        var scope = new ActiveScope(this);
        _currentScope.Value = scope;
        try
        {
            await operation().ConfigureAwait(false);
        }
        finally
        {
            scope.IsActive = false;
            _currentScope.Value = null;
            _semaphore.Release();
        }
    }

    public async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (IsInsideCurrentOperation)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await operation().ConfigureAwait(false);
        }

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        var scope = new ActiveScope(this);
        _currentScope.Value = scope;
        try
        {
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            scope.IsActive = false;
            _currentScope.Value = null;
            _semaphore.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _semaphore.Dispose();
    }
}
