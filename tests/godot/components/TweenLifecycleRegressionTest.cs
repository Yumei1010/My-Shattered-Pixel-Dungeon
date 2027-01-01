// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.tween_tree;
using Godot;

namespace MyShatteredPixelDungeon.GodotTests;

/// <summary>审阅回归：嵌套目标和无属性片段退出均必须结算播放。</summary>
public sealed partial class TweenLifecycleRegressionTest : INativeTest
{
    public string Name => "TweenLifecycle.Review";

    public async Task RunAsync(NativeTestContext context)
    {
        var target = context.AddNode(new Node2D { Name = "NestedReviewTarget" });
        context.Runner.AddChild(target);
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var sequence = new TweenSequenceNode();
        tree.AddChild(sequence);
        sequence.AddChild(new TweenPropertyNode
        {
            TargetNode = new NodePath("../../../NestedReviewTarget"),
            Property = "position", TargetValue = new Vector2(100, 0), Duration = 10,
        });
        var nested = tree.Play();
        await context.WaitFrames(2);
        target.Free();
        await RequireSettled(context, nested, "nested target exit");
        context.Equal(TweenPlaybackOutcome.Failed, (await nested.Completion).Outcome, "nested target failed");

        var intervalTree = context.AddNode(new TweenTree());
        context.Runner.AddChild(intervalTree);
        var interval = new TweenIntervalNode { Duration = 10 };
        intervalTree.AddChild(interval);
        var fragment = intervalTree.Play();
        await context.WaitFrames(2);
        interval.Free();
        await RequireSettled(context, fragment, "interval fragment exit");
        context.Equal(TweenPlaybackOutcome.Failed, (await fragment.Completion).Outcome, "fragment failed");

        var nilTree = context.AddNode(new TweenTree());
        context.Runner.AddChild(nilTree);
        nilTree.AddChild(new TweenPropertyNode
        {
            TargetNode = new NodePath("../.."), Property = "process_priority", Duration = 0,
        });
        var nil = nilTree.Play();
        await RequireSettled(context, nil, "nil value rejected");
        context.Equal(TweenPlaybackOutcome.Failed, (await nil.Completion).Outcome, "nil value failed");

        await FailedStartup(context);
        await IndexedProperties(context);
        await SequenceCallbacks(context);
        await ReentrantCallbacks(context);
        await InvalidCallbacks(context);
    }

    private sealed partial class DependencyProbe : TweenIntervalNode
    {
        public Exception? Failure;
        public Node? ExtraTarget;

        protected internal override void CollectTargets(List<Node> targets)
        {
            if (Failure is not null)
                throw Failure;
            base.CollectTargets(targets);
            if (ExtraTarget is not null)
                targets.Add(ExtraTarget);
        }
    }

    private static async Task FailedStartup(NativeTestContext context)
    {
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var calls = 0;
        var callback = new TweenCallbackNode();
        callback.SetCallback(() => calls++);
        tree.AddChild(callback);
        var failure = new InvalidOperationException("Cannot collect targets.");
        var probe = new DependencyProbe { Failure = failure, Duration = 0 };
        tree.AddChild(probe);

        var broken = tree.Play();
        context.True(broken.Completion.IsCompleted, "target collection failed synchronously");
        var result = await broken.Completion;
        context.Equal(TweenPlaybackOutcome.Failed, result.Outcome, "target collection failed");
        context.True(ReferenceEquals(failure, result.Error), "original collection error");
        context.False(tree.IsPlaying, "target collection left no active session");

        probe.Failure = null;
        probe.ExtraTarget = context.AddNode(new Node());
        var subscriptions = callback.GetSignalConnectionList(Node.SignalName.TreeExited).Count;
        var detached = tree.Play();
        await RequireSettled(context, detached, "detached dependency");
        context.Equal(TweenPlaybackOutcome.Failed, (await detached.Completion).Outcome, "detached target failed");
        context.Equal(subscriptions, callback.GetSignalConnectionList(Node.SignalName.TreeExited).Count,
            "partial subscriptions removed");
        await context.WaitFrames(2);
        context.Equal(0, calls, "failed setup leaves no pending callbacks");

        probe.ExtraTarget = null;
        var retry = tree.Play();
        await RequireSettled(context, retry, "retry after startup failure");
        context.Equal(TweenPlaybackOutcome.Completed, (await retry.Completion).Outcome, "startup recovered");
        context.Equal(1, calls, "retry ran once");
    }

    private static async Task IndexedProperties(NativeTestContext context)
    {
        var target = context.AddNode(new Node2D { Name = "IndexedTarget", Position = new Vector2(1, 7) });
        context.Runner.AddChild(target);
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var parallel = new TweenParallelNode();
        tree.AddChild(parallel);
        var x = new TweenPropertyNode
        {
            TargetNode = new NodePath("../../../IndexedTarget"),
            Property = "position:x", TargetValue = 42, Duration = 0,
        };
        parallel.AddChild(x);
        parallel.AddChild(new TweenPropertyNode
        {
            TargetNode = x.TargetNode, Property = "modulate:a", TargetValue = 0.25f, Duration = 0,
        });

        var play = tree.Play();
        await RequireSettled(context, play, "indexed properties");
        context.Equal(TweenPlaybackOutcome.Completed, (await play.Completion).Outcome, "indexed properties completed");
        context.Equal(new Vector2(42, 7), target.Position, "x only");
        context.Equal(new Color(1, 1, 1, 0.25f), target.Modulate, "alpha only");

        x.Property = "position:bad";
        context.Equal(TweenPlaybackOutcome.Failed, (await tree.PlayAsync()).Outcome, "missing subproperty");
        x.Property = "position:x";
        x.TargetValue = Vector2.One;
        context.Equal(TweenPlaybackOutcome.Failed, (await tree.PlayAsync()).Outcome, "subproperty type mismatch");
    }

