// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.action_queue;
using Xunit.Abstractions;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     动作队列失败通知路径的回归：只驱动真实 <see cref="ActionQueue" />，
///     验证失败结算与观察者隔离契约（迁移自缺陷现状实验）。
/// </summary>
/// <remarks>
///     原本这里断言的是缺陷现状（订阅者抛错使等待者永久未完成、
///     迟到的空闲等待看不到历史失败）；生产修复后改为期望契约断言。
/// </remarks>
public sealed class ActionQueueResearchTests(ITestOutputHelper output)
{
    /// <summary>第一个失败订阅者抛错时：其他订阅者仍被通知，步骤与本轮等待都以原异常结束。</summary>
    [Fact]
    public async Task 失败订阅者抛错_其他订阅者仍通知_结果不丢()
    {
        var queue = new ActionQueue();
        var gate = new TaskCompletionSource();
        var secondNotified = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var leftoverStepRan = false;

        queue.OnStepFailed += _ =>
            throw new InvalidOperationException("订阅者在 OnStepFailed 中抛错");
        queue.OnStepFailed += failure => secondNotified.TrySetResult(failure);

        _ = queue.Enqueue(() => gate.Task);
        var failedStep = queue.Enqueue(() => throw new InvalidOperationException("步骤失败"));
        var leftover = queue.Enqueue(() =>
        {
            leftoverStepRan = true;
            return Task.CompletedTask;
        });
        var idleTask = queue.WaitUntilIdleAsync();

        try
        {
            await Task.Run(() =>
            {
                Assert.Null(SynchronizationContext.Current);
                gate.SetResult();
            }).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            gate.TrySetResult();
        }

        // 步骤 Task 保留原始异常；被中止的本轮剩余步骤取消；本轮等待以原异常失败
        var stepError = await Assert.ThrowsAsync<InvalidOperationException>(() => failedStep);
        Assert.Equal("步骤失败", stepError.Message);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => leftover);
        var idleError = await Assert.ThrowsAsync<InvalidOperationException>(() => idleTask);
        Assert.Equal("步骤失败", idleError.Message);

        // 第二个订阅者被通知；剩余步骤未执行
        Assert.Same(stepError, await secondNotified.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(leftoverStepRan);

        output.WriteLine("观察者隔离后：本轮异常已交付，剩余取消，新轮次正常。");
    }

    /// <summary>A-04：失败通知中再次入队形成正常新轮次（新一轮不继承旧轮失败）。</summary>
    [Fact]
    public async Task 失败通知中再次入队_形成正常新轮次()
    {
        var queue = new ActionQueue();
        var observed = new List<string>();

        queue.OnStepFailed += _ => { };
        queue.OnStepFailed += failure =>
        {
            _ = queue.Enqueue(() =>
            {
                observed.Add("next");
                return Task.CompletedTask;
            });
        };
        _ = queue.Enqueue(() => throw new InvalidOperationException("首轮失败"));

        await queue.WaitUntilIdleAsync(CancellationToken.None);

        Assert.Equal(["next"], observed);
        Assert.True(queue.IsEmpty);
    }

    /// <summary>同步步骤失败：步骤 Task 立即失败；迟到的空闲等待只表示空闲（不追溯历史轮次）。</summary>
    [Fact]
    public async Task 同步失败_步骤结果可观察_迟到等待只表示空闲()
    {
        var queue = new ActionQueue();
        var failures = new List<Exception>();
        queue.OnStepFailed += failures.Add;

        var failed = queue.Enqueue(() => throw new InvalidOperationException("同步失败"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => failed);
        Assert.Equal("同步失败", error.Message);
        Assert.Single(failures);
        Assert.True(queue.IsEmpty);
        Assert.False(queue.IsRunning);

        // 失败轮结束后再等待：此刻空闲立即成功，不追溯上一轮失败
        var waiter = queue.WaitUntilIdleAsync();
        Assert.True(waiter.IsCompletedSuccessfully);
        await waiter;
        Assert.True(queue.IsEmpty);
    }
}
