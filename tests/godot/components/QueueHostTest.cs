using Godot;
using MyShatteredPixelDungeon.scripts.framework.godot;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class QueueHostTest : INativeTest
{
    public string Name => "ActionQueue owner lifetime";

    public async Task RunAsync(NativeTestContext context)
    {
        var owner = context.AddNode(new Node());
        context.Runner.AddChild(owner);
        var main = System.Environment.CurrentManagedThreadId;
        var initialListeners = owner.GetSignalConnectionList(Node.SignalName.TreeExiting).Count;

        Task Unexpected() => throw new InvalidOperationException("A stale step ran.");
        var oldQueue = MainThread.CreateQueue(owner);
        var deferred = oldQueue.Enqueue(Unexpected);
        var direct = MainThread.RunAsync(owner, CancellationToken.None, Unexpected);
        context.Runner.RemoveChild(owner);
        context.Runner.AddChild(owner);
        await ExpectCancelled(context, deferred);
        await ExpectCancelled(context, direct);
        await ExpectCancelled(context, oldQueue.Enqueue(Unexpected));
        context.Equal(initialListeners, owner.GetSignalConnectionList(Node.SignalName.TreeExiting).Count, "old bindings released");

        using var external = new CancellationTokenSource();
        var cancelled = MainThread.RunAsync(owner, external.Token, Unexpected);
        external.Cancel();
        await ExpectCancelled(context, cancelled);
        await Task.Run(() => MainThread.RunAsync(owner, CancellationToken.None, () =>
        {
            context.Equal(main, System.Environment.CurrentManagedThreadId, "bound step on main thread");
            return Task.CompletedTask;
        }));
        context.Equal(initialListeners, owner.GetSignalConnectionList(Node.SignalName.TreeExiting).Count, "one-shot bindings released");

        var doomed = context.AddNode(new Node());
        context.Runner.AddChild(doomed);
        var beforeFree = MainThread.RunAsync(doomed, CancellationToken.None, Unexpected);
        doomed.QueueFree();
        await ExpectCancelled(context, beforeFree);

        var queue = MainThread.CreateQueue(owner);
        var queuedStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var directStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = Task.Run(() => queue.Enqueue(token =>
        {
            context.Equal(main, System.Environment.CurrentManagedThreadId, "bound queue on main thread");
            queuedStarted.SetResult(token);
            return Task.Delay(Timeout.Infinite, token);
        }));
        var inFlight = MainThread.RunAsync(owner, CancellationToken.None, token =>
        {
            directStarted.SetResult(token);
            return Task.Delay(Timeout.Infinite, token);
        });
        var current = await queuedStarted.Task;
        var single = await directStarted.Task;
        var pending = queue.Enqueue(Unexpected);
        context.Runner.RemoveChild(owner);
        context.True(current.IsCancellationRequested && single.IsCancellationRequested, "exit cancels both tokens");
        context.True(pending.IsCanceled, "exit clears pending immediately");
        await ExpectCancelled(context, running);
        await ExpectCancelled(context, inFlight);
        context.Equal(initialListeners, owner.GetSignalConnectionList(Node.SignalName.TreeExiting).Count, "active bindings released");
        await ExpectCancelled(context, MainThread.RunAsync(owner, CancellationToken.None, Unexpected));
    }

    private static async Task ExpectCancelled(NativeTestContext context, Task step)
    {
        try
        {
            await step;
            throw new InvalidOperationException("Expected the owner-bound task to be cancelled.");
        }
        catch (OperationCanceledException)
        {
            context.True(step.IsCanceled, "preserve task cancellation");
        }
    }
}
