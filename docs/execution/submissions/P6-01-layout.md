# P6-01-B 第 4 项 · P1-04 交付与重放

2026-12-29 · refactor · [P1-04 房型选择与布局重试](../../work-packages/phases/p1.md#p1-04) · [独立结论](../../acceptance/reports/P6-01-layout.md)

## 范围

按[退回清单](P6-01.md#p6-01-b-退回清单)补核历史单人结论。直接前置 [P1-03](../../acceptance/reports/P6-01-creation-warrior.md) 已独立复验。起点 `07fd5b18`，产品 `23cc4da3`。layout_replay 实施 V 工具，Dot 主任务补单测、集成及开发验证，提交 `47a88552`。未改产品、原有托管测试、固定参考、存档或资源。

[历史交付](P1-04.md)只在本机保留扩展探针。原版 4.0.3 固定 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，RegularLevel.build 与 initRooms 确定房间集合和重试。托管 GenerateNext 经 TryBuildSewer 调用 SewerFloorPlan.BuildLayout，SewerLayoutBuilder.BuildSelected 在同一楼层流上重试。房间图和连接属于本次尝试。

- **P1-04-A**　[重放工具](../../../tools/verify/p103_creation.py)新增 `--layout`，在提交归档里改动探针的种子范围。每个根种子用一段连续的四层原版记录，核对种子、层号、结束记录和摘要。将[原测试](../../../tests/managed/generation/PlannedLayoutTests.cs)按根种子拆为 128 项，保留逐层断言和文件末尾检查。TRX 要求种子、偏移、长度与实际分段一一对应，错误带种子和层号。
- **P1-04-B**　保留互斥组、跨层 Pit 和末层禁用 WeakFloor。用原测试及独立临时副本验证重试耗尽和失败隔离。根 64–191 对应 8,357 行、512 层和 7,333 房。ASCII LF SHA-256 为 `80f03428694d7fbb243e2592e15088aad48a77743b5e27f9e1972be5f0b60f00`。
- **默认模式**　继续生成根 64–191 的 640 条创建计划，五层一组。历史摘要、种子与偏移检查保留。回退可单独撤回 `47a88552`，恢复 [P1-03 工具版本](P6-01-creation-warrior.md)。

## 开发自测

Linux x86_64、.NET 10.0.100、Godot 4.8 .NET、Temurin 17.0.21.1+2、Python 3.12.14。使用全新 git archive 副本和隔离的 CLI、临时目录及测试数据。下列正常入口均退出 0。未改游戏端，复查上轮同产品的导入和七项 Godot 冒烟日志，未见引擎错误。本轮未重新运行场景、 Windows 正式包、安卓真机或远端 CI。

| 范围 | 命令与观察 |
| --- | --- |
| 原参考 | `python3 -B tests/managed/generation/verify_creation.py "$source_dir"` 双 JVM 基础布局摘要均为 `069dca52875210d57f5bf2c87c29d594cbb94bde02827e9f6a68a400b0f024e7`，创建记录也一致。`python3 -B tools/reference/generation/replay.py --source "$source_dir" --print-hashes --report-json "$OUT/gen.json"` 十份样本两轮一致。`python3 -B -m unittest discover -s tools/reference/generation -v` 17/17。 |
| V | 按[开发说明](../../development.md#楼层创建与布局复验)分别运行两种模式，开发自测取 `--revision 07fd5b18`，均 128/128。三项单测覆盖连续分段、错误文本、缺项、重复项、跳过、长度和进程退出状态。 |
| 托管 | `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c "$cfg" --filter 'FullyQualifiedName~.generation.'`，Release 607/607、Debug 607/607。 |
| 追溯 | `python3 -B tools/verify/p6_scope.py` 和 `python3 -B -m unittest -v tools.verify.test_p6_scope` 3/3。索引仍只核对历史产品 `334b0cb8`。 |

[单测](../../../tools/verify/test_p103_creation.py)首次试图改坏续值，在负号前插入 1 导致格式先被拒绝，两条预期错误路径未命中，退出 1。改为去掉负号后仍为合法整数，验证次轮差异与相同漂移两种拒绝路径，三项通过。

额外负测在 `implementation.tar.gz` 中。七个 JVM 文本反例、两种替换位置错误、十一项 TRX 和退出状态异常，以及真实失败报告按实际和模拟退出码分别检查，共 22 个拒绝检查通过。单独改坏根 65 第 2 层的下一 Long，`dotnet vstest` 退出 1，127 过、1 错。即使模拟进程退出 0 仍能从报告定位该层。

在 `dev.tar.gz` 中另存临时 `proof/LayoutLimits.cs` 与 `proof/layout.txt`，只用于开发自测。把脚本复制到独立候选归档的 `tests/managed/generation/`，`LAYOUT_HOLDOUT` 指向该文本的绝对路径，运行 `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release --filter 'FullyQualifiedName~.generation.LayoutLimits.'`。两组均通过。768 层中 480 层少一次时耗尽，288 层零上限时拒绝。逐层在候选生成后取消，再用准确上限重建，逐项核对房间数、接下来的随机值和父栈。

原始日志与脚本仅留本实例 `artifacts/p6/P6-01-layout-07fd5b18/`。进入目录执行 `sha256sum -c SHA256SUMS` 核对。五份归档的清单 SHA-256 为 `c3e79d0efa44d2d591571cc21d98d1f07aa329e33c6d7707e35dea50200e0fb8`。新实例按上述入口从提交重建。
