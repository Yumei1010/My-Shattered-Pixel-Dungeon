using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.component.action_queue;
using MyShatteredPixelDungeon.scripts.constants;
using MyShatteredPixelDungeon.scripts.framework.events;
using MyShatteredPixelDungeon.scripts.framework.godot;

namespace MyShatteredPixelDungeon.GodotTests;

public partial class ComponentTestRunner : Node
{
    public override async void _Ready()
    {
        try
        {
            await GameEntryPoint.InitializationTask;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await Run("Channels & ActionQueue", CheckChannelsAndQueue);
            await Run("Deferred channel delivery", CheckDeferredChannels);
            await Run("Scoped channel lifetime", CheckScopedChannels);
            INativeTest[] tests =
            [
                new ItemSlotViewTest(), new InventoryViewTest(), new QuickViewsTest(), new ItemPopupTest(), new ItemOptionsTest(),
                new ItemDialogTest(), new ChoiceDialogTest(), new NoteAndCellTest(), new JournalNotesTest(),
                new PageViewsTest(),
                new QueueHostTest(), new BehaviorSceneNativeTest(),
                new TweenPlaybackNativeTest(), new TweenLifecycleRegressionTest()
            ];
            foreach (var test in tests)
                await Run(test.Name, test.RunAsync);
            GD.Print("COMPONENT TESTS PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task Run(string name, Func<NativeTestContext, Task> test)
    {
        var context = new NativeTestContext(this);
        try
        {
            await test(context).WaitAsync(TimeSpan.FromSeconds(30));
            GD.Print($"PASS {name}");
        }
        finally
        {
            context.Cleanup();
        }
        await context.WaitFrames(2);
    }

    private readonly record struct Selection(int ItemId);

    private async Task CheckScopedChannels(NativeTestContext context)
    {
        using var game = GameEntryPoint.Architecture.Channels.CreateScope("game");
        var owner = context.AddNode(new Node());
        AddChild(owner);
        var old = game.CreateScope("inventory");
        using var lifetime = old.DisposeWhenNodeExits(owner);
        var previous = old.CreateChannel("selection");
        using var current = game.CreateScope("inventory");
        var selection = current.CreateChannel("selection");
        int retired = 0, received = 0;
        using var before = this.RegisterEvent<Selection>(previous, _ => retired++);
        using var after = this.RegisterEvent<Selection>(selection, e =>
        {
            context.Equal(OS.GetMainThreadId(), OS.GetThreadCallerId(), "scoped handler thread");
            received += e.ItemId;
        });
        context.True(owner.SendEvent<Selection>(previous), "marker accepted");
        context.True(owner.SendEvent(selection, new Selection(2)), "data accepted");
        context.Equal((1, 2), (retired, received), "same names are independent");

        await Task.Run(() =>
        {
            MainThread.PostIfValid(owner, () => true, () =>
            {
                RemoveChild(owner);
                AddChild(owner);
            });
            previous.Publish(new Selection(100));
            selection.Publish(new Selection(3));
        });
        await context.WaitFrames(3);
        context.True(old.IsDisposed, "tree exit closes the bound window");
        context.False(owner.SendEvent(previous, new Selection(100)), "stale producer rejected");
        context.Equal((1, 5), (retired, received), "only live window receives delayed messages");
        game.Dispose();
        context.False(selection.Publish<Selection>(), "game exit closes descendants");
    }

    private async Task CheckDeferredChannels(NativeTestContext context)
    {
        var channels = GameEntryPoint.Architecture.Channels;
        var owner = context.AddNode(new Node());
        AddChild(owner);
        int deliveries = 0, late = 0;
        using var live = this.RegisterEvent<Selection>("live", e =>
        {
            context.Equal(OS.GetMainThreadId(), OS.GetThreadCallerId(), "handler thread");
            deliveries += e.ItemId;
        });
        using var retired = owner.RegisterEvent<Selection>("retired", _ => late++);
        using var replaced = this.RegisterEvent<Selection>("room", _ => late++);
        // 同一工作线程按顺序投递退树、重建频段和通知，令回调落在新实例上之前失效。
        await Task.Run(() =>
        {
            MainThread.PostIfValid(owner, () => true, () =>
            {
                RemoveChild(owner);
                AddChild(owner);
                channels.RemoveChannel("room");
                channels.SendOnChannel<Selection>("room");
            });
            channels.SendOnChannel<Selection>("retired");
            channels.SendOnChannel<Selection>("room");
            channels.SendOnChannel("live", new Selection(7));
        });
        await context.WaitFrames(3);
        context.Equal(7, deliveries, "worker event delivered once");
        context.Equal(0, late, "old tree membership and old channel ignored");
    }

    private async Task CheckChannelsAndQueue(NativeTestContext context)
    {
        var arch = GameEntryPoint.Architecture;
        var owner = context.AddNode(new Node());
        AddChild(owner);
        int ui = 0, gameplay = 0, domain = 0;
        using var ordinary = arch.Events.Subscribe<Selection>(_ => domain++);
        using var first = owner.RegisterEvent<Selection>(ChannelConstants.Ui, e => ui += e.ItemId);
        using var second = this.RegisterEvent<Selection>(ChannelConstants.Gameplay, _ => gameplay++);
        this.SendEvent(ChannelConstants.Ui, new Selection(5));
        context.Equal((5, 0, 0), (ui, gameplay, domain), "UI delivery only");
        arch.Events.Publish(new Selection(9));
        this.SendEvent<Selection>(ChannelConstants.Gameplay);
        context.Equal((5, 1, 1), (ui, gameplay, domain), "independent default and gameplay");
        second.Dispose();
        RemoveChild(owner);
        AddChild(owner);
        this.SendEvent(ChannelConstants.Ui, new Selection(5));
        this.SendEvent<Selection>(ChannelConstants.Gameplay);
        context.Equal((5, 1, 1), (ui, gameplay, domain), "exit and early disposal");
        bool delivered = false;
        MainThread.PostIfValid(owner, () => false, () => delivered = true);
        await context.WaitFrames(2);
        context.False(delivered, "late session callback");

        int main = System.Environment.CurrentManagedThreadId;
        var queue = new ActionQueue(MainThread.RunAsync);
        await Task.Run(() => queue.Enqueue(() =>
        {
            context.Equal(main, System.Environment.CurrentManagedThreadId, "worker dispatched to Godot thread");
            return Task.CompletedTask;
        }));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var step = queue.Enqueue(() => Task.FromCanceled(cancelled.Token));
        try
        {
            await step;
            throw new InvalidOperationException("Expected cancellation.");
        }
        catch (OperationCanceledException)
        {
            context.True(step.IsCanceled, "driver preserves task cancellation");
        }
    }
}
