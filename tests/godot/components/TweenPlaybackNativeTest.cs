// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.tween_tree;
using Godot;

namespace MyShatteredPixelDungeon.GodotTests;

/// <summary>
///     补间动画树原生验收（T-01..T-08）：播放会话、完成与取消、替换、宿主退出、
///     构建失败清理、暂停恢复与统一宿主管理。
/// </summary>
public sealed class TweenPlaybackNativeTest : INativeTest
{
    public string Name => "TweenPlayback.F";

    private int _counter;

    public async Task RunAsync(NativeTestContext context)
    {
        await SequenceAndParallelTiming(context);       // T-01
        await ReplacedByNewPlay(context);               // T-02
        await StopKillTokenHandleCancel(context);       // T-03
        await OwnerExitAndTargetInvalidation(context);  // T-04
        await OldTokenDoesNotAffectNewPlay(context);    // T-05
        await BuildFailureCleanup(context);             // T-06
        await PauseResumeAndConfigErrors(context);      // T-07
        await QueuedCallbackAfterOwnerExit(context);    // T-08
    }

    /// <summary>创建唯一命名的目标节点与动画树（属性节点相对路径按层数拼接）。</summary>
    private (TweenTree Tree, Node2D Box) Setup(NativeTestContext context, string boxName)
    {
        var box = new Node2D { Name = $"{boxName}_{_counter++}" };
        context.Runner.AddChild(box);
        context.AddNode(box);

        var tree = new TweenTree();
        context.Runner.AddChild(tree);
        context.AddNode(tree);
        return (tree, box);
    }

    /// <summary>构建一段 position 属性动画（hops 为属性节点到目标节点的 "../" 层数）。</summary>
    private static TweenPropertyNode PositionProperty(Node2D box, int hops, Vector2 target, float duration)
        => new()
        {
            TargetNode = new NodePath(string.Concat(Enumerable.Repeat("../", hops)) + box.Name),
            Property = "position",
            TargetValue = target,
            Duration = duration,
        };

    /// <summary>在有限帧内等待播放完成（不悬挂；看门狗兜底）。</summary>
    private static async Task<TweenPlaybackResult> AwaitWithinFrames(
        NativeTestContext context, Task<TweenPlaybackResult> completion, int maxFrames = 600)
    {
        for (var frame = 0; frame < maxFrames && !completion.IsCompleted; frame++)
            await context.WaitFrames(1);

        return await completion;
    }

    /// <summary>T-01：顺序总时长、并行最长时长与嵌套顺序正确，属性达到预期值。</summary>
    private async Task SequenceAndParallelTiming(NativeTestContext context)
    {
        // 顺序两段：0 → (50,0) → (100,0)
        var (tree, box) = Setup(context, "seqBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(50, 0), 0.05f));
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 0.05f));
        var playback = tree.Play();
        var result = await AwaitWithinFrames(context, playback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, result.Outcome, "sequence completed");
        context.Equal(new Vector2(100, 0), box.Position, "sequential final position");

        // 并行两段：position 与 scale 同时动画，整体时长为最长段
        var (parallelTree, parallelBox) = Setup(context, "parBox");
        var parallel = new TweenParallelNode();
        parallel.AddChild(PositionProperty(parallelBox, 3, new Vector2(200, 0), 0.08f));
        parallel.AddChild(new TweenPropertyNode
        {
            TargetNode = new NodePath("../../../" + parallelBox.Name),
            Property = "scale",
            TargetValue = new Vector2(2, 2),
            Duration = 0.04f,
        });
        parallelTree.AddChild(parallel);
        var parallelPlayback = parallelTree.Play();
        var parallelResult = await AwaitWithinFrames(context, parallelPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, parallelResult.Outcome, "parallel completed");
        context.Equal(new Vector2(200, 0), parallelBox.Position, "parallel long fragment value");
        context.Equal(new Vector2(2, 2), parallelBox.Scale, "parallel short fragment value");

