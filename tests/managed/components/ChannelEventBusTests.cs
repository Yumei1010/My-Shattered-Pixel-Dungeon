// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.constants;
using MyShatteredPixelDungeon.scripts.framework.events;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     频段事件总线测试。
///     验证：不同频段同名事件互不干扰、同频段多订阅者、取消订阅。
/// </summary>
public class ChannelEventBusTests
{
    /// <summary>
    ///     测试事件（带数据）。
    /// </summary>
    private sealed class TestEvent
    {
        public required string Value { get; init; }
    }

    /// <summary>
    ///     测试标记事件（无数据）。
    /// </summary>
    private sealed class MarkerEvent;

    [Fact]
    public void Send_ToChannel_OnlyNotifiesThatChannelSubscribers()
    {
        var bus = new ChannelEventBus();
        var gameplayReceived = new List<string>();
        var uiReceived = new List<string>();

        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Gameplay, e => gameplayReceived.Add(e.Value));
        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Ui, e => uiReceived.Add(e.Value));

        bus.SendOnChannel(ChannelConstants.Gameplay, new TestEvent { Value = "player-died" });

        Assert.Equal(new[] { "player-died" }, gameplayReceived);
        Assert.Empty(uiReceived);
    }

    [Fact]
    public void Send_ToMultipleChannels_NotifiesRespectiveSubscribers()
    {
        var bus = new ChannelEventBus();
        var gameplayReceived = new List<string>();
        var uiReceived = new List<string>();

        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Gameplay, e => gameplayReceived.Add(e.Value));
        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Ui, e => uiReceived.Add(e.Value));

        bus.SendOnChannel(ChannelConstants.Gameplay, new TestEvent { Value = "a" });
        bus.SendOnChannel(ChannelConstants.Ui, new TestEvent { Value = "b" });

        Assert.Equal(new[] { "a" }, gameplayReceived);
        Assert.Equal(new[] { "b" }, uiReceived);
    }

    [Fact]
    public void SameChannel_MultipleSubscribers_AllReceive()
    {
        var bus = new ChannelEventBus();
        var received1 = new List<string>();
        var received2 = new List<string>();

        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Gameplay, e => received1.Add(e.Value));
        bus.RegisterOnChannel<TestEvent>(ChannelConstants.Gameplay, e => received2.Add(e.Value));

        bus.SendOnChannel(ChannelConstants.Gameplay, new TestEvent { Value = "x" });

        Assert.Equal(new[] { "x" }, received1);
        Assert.Equal(new[] { "x" }, received2);
    }

    [Fact]
    public void Dispose_StopsReceiving()
    {
        var bus = new ChannelEventBus();
        var received = new List<string>();

        var unReg = bus.RegisterOnChannel<TestEvent>(ChannelConstants.Gameplay, e => received.Add(e.Value));
        bus.SendOnChannel(ChannelConstants.Gameplay, new TestEvent { Value = "before" });

        unReg.Dispose();
        bus.SendOnChannel(ChannelConstants.Gameplay, new TestEvent { Value = "after" });

        Assert.Equal(new[] { "before" }, received);
    }

    [Fact]
    public void MarkerEvent_NoData_SendsToChannel()
    {
        var bus = new ChannelEventBus();
        var gameplayFired = false;
        var uiFired = false;

        bus.RegisterOnChannel<MarkerEvent>(ChannelConstants.Gameplay, _ => gameplayFired = true);
        bus.RegisterOnChannel<MarkerEvent>(ChannelConstants.Ui, _ => uiFired = true);

        bus.SendOnChannel<MarkerEvent>(ChannelConstants.Gameplay);

        Assert.True(gameplayFired);
        Assert.False(uiFired);
    }

    [Fact]
    public void CustomChannel_Works()
    {
        var bus = new ChannelEventBus();
        var received = new List<string>();

        bus.RegisterOnChannel<TestEvent>("MyCustomChannel", e => received.Add(e.Value));
        bus.SendOnChannel("MyCustomChannel", new TestEvent { Value = "custom" });

        Assert.Equal(new[] { "custom" }, received);
    }

    [Fact]
    public void SameChannel_DifferentOwnersAndOldTokensAreIsolated()
    {
        var a = new ChannelEventBus();
        var b = new ChannelEventBus();
        const string room = "room-1";
        var received = new List<int>();
        using var old = a.RegisterOnChannel<int>(room, _ => received.Add(-1));
        using var other = b.RegisterOnChannel<int>(room, _ => received.Add(-2));
        Assert.True(a.RemoveChannel(room));
        using var fresh = a.RegisterOnChannel<int>(room, received.Add);
        old.Dispose();
        a.SendOnChannel(room, 5);
        Assert.Equal(new[] { 5 }, received);
        b.SendOnChannel(room, 7);
        Assert.Equal(new[] { 5, -2 }, received);
    }

    [Fact]
    public void RuntimeChannelCreation_IsLazy()
    {
        var bus = new ChannelEventBus();
        Assert.Equal(0, bus.ChannelCount);

        bus.SendOnChannel("runtime-channel", new TestEvent { Value = "x" });

        Assert.Equal(1, bus.ChannelCount);
        Assert.True(bus.ContainsChannel("runtime-channel"));
        Assert.Contains("runtime-channel", bus.ChannelNames);
    }

    [Fact]
    public void RemoveChannel_DropsSubscribers_AndRecreatesFresh()
    {
        var bus = new ChannelEventBus();
        var received = new List<string>();
        bus.RegisterOnChannel<TestEvent>("room-1", e => received.Add(e.Value));

        bus.SendOnChannel("room-1", new TestEvent { Value = "first" });
        Assert.Single(received);

        Assert.True(bus.RemoveChannel("room-1"));
        Assert.False(bus.ContainsChannel("room-1"));
        Assert.False(bus.RemoveChannel("room-1"));   // 幂等：移除不存在的频段返回 false

        // 移除后同名频段为全新实例，旧订阅者不再收到（Send 会懒创建新实例）
        bus.SendOnChannel("room-1", new TestEvent { Value = "second" });
        Assert.Single(received);
        Assert.True(bus.ContainsChannel("room-1"));  // 已重建为新实例
    }

    [Fact]
    public void ClearChannels_RemovesAllChannels()
    {
        var bus = new ChannelEventBus();
        bus.SendOnChannel("c1", new TestEvent { Value = "a" });
        bus.SendOnChannel("c2", new TestEvent { Value = "b" });
        Assert.Equal(2, bus.ChannelCount);

        bus.ClearChannels();

        Assert.Equal(0, bus.ChannelCount);
        Assert.Empty(bus.ChannelNames);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void EmptyChannel_Throws(string? channel)
    {
        var bus = new ChannelEventBus();

        // 用 ThrowsAny 兼容 ArgumentNullException（ArgumentException 的派生类型）
        Assert.ThrowsAny<ArgumentException>(() => bus.SendOnChannel(channel!, new TestEvent { Value = "x" }));
        Assert.ThrowsAny<ArgumentException>(() => bus.RegisterOnChannel<TestEvent>(channel!, _ => { }));
    }

    [Fact]
    public void ConcurrentChannelCreation_IsThreadSafe()
    {
        var bus = new ChannelEventBus();

        Parallel.For(0, 200, i => bus.SendOnChannel($"room-{i % 20}", new TestEvent { Value = i.ToString() }));

        Assert.Equal(20, bus.ChannelCount);
    }

    [Fact]
    public void OwnedChannel_SharesRootNameButNeverRevivesOrTargetsReplacement()
    {
        using var bus = new ChannelEventBus();
        using var old = bus.CreateChannel("inventory");
        var received = new List<int>();
        using var first = old.Subscribe<int>(received.Add);
        using var legacy = bus.RegisterOnChannel<int>(old.Name, e => received.Add(-e));
        Assert.Throws<InvalidOperationException>(() => bus.CreateChannel(old.Name));
        bus.SendOnChannel(old.Name, 1);
        Assert.True(old.Publish(2));
        Assert.Equal(new[] { 1, -1, 2, -2 }, received);

        Assert.True(bus.RemoveChannel(old.Name));
        Assert.True(old.IsDisposed);
        Assert.False(old.Publish(3));
        Assert.False(old.Publish<MarkerEvent>());
        Assert.Throws<ObjectDisposedException>(() => old.Subscribe<int>(received.Add));
        Assert.Empty(bus.ChannelNames);

        using var next = bus.CreateChannel(old.Name);
        using var current = next.Subscribe<int>(received.Add);
        old.Dispose();
        first.Dispose();
        Assert.False(old.Publish(4));
        Assert.True(next.Publish(5));
        Assert.Equal(new[] { 1, -1, 2, -2, 5 }, received);
        next.Dispose();
        Assert.Equal(0, bus.ChannelCount);
    }

    [Fact]
    public void Scope_ClosesDescendantsAndAllowsIndependentSameNamedWindows()
    {
        using var bus = new ChannelEventBus();
        using var game = bus.CreateScope("game");
        using var left = game.CreateScope("window");
        using var right = game.CreateScope("window");
        var a = left.CreateChannel("selection");
        var b = right.CreateChannel("selection");
        var nested = left.CreateScope("confirmation");
        var c = nested.CreateChannel("selection");
        var received = new List<string>();
        using var first = a.Subscribe<MarkerEvent>(_ => received.Add("left"));
        using var second = b.Subscribe<MarkerEvent>(_ => received.Add("right"));
        using var third = c.Subscribe<MarkerEvent>(_ => received.Add("confirmation"));
        Assert.Equal(0, bus.ChannelCount);
        Assert.Equal(1, left.ChannelCount);
        Assert.Contains("selection", right.ChannelNames);
        Assert.Throws<InvalidOperationException>(() => right.CreateChannel("selection"));
        Assert.True(a.Publish<MarkerEvent>());
        left.Dispose();
        Assert.True(nested.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => left.CreateScope("late"));
        Assert.Throws<ObjectDisposedException>(() => nested.CreateChannel("late"));
        Assert.False(a.Publish<MarkerEvent>());
        Assert.False(c.Publish<MarkerEvent>());
        Assert.True(b.Publish<MarkerEvent>());
        Assert.Equal(new[] { "left", "right" }, received);
        game.Dispose();
        Assert.True(b.IsDisposed);
        Assert.Empty(right.ChannelNames);
    }

    [Fact]
    public void Clear_ClosesAllScopesAndLeavesBusReusableUntilDispose()
    {
        using var bus = new ChannelEventBus();
        var former = bus.CreateChannel("input");
        var scope = bus.CreateScope("game");
        var child = scope.CreateChannel("input");
        bus.ClearChannels();
        Assert.True(former.IsDisposed);
        Assert.True(scope.IsDisposed);
        Assert.True(child.IsDisposed);
        var fresh = bus.CreateChannel("input");
        Assert.True(fresh.Publish(1));
        bus.Dispose();
        Assert.True(fresh.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => bus.SendOnChannel("input", 2));
        Assert.Throws<ObjectDisposedException>(() => bus.CreateScope("late"));
    }

    [Fact]
    public async Task InFlightPublication_CanCloseChannelWithoutHoldingTheRegistryLock()
    {
        using var bus = new ChannelEventBus();
        using var channel = bus.CreateChannel("window");
        using var entered = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        int calls = 0;
        using var first = channel.Subscribe<int>(_ =>
        {
            entered.Set();
            Assert.True(resume.Wait(TimeSpan.FromSeconds(5)));
        });
        using var second = channel.Subscribe<int>(_ => calls++);
        var pending = Task.Run(() => channel.Publish(1));
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
            channel.Dispose();
            using var replacement = bus.CreateChannel(channel.Name);
            using var token = replacement.Subscribe<int>(_ => calls++);
            Assert.False(channel.Publish(2));
        }
        finally
        {
            resume.Set();
        }
        Assert.True(await pending);
        Assert.Equal(0, calls);
    }
}
