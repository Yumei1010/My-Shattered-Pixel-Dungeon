// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.framework.events;

/// <summary>
///     每个架构独立持有的频段总线。固定频段按名称懒创建，临时会话传递实例句柄。
///     回调在发布线程同步执行，访问 Godot 节点时使用节点订阅扩展。
/// </summary>
public sealed class ChannelEventBus : IDisposable
{
    private readonly ChannelScope _root = new("root");

    /// <summary>仅统计根级命名频段，子作用域拥有各自的名字空间。</summary>
    public IReadOnlyCollection<string> ChannelNames => _root.ChannelNames;
    public int ChannelCount => _root.ChannelCount;

    /// <summary>独占创建一个根频段；同名的旧订阅和发送接口也能访问它。</summary>
    public EventChannel CreateChannel(string name) => _root.CreateChannel(name);

    public ChannelScope CreateScope(string name) => _root.CreateScope(name);

    public IDisposable RegisterOnChannel<T>(string channel, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return GetChannel(channel).Subscribe(handler);
    }

    public void SendOnChannel<T>(string channel, T eventData) => GetChannel(channel).Publish(eventData);

    public void SendOnChannel<T>(string channel) where T : new() => GetChannel(channel).Publish<T>();

    public bool ContainsChannel(string channel) => _root.ContainsChannel(channel);

    public bool RemoveChannel(string channel) => _root.RemoveChannel(channel);

    /// <summary>关闭所有根频段及子作用域，保留总线供下一局使用。</summary>
    public void ClearChannels() => _root.ClearChannels();

    internal EventChannel GetChannel(string channel) => _root.GetOrCreate(channel);

    public void Dispose() => _root.Dispose();
}
