namespace MyShatteredPixelDungeon.scripts.framework.events;

/// <summary>
///     会话的频段所有者。作用域名仅供诊断，同名弹窗也可以同时存在。
///     关闭时递归关闭子作用域，不影响父级与兄弟节点。
/// </summary>
public sealed class ChannelScope : IDisposable
{
    // 整棵树只在变动归属关系时使用同一把锁，发布与执行用户回调均不持锁。
    private readonly Lock _gate;
    private readonly HashSet<ChannelScope> _children = [];
    private readonly Dictionary<string, EventChannel> _channels = new(StringComparer.Ordinal);
    private ChannelScope? _parent;
    private volatile bool _disposed;

    internal ChannelScope(string name, ChannelScope? parent = null)
    {
        Name = name;
        _parent = parent;
        _gate = parent?._gate ?? new Lock();
    }

    public string Name { get; }
    public bool IsDisposed => _disposed;

    public int ChannelCount
    {
        get { lock (_gate) return _channels.Count; }
    }

    public IReadOnlyCollection<string> ChannelNames
    {
        get { lock (_gate) return _channels.Keys.ToArray(); }
    }

    public ChannelScope CreateScope(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var child = new ChannelScope(name, this);
            _children.Add(child);
            return child;
        }
    }

    /// <summary>同一作用域内每个名称只有一个所有者。共享时传递已有句柄。</summary>
    public EventChannel CreateChannel(string name) => GetOrCreate(name, exclusive: true);

    internal EventChannel GetOrCreate(string name, bool exclusive = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_channels.TryGetValue(name, out var existing))
            {
                if (exclusive)
                    throw new InvalidOperationException($"Channel '{name}' already exists in scope '{Name}'.");
                return existing;
            }

            var channel = new EventChannel(name, this);
            _channels.Add(name, channel);
            return channel;
        }
    }

    internal bool ContainsChannel(string name)
    {
        lock (_gate) return !string.IsNullOrEmpty(name) && _channels.ContainsKey(name);
    }

    internal bool RemoveChannel(string name, EventChannel? expected = null)
    {
        lock (_gate)
        {
            if (string.IsNullOrEmpty(name) || !_channels.TryGetValue(name, out var current) ||
                (expected != null && !ReferenceEquals(expected, current)))
                return false;

            _channels.Remove(name);
            current.Close();
            return true;
        }
    }

    internal void ClearChannels()
    {
        lock (_gate) CloseContents();
    }

    // 已持有整棵树的锁。遍历期间子作用域只断开父引用，不改动父级集合。
    private void CloseContents()
    {
        foreach (var channel in _channels.Values)
            channel.Close();
        _channels.Clear();
        foreach (var child in _children)
            child.CloseTree();
        _children.Clear();
    }

    private void CloseTree()
    {
        _parent = null;
        CloseContents();
        _disposed = true;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _parent?._children.Remove(this);
            CloseTree();
        }
    }
}
