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

## P5 实机对照

[P5 各包](../work-packages/phases/p5.md#skydive-实机流程)用 Skydive 操作 Steam 原版，再在交付提交的 Godot 窗口复跑。[矩阵样本](matrix.md#p5-交互样本)用于组织证据，各包 A/B 仍须逐条覆盖。交付者记录自测，独立验收者重新操作两端并单列结果。

### 版本与存档

- 保留 [4.0.3 / 0fbf411d](../research/README.md) 为固定基线。每轮记录 Steam 实际版本和可查的构建号。发行版与基线不一致时，列出实测行为、固定源码符号、差异原因及采用依据。更新后复核受影响样本，未决定的差异保持未决。
- 使用获准的测试局或空槽，记录结束时的存档和窗口状态。保护已有进度，不覆盖或删除个人存档，不改云同步设置。坏档、删除、死亡重开等可能损失进度的场景仅用可丢弃的测试数据。无法隔离时记录缺口，继续其他样本。

### 每个样本的证据

在[交付记录](../execution/submission-template.md)与验收报告中用同一编号关联两端材料。可将原始文件按 `artifacts/p5/<样本ID>/steam/` 和 `godot/` 分存。报告注明可复查的位置、文件名和复现步骤，区分已留存文件与仅在会话中观察到的画面。

| 记录项 | 核查内容 |
| --- | --- |
| 样本与环境 | 任务号、A/B、样本 ID、适用矩阵编号、两端版本与构建、语言、字体、客户区尺寸、界面模式、缩放和取景 |
| 前置与输入 | 起始页面或局面、到达步骤、目标、坐标原点、键鼠顺序、按住时长、取消或打断时点。相同种子仍需核对实际局面 |
| 双端结果 | 同步骤的参考图和实际图、焦点与命中范围、提示、可见状态变化、最终落点。动态画面注明相对输入的取帧时点 |
| 判定 | 期望与依据、首个不一致步骤、影响范围、复跑结果和未验证项。前置条件不同时标明可比范围 |

Skydive 单帧只能证明取帧时的可见状态。回合代价、请求次数、重复结算和旧会话隔离须结合固定源码或契约及 Godot 日志、事件或测试核验。精确帧序与输入恢复时点须有带时间标记的连续采集或实测记录。声音须有实际播放录音或音视频，事件日志和静音设备输出不能单独证明实播。

Steam 无对应入口的项目专属分支按项目契约核验，注明原因。必验实机场景因环境或测试局不可用而无法复现时记 Blocked。可复现的行为不符记 Rework。旧截图、源码推断和单端冒烟不能替代缺失的双端实测。未解释的交互、布局和反馈差异阻止 P5 通过。

## 历史记录

| 范围 | 报告 |
| --- | --- |
| P6-01-B · P5-03至07 现版交互与入口 | [P5-03 至 07 现版交互](reports/P6-01-desktop47.md) |
| P6-01-B · 桌面日志审计第一批 | [桌面日志审计第一批](reports/P6-01-logchecks.md) |
| P6-01-B · FAST-003 现版七路 | [FAST-003 源工程](reports/P6-01-currentfast.md) |
| P6-01-B · P5-03 天赋与选目标 | [P5-03 天赋与选目标](reports/P6-01-bag.md) |
| P6-01-B · P4-01 遭遇与返层 | [P4-01 遭遇与返层](reports/P6-01-encounter.md) |
| P6-01-B · P4-02 交互与特殊房 | [P4-02 交互与特殊房](reports/P6-01-interaction.md) |
| P6-01-B · P4-03 Goo | [P4-03 Goo](reports/P6-01-goo.md) |
| P6-01-B · P4-04 存读与返层 | [P4-04 存读与返层](reports/P6-01-restore.md) |
| P6-01-B · P5-01 导航与退出 | [P5-01 导航与退出](reports/P6-01-navigation.md) |
| P6-01-B · P5-02 HUD 与拾取 | [P5-02 HUD 与拾取](reports/P6-01-hud.md) |
| P6-01-B · P3-02 涂药镖合堆 | [P3-02 涂药镖合堆](reports/P6-01-dart.md) |
| P6-01-B · P3-05 穿戴提示 | [P3-05 穿戴提示](reports/P6-01-wear.md) |
| P6-01-B · P3-07 炼金历史 | [P3-07 炼金历史](reports/P6-01-alchemy.md) |
| P6-01-B · P3-09 逐项审计 | [P3-09 逐项审计](reports/P6-01-nine.md) |
| P6-01-B · P3-10 逐抽诊断 | [P3-10 逐抽诊断](reports/P6-01-draws.md) |
| P6-01-B · P5-06 触控回合等待 | [P5-06 触控回合等待](reports/P6-01-touch.md) |
| P6-01-B · P3-03 地图取点回放 | [P3-03 地图取点回放](reports/P6-01-aim.md) |
| P6-01-B · P3-08 任务与金库历史 | [P3-08 任务与金库历史](reports/P6-01-quest.md) |
| P6-01-B · P3-03 露珠和花瓣堆序 | [P3-03 露珠和花瓣堆序](reports/P6-01-order.md) |
| P6-01-B · P3-04 法杖和戒指历史 | [P3-04 法杖和戒指历史](reports/P6-01-magic.md) |
| P6-01-B · P3-05 神器显示 | [P3-05 神器显示](reports/P6-01-names.md) |
| P6-01-B · P3-04 黄金莲与涂药飞镖 | [P3-04 黄金莲与涂药飞镖](reports/P6-01-lotus.md) |
| P6-01-B · P3-06 饰品历史与回放退出 | [P3-06 饰品历史与回放退出](reports/P6-01-trinket.md) |
| P6-01-B · P2-03 战士规则 | [P2-03 战士天赋和护盾](reports/P6-01-warrior.md) |
| P6-01-B · P3-01 物品与四袋收纳 | [历史复验与扩展收纳](reports/P6-01-bags.md) |
| P6-01-B · P2-05 投放和正式隔离 | [开发、正式配置与命令行](reports/P6-01-lab.md) |
| P6-01-B · P1-02 R9 至 R15 与液金 | [334 条参考资料及 68 个排除项](reports/P1-02-R9-R15.md) |
| P6-01-B · P1-02 R7、R8 五组资料 | [66 条余项及关联字段](reports/P1-02-R7-R8.md) |
| P6-01-B · P1-02 R6 非近战资料 | [31 条修订与下游引用复验](reports/P1-02-R6.md) |
| P6-01-B · P1-02 R5 近战资料 | [动作增量、近战复验与非近战返工](reports/P1-02-R5.md) |
| P6-01-B · P2-04 环境与跨层交互 | [独立复核与返工复验](reports/P6-01-environment.md) |
| P6-01-B · P2-02 行动、战斗与状态 | [独立复核与返工复验](reports/P6-01-combat.md) |
| P6-01-B · FAST-002 串行通知、调度与存读 | [独立复核与返工复验](reports/P6-01-fast002.md) |
| P6-01-B · P1-07 第五层地图、存档校验与返层 | [独立复核与返工复验](reports/P6-01-boss.md) |
| P6-01-B · P1-06 初始放置、回访与幽灵任务选格 | [独立复核与返工复验](reports/P6-01-placement.md) |
| P6-01-B 历史补核 | [P1-05 两版绘制、局部更新与标题冒烟复核](reports/P6-01-paint.md) |
| P6-01-B 历史补核 | [P1-04 两版布局、房型拓扑和重放工具复核](reports/P6-01-layout.md) |
| P6-01-B 历史补核 | [P1-03 楼层创建、扩展工具与 P2-01 规格 R2 独立复核](reports/P6-01-creation-warrior.md) |
| P3-03、P3-05 联动 | [备用口粮直接充能和跨版本续玩复核](reports/P3-ration.md) |
| P6-01-B 物品证据 | [P1-02 R3、R4 分项结论与 P3-09 引用复核](reports/P1-02-R3-R4.md) |
| P6-01-B 桌面回放工具 | [FAST-003 源工程复验范围，正式包仍 Blocked](reports/FAST-003-desktop.md) |
| 重构前范围与差异审计 | [P6-01 · Blocked（A 追溯通过，B 退回补证）](reports/P6-01.md) |
| 补充组合回归 | [P5-10 · Accepted（R1，授权单人复验，仓库发行版对照）](reports/P5-10.md) |
| 窗口、导航与视觉布局 | [P5-09 · Accepted（R2，授权单人复验，仓库发行版对照）](reports/P5-09.md) |
| 背包、选物与瞄准 | [P5-08 · Accepted（R2，授权单人复验，仓库发行版对照）](reports/P5-08.md) |
| 连续移动、手势与打断 | [P5-07 · Accepted（R3，授权单人复验，仓库发行版对照）](reports/P5-07.md) |
| 旧集成分支的触摸专项 | [P5-07 · 1dca5a0 专项 Rework](reports/P5-07-1dca5a0.md) · [R12 修复](../execution/submissions/P5-07.md#r12-慢帧与触摸打断) · [指定输入与日志复验通过](reports/P6-01.md#p5-07-旧集成-r12) |
| 默认键位与回合语义 | [P5-06 · Accepted（单人验收）](reports/P5-06.md) |
| 桌面组合回归 | [P5-05 · Accepted（R1，单人验收）](reports/P5-05.md) |
| 反馈与演出时序 | [P5-04 · Accepted（R1，单人验收）](reports/P5-04.md) |
| 物品、天赋与目标选择 | [P5-03 · Accepted（R1，单人验收）](reports/P5-03.md) |
| 地牢输入与 HUD | [P5-02 · Accepted（R1，单人验收）](reports/P5-02.md) |
| 局外导航与界面清单 | [P5-01 · Accepted（R1，单人验收）](reports/P5-01.md) |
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
