// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.action_queue;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     动作队列契约测试（方案批次 A 验收 A-01..A-07 的补充项）。
/// </summary>
/// <remarks>
///     串行、运行中追加、失败通知等已由 <see cref="ActionQueueTests" /> 与
///     <see cref="Tests.components.ActionQueueResearchTests" /> 覆盖；
///     本文件补充结果交付、取消语义与执行权交接。
/// </remarks>
public class ActionQueueContractTests
{
    /// <summary>A-02：同步与异步抛错都能通过 Enqueue 返回值观察到（同轮内）。</summary>
    [Fact]
    public async Task A02_步骤结果_同步与异步失败均可观察()
    {
        var queue = new ActionQueue();
        var gate = new TaskCompletionSource();

        // 挂起第一步构成进行中的轮；第二步同步抛错、第四步不应执行
        var first = queue.Enqueue(() => gate.Task);
        var syncFail = queue.Enqueue(() => throw new InvalidOperationException("sync"));
        var success = queue.Enqueue(() => Task.CompletedTask);
        var round = queue.WaitUntilIdleAsync();

        gate.TrySetResult();   // 执行器继续 → 第二步同步抛 → 剩余取消

        await first;           // 挂起的第一步正常完成
        var syncError = await Assert.ThrowsAsync<InvalidOperationException>(() => syncFail);
        Assert.Equal("sync", syncError.Message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => success);
        await Assert.ThrowsAsync<InvalidOperationException>(() => round);

        // 异步抛错形态：新一轮的步骤 Task 同样交付原始异常
        var asyncFail = queue.Enqueue(async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("async");
        });
        var asyncError = await Assert.ThrowsAsync<InvalidOperationException>(() => asyncFail);
        Assert.Equal("async", asyncError.Message);
    }

    /// <summary>A-05：收尾两侧交接——运行中入队由同一轮执行器消费，不重复、不遗失。</summary>
    [Fact]
    public async Task A05_受控屏障_交接两侧不重复不遗失()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var executed = new List<string>();
        var lockGate = new Lock();

        // 调度器挂起步骤 1：执行器已取得执行权，pending 为空，但步骤未完成
        var scheduled = 0;
        var queue = new ActionQueue(async step =>
        {
            if (++scheduled == 1)
                await gate.Task;
            await step();
        });

        var running = queue.Enqueue(() => Task.CompletedTask);
        Assert.False(running.IsCompleted);

        // 侧 1：步骤 1 执行中入队（isRunning=true → 只入队，不开新执行器）
        var queued = queue.Enqueue(() =>
        {
            lock (lockGate)
            {
                executed.Add("queued");
            }
            return Task.CompletedTask;
        });

        // 放行步骤 1：执行器应从 pending 取到 queued，而不是先收尾再由新执行器接管
        gate.TrySetResult();
        await queued;
        await queue.WaitUntilIdleAsync(CancellationToken.None);

        Assert.False(running.IsFaulted);
        Assert.Equal(["queued"], executed);   // 无重复执行
        Assert.False(queue.IsRunning);

        // 侧 2：收尾后入队 → 新一轮执行器，且不继承旧轮失败
        var after = queue.Enqueue(() =>
        {
            lock (lockGate)
            {
                executed.Add("after");
            }
            return Task.CompletedTask;
        });
        await after;
        Assert.Equal(["queued", "after"], executed);
    }

    /// <summary>A-06：一个等待者取消不影响另一个等待者与队列执行。</summary>
    [Fact]
    public async Task A06_等待者取消_不影响队列与其他等待者()
    {
        using var cts = new CancellationTokenSource();
        var queue = new ActionQueue();
        var gate = new TaskCompletionSource();

        var step = queue.Enqueue(() => gate.Task);   // 先入队：轮进行中
        var waiter1 = queue.WaitUntilIdleAsync(cts.Token);
        var waiter2 = queue.WaitUntilIdleAsync();

        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter1);

        // 队列不受影响：放行后正常收尾，等待者 2 正常完成
        gate.TrySetResult();
        await step;
        await waiter2;
        Assert.True(queue.IsEmpty);
    }

    /// <summary>A-07：步骤返回取消 Task → 本项/剩余项/本轮等待取消，不触发失败事件；新一轮可继续。</summary>
    [Fact]
    public async Task A07_步骤取消_本轮取消且不发失败事件()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();   // FromCanceled 要求 token 已取消
        var queue = new ActionQueue();
        var failures = new List<Exception>();
        queue.OnStepFailed += failures.Add;
        var gate = new TaskCompletionSource();

        var running = queue.Enqueue(() => gate.Task);   // 先挂起：构成进行中的轮
        var round = queue.WaitUntilIdleAsync();
        var canceled = queue.Enqueue(() => Task.FromCanceled(cts.Token));
        var pending = queue.Enqueue(() => Task.CompletedTask);

        gate.TrySetResult();   // 执行器继续 → 第三步返回取消 Task

        await running;         // 挂起的第一步正常完成
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => round);
        Assert.Empty(failures);            // 取消不是失败
        Assert.True(queue.IsEmpty);

        // 新一轮可继续执行
        var next = queue.Enqueue(() => Task.CompletedTask);
        await next;
        Assert.True(next.IsCompletedSuccessfully);
    }

    /// <summary>A-07：步骤抛 OperationCanceledException 同样按取消结算。</summary>
    [Fact]
    public async Task A07_步骤抛取消异常_按取消结算()
    {
        var queue = new ActionQueue();
        var failures = new List<Exception>();
        queue.OnStepFailed += failures.Add;
        var gate = new TaskCompletionSource();

        var running = queue.Enqueue(() => gate.Task);   // 先挂起：构成进行中的轮
        var round = queue.WaitUntilIdleAsync();
        var canceled = queue.Enqueue(() => throw new OperationCanceledException("step canceled"));
        var pending = queue.Enqueue(() => Task.CompletedTask);

        gate.TrySetResult();

        await running;         // 挂起的第一步正常完成
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => round);
        Assert.Empty(failures);
        Assert.True(queue.IsEmpty);
    }

    /// <summary>Clear：清除未开始项（取消、不发失败事件），当前步骤继续，本轮按其结果收尾。</summary>
    [Fact]
    public async Task Clear_取消未开始项_当前步骤继续()
    {
        var queue = new ActionQueue();
        var failures = new List<Exception>();
        queue.OnStepFailed += failures.Add;
        var gate = new TaskCompletionSource();

        var current = queue.Enqueue(() => gate.Task);
        var dropped = queue.Enqueue(() => Task.CompletedTask);
        var round = queue.WaitUntilIdleAsync();

        queue.Clear();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dropped);
        Assert.Empty(failures);            // 清除不是失败

        gate.TrySetResult();               // 当前步骤完成 → 本轮正常成功
        await current;
        await round;
        Assert.True(round.IsCompletedSuccessfully);
        Assert.True(queue.IsEmpty);
    }

    /// <summary>不变量：失败后 PendingCount 归零且 IsRunning 复位（无孤儿待执行项）。</summary>
    [Fact]
    public async Task 不变量_失败后无待执行孤儿()
    {
        var queue = new ActionQueue();
        var gate = new TaskCompletionSource();

        _ = queue.Enqueue(() => gate.Task);
        _ = queue.Enqueue(() => throw new InvalidOperationException("boom"));
        var round = queue.WaitUntilIdleAsync();
        _ = queue.Enqueue(() => Task.CompletedTask);

        gate.TrySetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(() => round);

        Assert.Equal(0, queue.PendingCount);
        Assert.False(queue.IsRunning);
        Assert.True(queue.IsEmpty);
    }
}
