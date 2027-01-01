// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.component.hierarchical_state_machine;

/// <summary>
///     分层状态机核心类。
///     由一系列状态和它们之间的转换组成，任意时刻只有一个"当前状态"。
///     <para>
///         分层体现在：某个状态可以挂一个子状态机（<c>AttachSubMachine</c>）。
///         进入该状态时自动进入子状态机的初始状态；每帧更新递归到最深层；
///         退出时自底向上退出（先子后父）。
///     </para>
///     <para>
///         结构约束：整棵树的拓扑在运行期间冻结；状态与转换端点使用<b>引用身份</b>，
///         自挂载、祖先循环、重复占用都会被拒绝且失败不修改结构。
///         根操作（Start/Stop/Process/转换）期间的重入调用会被拒绝；
///         回调里的 <see cref="Stop" /> 只登记请求，回调返回后按阶段规则处理。
///     </para>
///     <para>
///         使用示例（角色 AI：移动 / 战斗[近战|远程]）：
///         <code>
///         var fsm = new HierarchicalStateMachine()
///             .AddState(move)
///             .AddState(fight)
///             .AddTransition(move, fight, new BoolCondition(() =&gt; hasTarget))
///             .AddTransition(fight, move, new BoolCondition(() =&gt; !hasTarget))
///             .AttachSubMachine(fight, new HierarchicalStateMachine()
///                 .AddState(melee)
///                 .AddState(ranged)
///                 .AddTransition(melee, ranged, new BoolCondition(() =&gt; distanceFar)));
///         fsm.Start();
///         </code>
///     </para>
/// </summary>
public sealed class HierarchicalStateMachine
{
    private readonly List<IState> _states = new();
    private readonly List<Transition> _transitions = new();
    private readonly Dictionary<IState, HierarchicalStateMachine> _subMachines =
        new(ReferenceEqualityComparer.Instance);
    private IState? _current;

    // 根操作协调状态：归本树的根机所有，子机递归共享
    private HierarchicalStateMachine Root => Parent?.Root ?? this;
    private RootOperationKind _rootOperation;
    private bool _stopRequested;

    private enum RootOperationKind
    {
        None,
        Start,
        Process,
        Transition,
        Stop
    }

    /// <summary>
    ///     本机直接持有的当前状态（不递归到子状态机）；未运行时为 null。
    /// </summary>
    /// <remarks>
    ///     当前状态挂有子状态机时，<see cref="CurrentState" /> 仍指向该父状态（不是 null）；
    ///     若需要"真正在运行的最深状态"，请使用 <see cref="ActiveState" />。
    /// </remarks>
    public IState? CurrentState => _current;

    /// <summary>
    ///     当前处于活动状态的最深层状态机（本机或递归的子机）。
    /// </summary>
    public HierarchicalStateMachine ActiveMachine =>
        _current is not null && _subMachines.TryGetValue(_current, out var sub) && sub._current is not null
            ? sub.ActiveMachine
            : this;

    /// <summary>
    ///     状态切换事件：参数为（来源状态, 目标状态）。
    /// </summary>
    /// <remarks>
    ///     <para>载荷是该次<b>完成</b>切换的最深来源与最深目标；子机的切换由子机自身的本事件通知，不冒泡。</para>
    ///     <para>观察者异常被隔离并记录，不会改变状态机的结构、当前状态与转换结果。</para>
    /// </remarks>
    public event Action<IState?, IState>? OnStateChanged;

    /// <summary>
    ///     是否处于运行中（存在活动状态）。
    /// </summary>
    public bool IsRunning => ActiveState is not null;

    /// <summary>
    ///     当前处于活动状态的最深层状态（递归到子状态机）；无活动状态时为 null。
    /// </summary>
    /// <remarks>
    ///     与 <see cref="CurrentState" /> 的区别：当前状态挂有子状态机时，
    ///     <see cref="CurrentState" /> 仍返回该父状态，而本属性返回真正在运行的最深状态。
    /// </remarks>
    public IState? ActiveState => ActiveMachine.CurrentState;

    /// <summary>
    ///     父状态机；顶级状态机（未被嵌套）时为 null。
    /// </summary>
    public HierarchicalStateMachine? Parent { get; private set; }

    /// <summary>
    ///     当前状态挂载的子状态机；当前状态没有子状态机时为 null。
    /// </summary>
    public HierarchicalStateMachine? SubMachine =>
        _current is not null && _subMachines.TryGetValue(_current, out var sub) ? sub : null;

