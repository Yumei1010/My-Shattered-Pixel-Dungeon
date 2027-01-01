using MyShatteredPixelDungeon.scripts.component.action_queue;

namespace MyShatteredPixelDungeon.Tests.components;

public sealed class ActionQueueCancellationTests
{
    [Fact]
    public async Task CancelCurrent_WaitsForActualExit_ThenRunsNextWithFreshToken()
    {
        var queue = new ActionQueue();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken captured = default;
        var current = queue.Enqueue(async token =>
        {
            captured = token;
            await release.Task;
            token.ThrowIfCancellationRequested();
        });
        var next = queue.Enqueue(token =>
        {
            Assert.False(token.IsCancellationRequested);
            return Task.CompletedTask;
        });
        var round = queue.WaitUntilIdleAsync();

        queue.CancelCurrent();
        queue.CancelCurrent();
        Assert.True(captured.IsCancellationRequested);
        Assert.False(current.IsCompleted);
        Assert.False(next.IsCompleted);
        Assert.Equal(1, queue.PendingCount);

        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current);
        await next;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => round);
        Assert.True(queue.IsEmpty);
    }

    [Fact]
    public async Task CancelAll_CancelsCurrentAndPending_AllowsNewWork()
    {
        var queue = new ActionQueue();
        var current = queue.Enqueue(token => Task.Delay(Timeout.Infinite, token));
        var pending = queue.Enqueue(() => throw new InvalidOperationException("Should not start."));
        var round = queue.WaitUntilIdleAsync();
        await Task.Run(queue.CancelAll);
        await queue.Enqueue(() => Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(5));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => round);
        await queue.WaitUntilIdleAsync();
    }

    [Fact]
    public async Task CancelWhileScheduled_DoesNotStartLegacyStep()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ActionQueue(async step =>
        {
            await release.Task;
            await step();
        });
        var current = queue.Enqueue(() => throw new InvalidOperationException("Should not start."));
        queue.CancelCurrent();
        release.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current);
        await queue.Enqueue(() => Task.CompletedTask);
    }

    [Fact]
    public async Task RealFailureAfterCancellation_WinsEvenIfWaiterHasLeft()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("Step failed during cleanup.");
        var notified = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ActionQueue();
        queue.OnStepFailed += error => notified.TrySetResult(error);
        var current = queue.Enqueue(() => release.Task);
        var pending = queue.Enqueue(() => Task.CompletedTask);
        using var waiter = new CancellationTokenSource();
        var abandoned = queue.WaitUntilIdleAsync(waiter.Token);
        waiter.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);

        queue.CancelCurrent();
        release.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => current));
        Assert.Same(failure, await notified.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await queue.WaitUntilIdleAsync();
    }

    [Fact]
    public async Task CancellationCallback_CanReenterQueueAndThrowWithoutStoppingIt()
    {
        var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new ActionQueue(observerFailureSink: error => reported.TrySetResult(error));
        var current = queue.Enqueue(token =>
        {
            token.Register(() =>
            {
                queue.CancelCurrent();
                throw new InvalidOperationException("Callback failed.");
            });
            return Task.Delay(Timeout.Infinite, token);
        });
        var next = queue.Enqueue(() => Task.CompletedTask);

        queue.CancelCurrent();

        await next.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current);
        var observerFailure = await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsType<InvalidOperationException>(observerFailure.GetBaseException());
    }

    [Fact]
    public async Task ConcurrentCancelAndCompletion_AllItemsSettleExactlyOnce()
    {
        var queue = new ActionQueue();
        for (var i = 0; i < 100; i++)
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var current = queue.Enqueue(token => gate.Task.WaitAsync(token));
            var executed = 0;
            var next = queue.Enqueue(() =>
            {
                Interlocked.Increment(ref executed);
                return Task.CompletedTask;
            });
            await Task.WhenAll(Task.Run(queue.CancelAll), Task.Run(queue.CancelCurrent), Task.Run(gate.SetResult));
            try
            {
                await Task.WhenAll(current, next).WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException)
            {
                Assert.True(current.IsCanceled || next.IsCanceled);
            }
            Assert.InRange(executed, 0, 1);
            Assert.True(current.IsCompleted && next.IsCompleted);
        }
        await queue.Enqueue(() => Task.CompletedTask);
    }
}
