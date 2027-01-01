// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using MyShatteredPixelDungeon.scripts.component.hierarchical_state_machine;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     层级状态机契约测试（方案批次 B 验收 H-01..H-08 的补充项）。
/// </summary>
/// <remarks>
///     结构约束、生命周期顺序、Enter 中 Stop 已由
///     <see cref="HierarchicalStateMachineTests" /> 与
///     <see cref="Tests.components.StateMachineResearchTests" /> 覆盖；
///     本文件补充引用身份、重入守卫、回调异常清理与事件中的停止。
/// </remarks>
public class HierarchicalStateMachineContractTests
{
    /// <summary>日志型状态。</summary>
    private sealed class TrackedState(string name, List<string> log) : IState
    {
        public int Enters { get; private set; }
        public int Exits { get; private set; }

        public void Enter()
        {
            Enters++;
            log.Add($"{name}.Enter");
        }

        public void Process(double delta) { }

        public void Exit()
        {
            Exits++;
            log.Add($"{name}.Exit");
        }
    }

    /// <summary>H-02：Equals 相同的两个状态实例仍独立注册（引用身份，不是内容合并）。</summary>
    [Fact]
    public void H02_Equals相同实例_仍独立注册()
    {
        var machine = new HierarchicalStateMachine();
        var first = new EquatableState();
        var second = new EquatableState();

        // 两个 Equals 相等但引用不同的实例
        machine.AddState(first);
        machine.AddState(second);

        // 引用身份：两实例都被保留（Start 后 Enter 只发生在第一个）
        machine.Start();

        Assert.Same(first, machine.CurrentState);
        Assert.Equal(1, first.Enters);
        Assert.Equal(0, second.Enters);
    }

    private sealed class EquatableState(int id = 0) : IState
    {
        private static int _nextId;
        private readonly int _id = id == 0 ? _nextId++ : id;

        public int Enters { get; private set; }

        public void Enter() => Enters++;

        public void Process(double delta) { }

        public void Exit() { }

        public override bool Equals(object? obj) => obj is EquatableState;

        public override int GetHashCode() => 42;
    }

    /// <summary>H-02：未注册端点的转换被拒绝，失败不修改结构。</summary>
    [Fact]
    public void H02_未注册端点_拒绝且不修改结构()
    {
        var machine = new HierarchicalStateMachine();
        var registered = new TrackedState("registered", []);
        var unregistered = new TrackedState("unregistered", []);
        machine.AddState(registered);

        Assert.Throws<ArgumentException>(
            () => machine.AddTransition(registered, unregistered, new BoolCondition(() => true)));

        Assert.Throws<ArgumentException>(
            () => machine.AddTransition(unregistered, registered, new BoolCondition(() => true)));

        // 结构未变：条件满足也不切换（没有可用转换）
        machine.Start();
        machine.Process(0.016);
        Assert.Same(registered, machine.CurrentState);
    }

    /// <summary>H-06：Enter 抛错 → 根操作终止，整树无遗留活动状态；主异常可观察。</summary>
    [Fact]
    public void H06_Enter抛错_无遗留活动状态()
    {
        var machine = new HierarchicalStateMachine();
        var parent = new TrackedState("parent", []);
        var child = new ThrowingState();
        var sub = new HierarchicalStateMachine().AddState(child);
        machine.AddState(parent).AttachSubMachine(parent, sub);

        var error = Record.Exception(() => machine.Start());

        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal("enter failed", error.Message);
        Assert.Null(machine.CurrentState);
        Assert.Null(machine.ActiveState);
        Assert.False(machine.IsRunning);
    }

    private sealed class ThrowingState : IState
    {
        public void Enter() => throw new InvalidOperationException("enter failed");

        public void Process(double delta) { }

        public void Exit() { }
    }

    /// <summary>H-08：条件回调中 Stop → 放弃后续转换并沿正常路径退出。</summary>
    [Fact]
    public void H08_条件回调中Stop_放弃转换并正常退出()
    {
        var log = new List<string>();
        var machine = new HierarchicalStateMachine();
        var first = new TrackedState("first", log);
        var second = new TrackedState("second", log);
        machine.AddState(first).AddState(second);

        // 条件回调里请求停止：本 Process 放弃转换，随后沿正常路径退出
        machine.AddTransition(first, second, new StopInConditionCondition(machine));

        machine.Start();
        machine.Process(0.016);

        Assert.False(machine.IsRunning);
        Assert.Null(machine.CurrentState);
        Assert.Equal(new[] { "first.Enter", "first.Exit" }, log);
    }