    private static async Task SequenceCallbacks(NativeTestContext context)
    {
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var sequence = new TweenSequenceNode();
        tree.AddChild(sequence);
        var first = new TweenCallbackNode();
        var last = new TweenCallbackNode();
        sequence.AddChild(first);
        sequence.AddChild(new TweenIntervalNode { Duration = 0 });
        sequence.AddChild(last);
        var order = new List<int>();
        first.SetCallback(() => order.Add(1));
        last.SetCallback(() => order.Add(2));

        var replaced = tree.Play();
        var current = tree.Play();
        first.SetCallback(() => order.Add(3));
        await RequireSettled(context, current, "callback playback");
        context.Equal(TweenPlaybackOutcome.Replaced, (await replaced.Completion).Outcome, "callback replaced");
        context.Equal(TweenPlaybackOutcome.Completed, (await current.Completion).Outcome, "callback completed");
        context.Equal("1,2", string.Join(",", order), "callback order and snapshot");

        var cancelled = tree.Play();
        cancelled.Cancel();
        await RequireSettled(context, cancelled, "callback cancelled");
        context.Equal(TweenPlaybackOutcome.Cancelled, (await cancelled.Completion).Outcome, "callback handle");
        context.Equal(TweenPlaybackOutcome.Cancelled,
            (await tree.PlayAsync(new CancellationToken(true))).Outcome, "pre-cancelled token");
        var exiting = tree.Play();
        tree.Free();
        context.Equal(TweenPlaybackOutcome.OwnerExited, (await exiting.Completion).Outcome, "callback owner exit");
        await context.WaitFrames(2);
        context.Equal("1,2", string.Join(",", order), "no callbacks after cancellation or exit");
    }

    private static async Task ReentrantCallbacks(NativeTestContext context)
    {
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var parallel = new TweenParallelNode();
        tree.AddChild(parallel);
        var first = new TweenCallbackNode();
        var last = new TweenCallbackNode();
        parallel.AddChild(first);
        parallel.AddChild(last);
        int calls = 0;
        TweenPlayback? current = null;
        first.SetCallback(() => current!.Cancel());
        last.SetCallback(() => calls++);
        current = tree.Play();
        await RequireSettled(context, current, "cancel inside parallel callback");
        context.Equal(TweenPlaybackOutcome.Cancelled, (await current.Completion).Outcome, "same frame cancellation");
        context.Equal(0, calls, "later parallel callback skipped");

        first.SetCallback(() =>
        {
            first.SetCallback(() => { });
            current = tree.Play();
        });
        var replaced = tree.Play();
        await RequireSettled(context, replaced, "replace inside parallel callback");
        context.Equal(TweenPlaybackOutcome.Replaced, (await replaced.Completion).Outcome, "reentrant replacement");
        await RequireSettled(context, current, "replacement session");
        context.Equal(TweenPlaybackOutcome.Completed, (await current.Completion).Outcome, "replacement completed");
        context.Equal(1, calls, "only replacement ran second callback");
    }

    private static async Task InvalidCallbacks(NativeTestContext context)
    {
        var target = context.AddNode(new Node2D());
        context.Runner.AddChild(target);
        var tree = context.AddNode(new TweenTree());
        context.Runner.AddChild(tree);
        var first = new TweenCallbackNode();
        var last = new TweenCallbackNode { Callback = new Callable(target, "hide") };
        tree.AddChild(first);
        tree.AddChild(last);
        context.Equal(TweenPlaybackOutcome.Failed, (await tree.PlayAsync()).Outcome, "missing callback");
        first.Callback = new Callable(target, "no_such_method");
        context.Equal(TweenPlaybackOutcome.Failed, (await tree.PlayAsync()).Outcome, "invalid callback");
        first.Callback = new Callable(target, "set_visible");
        context.Equal(TweenPlaybackOutcome.Failed, (await tree.PlayAsync()).Outcome, "wrong callback arity");

        var error = new InvalidOperationException("Callback failure.");
        first.SetCallback(() => throw error);
        var failed = tree.Play();
        await RequireSettled(context, failed, "callback exception");
        var result = await failed.Completion;
        context.Equal(TweenPlaybackOutcome.Failed, result.Outcome, "callback failed");
        context.True(ReferenceEquals(error, result.Error), "original callback error");
        await context.WaitFrames(2);
        context.True(target.Visible, "failed callback skipped later steps");

        first.SetCallback(() => target.Show());
        var retry = tree.Play();
        await RequireSettled(context, retry, "callback recovery");
        context.Equal(TweenPlaybackOutcome.Completed, (await retry.Completion).Outcome, "callback retry completed");
        context.False(target.Visible, "named callback executed");

        var pending = tree.Play();
        target.Free();
        await RequireSettled(context, pending, "callback target exited");
        context.Equal(TweenPlaybackOutcome.Failed, (await pending.Completion).Outcome, "callback target failed");
    }

    private static async Task RequireSettled(NativeTestContext context, TweenPlayback playback, string what)
    {
        for (var i = 0; i < 12 && !playback.Completion.IsCompleted; i++)
            await context.WaitFrames(1);
        context.True(playback.Completion.IsCompleted, what, "playback remained pending");
    }
}