    /// <summary>
    ///     注册一个状态到本状态机。重复注册同一状态实例会被忽略（引用身份）。
    /// </summary>
    /// <exception cref="ArgumentNullException">状态为 null 时抛出。</exception>
    /// <exception cref="InvalidOperationException">本树正在运行或处于根操作中时抛出。</exception>
    /// <returns>本状态机（支持链式调用）</returns>
    public HierarchicalStateMachine AddState(IState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ThrowIfStructureChangeForbidden();

        if (!_states.Any(existing => ReferenceEquals(existing, state)))
            _states.Add(state);

        return this;
    }

    /// <summary>
    ///     添加一条转换规则：当前处于 <paramref name="from"/> 且 <paramref name="condition"/> 满足时切换到 <paramref name="to"/>。
    ///     同一状态的多个转换按添加顺序检查，第一个满足条件的生效。
    /// </summary>
    /// <exception cref="ArgumentNullException">任一参数为 null 时抛出。</exception>
    /// <exception cref="ArgumentException">from 或 to 尚未注册时抛出（失败不修改结构）。</exception>
    /// <exception cref="InvalidOperationException">本树正在运行或处于根操作中时抛出。</exception>
    /// <returns>本状态机（支持链式调用）</returns>
    public HierarchicalStateMachine AddTransition(IState from, IState to, ITransitionCondition condition)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(condition);
        ThrowIfStructureChangeForbidden();

        if (!_states.Any(existing => ReferenceEquals(existing, from)) ||
            !_states.Any(existing => ReferenceEquals(existing, to)))
            throw new ArgumentException("Transition endpoints must be registered states before adding a transition", "from");
#pragma warning disable MA0015
        _ = to;   // 端点校验统一在 above 抛出； paramName 单值限制下只标 from
#pragma warning restore MA0015

