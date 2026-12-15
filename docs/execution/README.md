# 协作与交付

## 当前交接

2026-12-15 · Codex → Gemini neon。接手分支为本地 `dev`，开工时记录实际 HEAD。产品基线 `b590eeb`，七阶段拆包见 `4851a0a`。本次交接只更新文档。工作区原有未跟踪的 `export_presets.cfg` 保持原样，不纳入任务提交。

- **下一包**　Gemini neon 接续 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md)（Ready），Codex 负责独立验收。先核对[地牢投影契约](../contracts/dungeon-view-session-v1.md)与现有 DungeonPage 接收路径，再按 FV 用例实施。交付到 `docs/execution/submissions/FAST-001.md`，本次未执行该包的验收。
- **已有进度**　[FAST-004](../work-packages/FAST-004-sewer-generation.md) 已有开发与自测记录，最近一批记录为 682 项托管测试通过。整局随机消费、跨层坠落及部分房间交互仍有缺口。独立复核需按双方实际参与的提交划分，详见[实现台账](implementation-status.md)。
- **状态边界**　[七阶段任务](../work-packages/phases/README.md)保持 Planned。P1-01、P1-02 可优先准备研究材料。FAST-002 依赖 FAST-001 独立验收，当前不进入业务层修订。

下次交接覆盖本节，历史实现、提交和验收依据分别保留在台账、交付材料与独立报告。交替分工见[项目工作约定](../../AGENTS.md)。

## 开工

1. 阅读根目录 AGENTS、[开发说明](../development.md)和对应研究、契约、任务包。
2. 记录基线提交、分支、允许路径及已有工作区修改。
3. 用户指定的手动重构按当次范围执行；任务包只领取 Ready 或验收报告指定的 Rework。
4. 并行任务使用独立分支 / 工作树，共享注册、场景、CI 和测试宿主串行集成。原版与 Bladesmith 保持只读。

## 交付与验收

```text
研究与契约 → Ready → 实现 → Submitted → 独立验收 → Accepted / Rework / Blocked
```

- 用[交付模板](submission-template.md)记录提交、生产入口、原版依据、测试命令、退出码和报告。
- 独立验收检查真实生产链路、边界与失败语义，再运行受影响的集成回归，见[验收规则](../acceptance/README.md)。
- 返工在原任务分支修订；通过后更新[实现台账](implementation-status.md)及依赖任务状态。未验收的产品实现保留在开发分支。
- 规格错误或必须越界时，先记录源码证据和最小修订范围，再更新规格。

## 交付记录

下表收录执行者提交的材料。独立结论按提交查阅[验收报告](../acceptance/README.md)，后续开发进度见[实现台账](implementation-status.md)。

| 主题 | 交付材料 |
| --- | --- |
| 素材 | [A-001 定义](submissions/A-001.md) · [A-002 预览](submissions/A-002.md) |
| 单局基础与随机 | [M1-01 共享契约](submissions/M1-01.md) · [M1-02A 随机内核](submissions/M1-02A.md) |
| 原版对照 | [R-001 参考数据](submissions/R-001.md) |
| 标题页 | [UI-001 隐藏与恢复](submissions/UI-001-title-preview.md) · [UI-002 视觉对齐](submissions/UI-002-title-parity.md) |

产品顺序见[开发路线](../roadmap.md)，任务范围见[任务索引](../work-packages/README.md)。
