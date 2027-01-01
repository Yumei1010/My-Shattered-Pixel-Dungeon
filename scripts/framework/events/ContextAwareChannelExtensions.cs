// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using GFramework.Core.Events;
using GFramework.Godot.Extensions;
using MyShatteredPixelDungeon.scripts.framework.godot;
using Godot;
using MyShatteredPixelDungeon.global;

namespace MyShatteredPixelDungeon.scripts.framework.events;

/// <summary>节点在架构就绪后订阅频段。退树自动解绑，返回值可用于提前解绑。</summary>
public static class ContextAwareChannelExtensions
{
    private static void RequireLiveNode(Node owner)
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Use the channel service directly from background threads.");
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree() || owner.IsQueuedForDeletion())
            throw new InvalidOperationException("Channel operations require a live scene node.");
    }

    private static ChannelEventBus Channels(Node owner)
    {
        RequireLiveNode(owner);
        if (!GameEntryPoint.InitializationTask.IsCompletedSuccessfully)
            throw new InvalidOperationException("Wait for game initialization before using channels.");
        return GameEntryPoint.Architecture.Channels;
    }

    // 主线程直接通知。后台发布时，回到主线程后再核对当前入树周期及频段实例。
    public static IDisposable RegisterEvent<T>(this Node owner, string channel, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Bind(owner, Channels(owner).GetChannel(channel), handler);
    }

    public static IDisposable RegisterEvent<T>(this Node owner, EventChannel channel, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(handler);
        RequireLiveNode(owner);
        return Bind(owner, channel, handler);
    }

    private static IDisposable Bind<T>(Node owner, EventChannel channel, Action<T> handler)
    {
        bool detached = false;
        bool Active() => !Volatile.Read(ref detached) && !channel.IsDisposed;

        var token = channel.Subscribe<T>(message =>
        {
            if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            {
                MainThread.PostIfValid(owner, Active, () => handler(message));
                return;
            }

            if (Active() && !owner.IsQueuedForDeletion()) handler(message);
        });
        return new Subscription(() =>
        {
            Volatile.Write(ref detached, true);
            token.Dispose();
        }).DisposeWhenNodeExits(owner);
    }

    public static void SendEvent<T>(this Node owner, string channel, T value) =>
        Channels(owner).SendOnChannel(channel, value);

    public static void SendEvent<T>(this Node owner, string channel) where T : new() =>
        Channels(owner).SendOnChannel<T>(channel);

    public static bool SendEvent<T>(this Node owner, EventChannel channel, T value)
    {
        ArgumentNullException.ThrowIfNull(channel);
        RequireLiveNode(owner);
        return channel.Publish(value);
    }

    public static bool SendEvent<T>(this Node owner, EventChannel channel) where T : new()
    {
        ArgumentNullException.ThrowIfNull(channel);
        RequireLiveNode(owner);
        return channel.Publish<T>();
    }
}
