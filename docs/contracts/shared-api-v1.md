# M1 共享接口表 v1

本表区分已验收的共享基础与尚未实现的目标接口。M1-01 对 `81083e3` [验收通过](../acceptance/reports/M1-01-81083e3.md)，下述身份、信封、会话根操作及最小模拟状态归属作为已验收基础冻结。随机 / 网格 / 调度 / FOV 的算法 API 仍是后续任务目标，按各自依赖激活，不代表对应生产类型已存在。其他包不得定义平行身份或状态拥有者；改变已冻结公开语义 / 签名需先由 Codex 更新本表和依赖任务。

## 身份类型

每个类型独立文件。值类型允许 default 存在，但 default 代表无效值，业务边界必须校验；不能隐式生成新身份掩盖缺失。

| 类型 | 已实现位置 | 值与约束 |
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

`RunRequestResultEvent` 放 `scripts/cqrs/run/events/`，required/init 字段为 RunId（可空：无局结果，包括成功的无局快照请求，以及尚无局的失败 / 取消）、RequestId、Status、ReasonCode、StateRevision。Status 为 Accepted / Rejected / Cancelled / Faulted。ReasonCode 使用稳定英文字符串，成功可用 `none`；不同失败原因不能仅靠本地化消息区分。无局成功快照的可空身份是本次明确的例外，修正此前“仅失败可空”的窄表述，不伪造有效 RunId。

`RunSnapshotHeader` 放 `scripts/cqrs/run/query/result/`，包含 RunId、StateRevision、Lifecycle、可空 CurrentFloorId；新局尚未接入楼层时为空，不能伪造 depth=0 的有效 FloorId。具体地图/战斗/背包快照由对应包追加独立 record，不能让 header 持有整个可变 Model。没有有效局的查询使用明确的无局结果，不返回伪造 RunId 的 header。

现有 M0 的 ProjectStatusSnapshot 是工程状态展示，不强制接入游戏 RunId；不要为统一命名改写已验证的 M0 链路。

## M1-01 已验收增量与执行边界

以下内容在 `81083e3` 验收，后续包复用，不另建平行类型：

| 类型 / 入口 | 路径 / 已冻结语义 |
| --- | --- |
| `RunActionRequestContext` | `scripts/cqrs/run/`；不可变 Request（RunRequestContext）+ ActionId；动作回调专用 |
| `RunSnapshotQueryResult` | `scripts/cqrs/run/query/result/`；HasRun、Lifecycle、可空 Header；无局为 false / NoRun / null |
| `RunSnapshotHeader` 增量 | ImmutableArray<FloorId> VisitedFloors，EndReasonCode、FaultReasonCode、FaultStage；无可变 Model 引用，不保存第二份模拟动作状态 |
| `RunRequestResultEvent` 增量 | init 字段 StateChanged、TimeConsumed、可空 ActionId、DiagnosticMessage；以 RequestId 匹配请求，错误原因使用稳定英文码 |
| `RunSnapshotReadyEvent` | `scripts/cqrs/run/events/`；required/init RequestId + Result |
| `RunStateChangedEvent` | 同目录；required/init RunId、RequestId、PreviousRevision、StateRevision、Snapshot；先按 RunId 区分会话，再比较 revision |
| 外部入口 Command | `scripts/cqrs/run/command/`；BeginRunInitializationCommand、ResumeRunInitializationCommand、RequestRunSnapshotCommand、EndRunCommand、CompleteRunActionCommand；初始化仅到 Starting |
| 根操作边界 | RunSessionSystem.ExecuteSerializedOperationAsync；顶层操作及其通知串行，内部原子 Command / Query 不重新等门；执行体嵌套外部入口返回延迟 Rejected，原因 nested_external_request，不发布半提交快照 |
| 通知错误 | 状态通知失败且操作已部分写入时进入 Faulted；结果通知已派发后订阅者抛错只记录并重抛，不补第二个终态结果。终态 Ended 后的通知错误使用 notification_fault，不重开已结束的局 |
| 最小 SimulationModel | `scripts/model/simulation/`；独占 BoundRunId、Now、Phase、CurrentActorId、PendingActionId、下一动作 / 注册序号及完成去重；本包不含完整调度器 |

RunModel 拥有生命周期、当前 / 目标楼层、已访楼层及 StateRevision。恢复 revision 范围为 `[1, long.MaxValue-2]`，进行中最高 `long.MaxValue-1`，最后一个版本留给 Ended / Faulted。达到进行中上限时普通写入在执行体前拒绝；只读快照与终态结束仍可执行。ActionId / 注册序号正数递增，耗尽前拒绝，不回绕。

本包的动作完成入口暂由 RunSessionSystem 组合原子命令写 SimulationModel 并推进 RunModel revision；M1-04 引入 SimulationSystem 时复用同一拥有者与信封，不复制动作事实。SimulationPhase 默认 Stopped；枚举持久化格式与完整调度协议仍待对应任务定义。

内部 MutationVersion 是当前两个模型的故障检测标记，不是公开业务版本或存档字段；后续新增权威模型必须接入同等变更跟踪，或在可能部分写入的边界显式使用 RunOperationScope。不能只在原子命令成功返回后才假定它写过状态。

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
