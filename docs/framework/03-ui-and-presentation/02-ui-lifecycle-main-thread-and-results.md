# 02 UI 生命周期、主线程投递与统一请求回执

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有异步初始化页面、跨线程事件回调适配以及需要结束等待或反馈拒绝/失败的 UI 交互。

## 1 目的

用「三标识分工 + 主线程三条件防呆 + 统一轻量请求结果事件」彻底消灭页面中途退出崩溃、迟到回调污染新会话以及命令调用侧靠 `try/finally` 猜测业务终态的脆弱写法。

## 2 硬性不变量

1. **三标识各司其职、互不替代**：`pageSessionId` 拦截旧会话回调，`requestId` 匹配单次请求回执，`stateVersion` 比较业务状态新旧。
2. **所有节点操作必在 Godot 主线程且过三条件校验**：来自异步续体的回调经统一封装切回主线程，触碰节点前必须同时校验 `IsInstanceValid(this) && IsInsideTree() && session == _pageSessionId`。
3. **初始化中途退出立即中止**：页面在 `await WaitUntilReadyAsync()` 或加载资源中途已退出树时，醒来后立刻中止，不再触碰节点、不再发快照命令。
4. **纯事件驱动结束等待**：UI 统一通过轻量请求结果事件结束等待与反馈拒绝/失败，不在命令发送侧用 `try/finally` 猜测业务完成。

## 3 进场顺序与三标识分工

### 3.1 固定进场顺序

```text
1. 递增本地 _pageSessionId
2. 建立事件订阅（链式绑定 UnRegisterWhenNodeExitTree）
3. 等待架构就绪（WaitUntilReadyAsync）并加载本地展示资源
   └─ 每次 await 醒来立即校验三条件；失效直接 return
4. 分配 RequestId，经桥接发送 Request<Domain>SnapshotCommand(requestId)
5. 资源就绪前暂存快照；就绪后按 stateVersion 渲染最新版本并开放输入
```

### 3.2 三标识对照表

| 标识 | 来源与范围 | 解决的唯一问题 |
| --- | --- | --- |
| `pageSessionId` | 页面本地单调递增整型（每次进场与 `_ExitTree` 时递增） | 拦截页面关闭或重开前已排进 `CallDeferred` 的迟到主线程回调 |
| `requestId` | 调用侧分配（与 [追踪管线](../02-execution-and-data/01-tracing-pipeline-and-request-id.md) 共用） | 将 `SnapshotReadyEvent` 与 `RequestResultEvent` 精准匹配回发起方 |
| `stateVersion` | 权威 Model 单调递增版本号 | 防止初始化迟到的旧快照倒退覆盖已到达的新变化事件（切新局/读档时随新 `SessionId` 重置基线） |

## 4 统一轻量请求结果事件（`RequestResultEvent`）

按[请求、状态和外部效果](../02-execution-and-data/03-failure-recovery-results-and-cancel.md)分别消费消息。项目已有的回执可以承载相同语义。

| 收到的消息 | UI 处理 |
| --- | --- |
| 请求终态 | 只结束匹配会话与请求的等待。失败时展示稳定原因对应的提示，保留已提交内容。 |
| 状态变化或快照 | 按业务身份和内容版本更新。回执先到不能丢失后续事实，快照不补播历史动画。 |
| 应用或保存结果 | 标明未生效或未保存，重试失败的步骤，避免重复业务操作。 |

## 5 主线程投递封装与 `_ExitTree` 清理清单

- **主线程投递**：在 `.Events.cs` 统一通过公共小封装（内部使用 `Callable.From(...).CallDeferred()`）把事件处理切回 Godot 主线程，捕获进场时的 `session` 并在主线程入口复检三条件，避免每页手写遗漏。
- **渲染合并边界**：只有表达完整当前状态的快照可在积压时合并为最新一帧渲染；逐步动画、音效与一次性提示不能粗暴丢弃中间事件。
- **`_ExitTree()` 必做清理**：
  1. 递增 `_pageSessionId`，使全部排队中的迟到回调失效；
  2. 确认所有事件已退订（依赖 `UnRegisterWhenNodeExitTree(this)`）并断开手动信号（如 `Resized`）；
  3. 停止进行中的动效，清空渲染队列、等待映射与输入预缓存。

## 6 常见反例与验收清单

### 常见反例

- 用 `requestId` 替代 `stateVersion` 判断快照新旧，导致请求 A 发出后、并发的变更 B 先到，晚归的快照 A 依然覆盖了最新盘面。
- `ReadyAsync` 在 `await WaitUntilReadyAsync()` 期间页面已关闭，醒来未判 `IsInsideTree()` 直接给 `Label.Text` 赋值引发崩溃。
- 命令发送函数里写 `try { await SendCommandAsync(...); } finally { _pending = false; }`，业务拒绝或并发延迟时与事件流完全脱节。

### 验收清单

- [ ] 页面在 `WaitUntilReadyAsync()` 中途退出后零节点访问、零命令发出。
- [ ] 页面关闭后人为触发迟到异步事件与 `CallDeferred` 回调，全部被 `_pageSessionId` 无害拦截。
- [ ] 业务拒绝/无变化不发变化事件，但 UI 收到 `RequestResultEvent` 后正确解除等待状态。
