// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.behavior_tree;
using MyShatteredPixelDungeon.scripts.component.behavior_tree.core;
using MyShatteredPixelDungeon.scripts.enums.behavior_tree;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     行为树纯内核契约测试（方案批次 D 验收 B-01..B-08）。
/// </summary>
/// <remarks>
///     直接构造生产内核与短小的记录动作、显式时间量；不重写一套组合算法来证明自身。
/// </remarks>
public class BehaviorTreeCoreTests
{
    /// <summary>按脚本依次返回状态的记录动作；脚本耗尽后返回失败。</summary>
    private static ActionTask Scripted(params NodeStatus[] steps)
    {
        var index = 0;
        return new ActionTask(() => index < steps.Length ? steps[index++] : NodeStatus.Failure);
    }

    /// <summary>记录执行次数并返回成功的动作。</summary>
    private static ActionTask CountingAction(List<string> log, string name, NodeStatus result = NodeStatus.Success)
        => new(() =>
        {
            log.Add(name);
            return result;
        });

    /// <summary>持续 Running 的动作：每次执行记录并返回 Running，可注入中止清理。</summary>
    private static ActionTask GatedRunningAction(List<string> log, string name, Action? onAbort = null)
    {
        var task = new ActionTask();
        task.SetAction((BehaviorContext _) =>
        {
            log.Add(name);
            return NodeStatus.Running;
        });
        if (onAbort is not null)
            task.SetAbortHandler(_ => onAbort());
        return task;
    }