    /// <summary>H-08：回调中递归 Start/Process 被拒绝；操作之外重复 Start 幂等。</summary>
    [Fact]
    public void H08_回调中递归调用被拒绝_操作外Start幂等()
    {
        var log = new List<string>();
        var machine = new HierarchicalStateMachine();
        var hook = new HookState("hook", log, machine);
        var tail = new TrackedState("tail", log);
        machine.AddState(hook).AddState(tail);
        machine.AddTransition(hook, tail, new BoolCondition(() => true));

        // Enter 回调里 Start：拒绝（根操作进行中），机器保持停止
        Assert.Throws<InvalidOperationException>(() => machine.Start());
        Assert.False(machine.IsRunning);

        // Process 回调里 Process：拒绝
        var machine2 = new HierarchicalStateMachine();
        var hookProcess = new HookState("process-hook", log, machine2, hookProcess: true);
        var plain = new TrackedState("plain", log);
        machine2.AddState(hookProcess).AddState(plain);
        machine2.AddTransition(hookProcess, plain, new BoolCondition(() => false));

        Assert.Throws<InvalidOperationException>(() => machine2.Start());
        Assert.False(machine2.IsRunning);

        // 操作之外重复 Start：幂等（普通状态不重新 Enter）
        var machine3 = new HierarchicalStateMachine();
        var state = new TrackedState("state", log);
        machine3.AddState(state).AddState(new TrackedState("tail", log));

        machine3.Start();
        machine3.Start();
        Assert.Equal(1, state.Enters);
        Assert.True(machine3.IsRunning);
    }

    /// <summary>H-05：Exit 中 Stop 幂等（不递归再次 Exit）。</summary>
    [Fact]
    public void H05_Exit中Stop_不递归()
    {
        var log = new List<string>();
        var machine = new HierarchicalStateMachine();
        var inner = new TrackedState("state", log);

        // Exit 回调里 Stop：登记请求 → 完成已开始的退出，不再次 Exit
        var exitStopState = new ExitStopState(inner, machine);
        machine.AddState(exitStopState);
        machine.Start();
        machine.Stop();

        Assert.Equal(1, inner.Exits);
        Assert.False(machine.IsRunning);
        Assert.Equal(new[] { "state.Enter", "state.Exit" }, log);
    }

    /// <summary>H-05：OnStateChanged 观察者中 Stop → 整棵机器最终停止。</summary>
    [Fact]
    public void H05_事件中Stop_整棵机器最终停止()
    {
        var log = new List<string>();
        var machine = new HierarchicalStateMachine();
        var first = new TrackedState("first", log);
        var second = new TrackedState("second", log);
        var child = new TrackedState("child", log);
        var sub = new HierarchicalStateMachine().AddState(child);
        machine.AddState(first).AddState(second).AttachSubMachine(second, sub);
        machine.AddTransition(first, second, new BoolCondition(() => true));

        // 转换完成事件的通知期间请求停止：通知完成后整树退出（进入事件不触发）
        machine.OnStateChanged += (from, _) =>
        {
            if (from is not null)
                machine.Stop();
        };

        machine.Start();
        machine.Process(0.016);   // 触发转换 first → second（含子机）

        Assert.False(machine.IsRunning);
        Assert.Null(machine.CurrentState);
        Assert.Null(machine.ActiveState);
        Assert.Equal(1, second.Exits);
        Assert.Equal(1, child.Exits);
    }

    /// <summary>结构冻结：运行中 AddState/AddTransition/Attach 拒绝；停止后允许。</summary>
    [Fact]
    public void 结构冻结_运行中拒绝_停止后允许()
    {
        var machine = new HierarchicalStateMachine();
        var first = new TrackedState("first", []);
        var second = new TrackedState("second", []);
        var third = new TrackedState("third", []);
        var sub = new HierarchicalStateMachine().AddState(second);
        machine.AddState(first).AttachSubMachine(first, sub);

        machine.Start();

        Assert.Throws<InvalidOperationException>(() => machine.AddState(third));
        Assert.Throws<InvalidOperationException>(
            () => machine.AddTransition(first, second, new BoolCondition(() => true)));
        Assert.Throws<InvalidOperationException>(
            () => machine.AttachSubMachine(first, new HierarchicalStateMachine().AddState(third)));

        machine.Stop();

        // 停止后：结构可调整
        machine.AddState(third);
        machine.AddTransition(first, third, new BoolCondition(() => false));
    }

    /// <summary>CurrentState 挂子机时仍指向父状态；ActiveState 才是最深活动状态。</summary>
    [Fact]
    public void CurrentState与ActiveState_语义()
    {
        var machine = new HierarchicalStateMachine();
        var parent = new TrackedState("parent", []);
        var child = new TrackedState("child", []);
        var sub = new HierarchicalStateMachine().AddState(child);
        machine.AddState(parent).AttachSubMachine(parent, sub);

        machine.Start();

        Assert.Same(parent, machine.CurrentState);   // 本机直接状态（父层）
        Assert.Same(child, machine.ActiveState);     // 最深活动状态
    }

