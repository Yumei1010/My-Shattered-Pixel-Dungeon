# 独立验收

验收针对指定提交，检查真实生产链路、原版依据和受影响的集成边界。具体场景编号见[验收矩阵](matrix.md)。

## 通过门槛

| 检查 | 证据 |
| --- | --- |
| 范围 | 基线、提交、允许路径和改动归属 |
| 生产行为 | 真实模块、dispatcher 或场景入口，状态与通知可观察 |
| 原版对照 | 固定源码或参考数据、重现方式及已登记差异 |
| 边界与失败 | 任务要求的拒绝、异常、取消、重入和状态隔离 |
| 集成 | 前置契约与受影响的已有消费者回归 |
| 执行记录 | 命令、环境、退出码和报告；未运行项说明原因 |

必须项失败时返工，依赖或环境阻塞时记录原因。P0 / P1 正确性问题、丢档、串局、重复结算和主线程错误阻止 Accepted。

## 对照方法

- RNG 比较固定 JVM 调用的 int / long 数值和 Float 位模式。
- 寻路比较可达性、完整路径、下一步和邻居次序；FOV 比较完整位图、边界和遮挡。
- 调度核对时间、优先级和本项目定义的同键稳定次序。
- 生成先验拓扑、连通、配额、重试和状态清理；完整内容与消费对齐后冻结整图结果。
- 业务使用真实 CQRS 入口，检查状态、时间、事件载荷和失败结果。
- Godot 使用真实场景、按钮、回调和进退树，同时检查退出码、成功标记和引擎错误。
- 存档恢复后继续同一组输入，比较后续状态序列。
- 素材按原图登记、帧定义、开发预览、真实业务接入分别验收。

## 历史记录

| 范围 | 报告 |
| --- | --- |
| 素材 | [A-001](reports/A-001-5f08974.md)、[A-002](reports/A-002-d0f8cfd.md) |
| 单局共享基础 | [Accepted · 81083e3](reports/M1-01-81083e3.md)；[首轮返工](reports/M1-01-88a88cd.md)、[R1 返工](reports/M1-01-f5de233.md) |
| 原版参考数据 | [Accepted · 7e00113](reports/R-001-7e00113.md)；[首轮返工](reports/R-001-4652453.md) |
| 战士一区正式通关 | [FAST-003 · Accepted（R1，单人验收）](reports/FAST-003.md) · [40 份快照](reports/FAST-003-states.tsv) |
| 存档、换层与死亡 | [P4-04 · Accepted（R1，单人验收）](reports/P4-04.md) |
| 第五层战斗与出口 | [P4-03 · Accepted（R1，单人验收）](reports/P4-03.md) |
| 任务与特殊房交互 | [P4-02 · Accepted（R1，单人验收）](reports/P4-02.md) |
| 一区生物与探索 | [P4-01 · Accepted（R1，单人验收）](reports/P4-01.md) |
| 正式生成与整局随机续流 | [P3-10 · Accepted（R1，单人验收）](reports/P3-10.md) |
| 逐项覆盖审计 | [P3-09 · Accepted（R1，单人验收）](reports/P3-09.md) |
| 炼金与转化 | [P3-07 · Accepted（R1，单人复验）](reports/P3-07.md) |
| 任务、专属与其他物品 | [P3-08 · Accepted（R1，单人复验）](reports/P3-08.md) |
| 饰品 | [P3-06 · Accepted（R1，单人复验）](reports/P3-06.md) |
| 神器 | [P3-05 · Accepted（R1，单人复验）](reports/P3-05.md) |
| 法杖与戒指 | [P3-04 · Accepted（R1，单人复验）](reports/P3-04.md) |
| 消耗品与环境 | [P3-03 · Accepted（R1，单人复验）](reports/P3-03.md) |
| 装备及投掷物 | [P3-02 · Accepted（单人复验）](reports/P3-02.md) |
| 物品实例与容器 | [P3-01 · Accepted（R1，单人复验）](reports/P3-01.md) |
| 环境与跨层交互 | [P2-04 · Accepted（R1，单人复验）](reports/P2-04.md) |
| 一区开发入口与隔离 | [P2-05 · Accepted（R1，单人复验）](reports/P2-05.md) |
| 行动、战斗与状态结算 | [P2-02 · Accepted（R1，单人复验）](reports/P2-02.md) |
| 业务一致性与存读 | [FAST-002 · Accepted（R1，单人复验）](reports/FAST-002.md) |
| 地牢视图一致性 | [FAST-001 · Accepted](reports/FAST-001.md) |
| 下水道开发基线 | [d815c81 复核](reports/BASELINE-d815c81-20261211.md) |

原版数据的[独立复验工具](../../tools/verify/shattered/README.md)和 C# / Godot 产品测试分别检查数据来源与移植行为。当前模块状态见[实现台账](../execution/implementation-status.md)。
