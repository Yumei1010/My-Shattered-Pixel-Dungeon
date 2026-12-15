# 任务索引

具体实现与验收状态见[实现台账](../execution/implementation-status.md)，产品顺序见[开发路线](../roadmap.md)。用户指定的手动重构按当次范围执行。

## 当前任务

[FAST-001 地牢视图一致性](FAST-001-view-consistency.md) 为 Ready，执行者由用户分派。FAST-002–005 的前置条件见开发路线，发布完整规格后再激活。

[FAST-004 下水道生成对照](FAST-004-sewer-generation.md) 的 A / B 包由用户指定手动实现，已有房间几何、连接图和两种布局生成，待独立复核。C / D 包已将区域与环境绘制接入桌面第 1–4 层，待独立复核。

## 历史规格

| 范围 | 规格 | 记录 |
| --- | --- | --- |
| A-001 / A-002 | [素材定义](A-001-asset-definitions.md) / [素材预览](A-002-asset-preview.md) | [A-001 Accepted](../acceptance/reports/A-001-5f08974.md) / [A-002 Accepted](../acceptance/reports/A-002-d0f8cfd.md) |
| M1-01 | [单局共享基础](M1-01-session-contracts.md) | [Accepted · 81083e3](../acceptance/reports/M1-01-81083e3.md) |
| R-001 | [原版参考数据](R-001-reference-fixtures.md) | [Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md) |
| M1-02 | [随机父包](M1-02-random.md)、[纯内核 A](M1-02A-random-kernel.md)、[业务接入 B](M1-02B-random-business.md) | 已有实现；A 有[交付记录](../execution/submissions/M1-02A.md)，整包待独立复核 |
| M1-03 / 04 / 05 | [网格](M1-03-grid-pathfinding.md) / [调度](M1-04-timeline.md) / [FOV](M1-05-fov.md) | 已有实现，待独立复核 |
| A-003 / M1-06 | [地形映射](A-003-sewer-tile-mapping.md) / [生成](M1-06-level-generation.md) | 已有开发切片，1–4 层普通房布局已对照，Painter 已对照基础输入的最终地形，区域绘制已接入游戏 |
| M2 | [可玩切片分解](M2-playable-slice.md) | 已有桌面、玩法和存档实现，组合验收待完成 |

历史规格保留接口、用例和原版依据；新增修订以用户范围或当前 Ready 包为准。
