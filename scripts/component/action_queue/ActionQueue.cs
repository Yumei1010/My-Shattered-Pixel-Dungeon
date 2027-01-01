// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MyShatteredPixelDungeon.scripts.component.action_queue;

/// <summary>
///     串行执行异步步骤：前一步完成才执行下一步；一步失败即中止本轮，未开始步骤取消。
/// </summary>
/// <remarks>
///     <para>零 Godot / GFramework 依赖，允许跨线程入队；HSM 等单线程组件不适用本队列的并发面。</para>
///     <para>每次 <c>Enqueue</c> 返回该步骤自己的完成任务：步骤抛错时保留原始异常，
///     本轮剩余未开始步骤取消；<see cref="WaitUntilIdleAsync" /> 表示「加入等待时所在运行轮次」的结束，
///     不追溯历史轮次的结果。步骤主动取消时，本项与剩余项以取消结算，本轮等待者取消，
///     不触发 <see cref="OnStepFailed" />；取消不会记录为成功。</para>
///     <para>执行权在锁内交接：取不到下一项或失败清空时，都在同一次持锁操作中完成
///     「本轮关闭、运行标记归还、完成源摘取」；用户步骤、调度器、续体与事件处理器都在锁外执行。</para>
/// </remarks>
public sealed class ActionQueue
{
    private readonly Lock _gate = new();
    private readonly Queue<Entry> _pending = new();
    private readonly Func<Func<Task>, Task>? _schedule;
    private readonly Action<Exception>? _observerFailureSink;
    private TaskCompletionSource? _idle;
    private CancellationTokenSource? _current;
    private Task? _cancellationCallbacks;
    private bool _isRunning;

    /// <summary>
    ///     创建队列。
    /// </summary>
    /// <param name="schedule">每一步的调度方式（例如把步骤贴回主线程）；不传则直接调用步骤。</param>
    /// <param name="observerFailureSink">失败观察者或取消回调抛错时的诊断出口；不传则写 BCL Trace。</param>
    public ActionQueue(Func<Func<Task>, Task>? schedule = null, Action<Exception>? observerFailureSink = null)
    {
        _schedule = schedule;
        _observerFailureSink = observerFailureSink;
    }

    /// <summary>
    ///     某一步骤执行失败时触发（参数为该步骤抛出的原始异常）。
    /// </summary>
    /// <remarks>
    ///     步骤与本轮结果先完成结算，再逐个通知订阅者；订阅者异常被隔离并进入诊断出口，
    ///     不影响其他订阅者，也不会替换或吞掉步骤本身的异常。步骤主动取消不触发本事件。
    /// </remarks>
    public event Action<Exception>? OnStepFailed;

