# 01 公共追踪管线与 `RequestId` 闭环

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有经 GFramework 派发的顶层与嵌套 Command / Query 调用。

## 1 目的

在架构装配层以零业务样板的方式统一拦截所有 CQRS 执行，自动串联 `RequestId`、`StepId` 与 `ParentStepId`，打通「UI 发起 → 嵌套原子步骤日志 → 事件回执」全链路。

## 2 硬性不变量

1. **禁止在具体 Command / Query 中复制追踪样板**：生命周期开始/结束记录、耗时统计与异常状态标记一律由公共执行器装饰层统一采集。
2. **`RequestId` 全链路唯一贯穿**：同一顶层业务请求触发的所有嵌套 Command 与 Query 必须继承同一个 `RequestId`，并在发布快照就绪事件、请求结果事件与结构化日志时原样携带。
3. **追踪零副作用**：采集输入输出摘要只能使用当前执行点已持有的数据，**严禁为打日志额外发 Query、消费随机数或改变业务执行顺序**。

## 3 框架注入点（GFramework 0.7.1 实测验证）

优先在架构装配层统一拦截 CQRS 调用，避免在大量 Command / Query 中复制日志代码：

| 框架路径 | 标准注入机制 | 说明 |
| --- | --- | --- |
| **GFramework 0.7.1 统一入口**（含 `AbstractAsyncCommand` / `AbstractAsyncQuery` 及原生 CQRS） | 在 `Architecture.Configurator` 注册开放泛型 `IPipelineBehavior<TRequest, TResponse>`（如 `ExecutionTracingBehavior<,>`） | 实测确认：`CommandExecutor` 与 `AsyncQueryExecutor` 在存在 `CqrsRuntime` 时会自动通过 `Legacy*DispatchRequest` 桥接至 `CqrsRuntime`；在 Behavior 中拆包 `Target`/`Command` 属性即可统一拦截全部顶层与嵌套请求 |
| **无 `CqrsRuntime` 极简宿主** | 自定义或装饰命令/查询分发入口 | 仅当项目未引用 `GFramework.Cqrs` 时使用 |

## 4 `AsyncLocal` 作用域与可选接口契约

执行器装饰层维护不可变的 `AsyncLocal<ExecutionTraceScope>`，退出时在 `finally` 精确恢复外层作用域：

| 调用层级 | `RequestId` 来源 | `StepId` | `ParentStepId` |
| --- | --- | --- | --- |
| 顶层入口实现 `IIdentifiableRequest` | 采用调用侧生成的 `RequestId` | `"1"` | `null` |
| 顶层入口未实现 `IIdentifiableRequest` | 执行器自动生成唯一 `RequestId` | `"1"` | `null` |
| 内部嵌套 Command / Query | 继承外层 `RequestId` | 同请求内原子递增（`"2"`, `"3"`…） | 直接外层 `StepId` |

### 两个轻量可选扩展接口

- **`IIdentifiableRequest`**：由需要 UI 精准匹配回执（如 `RequestSnapshotCommand`、移动、保存）的顶层入口命令实现，让调用侧在发命令前即持有 `RequestId` 并在事件侧完成匹配。
- **`ITraceSummaryProvider`**：由具体原子 Command / Query 按需实现，返回轻量输入摘要与变更前后摘要（如 `before`/`after`、`cellIndex`/`tile`），供公共执行器写入 `Trace` 结构化字段（详见 [日志与 Trace 字段](07-logging-levels-trace-and-session-files.md)）。

## 5 常见反例与验收清单

### 常见反例

- 为 100 个原子 Command 手工编写 100 段重复的 `Stopwatch` + `_log.Trace` 样板代码。
- UI 发起快照请求不带 `RequestId`，无法区分哪条 `SnapshotReadyEvent` 属于自己本次打开页面。
- 在 `ITraceSummaryProvider` 中为了拼完整盘面又调用了一次 `SendQueryAsync`，导致追踪递归死循环。

### 验收清单

- [ ] 嵌套调用链（顶层入口 → 操作命令 → 原子写/查询）在会话日志中完整呈现同一 `requestId` 与准确的 `parentStepId → stepId` 树。
- [ ] 带 `IIdentifiableRequest` 的入口命令发出的 `RequestId` 与日志根 `requestId`、回执事件 `RequestId` 三处完全一致。
- [ ] 普通 Command / Query 类内部零手工 Trace 生命周期样板。
