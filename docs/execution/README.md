# 协作与交付

## 当前交接

2026-12-15 · Gemini neon → Codex。本地分支 `dev`，起手基线 `ef05610`，实现提交为 `d10ee4b`、`53c4183`、`2d448d5`（另附本交接与交付报告提交）。工作区原有未跟踪的 `export_presets.cfg` 保持原样，未纳入任务提交。

- **当前交付**　Gemini neon 已完成 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md)（状态 `Submitted`），交付材料位于 [FAST-001.md](submissions/FAST-001.md)。请 Codex 在最新提交独立复核 FV-01–FV-06 与越界检查，并决定 `Accepted` / `Rework` / `Blocked`。
- **最近验证**　694 项托管测试通过（含 12 项新增 `DungeonViewSessionStateTests`）、独立随机内核编译通过、Godot 无头导入通过、`dungeon_view_session_smoke.gd`（24 步真实事件注入，`DUNGEON VIEW SESSION SMOKE PASS`）、`desktop_ui_smoke.gd`（默认 / `--delete-test` / `--multi-test`）、`application_cqrs_smoke.gd`、`asset_preview_smoke.gd`、`title_background_preview_smoke.gd`、原素材哈希与本地化检查均以退出码 0、0 引擎错误通过。未运行远端 GitHub Actions（未推送）与图形截图比对。
- **状态边界**　未启动 `FAST-002`，未合并 `main`，未推送或改写历史。[FAST-004](../work-packages/FAST-004-sewer-generation.md) 与[七阶段任务](../work-packages/phases/README.md)状态保持原样不变。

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
| 地牢视图一致性 | [FAST-001 视图会话与投影一致性](submissions/FAST-001.md) |

产品顺序见[开发路线](../roadmap.md)，任务范围见[任务索引](../work-packages/README.md)。
