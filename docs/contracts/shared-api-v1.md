# M1 共享接口表 v1

这是供后续任务共同实现的**目标接口**。M1-01 已交付类型，但对 `f5de233` 的 [R1 复检仍为 Rework](../acceptance/reports/M1-01-f5de233.md)，生产增量尚未冻结，后续包不能据此提前编码。M1-01 不依赖随机/路径参考样本，其他包不得再定义平行类型；数值算法仍需 R-001 对应组验收。实现内部可分解；改变公开语义/签名要先由 Codex 更新本表和依赖任务。

## 身份类型

每个类型独立文件。值类型允许 default 存在，但 default 代表无效值，业务边界必须校验；不能隐式生成新身份掩盖缺失。

| 类型 | 规划位置 | 值与约束 |
| --- | --- | --- |
| `readonly record struct RunId(Guid Value)` | `scripts/model/run/RunId.cs` | 非空 Guid；继续恢复，重开更换 |
| `readonly record struct RequestId(Guid Value)` | `scripts/cqrs/run/RequestId.cs` | 非空 Guid；请求匹配 |
| `readonly record struct ActorId(int Value)` | `scripts/model/actor/ActorId.cs` | 正数；单局内唯一 |
| `readonly record struct ActionId(long Value)` | `scripts/model/simulation/ActionId.cs` | 正数；单局单调递增 |
| `readonly record struct FloorId(int Depth, int Branch)` | `scripts/model/world/FloorId.cs` | Depth≥1、Branch≥0；单局和此二元组确定身份 |

revision 使用非负 long，不另包装无行为类型。身份类型不持有 Node、场景路径或文件路径。

进行中的局必须保留进入 Ended / Faulted 的版本处理能力；正常写入不能耗尽最后的终态余量。恢复、激活和后续写入应在无法保证安全终止前无写入拒绝。不能因 revision 已达上限而跳过故障转换、只发布 Faulted 结果却继续接受正常请求。此边界在 R1 复检中进一步明确，不改变原有“部分写入异常须故障封锁”的期望。

`RunLifecycle`：NoRun / Starting / Active / Transitioning / Ended / Faulted。
`SimulationPhase`：Running / AwaitingInput / AwaitingPresentation / Stopped / Faulted。
生命周期和模拟等待分开；Active 不能由“创建了空模型”自动设置，后续开局包负责满足实际前置。

## 单局入口信封

`RunRequestContext` 放 `scripts/cqrs/run/`，不可变，包含 RunId、RequestId；涉及动作的完成另带 ActionId，不把 ActionId 放进每个无关查询。

创建新局的入口尚没有 RunId，只提交 RequestId 与已批准的开局参数；System 创建身份并在结果中交付，不允许调用方拿旧 RunId 冒充新局。既有局请求才使用 RunRequestContext。

`RunRequestResultEvent` 放 `scripts/cqrs/run/events/`，required/init 字段为 RunId（可空，仅在尚未创建局的失败结果中为空）、RequestId、Status、ReasonCode、StateRevision。Status 为 Accepted / Rejected / Cancelled / Faulted。ReasonCode 使用稳定英文字符串，成功可用 `none`；不同失败原因不能仅靠本地化消息区分。

`RunSnapshotHeader` 放 `scripts/cqrs/run/query/result/`，包含 RunId、StateRevision、Lifecycle、可空 CurrentFloorId；新局尚未接入楼层时为空，不能伪造 depth=0 的有效 FloorId。具体地图/战斗/背包快照由对应包追加独立 record，不能让 header 持有整个可变 Model。没有有效局的查询使用明确的无局结果，不返回伪造 RunId 的 header。

现有 M0 的 ProjectStatusSnapshot 是工程状态展示，不强制接入游戏 RunId；不要为统一命名改写已验证的 M0 链路。

## 随机接口

纯算法在 `scripts/world/random/`；Game Model 保存它的可序列化状态，业务通过 Command/Query 使用。允许 scripted stream 作为测试替身，因此定义 `IRandomStream` 有明确消费者。