    /// <summary>队列是否正在执行（有步骤运行中或待执行）。</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _isRunning;
            }
        }
    }

    /// <summary>当前待执行步骤数（不含正在执行的）。</summary>
    public int PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count;
            }
        }
    }

    /// <summary>是否为空（无待执行且未在运行）。</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return !_isRunning && _pending.Count == 0;
            }
        }
    }

    /// <summary>
    ///     排入一个异步步骤；队列空闲则立即开始执行，否则等待前序完成。
    /// </summary>
    /// <returns>该步骤自己的完成任务：成功/失败/取消都由此交付，不经过后续的空闲等待。</returns>
    /// <exception cref="ArgumentNullException">当 <paramref name="step" /> 为 <see langword="null" /> 时抛出。</exception>
    public Task Enqueue(Func<Task> step)
    {
        ArgumentNullException.ThrowIfNull(step);

        return Enqueue(_ => step());
    }

    /// <summary>排入可协作取消的步骤。步骤应把令牌传入异步操作，访问节点前再次检查令牌。</summary>
    public Task Enqueue(Func<CancellationToken, Task> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var shouldStart = false;
        lock (_gate)
        {
            _pending.Enqueue(new Entry(step, source));
            if (!_isRunning)
            {
                _isRunning = true;
                shouldStart = true;
            }
        }

        if (shouldStart)
        {
            _ = RunAsync();
        }

        return source.Task;
    }

    /// <summary>
    ///     清空所有未开始步骤（正在执行的步骤不受影响）。
    /// </summary>
    /// <remarks>被清除的步骤以取消结算；当前步骤完成后本轮按其结果正常收尾。</remarks>
    public void Clear()
    {
        lock (_gate)
            DropPending();
    }

    /// <summary>
    ///     请求取消当前步骤，等它实际退出后继续排队项。已加入本轮的等待者在队列清空时收到取消。
    ///     令牌不能强行打断代码。若步骤仍抛出非取消异常，保留该失败并中止本轮。
    /// </summary>
    public void CancelCurrent()
    {
        lock (_gate)
            RequestCancellation();
    }

    /// <summary>同时清除待执行项并请求取消当前步骤。不清除之后新入队的步骤。</summary>
    public void CancelAll()
    {
        lock (_gate)
        {
            DropPending();
            RequestCancellation();
        }
    }

    // 以下两个操作只在锁内调用。CancelAsync 同步置位，回调在其他线程执行。
    private void RequestCancellation() => _cancellationCallbacks ??= _current?.CancelAsync();

    private void DropPending()
    {
        while (_pending.TryDequeue(out var entry))
            entry.Source.TrySetCanceled();
    }

    /// <summary>
    ///     等待「加入等待时所在运行轮次」结束。
    /// </summary>
    /// <returns>加入时已空闲则立即成功；否则等本轮收尾——本轮某步骤失败时以该异常失败。</returns>
    /// <remarks>
    ///     不追溯历史轮次；失败轮结束后再等待得到的是新一轮（此刻空闲立即成功）。
    ///     <paramref name="cancellationToken" /> 只取消本等待者，不影响其他等待者与队列执行。
    /// </remarks>
    public Task WaitUntilIdleAsync(CancellationToken cancellationToken = default)
    {
        Task round;
        lock (_gate)
        {
            if (!_isRunning)
                return Task.CompletedTask;

            round = (_idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }
        return round.WaitAsync(cancellationToken);
    }

    private async Task RunAsync()
    {
        var roundCancelled = false;
        while (true)
        {
            Entry step;
            CancellationTokenSource cancellation;
            lock (_gate)
            {
                if (!_pending.TryDequeue(out step))
                {
                    CloseRound(null, roundCancelled);
                    return;
                }

                _current = cancellation = new CancellationTokenSource();
            }

            // 调度器可能延迟若干帧才调用委托，不能只在出队时检查令牌。
            Task Start()
            {
                cancellation.Token.ThrowIfCancellationRequested();
                return step.Step(cancellation.Token);
            }

            Exception? error = null;
            try
            {
                await (_schedule is null ? Start() : _schedule(Start)).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                error = exception;
            }

            Task? callbacks;
            lock (_gate)
            {
                _current = null;
                callbacks = _cancellationCallbacks;
                _cancellationCallbacks = null;
                if (callbacks is not null && error is OperationCanceledException)
                    error = null; // 主动请求只影响当前步骤，步骤自行取消才中止整轮。

                if (error is not null)
                {
                    if (error is OperationCanceledException cancelled)
                        step.Source.TrySetCanceled(cancelled.CancellationToken);
                    else
                        Fail(step.Source, error);

                    DropPending();
                    CloseRound(error, error is OperationCanceledException);
                }
                else if (callbacks is not null)
                {
                    roundCancelled = true;
                    step.Source.TrySetCanceled(cancellation.Token);
                }
                else
                {
                    step.Source.TrySetResult();
                }
            }

            // CancelAsync 与 Dispose 不可并发，且不能持锁等待可能重入队列的回调。
            if (callbacks is not null)
            {
                try
                {
                    await callbacks.ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    ReportObserverFailure(exception);
                }
            }
            cancellation.Dispose();

            if (error is not null)
            {
                if (error is not OperationCanceledException)
                    NotifyFailure(error);
                return;
            }
        }
    }

    // 所有完成源都使用 RunContinuationsAsynchronously，锁内结算不会同步执行用户续体。
    private void CloseRound(Exception? error, bool cancelled)
    {
        if (cancelled)
            _idle?.TrySetCanceled();
        else if (error is not null)
            Fail(_idle, error);
        else
            _idle?.TrySetResult();

        _idle = null;
        _isRunning = false;
    }

    private static void Fail(TaskCompletionSource? source, Exception error)
    {
        // 等待者可能已撤销，或调用方只订阅了失败通知。观察内部异常仍保留 await 的原始异常。
        if (source?.TrySetException(error) == true)
            _ = source.Task.Exception;
    }

    /// <summary>逐个通知失败订阅者；单个订阅者异常被隔离进诊断出口，不替换原步骤异常。</summary>
    private void NotifyFailure(Exception failure)
    {
        var handlers = OnStepFailed;
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<Exception>)handler)(failure);
            }
            catch (Exception observerError)
            {
                ReportObserverFailure(observerError);
            }
        }
    }

    /// <summary>观察者异常进入窄诊断出口；诊断出口自身失败也不得让队列悬挂。</summary>
    private void ReportObserverFailure(Exception observerError)
    {
        try
        {
            if (_observerFailureSink is not null)
            {
                _observerFailureSink(observerError);
            }
            else
            {
                Trace.TraceError("ActionQueue: observer or cancellation callback threw: {0}", observerError);
            }
        }
        catch (Exception sinkError)
        {
            Trace.TraceError("ActionQueue: failure observer sink threw: {0}", sinkError);
        }
    }

    /// <summary>一次入队的工作项：步骤委托与该步骤专属的结果源。</summary>
    private readonly record struct Entry(Func<CancellationToken, Task> Step, TaskCompletionSource Source);
}
