# Godot 与 GFramework 通用组件

这一批迁移提供五组组件。地牢的回合、存档、怪物决策和现有 UI 仍沿用原来的调用路径。组件的[来源和适配范围](provenance.md#通用组件)单独记录。

## 到哪里找

| 组件 | 创建方式 | 生命周期 |
| --- | --- | --- |
| [分层状态机](../scripts/component/hierarchical_state_machine/HierarchicalStateMachine.cs) | C# 中创建，使用 `AddState`、`AttachSubMachine`、`AddTransition` 配置 | 宿主调用 `Start` 和 `Process(delta)`，退出时 `Stop`。仅在同一线程使用 |
| [行为树](../scripts/component/behavior_tree/BehaviorTree.cs) | 编辑器添加 `BehaviorTree`，挂一个行为子节点。纯任务位于 [core](../scripts/component/behavior_tree/core) | 默认每帧推进。手动驱动先关闭 `AutoTick`，调用 `Tick(delta)`。运行中调整子树后显式 `Rebuild` |
| [动作队列](../scripts/component/action_queue/ActionQueue.cs) | 纯 C# 使用 `new ActionQueue()`。节点入树后在主线程使用 `MainThread.CreateQueue(this)` | 观察每个 `Enqueue` 返回的任务。退树时取消当前令牌并清空待执行项，重新入树后新建队列 |
| [补间树](../scripts/component/tween_tree/TweenTree.cs) | 编辑器添加 `TweenTree`，组合顺序、并行、属性、延时与回调片段 | `Play()` 返回独立句柄。等待 `Completion` 后区分完成、取消、替换、退出和失败。操作节点须在主线程 |
| [命名频段总线](../scripts/framework/events/ChannelEventBus.cs) | 架构通过 `ApplicationModule` 注册，每个架构实例拥有一份 `Channels` | 固定频段按名使用，临时频段用句柄和作用域，节点退树自动退订 |

## 同一个事件有谁能收到

以背包选中格子的高亮提示为例。格子内部点击可用 Godot `Pressed` 信号。若另一个独立面板也需要显示高亮，可以约定一个只包含数据的通知。下面是接入示例。

```csharp
public readonly record struct HighlightChanged(int ItemId);
```

两个节点引入 `MyShatteredPixelDungeon.scripts.framework.events` 和 `MyShatteredPixelDungeon.scripts.constants` 命名空间。在架构初始化完成、节点已入树时，在主线程执行相应代码。

```csharp
// 面板在本次入树时绑定。若需提前解除，保存返回值并调用 Dispose()。
this.RegisterEvent<HighlightChanged>(ChannelConstants.Ui, e => ShowHighlight(e.ItemId));

// 背包在高亮变化时通知。
this.SendEvent(ChannelConstants.Ui, new HighlightChanged(itemId));
```

- 频段名区分大小写。默认的 `Architecture.Events`、`Channels` 下的 `Ui` 和 `Gameplay` 三者相互隔离。默认业务通知继续用 GFramework 3.8 的 `Subscribe/Publish`。物品使用仍由一个控制器提交操作意图。
- [节点扩展](../scripts/framework/events/ContextAwareChannelExtensions.cs)在主线程直接通知。后台模块使用 `Architecture.Channels.SendOnChannel` 发布时，节点订阅会延迟回到主线程，投递前检查节点、订阅和频段实例。使用原始 `RegisterOnChannel` 的回调在发布线程执行，调用方负责退订。

### 一次选物，一份作用域

同一面板可以同时开两份。游戏会话持有 `var game = architecture.Channels.CreateScope("Dungeon")`，结束时调用 `game.Dispose()`。每份面板入树时创建自己的子作用域，并用 `GFramework.Godot.Extensions` 把它的寿命绑定到这次入树。

```csharp
var window = game.CreateScope("Inventory");
window.DisposeWhenNodeExits(this);
var selection = window.CreateChannel("Selection");
this.RegisterEvent<HighlightChanged>(selection, e => ShowHighlight(e.ItemId));

// 把 selection 传给这份面板的生产者。工作线程也可发布纯数据。
selection.Publish(new HighlightChanged(itemId));
```

- [作用域](../scripts/framework/events/ChannelScope.cs)按实例隔离。同一作用域内重复创建同名频段会抛出异常。子作用域可同名，彼此不会收到对方的消息。退树关闭这份窗口，父作用域关闭时同时关闭所有后代。隐藏时若已结束选物，也要主动释放该作用域。
- [频段句柄](../scripts/framework/events/EventChannel.cs)绑定原实例。关闭后 `Publish` 返回 `false`，新订阅抛出 `ObjectDisposedException`。已排队的节点通知在主线程再次检查句柄。已经执行中的回调仍须自行检查会话与取消令牌。
- `Channels.CreateChannel(name)` 创建根级句柄，固定名称的发送接口也能访问它。按名发送会懒创建，名称重用后可能命中新实例。临时生产者请保留原句柄。根级 `ChannelCount` 和 `ChannelNames` 仅统计根频段。`ClearChannels()` 会关闭所有频段及子作用域，不能用来关闭单个面板。

## 停止与重新进入

- **分层状态机** 的 `OnStateChanged` 报告切换前后的最深状态。子机 A 刚切到 B，父机同帧退出时报告 B 到目标状态。子机自己的转换仍只通知子机。
- **行为树** 在首帧前也能 `Stop()`。动作内停止会跳过后续分支，等当前回调返回再中止一次。该帧返回 `Failure`，不缓存终态。接口 `Abort` 中止运行中的树，`Reset` 清空终态，运行中须先中止。`Restart` 沿用原绑定，`Rebuild` 才应用更换的动作、条件、清理回调和节点结构。绑定的 Godot 方法必须存在且无参。
- **动作队列** 的 `Clear()` 只清除排队项，`CancelCurrent()` 只请求取消当前步骤，`CancelAll()` 同时执行两者。当前步骤实际退出后才会继续。已加入本轮的 `WaitUntilIdleAsync()` 会在本轮结束时收到取消。真实异常仍以失败交付。跨线程长期投递使用绑定节点的队列，单次投递可在主线程调用 `MainThread.RunAsync(owner, token, step)`。
- **补间树** 的 `TweenPropertyNode.Property` 支持 `position:x`、`modulate:a` 等子属性，目标值按末级类型填写。用 [TweenCallbackNode](../scripts/component/tween_tree/TweenCallbackNode.cs) 的 `Callback` 或 `SetCallback(Action)` 插入无参同步回调。每次播放固定绑定，构建或 C# 回调失败通过该次播放的 `Completion` 返回 `Failed`。回调只做表现，业务结算仍由命令完成。

节点绑定队列示例。步骤需要主动传递令牌，等待后再次检查令牌再访问场景。调用方要观察返回任务，区分取消与异常。

```csharp
// 入树时创建一次，保存在面板字段中。
_queue = MainThread.CreateQueue(this);

// 在异步方法中排入一步。ShowHighlight 在主线程执行。
await _queue.Enqueue(async token =>
{
    await Task.Delay(100, token);
    token.ThrowIfCancellationRequested();
    ShowHighlight(itemId);
});
```

## 验证

使用[开发环境](development.md)中的 .NET 10 和 Godot 4.8 .NET，在项目根目录运行。下列 Bash 示例将存档写入临时目录。

```bash
export SPD_SAVE_DIR="$(mktemp -d)"
dotnet test tests/managed -c Debug --filter 'FullyQualifiedName~Tests.components|FullyQualifiedName~Tests.application'
dotnet build My-Shattered-Pixel-Dungeon.csproj -c Debug -p:ComponentTests=true
godot --headless --editor --path . --import
godot --headless --path . --max-fps 90 res://tests/godot/components/runner.tscn
dotnet build My-Shattered-Pixel-Dungeon.csproj -c Debug
```

原生测试检查真实架构订阅、同名窗口隔离、主线程投递、退树重入、树结构错误、取消、补间子属性和动画资源清理。无效行为树用例会主动触发警告。成功时应看到 `COMPONENT TESTS PASS` 并以 0 退出。仅显式启用 `ComponentTests` 的 Debug 构建包含原生测试宿主，最后一条命令恢复日常构建。
