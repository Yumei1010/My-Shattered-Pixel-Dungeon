// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;
using MyShatteredPixelDungeon.scripts.component.action_queue;

namespace MyShatteredPixelDungeon.scripts.framework.godot;

/// <summary>
///     把异步步骤贴回 Godot 主线程执行。
/// </summary>
/// <remarks>
///     节点只能在主线程访问；<c>await</c> 之后的续体落点由同步上下文与实现细节决定，
///     不能假定它自然回到主线程，也不能假定 TaskCompletionSource 的续体默认异步。
///     纯逻辑组件（如 <see cref="component.action_queue.ActionQueue" />）不该依赖 Godot，
///     因此由这一侧提供调度器，把每个步骤显式送回主线程，并在结果设置时再次投递，
///     等待方仍须遵守自己的同步上下文。
/// </remarks>
public static class MainThread
{
    /// <summary>
    ///     在主线程执行一步异步逻辑，完成（或失败）后再回到主线程完成返回的任务。
    /// </summary>
    public static Task RunAsync(Func<Task> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // 必须用语句体的 Action：表达式体 lambda 会被推断成 Func<Task>，
        // Godot 在 CallDeferred 时会把返回值当 Variant 转换而报错
        Callable.From(() =>
        {
            _ = RunStepAsync(step, completion);
        }).CallDeferred();

        return completion.Task;
    }

    /// <summary>
    ///     在主线程为本次入树创建队列。可从任意线程入队，步骤在主线程开始。
    ///     退树时取消当前令牌并清空排队项，重新入树须重新创建。
    /// </summary>
    public static ActionQueue CreateQueue(Node owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!IsMainThread || !CanRun(owner))
            throw new InvalidOperationException("Create the queue on the main thread while its owner is in the tree.");

        var exited = false;
        var queue = new ActionQueue(step => RunAsync(() =>
            !exited && CanRun(owner) ? step() : Task.FromCanceled(new CancellationToken(true))));
        owner.TreeExiting += Exit;
        return queue;

        void Exit()
        {
            owner.TreeExiting -= Exit;
            exited = true;
            queue.CancelAll();
        }
    }

    /// <summary>宿主退出或令牌取消后不再启动步骤。已开始的无令牌步骤仍须等待其自行退出。</summary>
    public static Task RunAsync(Node owner, CancellationToken token, Func<Task> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return RunAsync(owner, token, _ => step());
    }

    /// <summary>
    ///     在主线程绑定一次投递。工作线程调用时从主线程接收请求起跟踪退树，
    ///     跨线程长期投递应使用 <see cref="CreateQueue" />。步骤在 await 后访问节点前须检查令牌。
    /// </summary>
    public static Task RunAsync(Node owner, CancellationToken token, Func<CancellationToken, Task> step)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(step);
        if (token.IsCancellationRequested)
            return Task.FromCanceled(token);
        if (!IsMainThread)
            return RunAsync(() => RunAsync(owner, token, step));
        if (!CanRun(owner))
            return Task.FromCanceled(new CancellationToken(true));

        return RunBoundAsync(owner, token, step);
    }

    private static async Task RunBoundAsync(Node owner, CancellationToken token, Func<CancellationToken, Task> step)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        Task? callbacks = null;
        void Exit() => callbacks ??= lifetime.CancelAsync();

        // 在延迟投递前绑定，防止同一帧退树又入树后误执行旧步骤。
        owner.TreeExiting += Exit;
        try
        {
            await RunAsync(() =>
            {
                lifetime.Token.ThrowIfCancellationRequested();
                if (!CanRun(owner))
                    throw new OperationCanceledException();
                return step(lifetime.Token);
            });
        }
        finally
        {
            // 即使发起方没有 Godot 同步上下文，也只在主线程访问节点和信号。
            Task Detach()
            {
                if (GodotObject.IsInstanceValid(owner))
                    owner.TreeExiting -= Exit;
                return Task.CompletedTask;
            }

            await (IsMainThread ? Detach() : RunAsync(Detach));
            if (callbacks is not null)
            {
                try
                {
                    await callbacks;
                }
                catch (Exception error)
                {
                    System.Diagnostics.Trace.TraceError("MainThread: cancellation callback threw: {0}", error);
                }
            }
        }
        lifetime.Token.ThrowIfCancellationRequested();
    }

    private static bool IsMainThread => OS.GetThreadCallerId() == OS.GetMainThreadId();

    private static bool CanRun(Node node) =>
        GodotObject.IsInstanceValid(node) && node.IsInsideTree() && !node.IsQueuedForDeletion();

    /// <summary>
    ///     将事件或异步回调延迟投递到 Godot 主线程，并在执行前统一执行节点有效性与会话守卫。
    /// </summary>
    public static void PostIfValid(Node node, Func<bool> sessionGuard, Action action)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(sessionGuard);
        ArgumentNullException.ThrowIfNull(action);

        Callable.From(() =>
        {
            if (!CanRun(node) || !sessionGuard())
            {
                return;
            }

            action();
        }).CallDeferred();
    }

    private static async Task RunStepAsync(Func<Task> step, TaskCompletionSource completion)
    {
        try
        {
            await step();
            Callable.From(() => { completion.TrySetResult(); }).CallDeferred();
        }
        catch (OperationCanceledException cancelled)
        {
            Callable.From(() => { completion.TrySetCanceled(cancelled.CancellationToken); }).CallDeferred();
        }
        catch (Exception exception)
        {
            Callable.From(() => { completion.TrySetException(exception); }).CallDeferred();
        }
    }
}