| API | 契约 |
| --- | --- |
| `int NextInt()`、`int NextInt(int exclusiveMax)` | 有符号 int；bound<=0 返回 0 且不推进 |
| `long NextLong()`、`float NextFloat()` | 对照 R-001 序列/位模式 |
| `int IntRange(int min,int inclusiveMax)` | 上界包含；调用方合法域与溢出检查明确 |
| `int NormalIntRange(int min,int inclusiveMax)` | 两次 Float 的源码表达式 |
| `RandomStreamState Capture()` | 算法 ID、状态的无损表示、内部推进计数；无可变引用 |
| `void Restore(RandomStreamState state)` | 算法/状态合法性校验；恢复不再次 scramble |
| `IDisposable PushSeed(long rawSeed)` | scoped 栈接口；raw seed 经原版 scramble，退出恢复父源 |
| `RandomStackState CaptureStack()` / `RestoreStack(...)` | 按明确顺序恢复栈及当前源，拒绝空栈/版本不符 |

`RandomStreamState` 的持久化数字使用无损格式；算法内部状态可采用 ulong，JSON DTO 使用定宽十六进制。推进计数是底层随机状态推进次数，不只是高级 API 调用次数；拒绝采样的额外推进必须计入。

## 网格 / 路径接口

`GridSize` 放 `scripts/world/grid/`，只保存 width/height，并提供 checked 的 Length、ContainsCell、IsInterior、CellToPoint / PointToCell。点类型使用纯 C# 值，不引用 Godot.Vector2I。

`GridPathfinder` 放 `scripts/world/pathfinding/`，每次查询显式传 GridSize、from、to 和 passable；接口同步纯函数/实例方法即可，不为纯算法增加 Task。

结果 `PathResult` 包含 Status（Found / AlreadyAtTarget / Unreachable）和不可变 Steps；Found 的 Steps **不包含起点、包含终点**，与原路径列表对齐。AlreadyAtTarget 的 Steps 为空。非法尺寸、掩码长度或 cell 通过 ArgumentException / ArgumentOutOfRangeException 区别于合法不可达，业务层转换为请求结果。

`FindPath(...)`、`GetStep(...)` 和 `BuildDistanceMap(...)` 的方向顺序按原版；GetStep 需要用可空 cell 或明确结果表达无步，不把 0 当无效哨兵。distance 的 unreachable 值在接口激活时与 R-001 的 int.MaxValue 一致；不得复用数组泄漏历史查询状态。

## 时间线接口

`ActorScheduleEntry` 为不可变值：ActorId、Time(float)、Priority(int)、RegistrationOrder(long)、Active(bool)。ActorModel 拥有时间；调度选择器消费独立条目，不再保存一份可独立写入的 Actor 时间。

纯 `TimelineRules.SelectNext(entries)` 返回可空 ActorId，按 Time ↑ / Priority ↓ / RegistrationOrder ↑；没有有效候选返回空。

纯 `ActorTimeRules` 负责 SpendConstant、Postpone 和源码整点修正；普通 Spend 的可变时间策略由角色/效果规则决定后调用，不将所有策略写死进调度比较器。

内部时间平移/退款允许源码所需的负调整，不能把“玩家不能支付负费用”错误推广为所有时间 helper 都拒绝负数。NaN/Infinity 属于无效输入；停用状态使用显式 Active 标志。

`SimulationModel` 保存 Now、Phase、CurrentActorId、PendingActionId 与下一动作/注册序号；`SimulationSystem` 才是推进、完成/取消和预算控制入口。它通过已冻结的命令/查询访问模型。M1-04 的提交必须补齐操作表和状态转移，不增加可变的全局 static Actor 集合。

## 基础 FOV 接口

`ShadowCaster` 放 `scripts/world/visibility/`；输入 GridSize、source cell、blocking 只读数据、distance，输出独立可见位图。计算可内部复用工作区，但输出不别名，跨地图不共享静态尺寸。

支持半径≥0并按原版最大 20 裁剪；源点与数组不合法明确拒绝。探索记忆和特殊视觉不放进该基础算法。
