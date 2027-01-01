using GFramework.Core.Events;

namespace MyShatteredPixelDungeon.scripts.framework.events;

/// <summary>绑定单次创建的频段。关闭后旧生产者无法按名称找到或重建下一次会话。</summary>
public sealed class EventChannel : IDisposable
{
    private volatile ChannelScope? _owner;
    private volatile EventBus? _bus = new();

    internal EventChannel(string name, ChannelScope owner)
    {
        Name = name;
        _owner = owner;
    }

    public string Name { get; }
    public bool IsDisposed => _bus is null;

    public IDisposable Subscribe<T>(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var bus = _bus;
        ObjectDisposedException.ThrowIf(bus is null, this);
        return bus.Subscribe<T>(e =>
        {
            // 有订阅者在本次发布期间关闭了会话时，跳过快照中尚未开始的回调。
            if (!IsDisposed) handler(e);
        });
    }

    /// <summary>频段已关闭时返回 false。已进入的回调由调用方负责协作取消。</summary>
    public bool Publish<T>(T value)
    {
        var bus = _bus;
        if (bus is null) return false;
        bus.Publish(value);
        return true;
    }

    public bool Publish<T>() where T : new() => !IsDisposed && Publish(new T());

    public void Dispose() => _owner?.RemoveChannel(Name, this);

    internal void Close()
    {
        _bus = null;
        _owner = null;
    }
}
