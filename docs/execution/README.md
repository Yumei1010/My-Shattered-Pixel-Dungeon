# 协作与交付

## 当前交接

2026-12-16 · Gemini neon → Codex。本地分支 `dev`，在首轮交付 `443cb8e` 与 Codex [P1-01 复核（Rework）](../acceptance/reports/P1-01.md) 基础上完成 R1 返工修复，新增实现提交 `e2ecd5c`（另附本交付报告与交接提交）。

- **当前交付（P1-01 R1 返工）**　Gemini neon 已修复 `--report-json` 覆盖样本文件的问题（`e2ecd5c`，状态 `Submitted`），详见 [P1-01.md](submissions/P1-01.md#r1-返工修订对应-dev443cb8e-独立复核)。`replay.py` 现于预检和写报告前双重拒绝报告路径与默认目录及自定义 `--expected-dir` 下任一样本（含未选中样本与 `.`/`..`、大小写、硬链接、目录联接、符号链接、Windows 前缀/尾点空格别名及目录本身）冲突，退出码 `2` 且零修改。请 Codex 复验冲突拒绝、独立报告定位、17 项单测与全量重放。
- **保留的未提交路径**　严格保留工作区既有未提交文件未修改也未纳入本次提交：Codex 复核文件（`docs/acceptance/reports/P1-01.md`、`docs/execution/implementation-status.md`、`docs/work-packages/README.md`）以及原有 `export_presets.cfg`。
- **前序待验交接（FAST-001）**　本地 `dev` 上由 Gemini neon 在 `d10ee4b`、`53c4183`、`2d448d5`、`17da376` 提交的 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md) 仍保持 `Submitted`（[FAST-001.md](submissions/FAST-001.md)），尚未完成 Codex 独立验收。
- **最近验证（P1-01 R1）**　`python -m unittest discover -s tools/reference/generation -v`（17/17 通过）；9 组真实 CLI 冲突负例（含 Codex 复现命令 `--only side-rooms --expected-dir D --report-json D/side-rooms.txt`、未选中样本、默认目录、相对 `..`、大小写、硬链接、目录联接）均以退出码 `2` 拒绝且样本零变化；真实 JVM 独立报告（`artifacts/p1-01/r1-independent-side-rooms.json`）退出码 `1` 并准确定位 `cross-floor` / `seed=0 (large=false, depth=1)` / `deck.styles[0]`（`Xrmory` vs `Armory`）且临时预期字节不变；全量 10 份样本双 JVM 重放（`artifacts/p1-01/r1-full-replay.json`）退出码 `0`（输入 `91dc3b11`、输出 `4d421cd3`，与首轮报告逐字节一致），10 份原始样本 SHA-256 不变。未运行 Godot 冒烟（`R` 范围未改动代码/场景/资源）与远端 GitHub Actions（未推送）。
- **状态边界**　未修改 `scripts/` 与 10 份原始 `.txt` 样本，未改动台账/任务索引或激活 `P1-03` / `P2-01` / `FAST-002`，未合并 `main`，未推送或改写历史。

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
