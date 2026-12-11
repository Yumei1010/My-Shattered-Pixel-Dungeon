# 随机内核契约 v1（M1-02A）

**规格保持冻结；2026-12-11 已有生产实现与交付，待独立验收。** 本文仍是 [M1-02A](../work-packages/M1-02A-random-kernel.md) 的接口依据；Model/CQRS 接入也已有代码，其回溯规格与集成验收见[实现台账](../execution/implementation-status.md)。

## 设计决策

规则随机采用显式实例：48 位序列推进、采样、作用域和可持久状态分层，禁止静态全局规则源或 ThreadStatic。后续 Model 私有拥有一个 RuleRandomContext；Capture 返回独立值，不能再维护另一份可独立写入的权威 seed/state。

存档只在业务安全点进行。活动 scope 的随机栈不能代表该业务调用的完整续体，因此 v1 允许抓取嵌套诊断快照，却仅允许深度 1 的持久化/恢复。此项是项目决策，不是原版 saveGame 行为；以后支持中途恢复需连同业务续体另开协议版本。

算法 ID 固定 `spd-java48-mx3-v1`。原版依据为固定提交的 S17 Random.java 与 S01 Dungeon.seedForDepth；JDK 21 本机 src.zip 中 java.util.Random 的公开算法规范也已核对。禁止复制 JDK 整类实现、调用私有反射或把 System.Random 用于兼容流。

## 类型与签名

命名空间 `MyShatteredPixelDungeon.scripts.world.random`，路径 `scripts/world/random/`；全部 Godot/GFramework-free。公开类型如下，内部拆分按职责决定，不按文件数凑类型。

| 类型 | 公开成员 |
| --- | --- |
| `IRandomStream` | 下表 10 个采样重载；不含保存或 scope，供规则采样消费者和 fixture 适配器使用 |
| `sealed class JavaRandomStream : IRandomStream` | `JavaRandomStream(long rawSeed)`；`RandomStreamState Capture()`；`void Restore(RandomStreamState state)` |
| `sealed class RuleRandomContext : IRandomStream` | `RuleRandomContext(long rawRunSeed)`；只读 `long RootSeed`、`int Depth`；`IDisposable PushSeed(long rawSeed)`；`RandomStackState CaptureStack()`；`RandomStackState CaptureForSave()`；`void RestoreStack(RandomStackState state)` |
| `sealed record RandomStreamState` | 构造参数/只读 init 属性 `string AlgorithmId, string State48Hex, string AdvanceCountHex` |
| `sealed record RandomStackState` | `int SchemaVersion, string RootSeedHex, ImmutableArray<RandomStreamState> Frames`；base-first 顺序 |
| `static class RandomStateCodec` | `string Serialize(RandomStackState state)`；`RandomStackState Deserialize(string json)`；持久化入口，不使用各自不同的 JsonSerializer 选项 |
| `static class FloorSeedRules` | `long ForFloor(long rawRunSeed, FloorId floor)`；复用已验收的 `scripts/model/world/FloorId.cs` |

| 采样 API | 语义与有效域 |
| --- | --- |
| `int NextInt()` | Java 有符号 32 位输出 |
| `int NextInt(int exclusiveMax)` | bound<=0 返回 0、不消费；正数完全保留 nextInt(bound) 拒绝采样 |
| `int NextInt(int min, int exclusiveMax)` | min<=max；数学跨度在 [0,int.MaxValue]；相等返回 min、不消费 |
| `int IntRange(int min, int inclusiveMax)` | min<=max，数学闭区间跨度在 [1,int.MaxValue]；退化区间仍消费一次 nextInt(1) |
| `int NormalIntRange(int min, int inclusiveMax)` | 相同闭区间有效域；`min + (int)((NextFloat() + NextFloat()) * span / 2f)`，span 为闭区间整数跨度；退化区间仍消费两次 |
| `long NextLong()` | 两次 next(32)，两个结果先各按有符号 int 解释，再按 Java long 移位/相加；不是无符号拼接 |
| `float NextFloat()` | next(24) / 2^24 |
| `float NextFloat(float max)` | max 有限且>=0；max=0 仍消费一次 |
| `float NextFloat(float min, float max)` | 有限 min<=max，float32 的 max-min 必须有限；按源码运算顺序 |
| `float NormalFloat(float min, float max)` | 同上；两次 Float(span) 先相加，再除 2、加 min |

浮点计算逐步使用 Single，不重排、FMA 或额外 clamp。经过舍入的缩放结果可能命中 max；NormalFloat 的中间加法也可能溢出为 Infinity，即使输入有限。保留这些原版输出，不把它们伪装成参数错误。NaN/Infinity 参数、负 max、反向区间、非法整数跨度在消费前拒绝。

## 状态推进与失败

