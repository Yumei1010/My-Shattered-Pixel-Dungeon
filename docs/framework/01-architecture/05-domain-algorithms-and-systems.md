# 05 领域计算与 System 编排边界

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有纯规则计算、数学/几何/寻路/合并/随机掷骰算法，以及注册于 `SystemModule` 的业务 System。

## 1 目的

防止将纯计算逻辑强行塞进 `AbstractSystem` 造成容器膨胀和测试沉重，明确纯领域算法与业务编排 System 的边界、命名及缓存装配规则。

## 2 硬性不变量

1. **纯计算与纯规则算法独立实现，不强制注册为 System**：不涉及流程编排、跨原子步骤协调和事件发布的纯算法（网格几何、寻路、视野 FOV、合并推演、伤害/配方计算、牌型判定、随机选格掷块），统一实现为独立领域类放置于 `scripts/domain/<domain>/`。
2. **不注册为架构 System 的类严禁带 `System` 后缀**：`System` 后缀专用于注册的业务编排系统；独立领域类直接以职责命名（如 `GridGeometry`、`BoardMerger`、`GridPathfinder`、`TileSpawner`）。
3. **业务 System 聚焦编排且互不直连**：业务 System 负责准入判定、执行门协调、组合原子 Command/Query 与领域算法、提交/回滚与发布事件；**业务 System 之间禁止直接 `GetSystem`**。
4. **System 不保存第二份业务事实**：System 仅允许持有**非业务执行协调态**（如 `OperationGate`、只读服务引用），绝不持有可写业务状态。

## 3 领域计算 vs 业务 System 对照

| 维度 | 纯领域算法（`scripts/domain/`） | 业务 System（`scripts/system/`） |
| --- | --- | --- |
| 回答的问题 | 「按规则算出来是什么结果？」 | 「这次请求能不能做、按什么顺序做、做完通知谁？」 |
| 调用方式 | 同步纯方法，显式入参 + 结构化结果 | 经异步 CQRS 入口调用，编排原子步骤 |
| 外部依赖 | 零 Godot、零 Model、零 CQRS、零容器查询 | 经 Command / Query 访问 Model，按需取只读 Utility |
| 架构注册 | 不注册为 System | 注册于 `SystemModule` |
| 单元测试 | 无需启动容器，直接调用毫秒级验证 | 装配内存测试架构验证完整 CQRS + 事件闭环 |

## 4 算法装配、依赖传入与缓存策略

### 4.1 依赖显式传参

算法所需的随机源、配方目录或规则配置（如 `IRandomStream`、`RecipeCatalog`）一律通过**方法参数显式传入**，严禁算法内部 `GetUtility`，也不再编写 `UseDependencies(...)` 类测试专用后门。

### 4.2 工作缓冲与结构化结果

- 允许算法就地操作调用方传入的**工作缓冲**（如 `Span<T>`）以减少分配，但严禁直接接触 Model 内部数组。
- 涉及随机决策或需驱动表现动画的算法应返回**结构化事实结果**（如生成返回 `(Spawned, CellIndex, Item)`，合并返回 `(Moved, Movements)`），既便于精确原子写入，也为 [日志与复现](../02-execution-and-data/07-logging-levels-trace-and-session-files.md) 提供确定性依据。

### 4.3 缓存所有权选型

| 缓存场景 | 推荐装配方式 | 所有权与并发约束 |
| --- | --- | --- |
| **纯函数小集合缓存**（如各尺寸方向线表） | 领域类内部线程安全不可变缓存（`ConcurrentDictionary` + `ImmutableArray` / 只读包装） | 对外只返回不可变视图，**禁止裸露内部可变 `int[][]`** |
| **静态配置派生的只读目录**（如配方/技能索引） | 在 `ConfigModule` 注册为只读 `IUtility` | 装配期一次性构建，运行期只读，由调用方传参给算法 |
| **高频大缓冲工作区**（如寻路 A* 开放集） | 归属单一执行门独占持有，或池化租借并在 `finally` 归还 | 严禁跨并发请求共享同一可变工作区 |

### 4.4 调用位置选择

- 仅单个业务 System 使用的纯算法：由 System 读快照后直接同步调用，再经原子写命令提交。
- 跨多个 System 复用或需独立原子 Trace 的步骤：封装为可组合操作命令（读 → 调算法 → 原子写 → 返回结构化结果），仍由上层 System 编排与发事件。

## 5 常见反例与验收清单

### 常见反例

- 无状态的几何/合并类继承 `AbstractSystem` 注册进容器，导致纯函数单测被迫装配框架。
- 缓存方向线表的类直接返回内部 `int[][]`，调用方改动元素污染全局缓存。
- `MoveSystem` 直接 `GetSystem<StartSystem>()`，破坏执行门边界并形成系统网状耦合。

### 验收清单

- [ ] `scripts/domain/` 下所有类不继承 `AbstractSystem`、不带 `System` 后缀、不引用 Godot 与 Model。
- [ ] 缓存类对外返回不可变只读视图；所有外部依赖经方法参数传入，无测试注入后门。
- [ ] 业务 System 之间无直接 `GetSystem<其他业务System>` 调用。
