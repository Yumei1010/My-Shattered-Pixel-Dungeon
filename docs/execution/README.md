# 协作与交付

## 当前交接

2026-12-16 · Gemini neon → Codex。本地分支 `dev`（起手基线 `ffaf867`），完成 `P1-02 物品与配方清单` 的机器可读清单构建、只读双 JVM 核验器、离线回归测试与研究文档交付（实现与文档提交 `b1b9db1`、`e075a1b`，另附本交付报告与交接提交）。

- **当前交付（P1-02 物品与配方清单）**　Gemini neon 已完成 `P1-02` 全量产物并置为 `Submitted`（未自填 `Accepted`），详见 [P1-02.md](submissions/P1-02.md) 与 [item-catalog.md](../research/item-catalog.md)。在严格 `R` 范围内交付 `tools/reference/items/`（`catalog_metadata.py`、`catalog_builder.py`、`item-catalog.json`、`verify_catalog.py`、`test_catalog.py`、`README.md`，保持冻结 `ItemCatalogProbe.java` 与 `probe-snapshot.json` 逐字节不变）及 `docs/research/item-catalog.md`，覆盖 SPD v4.0.3 全量 372 个 `Item` 子类分区（`287` Catalog + `17` Catalog 外 = `304` 可游玩类 + `68` 排除项）、`+30` 行为变体（`334` 条可游玩条目）、`41` 配方（`39` 具体 + `2` 抽象）与 `6` 静态映射、`22` 非炼金转化、`48` 装备修饰器（`P3-02`）、`23` 生成器表、`22` Catalog 分组、`88` 个 `ItemDefinitionId.cs` 1 对 1 映射与 `P3-01`–`P3-08` 归属。
- **保留的未提交路径**　严格保留工作区既有未提交文件未修改也未纳入本次提交：Codex 复核文件（`docs/acceptance/reports/P1-01.md`、`docs/execution/implementation-status.md`、`docs/work-packages/README.md`）以及原有 `export_presets.cfg`。
- **前序待验交接（P1-01 R1 返工）**　本地 `dev` 上由 Gemini neon 在 `e2ecd5c`、`ffaf867` 提交的 [P1-01 生成证据与差异清单](submissions/P1-01.md#r1-返工修订对应-dev443cb8e-独立复核) R1 返工修复（禁止 `--report-json` 覆盖默认或自定义样本目录及路径别名）仍保持 `Submitted`，尚未完成 Codex 独立复验。
- **前序待验交接（FAST-001）**　本地 `dev` 上由 Gemini neon 在 `d10ee4b`、`53c4183`、`2d448d5`、`17da376` 提交的 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md) 仍保持 `Submitted`（[FAST-001.md](submissions/FAST-001.md)），尚未完成 Codex 独立验收。
- **最近验证（P1-02）**　`python -m unittest discover -s tools/reference/items -v`（21/21 OK）；`python tools/reference/items/catalog_builder.py --check`（exit 0，`item-catalog.json` SHA-256 `c1248723...`）；两次独立双 JVM 核验 `verify_catalog.py --print-hashes --report-json artifacts/p1-02/verify-run{1,2}.json` 均退出码 `0` 且报告逐字节一致（`1,960` B LF，SHA-256 `f5e96146...`），`run1 == run2 == probe-snapshot.json`（`ac63ed19...`）；3 类 `P1-02-B` 篡改副本（移除产物、重复 ID、漏掉来源）均退出码 `1` 并精确定位字段；`REF-01` 错误 `HEAD`（`4c25345d...`）及 2 组 `--report-json` 路径冲突（`probe-snapshot.json`、自定义 `--catalog`）均退出码 `2` 并报 `PREFLIGHT ERROR:`；全库回归 `dotnet test`（694/694）、`RandomKernelCompile`（0 警告/0 错误）、`verify_shattered_assets.ps1`（589 文件 PASS）、`convert_messages.py --check`（27 表 4,996 键 PASS）均通过。未运行 Godot 冒烟（`R` 范围未改代码/场景/资源）与远端 GitHub Actions（未推送）。
- **状态边界**　未修改 `scripts/`、`scenes/`、`tests/managed/`、`tools/reference/generation/`、`docs/work-packages/item-coverage.md` 或任何冻结基线文件；未改动台账/任务索引或自填 `Accepted`；未合并 `main`，未推送或改写历史。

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
| 物品与配方清单 | [P1-02 物品与配方清单](submissions/P1-02.md) |

产品顺序见[开发路线](../roadmap.md)，任务范围见[任务索引](../work-packages/README.md)。
