# C# / GFramework 迁移约定

本目录定义 C# / GFramework 接口和行为规则，依据[原版研究](../research/README.md)制定。实现与验收状态统一记录在[实现台账](../execution/implementation-status.md)。

共享类型与纯算法入口的 v1 定义见 [共享接口表](shared-api-v1.md)。后续包以其为共同入口，不能独立发明不兼容类型。

原版样本的输入程序、数值编码、来源固定与消费者边界见 [参考数据协议 v1](reference-fixtures.md)。它不激活尚未发布 API 的产品任务。

[随机内核契约 v1](random-v1.md) 已有对应实现和交付，业务接入也已有代码，符合性待独立复核。当前 FAST-001 使用[地牢投影契约](dungeon-view-session-v1.md)，真实进度见[实现台账](../execution/implementation-status.md)。

## 职责与调用

```text
Godot 输入/信号 → 业务入口 Command → 业务 System
                                     ├─ Query：只读独立投影
                                     ├─ 原子 Command：受控修改 Model
                                     └─ Event：事实/快照/请求结果
Event → 主线程适配 → 视图显示与动画
```

- 视图只发业务意图；不发布自定义请求事件，不引用 Model 或调用业务 System，也不在命令结束后查询补齐显示。
- System 组合 Command / Query，不能通过 GetSystem 直接调用兄弟系统；跨域入口用 Command。
- 原子 Command / Query 可直接访问其负责的 Model；纯规则函数可以返回计算结果，但不能写 Model 或持有 Godot Node。
- 消息允许细到字段。只有真实组合需要才添加类型，不为尚未研究的所有内容批量生成空类。
- 公共业务入口的结果用事件交付。Command 成功返回 Task 不代表业务必然被接受，拒绝要有明确原因。
- 同步 CQRS 不进入 Godot 回调；没有 await 条件的信号边界用已有分发入口观察异常。

## 状态归属

以下是实施时的职责划分，不要求一次性创建所有 Model。任务包只授权当前阶段所需部分。

| 状态 | 规划拥有者 | 不得重复持有权威副本的位置 |
| --- | --- | --- |
| RunId、阶段、挑战、当前层、状态版本 | `model/run` | 自动加载节点、页面静态字段 |
| Actor 标识、位置、角色/效果实例及各自时间 | `model/actor` | Sprite、TileMap、UI 条目 |
| now、当前执行 Actor、执行阶段与动作标识 | `model/simulation` | 帧循环、动画队列 |
| 各楼层 terrain、探索、地面堆/陷阱/区域效果 | `model/world` | Godot TileMapLayer |
| 物品实例、容器、装备归属 | `model/inventory` | 图标数组、快捷栏节点 |
| 类型识别表与 known 状态 | `model/identification`，单局隔离 | 物品名字/纹理、全局静态字典 |
| 可恢复随机状态及 scoped 栈 | `model/random`，算法为纯 C# | Random.Shared、Godot RNG 单例 |
| 玩家长期记录与本局数据的序列化 | `data/persistence` / 持久化接入 | 领域对象中的文件句柄 |

占用表、terrain flags、路径缓存、FOV 等是派生状态，需要定义来源和失效条件。不得通过另一份可独立写入的数组补救不同步。存档使用显式 DTO 和稳定 ID，不直接序列化 Node 或整个依赖注入容器。

M1 以 Model 为权威状态实现。当前没有要求引入 ECS；若实现者认为必须使用，先报告具体用例及契约差异，由 Codex 更新规格后再做。

## 身份与消息信封

| 名称 | 语义 |
| --- | --- |
| `RunId` | 每次新局一个 Guid，继续本项目存档时恢复原值 |
| `RequestId` | 每项外部请求的 Guid，用于回复匹配和诊断；不是状态版本 |
| `ActionId` | 单局单调递增的动作标识；不得用动画节点实例 ID 代替 |
| `ActorId` | 正数、单局唯一；换层不会随意重新编号 |
| `FloorId` | `(Depth, Branch)`，二者共同确定楼层 |
| `StateRevision` | 单局对外可观察状态版本，提交变化后递增；不因查询或拒绝请求自增 |

需要接收旧局/旧动作消息的入口必须检查身份；迟到或重复回调不能造成重复结算。C# 类型名可在首个共享契约包中细化，但一经验收不得由并行任务各自发明另一套身份类型。

事件属性使用 required/init；快照使用不可变值及真正受保护的集合。`IReadOnlyList<T>` 包住原可变 List 不够；只复制数组也不能阻止订阅者修改共享数组。需要验证 Model、多个订阅者和历史快照之间均互不污染。

## 请求、执行与失败

外部请求结果区分 `Accepted`、`Rejected`、`Cancelled` 和 `Faulted`，使用稳定英文原因码及诊断文字；面向玩家的中文由表现资源映射。原因码至少能区分旧会话、目标无效、当前阶段不允许、重复完成和持久化失败。

- 拒绝结果必须说明是否发生时间/状态变化；不把所有失败统一解释为“不耗时”。以逐动作规格为准。
- 查询无副作用，不发“状态已变化”事件；初始化显示通过请求快照命令，由 System 发送快照就绪事件。
- 顶层单局请求串行执行，队列覆盖整个业务操作；嵌套 Command / Query 沿当前操作执行，不能再次等待同一队列而自锁。
- 不允许由 UI 分别发送多个原子写命令拼装一次移动或一次攻击。
- 完整操作后发布事实；中间字段写入不逐步宣告整项动作成功。需要逐步演出的内容用明确的表现步骤描述，不泄露一半完成的权威状态。
- 不假定 GFramework 提供业务事务。先校验可预见拒绝条件；若部分写入后出现未知异常，进入不可继续的故障状态，记录实际阶段，不伪报回滚或继续正常输入。
- 仅捕获有明确恢复/结算目的的异常；最终边界记录原异常和 InnerException。所有 Task 有观察者。

## 诊断与数值

原子 Command / Query 和组合步骤保留开始、结果或失败的英文日志；必要字段为 RunId、RequestId、ActionId、类型、前后 revision、逻辑时间及随机上下文/消费计数。不得仅记录“Command 完成”却省掉影响结果的步骤。完整重放不是这些日志自动提供的功能。

规则以原版 Java 的整数、float 与取整语义为依据；C# `Math.Round` 的默认中点舍入不能未经核对替代 Java Math.round。乘法溢出、无符号右移、整除、随机区间和集合迭代顺序均需参考数据验证。

## 目录和变更控制

延续现有 `model/<domain>`、`system/<domain>`、`cqrs/<domain>`、`ui/<kind>/<page>`、`framework`、`module`。纯世界/模拟算法按域放 `scripts/world/`、`scripts/simulation/` 或对应任务指定位置；不要建平行的 engine2 / new_core 等目录。

只有接线层和表现适配层依赖 Godot；领域数据与规则可在 Core 测试宿主运行。新增框架包、共享契约、程序集拆分或依赖版本必须在任务报告中提出，不能作为“顺手清理”混入。

详细协议：[时间与世界](simulation-and-world.md)、[表现、存档与资源](presentation-and-persistence.md)。
