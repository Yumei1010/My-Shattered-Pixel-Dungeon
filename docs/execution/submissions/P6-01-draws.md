# P6-01-B · 秘密房逐次抽取诊断

2026-12-30 北京时间，`refactor`。Dot 主任务，关联 [P3-10](P3-10.md) 及[首轮差异](../../acceptance/reports/P6-01.md#p3-10-连续生成)。本次保留原比较器、参考摘要和产品。只分析 Linux 上的七处物品差异，不改变正式验收状态。

## 采样和基准

1. 复用 `334b0cb8` 首轮 9 局 45 层的两份输出，逐字节核对。Linux JVM SHA-256 为 `d9d4e87757b08c7bcb65b3989401473767dc776f7171ac7ac3704a1786c411c8`，托管输出为 `a5d1d28201437141c6fd24cf3c744b7dac30d7a13349131ee965c367b47bd124`。正式比较器要求另一份 Windows 原环境摘要。
2. 使用 [RunProbe](../../../tests/sewer_run/RunProbe.java) 和 [原版重放脚本](../../../tests/sewer_run/replay_run.py) 对应的固定源码 `0fbf411d`。仅在私有解包的 Java 源里记录 Float(max) 原调用的单位抽取值，在秘密房的 chances 返回后记房型、格号和类。生成全部结束并输出原有类键顺序后再向标准错误输出记录。无额外随机调用。Linux OpenJDK 21.0.13，同提交、同输入连跑两次，完整标准输出与上述 JVM 摘要相同，八条十六进制浮点记录逐条相同。
3. 读取原版权重和进程实测 HashMap 键序，另读取 [SewerPainter.Rewards](../../../scripts/world/generation/SewerPainter.Rewards.cs) 与物品目录的固定顺序。按实际抽取顺序分别将每次已取的物品权重置零，以单精度乘各自剩余总权重。使用原比较器 read 函数核对完整字段。首次诊断错误地要求两种卷轴的鉴定位相同，1076 的盛怒卷轴在战士本局已识别。改为按每种物品单独核对战士知识、数量、等级、诅咒和修饰，未忽略字段。

| 种子 / 层 | 格号 | JVM 单位抽取值 | 剩余总权重，JVM / 托管 | 实测 JVM | 同值按托管顺序复算及原托管输出 |
| --- | ---: | --- | ---: | --- | --- |
| 301004 / 2 | 1127 | `0x1.bba638p-1` | 38 / 38 | Recharging | Terror |
| 301004 / 2 | 1084 | `0x1.02844p-5` | 35 / 34 | Teleportation | Retribution |
| 301004 / 2 | 1166 | `0x1.14e7cp-1` | 32 / 30 | Terror | MagicMapping |
| 431 / 3 | 1044 | `0x1.f8a4ap-1` | 38 / 38 | Lullaby | Recharging |
| 431 / 3 | 1076 | `0x1.e9fc7p-2` | 34 / 35 | Rage | Lullaby |
| 431 / 3 | 1042 | `0x1.2e31p-3` | 30 / 31 | Transmutation | Transmutation |
| 137 / 4 | 1534 | `0x1.33be4p-3` | 38 / 38 | Frost | MindVision |
| 137 / 4 | 1599 | `0x1.8d95c8p-1` | 35 / 36 | Invisibility | Frost |

首个分歧改变了后续可选池和总权重。431 三层第三次抽取即使两边总量不同，仍抽到同一种卷轴。该对照表明顺序差异足以解释这七处结果，未直接读取 Windows 或托管端的逐抽值。不能据此断言两个平台随机流完全相同。正式比较与 34 组反例仍须在原环境完成。
