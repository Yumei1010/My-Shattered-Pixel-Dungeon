# 执行任务队列 v3（2026-12-11）

Gemini neon 主力，Codex 研究与独立验收。当前代码基线 d815c81，已存在 M1 / M2 及部分 M3 实现；历史任务状态已回溯校正。[快速计划](../execution/rapid-development-plan.md)说明顺序，[实现台账](../execution/implementation-status.md)说明提交与证据。

## 当前派发

| ID | 任务 | 状态 / 解锁条件 |
| --- | --- | --- |
| FAST-001 | [地牢视图一致性与交付基线](FAST-001-view-consistency.md) | **Ready，当前唯一可领取产品维护包**；详见[开工提示词](../execution/gemini-neon-start.md) |
| FAST-002 | 根业务通知、查询、故障与保存一致性 | Planned；Codex 核对现有 M1 集成并冻结接口 / 允许路径；FAST-001 验收后派发 |
| FAST-003 | 下水道 1–5 层纵向组合验收与定点修订 | Planned；依赖 FAST-002 和对应战士 / Rat / Goo 行为规格 |
| FAST-004 | 原版生成与地形对齐 | Planned / 研究前置；指定房间 / Builder / Painter 规格与证据明确后激活 |
| FAST-005 | 监狱 6–10 层分包 | Planned；主轴及生成依赖通过，按区域 / 环境 / Boss 分别发包 |

FAST-002–005 是计划槽位，没有完整任务包之前不能编码。现有未验收内容不作为下游依赖通过；维护现有链路不要求先重新实现这些内容。

## 历史包的实现与验收

| ID | 资料 | 当前记录 |
| --- | --- | --- |
| A-001 | [素材定义](A-001-asset-definitions.md) | [Accepted · 5f08974](../acceptance/reports/A-001-5f08974.md) |
| A-002 | [独立素材预览](A-002-asset-preview.md) | [Accepted · d0f8cfd](../acceptance/reports/A-002-d0f8cfd.md) |
| M1-01 | [单局共享基础](M1-01-session-contracts.md) | [Accepted · 81083e3](../acceptance/reports/M1-01-81083e3.md)；后续集成变更另验 |
| R-001 | [原版参考](R-001-reference-fixtures.md) | [Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md)，已在当前祖先 |
| M1-02A | [纯随机内核](M1-02A-random-kernel.md) | 已有[交付报告](../execution/submissions/M1-02A.md)，待独立验收；不重派从零实现 |
| M1-02B | [单局随机接入](M1-02B-random-business.md) | 有实现，原业务规格仍需回溯，待独立验收 |
| M1-03 / 04 / 05 | [网格](M1-03-grid-pathfinding.md) / [调度](M1-04-timeline.md) / [FOV](M1-05-fov.md) | 有实现与测试，待独立验收 |
| A-003 / M1-06 | [地形](A-003-sewer-tile-mapping.md) / [生成](M1-06-level-generation.md) | 有开发切片实现；原版生成语义与视觉对照未关闭 |
| M2-* | [原分解](M2-playable-slice.md) | 已有玩法 / 桌面 / 保存实现；基本冒烟通过，纵向组合待验 |
| M3-01–04 | [实现台账](../execution/implementation-status.md) | 装备 / Buff / 陷阱 Boss / 魔法等已有实现；不以提交标题自动 Accepted |

## 通用约束

只执行 Ready 或独立报告指定的 Rework。依赖按具体消费者解锁，Planned 不授权编码。共享状态 / 注册 / 场景 / CI 一次由一个执行者处理；原版与 Bladesmith 只读，已冻结 fixture 不改。

现有成果不推倒重来；没有独立证据的等价性不补写为通过。完成提交为 Submitted，Codex 验收后才能更新 Accepted 和后续依赖；未验收不合入 main，无自动模型调用或远端历史改写。