    /// <summary>B-01：一次动作与多帧 Wait 并行，动作只执行一次，完成后再次 Execute 仍无副作用。</summary>
    [Fact]
    public void B01_并行_动作只执行一次_终态后无副作用()
    {
        var log = new List<string>();
        var action = CountingAction(log, "action");
        var parallel = new ParallelTask();
        parallel.Add(action);
        parallel.Add(new WaitTask(0.1));
        var runner = new BehaviorRunner(parallel);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));
        Assert.Equal(["action"], log);           // 动作执行一次，等待继续
        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));
        Assert.Equal(["action"], log);           // 已成功的孩子不再执行副作用
        Assert.Equal(NodeStatus.Success, runner.Tick(0.08));
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));
        Assert.Equal(["action"], log);           // 整体终态缓存，无新副作用
    }

    /// <summary>B-02：RequireAll 的 Running / 成功 / 失败与空集合策略。</summary>
    [Fact]
    public void B02_并行_RequireAll策略()
    {
        // 任一失败即整体失败，仍在 Running 的孩子被中止
        var aborts = 0;
        var failing = Scripted(NodeStatus.Failure);
        var running = GatedRunningAction(new List<string>(), "run", () => aborts++);
        var all = new ParallelTask(ParallelPolicy.RequireAll);
        all.Add(failing);
        all.Add(running);
        var runner = new BehaviorRunner(all);

        Assert.Equal(NodeStatus.Failure, runner.Tick(0.01));
        Assert.Equal(1, aborts);                       // Running 孩子被中止，清理恰好一次
        Assert.Null(running.LastStatus);               // 被中止的孩子回到未执行
        Assert.Equal(NodeStatus.Failure, all.LastStatus);

        // 全部同帧成功
        var success1 = Scripted(NodeStatus.Success);
        var success2 = Scripted(NodeStatus.Success);
        var all2 = new ParallelTask(ParallelPolicy.RequireAll);
        all2.Add(success1);
        all2.Add(success2);
        Assert.Equal(NodeStatus.Success, new BehaviorRunner(all2).Tick(0.01));

        // 空集合保留默认成功（记录约定，两种策略一致）
        var empty = new ParallelTask(ParallelPolicy.RequireAll);
        Assert.Equal(NodeStatus.Success, new BehaviorRunner(empty).Tick(0.01));
        var emptyOne = new ParallelTask(ParallelPolicy.RequireOne);
        Assert.Equal(NodeStatus.Success, new BehaviorRunner(emptyOne).Tick(0.01));
    }

    /// <summary>B-02：RequireOne 的 Running / 成功 / 全部失败策略。</summary>
    [Fact]
    public void B02_并行_RequireOne策略()
    {
        var failing = Scripted(NodeStatus.Failure, NodeStatus.Failure);
        var succeeding = Scripted(NodeStatus.Running, NodeStatus.Success);
        var one = new ParallelTask(ParallelPolicy.RequireOne);
        one.Add(failing);
        one.Add(succeeding);
        var runner = new BehaviorRunner(one);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // 尚无成功
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));   // 第二个孩子成功 → 整体成功
        Assert.Equal(NodeStatus.Success, one.LastStatus);

        // 全部失败才整体失败（脚本耗尽后返回失败）
        runner.Restart();
        Assert.Equal(NodeStatus.Failure, runner.Tick(0.01));
        Assert.Equal(NodeStatus.Failure, one.LastStatus);
    }

    /// <summary>B-03：父任务提前终止时中止其他 Running 子树（含嵌套），清理回调恰好一次；已终结孩子留待 Reset。</summary>
    [Fact]
    public void B03_提前终止_中止其他Running子树_清理恰好一次()
    {
        var leafAborts = 0;
        var leaf = GatedRunningAction(new List<string>(), "leaf", () => leafAborts++);
        var sequence = new SequenceTask();
        sequence.Add(leaf);

        var failing = Scripted(NodeStatus.Running, NodeStatus.Failure);
        var parallel = new ParallelTask(ParallelPolicy.RequireAll);
        parallel.Add(sequence);
        parallel.Add(failing);
        var runner = new BehaviorRunner(parallel);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // 叶子 Running，另一孩子尚未失败
        Assert.Equal(NodeStatus.Running, leaf.LastStatus);

        Assert.Equal(NodeStatus.Failure, runner.Tick(0.01));   // 第二个孩子失败 → 整体失败
        Assert.Equal(1, leafAborts);                           // 嵌套叶子清理恰好一次
        Assert.Null(leaf.LastStatus);
        Assert.Null(sequence.LastStatus);                      // 整个子树重置回未执行
        Assert.Equal(NodeStatus.Failure, parallel.LastStatus);

        // 已终结的孩子（此前成功）留待父任务 Reset 时重置，不重新触发副作用
        var succeeded = Scripted(NodeStatus.Success);
        var lateFailure = Scripted(NodeStatus.Running, NodeStatus.Failure);
        var parallel2 = new ParallelTask(ParallelPolicy.RequireAll);
        parallel2.Add(succeeded);
        parallel2.Add(lateFailure);
        var runner2 = new BehaviorRunner(parallel2);
        Assert.Equal(NodeStatus.Running, runner2.Tick(0.01));
        Assert.Equal(NodeStatus.Success, succeeded.LastStatus);
        Assert.Equal(NodeStatus.Failure, runner2.Tick(0.01));
        Assert.Equal(NodeStatus.Success, succeeded.LastStatus);   // 终态保持，未被中止
        runner2.Restart();                                        // Reset 重置整个子树
        Assert.Null(succeeded.LastStatus);
    }

    /// <summary>B-04：Repeat 只统计本次执行；中止重启从零开始。</summary>
    [Fact]
    public void B04_重复_计数与中止重启()
    {
        var log = new List<string>();
        var action = CountingAction(log, "swing");
        var repeat = new RepeatTask(2);
        repeat.Add(action);
        var runner = new BehaviorRunner(repeat);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // 第一轮成功 → 继续
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));   // 第二轮 → 完成
        Assert.Equal(["swing", "swing"], log);
        Assert.Equal(NodeStatus.Success, repeat.LastStatus);

        // 中止重启从零开始：若计数未重置，一次 Tick 就会完成
        runner.Stop();
        runner.Restart();
        log.Clear();
        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));
        Assert.Equal(["swing"], log);
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));
        Assert.Equal(["swing", "swing"], log);
    }

    /// <summary>B-04：孩子失败使本次 Repeat 立即失败且不计数；无限重复不在一帧内阻塞。</summary>
    [Fact]
    public void B04_重复_失败不计数_无限重复逐帧推进()
    {
        var failing = Scripted(NodeStatus.Failure);
        var repeat = new RepeatTask(3);
        repeat.Add(failing);
        var runner = new BehaviorRunner(repeat);

        Assert.Equal(NodeStatus.Failure, runner.Tick(0.01));   // 失败立即终结，不计数
        Assert.Equal(NodeStatus.Failure, failing.LastStatus);
        runner.Restart();
        Assert.Equal(NodeStatus.Failure, runner.Tick(0.01));   // 计数从零：仍立即失败

        // 无限重复（Times <= 0）：每次 Tick 至多完成一次重复
        var tickLog = new List<string>();
        var forever = new RepeatTask(0);
        forever.Add(CountingAction(tickLog, "hit"));
        var infiniteRunner = new BehaviorRunner(forever);
        for (var frame = 0; frame < 3; frame++)
        {
            Assert.Equal(NodeStatus.Running, infiniteRunner.Tick(0.01));
            Assert.Equal(Enumerable.Repeat("hit", frame + 1), tickLog);
        }
    }

    /// <summary>B-05：Wait 显式时间量推进；零时长立即成功；停止重启清计时；非法值确定拒绝。</summary>
    [Fact]
    public void B05_等待_显式推进与非法值()
    {
        var wait = new WaitTask(1.0);
        var runner = new BehaviorRunner(wait);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.4));    // 首次 Execute 就计入该次时间量
        Assert.Equal(NodeStatus.Success, runner.Tick(0.6));    // 0.4 + 0.6 达到时长

        // 零时长：首次推进即成功
        var zero = new WaitTask(0);
        Assert.Equal(NodeStatus.Success, new BehaviorRunner(zero).Tick(0.0));

        // 停止重启：计时清零后重新等待
        var gated = new WaitTask(1.0);
        var gatedRunner = new BehaviorRunner(gated);
        Assert.Equal(NodeStatus.Running, gatedRunner.Tick(0.5));
        gatedRunner.Stop();
        gatedRunner.Restart();
        Assert.Equal(NodeStatus.Running, gatedRunner.Tick(0.5));   // 若计时未清零，这里会直接成功

        // 非法时长与非法时间量确定拒绝
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaitTask(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaitTask(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaitTask(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaitTask(1).Duration = -1);
        var deltaRunner = new BehaviorRunner(new WaitTask(1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => deltaRunner.Tick(-0.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => deltaRunner.Tick(double.NaN));
    }

    /// <summary>B-06：Sequence/Selector 从暂停位置继续；Reset 后从头；成功/失败项不再重复执行。</summary>
    [Fact]
    public void B06_顺序与选择_记忆式推进()
    {
        var log = new List<string>();
        var first = CountingAction(log, "a");
        var gated = GatedRunningAction(log, "b");
        var third = CountingAction(log, "c");
        var sequence = new SequenceTask();
        sequence.Add(first);
        sequence.Add(gated);
        sequence.Add(third);
        var runner = new BehaviorRunner(sequence);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // a 成功，b Running
        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // 从 b 继续，a 不重复
        Assert.Equal(["a", "b", "b"], log);                    // third 未到达

        runner.Stop();
        runner.Restart();
        log.Clear();
        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));   // Reset 后从头开始
        Assert.Equal(["a", "b"], log);

        // 选择器：前面失败的孩子不再重复执行，成功后兜底项未到达
        var selectorLog = new List<string>();
        var fallback = Scripted(NodeStatus.Failure);
        var selectorGated = GatedRunningAction(selectorLog, "s");
        var neverReached = CountingAction(selectorLog, "x");
        var selector = new SelectorTask();
        selector.Add(fallback);
        selector.Add(selectorGated);
        selector.Add(neverReached);
        var selectorRunner = new BehaviorRunner(selector);
        Assert.Equal(NodeStatus.Running, selectorRunner.Tick(0.01));
        Assert.Equal(NodeStatus.Running, selectorRunner.Tick(0.01));
        Assert.Equal(["s", "s"], selectorLog);
    }

    /// <summary>B-07：同一任务实例不被同时挂到两个执行父项；自环与祖先环拒绝；开始后拒绝新增。</summary>
    [Fact]
    public void B07_挂载约束_实例共享与环拒绝()
    {
        var child = new ActionTask(() => NodeStatus.Success);
        var parentA = new SequenceTask();
        var parentB = new SelectorTask();
        parentA.Add(child);

        Assert.Throws<InvalidOperationException>(() => parentB.Add(child));   // 已被其他父项持有
        Assert.Throws<InvalidOperationException>(() => parentA.Add(child));   // 重复添加到同一父项
        Assert.Single(parentA.Children);
        Assert.Empty(parentB.Children);

        // 自环与祖先环
        var selfLoop = new SequenceTask();
        Assert.Throws<InvalidOperationException>(() => selfLoop.Add(selfLoop));
        var parent = new SequenceTask();
        var nested = new SequenceTask();
        parent.Add(nested);
        Assert.Throws<InvalidOperationException>(() => nested.Add(parent));   // 祖先

        // 开始执行后拒绝新增
        var started = new SequenceTask();
        started.Add(new ActionTask(() => NodeStatus.Success));
        var runner = new BehaviorRunner(started);
        runner.Tick(0.01);
        Assert.Throws<InvalidOperationException>(() => started.Add(new ActionTask(() => NodeStatus.Success)));

        // 根任务已被运行器持有 → 第二个运行器拒绝
        Assert.Throws<InvalidOperationException>(() => new BehaviorRunner(started));
    }

    /// <summary>B-08：用户委托抛错 → 原异常可观察、本树停止、清理完成；清理抛错聚合且主异常排首位。</summary>
    [Fact]
    public void B08_用户异常_停止交付与清理聚合()
    {
        var original = new InvalidOperationException("boom");
        var aborts = 0;
        var calls = 0;
        var action = new ActionTask();
        action.SetAction((BehaviorContext _) =>
        {
            calls++;
            return calls == 1 ? NodeStatus.Running : throw original;
        });
        action.SetAbortHandler(_ => aborts++);
        var repeat = new RepeatTask(0);                 // 无限重复也不会逐帧重试
        repeat.Add(action);
        var runner = new BehaviorRunner(repeat);

        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));    // 先运行一帧，构成 Running 子树
        var delivered = Assert.Throws<InvalidOperationException>(() => runner.Tick(0.01));
        Assert.Same(original, delivered);               // 原异常交付
        Assert.Equal(1, aborts);                        // 树被尽力中止，清理恰好一次
        Assert.Null(action.LastStatus);                 // 中止后重置回未执行
        Assert.False(runner.IsActive);                  // 故障停止

        // 再次 Tick 拒绝，且可观察到原错误（不逐帧反复重试）
        var refused = Assert.Throws<InvalidOperationException>(() => runner.Tick(0.01));
        Assert.Same(original, refused.InnerException);

        // 清理委托抛错：主异常排聚合首位，原错误仍可观察
        var cleanupError = new InvalidOperationException("cleanup failed");
        var calls2 = 0;
        var failingAction = new ActionTask();
        failingAction.SetAction((BehaviorContext _) =>
        {
            calls2++;
            return calls2 == 1 ? NodeStatus.Running : throw original;
        });
        failingAction.SetAbortHandler(_ => throw cleanupError);
        var failingRunner = new BehaviorRunner(failingAction);
        Assert.Equal(NodeStatus.Running, failingRunner.Tick(0.01));   // 构成 Running 子树
        var aggregated = Assert.Throws<AggregateException>(() => failingRunner.Tick(0.01));
        Assert.Same(original, aggregated.InnerExceptions[0]);
        Assert.Contains(aggregated.InnerExceptions, e => ReferenceEquals(e, cleanupError));
    }

    /// <summary>Running 时 Reset 拒绝并要求先 Abort；对终态与未开始任务 Abort 为无操作（不清终态）。</summary>
    [Fact]
    public void 生命周期_Running重置拒绝_终态Abort无操作()
    {
        var repeat = new RepeatTask(2);
        repeat.Add(new ActionTask(() => NodeStatus.Success));
        var runner = new BehaviorRunner(repeat);
        Assert.Equal(NodeStatus.Running, runner.Tick(0.01));
        Assert.Throws<InvalidOperationException>(repeat.Reset);

        // 对终态任务 Abort 为无操作：终态保留，孩子缓存保留
        runner.Restart();
        runner.Tick(0.01);
        runner.Tick(0.01);
        Assert.Equal(NodeStatus.Success, repeat.LastStatus);
        repeat.Abort(new BehaviorContext());
        Assert.Equal(NodeStatus.Success, repeat.LastStatus);

        // 对未开始任务 Abort 为无操作
        var fresh = new SequenceTask();
        fresh.Add(new ActionTask(() => NodeStatus.Success));
        fresh.Abort(new BehaviorContext());
        Assert.Null(fresh.LastStatus);
    }

    /// <summary>自然完成后 Stop 保留终态；Restart 后从头开始新一次执行。</summary>
    [Fact]
    public void 生命周期_完成后Stop保留终态_Restart重新执行()
    {
        var log = new List<string>();
        var action = CountingAction(log, "a");
        var sequence = new SequenceTask();
        sequence.Add(action);
        var runner = new BehaviorRunner(sequence);

        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));
        runner.Stop();
        Assert.Equal(NodeStatus.Success, sequence.LastStatus);   // 终态保留
        Assert.False(runner.IsActive);

        runner.Restart();
        log.Clear();
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));     // 新一次执行：动作重新执行
        Assert.Single(log);
    }

    /// <summary>未配置委托的任务确定性失败；返回非法枚举值转为故障。</summary>
    [Fact]
    public void 失败契约_未配置委托与非法状态值()
    {
        Assert.Throws<InvalidOperationException>(() => new BehaviorRunner(new ActionTask()).Tick(0.01));
        Assert.Throws<InvalidOperationException>(() => new BehaviorRunner(new ConditionTask()).Tick(0.01));

        var undefined = new ActionTask(() => (NodeStatus)999);
        var runner = new BehaviorRunner(undefined);
        var delivered = Assert.Throws<InvalidOperationException>(() => runner.Tick(0.01));
        Assert.Contains("undefined NodeStatus", delivered.Message, StringComparison.Ordinal);
        Assert.False(runner.IsActive);

        // 非法并行策略在构造时拒绝
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParallelTask((ParallelPolicy)999));
    }

    /// <summary>Repeat/Inverter 恰好一个孩子；Inverter 交换成功与失败、Running 透传。</summary>
    [Fact]
    public void 装饰与重复_唯一孩子约束与取反()
    {
        var repeat = new RepeatTask(1);
        repeat.Add(new ActionTask(() => NodeStatus.Success));
        Assert.Throws<InvalidOperationException>(() => repeat.Add(new ActionTask(() => NodeStatus.Success)));

        var inverter = new InverterTask();
        inverter.Add(new ConditionTask(() => false));
        Assert.Throws<InvalidOperationException>(() => inverter.Add(new ConditionTask(() => true)));

        var runner = new BehaviorRunner(inverter);
        Assert.Equal(NodeStatus.Success, runner.Tick(0.01));   // 条件失败 → 取反成功

        // Running 透传
        var invertedGate = new InverterTask();
        invertedGate.Add(GatedRunningAction(new List<string>(), "g"));
        var gateRunner = new BehaviorRunner(invertedGate);
        Assert.Equal(NodeStatus.Running, gateRunner.Tick(0.01));
    }

    [Fact]
    public void 首帧抛错_清理所有已开始的并行分支()
    {
        var cleaned = new List<string>();
        var first = new ActionTask(() => NodeStatus.Running);
        first.SetAbortHandler(_ => cleaned.Add("first"));
        var original = new InvalidOperationException("First tick failed.");
        var second = new ActionTask(() => throw original);
        second.SetAbortHandler(_ => cleaned.Add("second"));
        var root = new ParallelTask();
        root.Add(first);
        root.Add(second);
        var runner = new BehaviorRunner(root);

        Assert.Same(original, Assert.Throws<InvalidOperationException>(() => runner.Tick(0.1)));
        Assert.Equal(new[] { "first", "second" }, cleaned);
        Assert.Null(root.LastStatus);
        Assert.Null(first.LastStatus);
        Assert.Null(second.LastStatus);
        Assert.False(runner.IsActive);
    }

    [Fact]
    public void 停止时清理抛错_运行器仍保持停止()
    {
        var task = new ActionTask(() => NodeStatus.Running);
        task.SetAbortHandler(_ => throw new InvalidOperationException("Cleanup failed."));
        var runner = new BehaviorRunner(task);
        runner.Tick(0.1);

        Assert.Throws<InvalidOperationException>(runner.Stop);
        Assert.False(runner.IsActive);
        Assert.Throws<InvalidOperationException>(() => runner.Tick(0.1));
        runner.Stop();
        runner.Restart();
        Assert.True(runner.IsActive);
    }

    [Theory]
    [InlineData("sequence", NodeStatus.Success)]
    [InlineData("selector", NodeStatus.Failure)]
    [InlineData("parallel", NodeStatus.Running)]
    public void 回调内停止_跳过后续分支且退出回调后只清理一次(string kind, NodeStatus result)
    {
        CompositeTask root = kind switch
        {
            "sequence" => new SequenceTask(),
            "selector" => new SelectorTask(),
            _ => new ParallelTask()
        };
        var events = new List<string>();
        var runner = new BehaviorRunner(root);
        var requestStop = true;
        var first = new ActionTask(() =>
        {
            if (!requestStop)
                return result;

            runner.Stop();
            events.Add("returned");
            return result;
        });
        first.SetAbortHandler(context =>
        {
            events.Add("abort");
            runner.Stop();
            first.Abort(context);
        });
        root.Add(first);
        root.Add(CountingAction(events, "next"));

        Assert.Equal(NodeStatus.Failure, runner.Tick(0.1));
        runner.Stop();
        Assert.Equal(new[] { "returned", "abort" }, events);
        Assert.Null(runner.LastStatus);
        Assert.Null(first.LastStatus);
        Assert.Null(runner.Fault);
        Assert.False(runner.IsActive);

        requestStop = false;
        runner.Restart();
        runner.Tick(0.1);
        Assert.Equal("next", events[^1]);
        runner.Stop();
    }

    [Fact]
    public void 运行与清理回调拒绝重入_递归停止幂等()
    {
        var task = new ActionTask();
        var runner = new BehaviorRunner(task);
        var aborts = 0;
        task.SetAction(context =>
        {
            Assert.Throws<InvalidOperationException>(() => runner.Tick(0.2));
            Assert.Throws<InvalidOperationException>(() => runner.Restart());
            Assert.Throws<InvalidOperationException>(() => task.Execute(context));
            Assert.Equal(0.1, context.Delta);
            return NodeStatus.Running;
        });
        task.SetAbortHandler(context =>
        {
            aborts++;
            runner.Stop();
            Assert.Throws<InvalidOperationException>(() => runner.Restart());
            Assert.Throws<InvalidOperationException>(() => task.Execute(context));
        });

        Assert.Equal(NodeStatus.Running, runner.Tick(0.1));
        runner.Stop();
        Assert.Equal(1, aborts);
        Assert.Null(runner.LastStatus);
        Assert.False(runner.IsActive);
    }

    [Fact]
    public void 并行提前结束时中止回调请求停止_不继续外层序列()
    {
        var sequence = new SequenceTask();
        var runner = new BehaviorRunner(sequence);
        var log = new List<string>();
        var parallel = new ParallelTask(ParallelPolicy.RequireOne);
        parallel.Add(GatedRunningAction(log, "running", () =>
        {
            log.Add("cleaned");
            runner.Stop();
        }));
        parallel.Add(CountingAction(log, "done"));
        sequence.Add(parallel);
        sequence.Add(CountingAction(log, "unexpected"));

        Assert.Equal(NodeStatus.Failure, runner.Tick(0.1));
        Assert.Equal(new[] { "running", "done", "cleaned" }, log);
        Assert.Null(sequence.LastStatus);
        Assert.False(runner.IsActive);
    }

    /// <summary>黑板保留与清除由 Restart 参数决定；Stop 默认保留。</summary>
    [Fact]
    public void 运行器_黑板保留与清除()
    {
        var runner = new BehaviorRunner(new SequenceTask());
        runner.Blackboard.Set("key", "value");

        runner.Stop();
        Assert.Equal("value", runner.Blackboard.Get<string>("key"));   // Stop 默认保留

        runner.Restart();
        Assert.Equal("value", runner.Blackboard.Get<string>("key"));   // Restart 默认保留

        runner.Restart(clearBlackboard: true);
        Assert.Null(runner.Blackboard.Get<string>("key"));
    }
}
