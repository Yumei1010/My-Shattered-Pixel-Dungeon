# 04 Model 权威状态、多聚合拆分与版本快照

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有在 `ModelModule` 中注册为权威业务状态的 `Model`。

## 1 目的

确立 `Model` 作为权威状态持有者的职责边界、数据不变量与业务策略的分离准则、多 Model 拆分判据，以及 `StateVersion` 与轻量回滚快照契约。

## 2 硬性不变量

1. **单一权威拥有者**：每项运行时业务事实只能归属一个 Model（或启用 ECS 时归属 `Arch World`），严禁多份可独立写入的副本。
2. **Model 绝不反向依赖上层**：禁止调用 `SendCommand`、`SendQuery`、`SendEvent`，禁止 `GetSystem` 或 `GetModel` 互相串门，禁止依赖 Godot 节点或直接 IO。
3. **不存储可派生的第二份可写状态**：可由权威事实严格推导的属性（如 `CellCount`、`CanMove`、`IsFull`）只提供纯只读派生属性或查询，绝不另存独立可写字段。
4. **守护数据结构不变量，不夹带业务策略**：Model 写入入口负责内存表示合法（如尺寸变更同步重建缓冲长度），但跨字段业务策略（如「切规则是否重置行动次数」）由业务 System 显式编排。
5. **不为空壳概念预建 Model**：仅凭直觉或 UI 节点数量建出无独立事实的空 Model 会诱导造出第二份状态；只有出现独立业务事实与生命周期时再拆分。

## 3 Model 允许与禁止内容

| 允许包含 | 禁止包含 |
| --- | --- |
| 所属聚合的权威业务事实、值对象与内部集合 | 跨能力业务流程编排与多步骤决策 |
| 受控只读访问（返回只读视图/副本，不外泄可变内部数组） | 直接返回内部 `T[]` / `List<T>` / `Dictionary<,>` 供外部改写 |
| 守护数据结构不变量的受控写入方法 | 在 setter 里偷偷触发其他业务流程或广播 UI 事件 |
| 纯派生只读属性 | 可被外部独立覆写的派生状态字段 |
| 单调递增的 `long StateVersion` 及版本推进入口 | 动画进度、悬停态等本地 UI 展示状态 |
| 轻量快照 `CaptureMemento()` / `RestoreMemento()`（采用模式 1 回滚时） | 文件/网络 IO 或直接操控引擎音频/窗口 API |

> 框架设置模型（如 `SettingsModel`）挂载引擎 `Applicator` 属于框架既定扩展机制，项目侧复用同一权威源而不复制第二套设置 Model，适配边界见 [数据分类与配置治理](../02-execution-and-data/04-data-classification-config-and-settings.md)。

## 4 多 Model 拆分判据

| 判断维度 | 倾向归入同一 Model | 倾向拆分为独立 Model |
| --- | --- | --- |
| 业务语义 | 共同描述同一个聚合实体或单局整体 | 能独立说明自己拥有哪一类业务事实 |
| 逻辑生命周期 | 一起创建、开局重置、结局部落 | 跨局保留或拥有独立重置/存档周期（如跨局货币、图鉴） |
| 一致性约束 | 字段间必须同时合法演进 | 校验与演进主要在各自内部完成 |
| 协作演进 | 绝大多数操作同时读写这组字段 | 有独立的读写入口、存档槽位或演进方向 |

- 跨 Model 关联使用**稳定 ID**（`ItemId`、`RunId`、`UnitId`），不持有对方内部可变引用。
- 单个 Model 结构复杂时优先拆**内部值对象、子数据对象或 partial 文件**，不盲目拆注册 Model。
- 若未来某元素从「容器内数值」演化为「拥有独立身份、可离盘进背包并跨工序加工的实体」，先明确**谁权威记录“实体当前位于何处”**再拆分。

## 5 `StateVersion` 与 `Memento` 契约

- **`StateVersion`**：每个需要事件保序、防旧快照覆盖或重放比对的权威 Model 维护单调递增 `long StateVersion`，按**每次有效顶层业务变更提交递增 1**；拒绝、无变化、取消或异常回滚后版本号不变。新局或读档时隔离版本比较基线。续局可恢复存档中的 `RunId`，另用会话令牌隔离加载前的回调。
- **`Memento`**：采用 [模式 1 回滚](../02-execution-and-data/03-failure-recovery-results-and-cancel.md) 的聚合由 Model 提供内部可见的 `CaptureMemento()` / `RestoreMemento(memento)`，深拷贝所有权威字段与 `StateVersion` 以支持异常原子还原。

## 6 常见反例与验收清单

### 常见反例

- `GetCells()` 直接返回内部 `_cells` 数组，导致调用方或事件订阅者顺手修改污染 Model。
- `Configure(profile)` 既校验重建格子数组，又硬编码重置预算，策略与结构约束耦合。
- 预先建出空的 `GridCellsModel`、`TilesModel`，与主盘面 Model 语义重叠。

### 验收清单

- [ ] Model 源码零引用 Godot 节点、业务 System、Command/Query 与 EventBus。
- [ ] 所有公开读接口均不暴露内部可变数组或集合引用。
- [ ] 有效顶层变更 `StateVersion` 严格 `+1`；拒绝、无变化、回滚后不变。