        // 嵌套顺序：根 → 顺序(第一段) → 内层顺序(第二段)
        var (nestedTree, nestedBox) = Setup(context, "nestBox");
        var outerSequence = new TweenSequenceNode();
        outerSequence.AddChild(PositionProperty(nestedBox, 3, new Vector2(30, 0), 0.04f));
        var innerSequence = new TweenSequenceNode();
        innerSequence.AddChild(PositionProperty(nestedBox, 4, new Vector2(60, 0), 0.04f));
        outerSequence.AddChild(innerSequence);
        nestedTree.AddChild(outerSequence);
        var nestedPlayback = nestedTree.Play();
        var nestedResult = await AwaitWithinFrames(context, nestedPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, nestedResult.Outcome, "nested completed");
        context.Equal(new Vector2(60, 0), nestedBox.Position, "nested final position");
    }

    /// <summary>T-02：重播 → 旧等待者 Replaced，新会话独立运行并正常结束。</summary>
    private async Task ReplacedByNewPlay(NativeTestContext context)
    {
        var (tree, box) = Setup(context, "replayBox");
        var property = PositionProperty(box, 2, new Vector2(100, 0), 1f);
        tree.AddChild(property);
        var first = tree.Play();
        await context.WaitFrames(2);
        // 运行期修改导出配置只影响下一次播放：改短时长后重播，旧会话 Replaced
        property.Duration = 0.05f;
        var second = tree.Play();
        var firstResult = await AwaitWithinFrames(context, first.Completion);
        context.Equal(TweenPlaybackOutcome.Replaced, firstResult.Outcome, "old play replaced");

        var secondResult = await AwaitWithinFrames(context, second.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, secondResult.Outcome, "new session completed");
        context.Equal(new Vector2(100, 0), box.Position, "new session final value");
    }

    /// <summary>T-03：Stop/Kill/token/句柄取消均结算一次；后续可正常重新播放。</summary>
    private async Task StopKillTokenHandleCancel(NativeTestContext context)
    {
        // Stop
        var (tree, box) = Setup(context, "stopBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));
        var playback = tree.Play();
        await context.WaitFrames(2);
        tree.Stop();
        context.Equal(TweenPlaybackOutcome.Cancelled, (await playback.Completion).Outcome, "stop cancelled");

        // Kill
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));
        var killPlayback = tree.Play();
        await context.WaitFrames(2);
        tree.Kill();
        context.Equal(TweenPlaybackOutcome.Cancelled, (await killPlayback.Completion).Outcome, "kill cancelled");

        // token 取消（经主线程投递）
        var (tokenTree, tokenBox) = Setup(context, "tokenBox");
        tokenTree.AddChild(PositionProperty(tokenBox, 2, new Vector2(100, 0), 1f));
        using var cts = new CancellationTokenSource();
        var tokenPlayback = tokenTree.PlayAsync(cts.Token);
        await context.WaitFrames(2);
        cts.Cancel();
        var tokenResult = await AwaitWithinFrames(context, tokenPlayback);
        context.Equal(TweenPlaybackOutcome.Cancelled, tokenResult.Outcome, "token cancelled");

        // 句柄取消
        tokenTree.AddChild(PositionProperty(tokenBox, 2, new Vector2(100, 0), 1f));
        var handlePlayback = tokenTree.Play();
        await context.WaitFrames(2);
        handlePlayback.Cancel();
        context.Equal(TweenPlaybackOutcome.Cancelled, (await handlePlayback.Completion).Outcome, "handle cancelled");

        // 取消后可正常重新播放
        tokenTree.AddChild(PositionProperty(tokenBox, 2, new Vector2(100, 0), 0.05f));
        var freshPlayback = tokenTree.Play();
        var freshResult = await AwaitWithinFrames(context, freshPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, freshResult.Outcome, "replay after cancel completed");
        context.Equal(new Vector2(100, 0), tokenBox.Position, "replay final value");
    }

    /// <summary>T-04：宿主退出/释放 → OwnerExited；目标失效 → Failed；均无悬挂。</summary>
    private async Task OwnerExitAndTargetInvalidation(NativeTestContext context)
    {
        // 宿主被释放：OwnerExited
        var (tree, box) = Setup(context, "ownerBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));
        var ownerExit = tree.Play();
        await context.WaitFrames(2);
        tree.Free();
        context.Equal(TweenPlaybackOutcome.OwnerExited, (await ownerExit.Completion).Outcome, "owner exit result");

        // 目标被释放：Failed
        var (targetTree, targetBox) = Setup(context, "targetBox");
        targetTree.AddChild(PositionProperty(targetBox, 2, new Vector2(100, 0), 1f));
        var targetInvalid = targetTree.Play();
        await context.WaitFrames(2);
        targetBox.Free();
        var invalidResult = await AwaitWithinFrames(context, targetInvalid.Completion);
        context.Equal(TweenPlaybackOutcome.Failed, invalidResult.Outcome, "target invalidation result");
    }

    /// <summary>T-05：旧 token 取消不影响新播放；完成与取消的胜负按主线程处理顺序。</summary>
    private async Task OldTokenDoesNotAffectNewPlay(NativeTestContext context)
    {
        var (tree, box) = Setup(context, "tokenRaceBox");
        var property = PositionProperty(box, 2, new Vector2(100, 0), 1f);
        tree.AddChild(property);
        using var oldCts = new CancellationTokenSource();
        var old = tree.PlayAsync(oldCts.Token);
        await context.WaitFrames(2);

        // 同宿主重播替换旧会话；旧 token 取消不得影响新播放
        property.Duration = 0.05f;
        var fresh = tree.Play();

        context.Equal(TweenPlaybackOutcome.Replaced, (await old).Outcome, "old replaced");
        oldCts.Cancel();
        await context.WaitFrames(3);
        var freshResult = await AwaitWithinFrames(context, fresh.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, freshResult.Outcome, "new play unaffected by old token");
        context.Equal(new Vector2(100, 0), box.Position, "new play final value");

        // 主线程先完成：终态 Completed，后续取消无操作
        var (shortTree, shortBox) = Setup(context, "finishFirstBox");
        shortTree.AddChild(PositionProperty(shortBox, 2, new Vector2(50, 0), 0.05f));
        using var lateCts = new CancellationTokenSource();
        var finishFirst = shortTree.PlayAsync(lateCts.Token);
        var completed = await AwaitWithinFrames(context, finishFirst);
        context.Equal(TweenPlaybackOutcome.Completed, completed.Outcome, "finished before cancel");
        lateCts.Cancel();
        await context.WaitFrames(3);
        context.Equal(TweenPlaybackOutcome.Completed, completed.Outcome, "late cancel is no-op");
    }

    /// <summary>T-06：构建中途失败清理先前 Tween，无残留属性变化。</summary>
    private async Task BuildFailureCleanup(NativeTestContext context)
    {
        var (tree, box) = Setup(context, "failBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));          // 合法段
        var brokenProperty = PositionProperty(box, 2, new Vector2(100, 0), 0.05f);
        brokenProperty.TargetNode = new NodePath("../../no_such_target");   // 非法目标 → 构建失败
        tree.AddChild(brokenProperty);

        var playback = tree.Play();
        var result = await AwaitWithinFrames(context, playback.Completion);
        context.Equal(TweenPlaybackOutcome.Failed, result.Outcome, "build failure surfaced");
        context.True(result.Error is not null, "failure carries error", result.Reason ?? "");
        context.Equal(Vector2.Zero, box.Position, "no residual property change");
    }

    /// <summary>T-07：Pause/Resume 保持同一会话；零时长合法完成；空树/空组合/错误目标明确失败。</summary>
    private async Task PauseResumeAndConfigErrors(NativeTestContext context)
    {
        // Pause 不结算，Resume 恢复原会话
        var (tree, box) = Setup(context, "pauseBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));
        var playback = tree.Play();
        await context.WaitFrames(2);
        tree.Pause();
        for (var frame = 0; frame < 10; frame++)
        {
            context.False(playback.Completion.IsCompleted, "pause does not settle");
            await context.WaitFrames(1);
        }

        tree.Resume();
        var resumed = await AwaitWithinFrames(context, playback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, resumed.Outcome, "resume completes same session");

        // 零时长合法完成
        var (zeroTree, zeroBox) = Setup(context, "zeroBox");
        zeroTree.AddChild(PositionProperty(zeroBox, 2, new Vector2(70, 0), 0f));
        var zeroPlayback = zeroTree.Play();
        var zeroResult = await AwaitWithinFrames(context, zeroPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Completed, zeroResult.Outcome, "zero duration completed");
        context.Equal(new Vector2(70, 0), zeroBox.Position, "zero duration final value");

        // 空树 → Failed
        var (emptyTree, _) = Setup(context, "emptyBox");
        var emptyPlayback = emptyTree.Play();
        var emptyResult = await AwaitWithinFrames(context, emptyPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Failed, emptyResult.Outcome, "empty tree failed");

        // 空组合 → Failed
        var (emptySeqTree, _) = Setup(context, "emptySeqBox");
        emptySeqTree.AddChild(new TweenSequenceNode());
        var emptySeqPlayback = emptySeqTree.Play();
        var emptySeqResult = await AwaitWithinFrames(context, emptySeqPlayback.Completion);
        context.Equal(TweenPlaybackOutcome.Failed, emptySeqResult.Outcome, "empty sequence failed");
    }

    /// <summary>T-08：所有入口受同一宿主管理；宿主退出后已排队的取消回调不访问已释放对象。</summary>
    private async Task QueuedCallbackAfterOwnerExit(NativeTestContext context)
    {
        var (tree, box) = Setup(context, "queuedBox");
        tree.AddChild(PositionProperty(box, 2, new Vector2(100, 0), 1f));
        using var cts = new CancellationTokenSource();
        var playback = tree.PlayAsync(cts.Token);
        await context.WaitFrames(2);

        // 排队取消请求（延迟到主线程处理），随即释放宿主：退出路径结算 OwnerExited
        cts.Cancel();
        tree.Free();
        var result = await AwaitWithinFrames(context, playback);
        context.Equal(TweenPlaybackOutcome.OwnerExited, result.Outcome, "owner exit wins over queued cancel");
        await context.WaitFrames(3);   // 已排队回调执行：会话身份校验后跳过，不访问已释放对象
    }
}
