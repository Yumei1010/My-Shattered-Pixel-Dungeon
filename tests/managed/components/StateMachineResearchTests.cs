// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
#pragma warning disable MA0048 // 文件内附带最小状态记录类型
using MyShatteredPixelDungeon.scripts.component.hierarchical_state_machine;

namespace MyShatteredPixelDungeon.Tests.components;

/// <summary>
///     分层状态机的结构与生命周期回归（迁移自缺陷现状实验）：只通过公开 API 观察。
/// </summary>
/// <remarks>
///     安全边界：凡是会形成图环的用例（自挂载、祖先循环）都<b>只验证 Parent 图与拒绝</b>，绝不调用 Start。
///     原实验记录的缺陷现状（自挂载被接受、祖先环被接受、运行中替换遗留孤儿子机、
///     Enter 内 Stop 留下运行中的子机）在生产修复后已迁移为期望契约断言。
/// </remarks>
public sealed class StateMachineResearchTests
{
    /// <summary>H-01/H-02：自挂载被拒绝，失败后结构不变。</summary>
    [Fact]
    public void 自挂载_被拒绝且结构不变()
    {
        var machine = new HierarchicalStateMachine();
        var state = new RecordingState("only");
        machine.AddState(state);

        Assert.Throws<InvalidOperationException>(() => machine.AttachSubMachine(state, machine));

        // 失败操作不修改结构：Parent 仍为 null，状态仍已注册
        Assert.Null(machine.Parent);
        Assert.Null(machine.SubMachine);
        Assert.Null(machine.CurrentState);
        Assert.False(machine.IsRunning);
        Assert.Equal(0, state.EnterCount);
    }

    /// <summary>H-01：祖先环（反向挂载祖先）被拒绝，两侧 Parent 保持原值。</summary>
    [Fact]
    public void 祖先环_被拒绝且两侧Parent不变()
    {
        var parentMachine = new HierarchicalStateMachine();
        var parentState = new RecordingState("parent");
        parentMachine.AddState(parentState);

        var childMachine = new HierarchicalStateMachine();
        var childState = new RecordingState("child");
        childMachine.AddState(childState);

        parentMachine.AttachSubMachine(parentState, childMachine);
        Assert.Same(parentMachine, childMachine.Parent);

        // 反向挂载祖先：形成环，必须拒绝
        Assert.Throws<InvalidOperationException>(
            () => childMachine.AttachSubMachine(childState, parentMachine));

        // 失败不修改结构：Parent 链保持单向
        Assert.Null(parentMachine.Parent);
        Assert.Same(parentMachine, childMachine.Parent);

        // 同样不调用 Start
        Assert.False(parentMachine.IsRunning);
        Assert.False(childMachine.IsRunning);
        Assert.Equal(0, parentState.EnterCount);
        Assert.Equal(0, childState.EnterCount);
    }

    /// <summary>H-03：运行中替换子机被拒绝；停止后替换解除旧 Parent 并能正常再次启动。</summary>
    [Fact]
    public void 运行中替换子机_被拒绝_停止后替换解除旧Parent()
    {
        var log = new List<string>();
        var parentMachine = new HierarchicalStateMachine();
        var combat = new RecordingState("combat", log);
        var melee = new RecordingState("melee", log);
        var oldSub = new HierarchicalStateMachine().AddState(melee);
        parentMachine.AddState(combat).AttachSubMachine(combat, oldSub);

        parentMachine.Start();

        // 前置事实：旧子机确实在跑，活动状态是最深的 melee
        Assert.True(oldSub.IsRunning);
        Assert.Same(oldSub, parentMachine.SubMachine);
        Assert.Same(melee, parentMachine.ActiveState);
        Assert.Equal(new[] { "combat.Enter", "melee.Enter" }, log);

        var ranged = new RecordingState("ranged", log);
        var newSub = new HierarchicalStateMachine().AddState(ranged);

        // 运行中替换：拒绝，旧子机继续运行
        Assert.Throws<InvalidOperationException>(() => parentMachine.AttachSubMachine(combat, newSub));
        Assert.Same(oldSub, parentMachine.SubMachine);
        Assert.True(oldSub.IsRunning);
        Assert.Null(newSub.Parent);

        // 停止后替换：旧子机 Parent 解除、新子机接管
        parentMachine.Stop();
        Assert.Equal(new[] { "combat.Enter", "melee.Enter", "melee.Exit", "combat.Exit" }, log);

        parentMachine.AttachSubMachine(combat, newSub);

        Assert.Null(oldSub.Parent);
        Assert.Same(parentMachine, newSub.Parent);
        Assert.False(oldSub.IsRunning);

        parentMachine.Start();
        Assert.Same(ranged, parentMachine.ActiveState);
        Assert.Equal(new[] { "combat.Enter", "melee.Enter", "melee.Exit", "combat.Exit", "combat.Enter", "ranged.Enter" }, log);
    }