    /// <summary>OnStateChanged 载荷是完成切换的最深来源与目标。</summary>
    [Fact]
    public void 事件载荷_最深来源与目标()
    {
        var machine = new HierarchicalStateMachine();
        var parent = new TrackedState("parent", []);
        var child = new TrackedState("child", []);
        var sub = new HierarchicalStateMachine().AddState(child);
        var other = new TrackedState("other", []);
        machine.AddState(parent).AddState(other).AttachSubMachine(parent, sub);
        machine.AddTransition(parent, other, new BoolCondition(() => true));

        var payloads = new List<(IState? From, IState To)>();
        machine.OnStateChanged += (from, to) => payloads.Add((from, to));

        machine.Start();
        machine.Process(0.016);

        // 进入：from=null，to=最深 child；切换：from=child，to=other（子机先退出）
        Assert.Equal(2, payloads.Count);
        Assert.Null(payloads[0].From);
        Assert.Same(child, payloads[0].To);
        Assert.Same(child, payloads[1].From);
        Assert.Same(other, payloads[1].To);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 子机换叶后父机切换_上一个状态取实际退出的叶子(bool sameFrame)
    {
        var parent = new TrackedState("parent", []);
        var left = new TrackedState("left", []);
        var right = new TrackedState("right", []);
        var end = new TrackedState("end", []);
        var sub = new HierarchicalStateMachine().AddState(left).AddState(right);
        sub.AddTransition(left, right, new BoolCondition(() => true));
        var machine = new HierarchicalStateMachine().AddState(parent).AddState(end);
        machine.AttachSubMachine(parent, sub);
        var leave = sameFrame;
        machine.AddTransition(parent, end, new BoolCondition(() => leave));

        machine.Start();
        var changes = new List<(IState? From, IState To)>();
        machine.OnStateChanged += (from, to) => changes.Add((from, to));
        machine.Process(0.016);
        if (!sameFrame)
        {
            Assert.Same(right, machine.ActiveState);
            Assert.Empty(changes);
            leave = true;
            machine.Process(0.016);
        }

        var change = Assert.Single(changes);
        Assert.Same(right, change.From);
        Assert.Same(end, change.To);
    }

    /// <summary>仅子机状态变化：子机自身事件触发，父机事件不冒泡。</summary>
    [Fact]
    public void 子机事件_不冒泡到父机()
    {
        var machine = new HierarchicalStateMachine();
        var parent = new TrackedState("parent", []);
        var left = new TrackedState("left", []);
        var right = new TrackedState("right", []);
        var sub = new HierarchicalStateMachine().AddState(left).AddState(right);
        sub.AddTransition(left, right, new BoolCondition(() => true));
        machine.AddState(parent).AttachSubMachine(parent, sub);

        var parentEvents = 0;
        var subEvents = 0;
        machine.OnStateChanged += (_, _) => parentEvents++;
        sub.OnStateChanged += (_, _) => subEvents++;

        machine.Start();
        machine.Process(0.016);   // 子机内 left → right

        // 子机事件由子机发出；父机没有新的切换事件（父层状态没变）
        Assert.Equal(1, parentEvents);   // 仅进入 parent 那一次
        Assert.Equal(2, subEvents);      // 进入 left + left→right
    }

    /// <summary>已挂载的空子机在启动时拒绝（配置错误，不静默吞掉父状态 Process）。</summary>
    [Fact]
    public void 已挂载空子机_启动时拒绝()
    {
        var machine = new HierarchicalStateMachine();
        var parent = new TrackedState("parent", []);
        machine.AddState(parent).AttachSubMachine(parent, new HierarchicalStateMachine());

        Assert.Throws<InvalidOperationException>(() => machine.Start());
        Assert.Null(machine.CurrentState);
        Assert.False(machine.IsRunning);
    }

    private sealed class HookState(string name, List<string> log, HierarchicalStateMachine machine, bool hookProcess = false) : IState
    {
        public int Enters { get; private set; }

        public void Enter()
        {
            Enters++;
            log.Add($"{name}.Enter");
            machine.Start();
        }

        public void Process(double delta)
        {
            log.Add($"{name}.Process");
            if (hookProcess)
                machine.Process(delta);
        }

        public void Exit() => log.Add($"{name}.Exit");
    }

    private sealed class ExitStopState(IState inner, HierarchicalStateMachine machine) : IState
    {
        public void Enter() => inner.Enter();

        public void Process(double delta) => inner.Process(delta);

        public void Exit()
        {
            machine.Stop();   // Exit 中请求停止：登记，不递归
            inner.Exit();
        }
    }

    private sealed class StopInConditionCondition(HierarchicalStateMachine machine) : ITransitionCondition
    {
        public bool ShouldTransition()
        {
            machine.Stop();
            return true;
        }
    }
}
