# M1-02A 激活依据

本文是 Codex 的研究/验收准备，不是随机内核完成记录。源项目只读，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。

## 为什么先交纯内核

R-001 已提供原版输出，但 M1-02 原包还混有算法兼容、持久状态、单局生命周期和 CQRS 接线。A 先固定可独立执行的内核与安全点保存；B 再绑定 RunId、Model 唯一归属、mutation/revision 和通知。这样每轮返工可以明确定位数值或集成边界，父包也不会因某一层通过而被误标完成。

原先共享表中的随机接口为未激活目标，尚无生产类型。本轮把 A 的实际 API 冻结到 [random-v1](../contracts/random-v1.md)，并将其规则范围明确为“显式 seeded stream + scoped context”。原版无参随机子源、base-pop 诊断和 boolean 底源访问不逐字进入规则接口；这三个参考案例用于理解原版及后续 cosmetic 分离，不虚报完整生产映射。

## 来源

| 来源 | 固定标识 | 核对内容 |
| --- | --- | --- |
| S17 Random.java | blob `38c1fe541f00b77376cf5492a84972a80b11338a` | MX3、采样公式、公开 push/pop 与 Float/Long 消费 |
| S01 Dungeon.java | blob `1c025059ec848fbd0ea2e6da344c870b7045afca` | seedForDepth：depth + 30*branch 次 Long 后再取一次；注释假设 depth 1..30 |
| 本机 Temurin 21.0.13.1 src.zip / java.base/java/util/Random.java | 条目 SHA-256 `cc476abf6c1935983d36a55fba301c526db1debd2b9221f9e65cc1bda54d60be` | 48-bit LCG、nextInt 拒绝采样、两个有符号 next(32) 组合 nextLong、next(24) 生成 Float |

Stream 的 raw seed 先 MX3，再走 Java 构造 seed 转换；恢复保存的 48-bit state 不重复转换。推进计数记录 next(bits) 次数，能区分拒绝重试与高级调用。所有高层采样以局部状态计算，成功后提交，保证计数耗尽时没有半次推进。

## 楼层参考的来源分类

[补充 fixture](../../tests/fixtures/reference/random_activation_v1/cases.json) 不修改已冻结 R-001，也不纳入其六文件 manifest。

- 40 个普通 floor 向量：实际编译固定原版 Random.java，在最小宿主中按 S01 的公开调用顺序组合，额外对照独立父源前后接续。没有编译整个 Dungeon，统一准确标为 `source-derived`，明确 primitive execution 依据。
- 3 个最大有效 offset 向量：depth=7、branch=71582788，k=int.MaxValue；以公开 48-bit 递推作仿射幂推导。该推导先与全部 40 个 JVM 组合结果交叉验证，未声称实际运行数十亿次 JVM Long。
- 组合/推导输出由 [可复验工具](../../tools/acceptance/random_activation/reference.py) 生成；64 位数为 dec/hex64 字符串，不经 double。

大输入采用有界推导是为满足 FloorId/有效域的实际输入契约，不让一次合法查询占用数十亿步；不扩大为公共 Skip API。非法 depth/branch/整数溢出以项目异常协议拒绝，其 expected 由任务规范给出，不混入原版运行结果。

## Float 边界

四个附加宿主场景实际调用原版公开 API，仍作为补充的 `source-derived` 资料，附原始输出和接续 Long：

| caseId | 输入（seed=0） | 实际返回位 |
| --- | --- | --- |
| float.edge.0 | Float(1f, 下一可表示的 1f) | `3F800001`：舍入后等于上界 |
| float.edge.1 | NormalFloat(0f, float.MaxValue) | `7F800000`：中间相加溢出 Infinity |
| float.edge.2 | Float(0f) | `00000000`：返回零但仍消费一次 |
| float.edge.3 | NormalFloat(5f,5f) | `40A00000`：退化区间仍消费两次 |

因此不能简单给所有缩放浮点结果 clamp，也不能将三角采样改成两个整数平均。参数拒绝与原式浮点运算的结果分开处理。

## 保存决策

状态快照分诊断与可持久化用途。CaptureStack 可观察所有帧；CaptureForSave、Codec 和 RestoreStack 限制为深度 1。越序 lease 失败不变后可重试；已关闭 lease 幂等。此决定避免只保存随机栈而丢失调用续体的伪恢复；B 必须在串行业务安全点接入它。

JSON 的 algorithm/schema、hex 无损表示与重复/未知字段统一由 Codec 校验；恢复在全部验证通过后一次替换。结构校验不证明历史真实性，存档完整性和版本升级不是本轮已实现能力。

## 已执行与未执行

2026-12-09 在新工作树执行 generate 与 verify，均退出 0：43 个 floor 向量、4 个 Float 场景，cases.json SHA-256 `77f9b165f0b68e5f52ffb2f608d6e63913136bf22c4f5379745e7a3a508379ad`，raw.txt SHA-256 `4cb2390f11ec968c6f58dd2d7e42024c67a3508e53a3504559b1d0a0b5e7b854`。实际日志/源码副本在 `artifacts/random_activation/`。

另以篡改的独立 fixture 副本核对 verify 会非零拒绝且不修写 expected。R-001 独立验收器也在本工作树重跑通过：58 个案例、513 项比较、11 项检查；结果位于 `artifacts/acceptance/upstream_reference/29765906af4143b89f4c3bd43cd6cb56/result.json`。已冻结的 R-001 fixture 未修改。

纯 .NET 编译宿主已经准备；在 JavaRandomStream.cs 缺失时实际退出 1，输出 `The production random kernel is not implemented; an empty compile host cannot pass acceptance.`，0 个警告。该拒绝只证明不会“空宿主绿灯”，不证明任何随机 C# 实现已通过。A 的托管实现测试尚未执行，由 Gemini 提交实现后验收。