    /// <summary>H-04/H-05：Enter 中 Stop 不启动子机、不发未完成进入的切换通知；已进入状态得到配对 Exit。</summary>
    [Fact]
    public void Enter中Stop_不启动子机_不发假成功事件()
    {
        var log = new List<string>();
        var parentMachine = new HierarchicalStateMachine();
        var boss = new RecordingState("boss", log);
        var phase = new RecordingState("phase", log);
        var phaseSub = new HierarchicalStateMachine().AddState(phase);
        parentMachine.AddState(boss).AttachSubMachine(boss, phaseSub);

        // 进入 boss 时立即停止整台状态机（回调中 Stop 只登记请求）
        boss.OnEnter = parentMachine.Stop;

        var changes = new List<(IState? From, IState To)>();
        parentMachine.OnStateChanged += (from, to) => changes.Add((from, to));

        parentMachine.Start();

        // 父机已停止：当前状态清空，boss 收到配对 Exit
        Assert.Null(parentMachine.CurrentState);
        Assert.False(parentMachine.IsRunning);
        Assert.Null(parentMachine.ActiveState);
        Assert.Null(parentMachine.SubMachine);
        Assert.Equal(1, boss.EnterCount);
        Assert.Equal(1, boss.ExitCount);

        // 子机未被启动：没有孤儿后代
        Assert.False(phaseSub.IsRunning);
        Assert.Equal(0, phase.EnterCount);
        Assert.Equal(0, phase.ExitCount);

        // 未完成进入的切换没有发出"假成功"事件
        Assert.Empty(changes);

        parentMachine.Process(0.016);
        Assert.Equal(0, phase.ProcessCount);

        Assert.Equal(new[] { "boss.Enter", "boss.Exit" }, log);
    }

    /// <summary>记录型状态：只统计生命周期调用，不碰 Godot。</summary>
    private sealed class RecordingState : IState
    {
        private readonly List<string> _log;

        /// <summary>构造记录型状态；未提供日志时自建（自挂载/环用例无需日志）。</summary>
        public RecordingState(string name, List<string>? log = null)
        {
            Name = name;
            _log = log ?? new List<string>();
        }

        /// <summary>状态名（用于日志与断言）。</summary>
        public string Name { get; }

        /// <summary>Enter 调用次数。</summary>
        public int EnterCount { get; private set; }

        /// <summary>Exit 调用次数。</summary>
        public int ExitCount { get; private set; }

        /// <summary>Process 调用次数。</summary>
        public int ProcessCount { get; private set; }

        /// <summary>Enter 内部回调（用于复现"Enter 里停止状态机"）。</summary>
        public Action? OnEnter { get; set; }

        /// <inheritdoc />
        public void Enter()
        {
            EnterCount++;
            _log.Add($"{Name}.Enter");
            OnEnter?.Invoke();
        }

        /// <inheritdoc />
        public void Process(double delta) => ProcessCount++;

        /// <inheritdoc />
        public void Exit()
        {
            ExitCount++;
            _log.Add($"{Name}.Exit");
        }
    }
}