        _transitions.Add(new Transition(from, to, condition));
        return this;
    }

    /// <summary>
    ///     给某个状态挂载子状态机：进入该状态时自动进入 <paramref name="sub"/> 的初始状态，
    ///     每帧更新递归到子状态机，退出该状态时先退出子状态机。
    /// </summary>
    /// <remarks>
    ///     子机正在独立运行、自挂载、祖先循环、被其他父机占用、同一子机挂到本机另一状态时拒绝；
    ///     相同状态与相同子机的重复挂载视为幂等。停止期间替换子机会解除旧子机的 Parent。
    /// </remarks>
    /// <exception cref="InvalidOperationException">结构约束不满足或本树正在运行时抛出（失败不修改结构）。</exception>
    /// <returns>本状态机（支持链式调用）</returns>
    public HierarchicalStateMachine AttachSubMachine(IState state, HierarchicalStateMachine sub)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sub);
        ThrowIfStructureChangeForbidden();

        if (!_states.Any(existing => ReferenceEquals(existing, state)))
            throw new ArgumentException("Attach target state must be registered before attaching a sub-machine", nameof(state));

        // 候选关系验证（不动任何结构）：自挂载 / 祖先环 / 重复占用
        if (ReferenceEquals(sub, this))
            throw new InvalidOperationException("A state machine cannot be attached to itself");

        // 环判定双向：this 在 sub 的父链上，或 sub 已是 this 的祖先（挂载后 sub.Parent 将指向 this 形成环）
        if (ContainsInChain(this, static machine => machine.Parent, sub))
            throw new InvalidOperationException("Attaching this sub-machine would create a cycle in the parent chain");

        if (sub.Parent is not null && !ReferenceEquals(sub.Parent, this))
            throw new InvalidOperationException("The sub-state machine is already attached to another parent and cannot be attached again");

        if (sub.IsRunning)
            throw new InvalidOperationException("A running sub-machine cannot be attached; stop it first");

        // 同一子机已挂在本机另一个状态：拒绝（一个子机只能属于本机一个状态）
        foreach (var pair in _subMachines)
            if (ReferenceEquals(pair.Value, sub) && !ReferenceEquals(pair.Key, state))
                throw new InvalidOperationException("The sub-machine is already attached to another state of this machine");

        // 幂等：完全相同的状态与子机
        if (_subMachines.TryGetValue(state, out var existing) && ReferenceEquals(existing, sub))
            return this;

        // 停止期间替换：解除旧子机的 Parent（受控替换）
        if (_subMachines.TryGetValue(state, out var oldSub) && !ReferenceEquals(oldSub, sub))
            oldSub.Parent = null;

        _subMachines[state] = sub;
        sub.Parent = this;
        return this;
    }

    /// <summary>
    ///     进入状态机：进入初始状态（第一个注册的状态）。
    ///     若初始状态挂有子状态机，则递归进入其初始状态。
    /// </summary>
    /// <remarks>
    ///     已运行时无操作（幂等）；显式重启请先 <see cref="Stop" />。
    ///     已挂载的空子机（没有任何状态）视为配置错误，在启动前拒绝。
    /// </remarks>
    /// <exception cref="InvalidOperationException">根操作重入、外部驱动子机，或已挂载子机为空时抛出。</exception>
    public void Start()
    {
        ThrowIfPublicEntryForbidden(nameof(Start));

        if (_current is not null)
            return;

        if (_states.Count == 0)
            return;

        RunRootOperation<object?>(RootOperationKind.Start, static (machine, _) => machine.StartInternal(), null);
    }

    /// <summary>
    ///     停止状态机：自底向上退出当前状态（先子后父）并清空当前状态。
    /// </summary>
    /// <remarks>
    ///     用户回调（Enter/Process/条件/Exit）中调用时只登记停止请求：
    ///     Process 或条件回调请求停止会放弃尚未开始的转换，沿正常路径退出活动状态；
    ///     Enter 中请求停止不再启动尚未进入的后代、不发未完成进入的切换通知；
    ///     Exit 中请求停止完成已开始的退出并取消后续 Enter，重复调用幂等。
    /// </remarks>
    /// <exception cref="InvalidOperationException">外部直接驱动已挂载的子机时抛出。</exception>
    public void Stop()
    {
        if (Parent is not null)
            throw new InvalidOperationException("A sub-machine must be stopped by its parent; Stop on a sub-machine is forbidden");

        if (Root._rootOperation is not RootOperationKind.None)
        {
            // 根操作进行中（包括回调里）：登记停止请求，回调返回后按阶段规则处理
            Root._stopRequested = true;
            return;
        }

        if (_current is null)
            return;

        RunRootOperation<object?>(RootOperationKind.Stop, static (machine, _) => machine.ExitCurrentStateInternal(), null);
    }

    /// <summary>
    ///     每帧更新：若当前状态挂有子状态机则递归更新子状态机，否则更新当前状态；
    ///     随后检查本机转换。
    /// </summary>
    /// <remarks>
    ///     只向叶状态分发 Process；同一机器同一 Process 最多取一条转换（按注册顺序取第一个满足条件者）。
    ///     条件回调里请求停止时，放弃尚未开始的转换并沿正常路径退出活动状态。
    /// </remarks>
    /// <param name="delta">距上一帧的时间（秒）</param>
    /// <exception cref="InvalidOperationException">根操作重入或外部驱动子机时抛出。</exception>
    public void Process(double delta)
    {
        ThrowIfPublicEntryForbidden(nameof(Process));

        if (_current is null)
            return;

        RunRootOperation<double>(RootOperationKind.Process, static (machine, d) => machine.ProcessInternal(d), delta);
    }

    /// <summary>本机直接状态；仅父级在进入/退出本机时写入。</summary>
    private void ChangeStateInternal(IState next)
    {
        var root = Root;
        // 子机可能刚在本帧完成切换。必须在退出清空活动路径之前取当前叶子。
        var previousDeepest = ActiveState;

        ExitCurrentStateInternal();
        if (root._stopRequested)
            return;   // Exit 回调请求停止：完成已开始的退出，取消后续 Enter

        _current = next;
        next.Enter();
        if (root._stopRequested)
            return;   // Enter 回调请求停止：不启动尚未进入的后代，不发未完成进入的切换通知

        if (_subMachines.TryGetValue(next, out var sub))
        {
            if (sub._states.Count == 0)
                throw new InvalidOperationException("An attached sub-machine has no states; configure it before starting the machine");

            sub.StartInternal();
        }

        if (root._stopRequested)
            return;

        RaiseStateChanged(previousDeepest, ActiveState ?? next);
    }

    private void StartInternal()
    {
        ChangeStateInternal(_states[0]);
    }

    private void ProcessInternal(double delta)
    {
        if (_current is null)
            return;
        if (_subMachines.TryGetValue(_current, out var sub))
            sub.ProcessInternal(delta);
        else
            _current.Process(delta);
        if (!Root._stopRequested)
            TryTransitionInternal();
    }

    private void TryTransitionInternal()
    {
        if (_current is null)
            return;

        var root = Root;
        foreach (var transition in _transitions)
        {
            var matches = transition.ShouldTransition(_current);
            if (root._stopRequested)
                return;
            if (!matches)
                continue;

            root._rootOperation = RootOperationKind.Transition;
            try
            {
                ChangeStateInternal(transition.To);
            }
            catch (Exception error)
            {
                throw FailRootOperation(error);
            }
            finally
            {
                root._rootOperation = RootOperationKind.Process;
            }

            return;
        }
    }

    private void CompleteStopRequestIfAny()
    {
        var root = Root;
        if (!root._stopRequested)
            return;

        root._stopRequested = false;
        root._rootOperation = RootOperationKind.Stop;
        try
        {
            root.ExitCurrentStateInternal();
        }
        finally
        {
            root._rootOperation = RootOperationKind.Start;
        }
    }

    /// <summary>退出当前状态：先递归退出子机，再退出本机状态；结构引用先清再回调，保证清理路径不会重复 Exit。</summary>
    private void ExitCurrentStateInternal()
    {
        if (_current is null)
            return;

        if (_subMachines.TryGetValue(_current, out var sub))
            sub.ExitCurrentStateInternal();

        var exiting = _current;
        _current = null;
        exiting.Exit();
    }

    /// <summary>运行一个根操作：登记种类 → 执行 → 统一失败清理与请求收尾。</summary>
    private void RunRootOperation<TArg>(RootOperationKind kind, Action<HierarchicalStateMachine, TArg> body, TArg argument)
    {
        var root = Root;
        root._rootOperation = kind;
        try
        {
            body(this, argument);
            CompleteStopRequestIfAny();
        }
        catch (Exception error)
        {
            throw FailRootOperation(error);
        }
        finally
        {
            FinishRootOperation();
        }
    }

    private void RunRootOperation(RootOperationKind kind, Action<HierarchicalStateMachine> body)
    {
        var root = Root;
        root._rootOperation = kind;
        try
        {
            body(this);
            CompleteStopRequestIfAny();
        }
        catch (Exception error)
        {
            throw FailRootOperation(error);
        }
        finally
        {
            FinishRootOperation();
        }
    }

    /// <summary>回调抛错：终止本次根操作并尽力退出活动路径；主异常排第一位，清理异常聚合在后。</summary>
    private Exception FailRootOperation(Exception main)
    {
        var root = Root;
        var cleanupErrors = new List<Exception>();
        root.CleanupAfterFailure(cleanupErrors);

        root._stopRequested = false;

        return cleanupErrors.Count == 0 ? main : new AggregateException([main, .. cleanupErrors]);
    }

    private void CleanupAfterFailure(List<Exception> errors)
    {
        foreach (var sub in _subMachines.Values)
            sub.CleanupAfterFailure(errors);
        var exiting = _current;
        _current = null;
        if (exiting is null)
            return;
        try { exiting.Exit(); }
        catch (Exception error) { errors.Add(error); }
    }

    /// <summary>清理路径中顺藤摸瓜的子机（此时不能走 SubMachine 属性，它只看 _current）。</summary>
    private HierarchicalStateMachine? SubMachineInternalWhileCleaning()
    {
        foreach (var pair in _subMachines)
        {
            if (pair.Value._current is not null)
                return pair.Value;
        }

        return null;
    }

    private void FinishRootOperation()
    {
        var root = Root;
        root._rootOperation = RootOperationKind.None;
        root._stopRequested = false;
    }

    private void ThrowIfStructureChangeForbidden()
    {
        var root = Root;
        if (root._rootOperation is not RootOperationKind.None)
            throw new InvalidOperationException("The state machine structure is frozen during a root operation; stop it before changing the structure");

        if (root._current is not null)
            throw new InvalidOperationException("The state machine structure is frozen while running; stop it before changing the structure");
    }

    /// <summary>公开入口守卫：根操作重入拒绝；外部不能驱动已挂载的子机。</summary>
    private void ThrowIfPublicEntryForbidden(string entry)
    {
        var root = Root;
        if (Parent is not null)
            throw new InvalidOperationException($"A sub-machine must be driven by its parent; {entry} on a sub-machine is forbidden");

        if (root._rootOperation is not RootOperationKind.None)
            throw new InvalidOperationException($"Reentrant {entry} is forbidden while a root operation is in progress");
    }

    private void RaiseStateChanged(IState? from, IState to)
    {
        var handlers = OnStateChanged;
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<IState?, IState>)handler)(from, to);
            }
            catch (Exception observerError)
            {
                TraceObserverError(observerError);
            }
        }
    }

    private void TraceObserverError(Exception error)
    {
        try
        {
            System.Diagnostics.Trace.TraceError("HierarchicalStateMachine: OnStateChanged observer threw: {0}", error);
        }
        catch
        {
            // 诊断出口自身失败也不得破坏状态机
        }
    }

    /// <summary>沿指定链步进，判断目标是否出现在链上（含起点）；用于父链环检测。</summary>
    private static bool ContainsInChain<TState>(
        TState start,
        Func<TState, TState?> next,
        TState target)
        where TState : class
    {
        var cursor = start;
        var seen = new HashSet<TState>(ReferenceEqualityComparer.Instance);
        while (cursor is not null)
        {
            if (ReferenceEquals(cursor, target))
                return true;

            if (!seen.Add(cursor))
                return true;   // 链本身已成环（含目标与否都视为危险）

            cursor = next(cursor);
        }

        return false;
    }
}