- raw seed 必须先执行原版 MX3 的 64 位溢出/无符号移位，再执行 Java seed 初始化 `(mixedSeed ^ 0x5DEECE66D) & ((1UL<<48)-1)`。
- LCG：`state=(state*0x5DEECE66D+0xB) mod 2^48`；每次 next(bits) 的状态转移计一次。Capture 的计数是 UInt64，不是高级 API 次数；构造、scope push/pop、Capture/Restore 不额外消费。
- 每个公开采样方法要么完整提交 state/count，要么不改状态。用局部副本完成复合采样与计数检查，成功后一次提交；拒绝采样中途计数溢出也必须回到调用前状态。
- 计数不回绕；不足以完成本次采样时抛 `OverflowException`。max<=0 的 NextInt 在计数已满时仍返回 0。
- 参数有效域错误抛 `ArgumentOutOfRangeException`；不消耗、不返回伪造成功。Restore/Codec 的语义数据错误用 `ArgumentException`，null 对象用 `ArgumentNullException`；异常消息英文。

## scope 与保存

- Context base 是由显式 run seed 创建的确定流；不实现原版无参 unseeded push，也不提供 boolean 路由或手动 Pop。纯音画随机在 B 单独设计。
- PushSeed 不推进父源，返回绑定本实例和本帧的 lease。Dispose 必须 LIFO；越序时抛 InvalidOperationException，栈/流/lease 不变，可在内层正确关闭后重试。成功 Dispose 后重复调用无效且不影响新 scope。
- 不跨实例共享流、栈或 lease；API 同步且单实例不承诺并发安全，由后续串行业务入口保证独占。不同实例允许独立运行。
- CaptureStack 任意深度都返回独立不可变诊断值；CaptureForSave 仅 Depth==1，其他情况抛 InvalidOperationException。
- RestoreStack 仅当前 Depth==1 且输入 Frames.Length==1。当前有活动 scope 时先拒绝 InvalidOperationException；其他非法 payload 拒绝 ArgumentException。先完整解析/验证，再替换 base 与 RootSeed，不再次 scramble。
- 旧的已成功关闭 lease 在 restore 后仍为无效重复 Dispose；不能弹出新的帧。

## 持久化格式

SchemaVersion=1；State48Hex 为 12 位大写十六进制（零有效），AdvanceCountHex 与 RootSeedHex 为 16 位大写十六进制。RootSeed 为 long 的二进制补码，计数为 UInt64；不得经 JSON number/double 中转。

JSON 键固定 `schemaVersion/rootSeedHex/frames`，帧键为 `algorithmId/state48Hex/advanceCountHex`。Codec 在 Serialize/Deserialize 均校验：schema、algorithm、hex 长度/字符、帧数==1、非 default 数组、非 null 帧。缺失/重复/未知属性或 JSON 类型错误抛 JsonException，结构完整但语义非法抛 ArgumentException；不能默认 seed=0。

状态字和计数是保存的权威值；结构校验不声称证明其完整历史真实性。存档文件完整性、版本迁移与业务恢复事务属于后续包。

## 楼层 seed

ForFloor 只消费独立临时兼容流，等价于 S01 的 push(runSeed) → 跳过 k 次 Long → 取 Long → pop，其中 `k=depth+30*branch`。不读取/修改任何已存在 Context，不维护缓存或另一个 run seed。

支持 depth 1..30（原版注释假设）、branch>=0，数学 k<=int.MaxValue；其他输入抛 ArgumentOutOfRangeException。此有效域/溢出拒绝是明确项目边界，不照抄 Java 溢出后的偶然行为，也不改 FloorId 通用身份约束。

必须使用等价的有界步数推导（如内部 48 位仿射 jump-ahead，O(log k)），不能对有效的大 branch 执行数十亿次循环。只在内部使用，不扩展成未授权的公共随机 API。43 个 [补充参考](../research/random-activation.md) 中，40 例由原版 Random 公共调用组合运行，3 例为经前者交叉验证的数学推导；均准确标为 source-derived。

## R-001 映射与未实现边界

19 个确定性 RNG 案例完整执行 input.programs；fixture adapter 通过 scope lease 表模拟其 push/pop，reset 表示重建 Context，Float/Long 数字按位/精确值比较。排除 `rng.scoped.unseeded-child`、`rng.scoped.pop-last-guard`、`rng.base-generator-isolation` 三例的逐调用直译；它们记录原版 unseeded/global API，本项目以明确的 LIFO 错误协议与测试过程中的随机噪声隔离验证，不虚报全 22 例生产接口等价。

规则状态归属 Model、RunId 校验、mutation/revision、CQRS 结果事件与 cosmetic provider 属于 B 接入范围，现有代码及未闭合的验收单独记入实现台账。A 的纯内核验收不自动证明完整调度或可玩闭环。
