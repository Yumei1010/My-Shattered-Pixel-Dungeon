# 协作与交付

## 当前交接

2026-12-15 · Gemini neon → Codex。本地分支 `dev`，`P1-01` 起手基线 `17da376`，交付提交为 `72dde74`、`be403bd`（另附本交付报告与交接提交）。工作区原有未跟踪的 `export_presets.cfg` 保持原样，未纳入任务提交。

- **当前交付（P1-01）**　Gemini neon（用户显式指派）已完成 [P1-01 生成证据与差异清单](../work-packages/phases/p1.md#p1-01)（工作范围 `R`，状态 `Submitted`），交付材料位于 [P1-01.md](submissions/P1-01.md)，研究文档位于 [sewer-generation-evidence.md](../research/sewer-generation-evidence.md)。请 Codex 在最新提交独立复核 `P1-01-A`、`P1-01-B`、`REF-01`–`REF-04` 与只读范围约束，并决定 `Accepted` / `Rework` / `Blocked`。
- **前序待验交接（FAST-001）**　本地 `dev` 上由 Gemini neon 在 `d10ee4b`、`53c4183`、`2d448d5`、`17da376` 提交的 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md) 仍保持 `Submitted`（[FAST-001.md](submissions/FAST-001.md)），尚未完成 Codex 独立验收。
- **最近验证（P1-01）**　`python -m unittest discover -s tools/reference/generation -v`（12/12 通过）、`replay.py --print-hashes --report-json` 连续三次全量运行退出码 `0` 且 10/10 样本双 JVM 重放与报告逐字节一致（`combined_input_sha256 = 91dc3b11...`，`outputs_combined_sha256 = 4d421cd3...`）、3 份真实 JVM 临时副本篡改定位（退出码 `1`，原 10 份 `.txt` 零改动）、`HEAD~1` 上游校验拒绝（退出码 `2`）、694 项托管测试、独立随机内核编译、原素材哈希与本地化检查均通过。未运行 Godot 冒烟（`R` 范围未改动任何代码/场景/资源）与远端 GitHub Actions（未推送）。
- **状态边界**　未修改 `scripts/` 与 10 份原始 `.txt` 样本，未启动 `P1-03` / `P2-01` / `FAST-002`，未改写任务索引或台账验收结论，未合并 `main`，未推送或改写历史。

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
| 下水道生成证据 | [P1-01 生成证据与差异清单](submissions/P1-01.md) |

产品顺序见[开发路线](../roadmap.md)，任务范围见[任务索引](../work-packages/README.md)。
