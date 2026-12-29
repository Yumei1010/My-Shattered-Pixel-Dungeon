# P6-01-B 第 4 项 · P1-05 绘制与地形派生

2026-12-30 · refactor · [P1-05](../../work-packages/phases/p1.md#p1-05) · [独立报告](../../acceptance/reports/P6-01-paint.md)

## 范围与版本

[退回清单](P6-01.md#p6-01-b-退回清单)要求按历史归属补核 A、B。直接前置 [P1-04](../../acceptance/reports/P6-01-layout.md) 已复核。对照[原交付](P1-05.md) `5225399`、历史复验版 `508f2b1` 与本轮起点 `14535e1f`。产品保持 `23cc4da3`。p105_grid_v 实施 V 测试，Dot 主任务集成到 `a084455ff338e229b01eab8b18974daab201a466`，核对隔离副本与该提交的 4,423 个归档文件，内容一致。回退时可单独撤回该测试提交。未改产品、参考文件、素材或存档。

### A · 绘制

[SewerPainter.PaintFloor](../../../scripts/world/generation/SewerPainter.cs) 按布局绘制房间、门、水、草、陷阱和装饰。依据原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 RegularPainter 和各房间实现，[探针](../../../tests/managed/generation/verify_paint.py)记录各段地形摘要、请求格与随机步数、标志及后续 Long。39 组环境[检查点](../../../tests/managed/generation/paint-checks.txt)的 SHA-256 为 `dd663f724e0c0d4ec15cac55fd10d24158c1064c70765a2c55d7777b8feb02fa`。

另从 41 组区域终图重算地形与陷阱格的对应。12,094 格中隐藏、显露、失效陷阱分别为 157、70、35 个。39 组环境图共 11,634 格，核对末段地形哈希、全图标志摘要、359 个阶段的数量、32 次请求的格号范围和 27 个有显式续值的记录。在复核者的换种子副本中同样核对，陷阱分别为 150、72、35 个。复核者另跑正式托管断言。

### B · 局部变更

[新增测试](../../../tests/managed/pathfinding/TerrainCacheTests.cs)直接调用 [FloorRuntimeState.SetTerrain](../../../scripts/model/dungeon/DungeonActorStates.cs)，在变更前建立缓存。原版 Terrain.flags 与 SewerLevel.buildFlagMaps 确定 12 种静态掩码。独立计算外框、全部 2×2 可容纳区域和 Level.cleanWalls 线性九邻域，每步对整图的地形、标志、开放格、可发现格逐格断言，不使用产品重建函数产生期望。

[历史临时程序](../../acceptance/reports/P1-05.md)未入库。保留其种子和规模，重新固定输入。5×6、12×7、9×11、22×20 各自从全墙和 `System.Random(120516)` 开始，前 12 次覆盖四角、跨行、关门与两类木桶，后 988 次随机选格并排除同值。共 4,000 次实际改变、653,000 格比较。原始随机序列无法逐项复原。

## 开发验证

Linux x86_64、.NET 10.0.100、Godot 4.8 .NET、Temurin 17.0.21.1+2、Python 3.12.14。隔离归档、临时目录和 XDG 数据。只读原版放在相邻的 `shattered-pixel-dungeon`，`source_dir` 指向该源树。下表列出开发自测。除标明的失败和反例，命令均退出 0。

| 编号 | 命令 | 结果 |
| --- | --- | --- |
| A | `python3 -B tests/managed/generation/verify_paint.py` 与 `python3 -B tools/reference/generation/replay.py --source "$source_dir" --print-hashes --report-json "$OUT/gen.json"` | 双 JVM 各 39 组检查点，10 份参考逐一匹配，组合摘要 `4d421cd3303fecef30c91856280e9d8e5a6bfc8224b65c78a97ce77f4dcbb58c`。 |
| A | `python3 -B -m unittest discover -s tools/reference/generation -v`、临时 `fixture.py` | 17/17，两组终图交叉核对通过。 |
| B | `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release --filter 'FullyQualifiedName~.TerrainCacheTests.'` | 4/4。实施者另按 pathfinding 复测 10/10。 |
| A、B | `bash tools/cloud/dev.sh run dotnet build My-Shattered-Pixel-Dungeon.csproj -m:1 -c Release`，再以 `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c "$cfg" --filter 'FullyQualifiedName~.generation.\|FullyQualifiedName~.pathfinding.\|FullyQualifiedName~.visibility.'` 跑两种配置 | 构建零警告、零错误。Release、Debug 各 619/619，含生成 607、寻路 10、视野 2，TRX 用例名单一致。 |
| 集成 | `bash tools/cloud/dev.sh smoke` | `a084455f` 首次在标题恢复处退出 1。原样单跑标题三次均通过，重跑完整导入与七项无头冒烟退出 0，未见引擎错误。桌面存读和模拟触控均覆盖。详见下文。 |
| 追溯 | `python3 -B tools/verify/p6_scope.py` 与 `python3 -B -m unittest -v tools.verify.test_p6_scope` | 历史索引及 3/3 反例通过，保留原 2 份独立、37 份单人记录。 |

实施者首次 pathfinding 的 dotnet 和 TRX 成功，外层会话返回 1，原因未定。临时负例中，按行裁剪邻格、排除关门、漏木桶可燃和绕过更新导致缓存过期分别在第 1、9、12、1,000 步被发现。四种尺寸共 16 个预期失败，另 10 项通过，dotnet 返回 1。移出变体重建后，dotnet、外层会话和 TRX 校验都返回 0。

## 附带返工 · 标题页冒烟

独立复核者 p105_paint_check 对首次冒烟失败给出[限定返工](../../acceptance/reports/P6-01-paint.md#标题冒烟--rework)。p105_grid_v 在 `a084455f` 基础上实施，Dot 主任务集成到 `98e73f783edeb9b37d0f662b17f41f8a18492086`。仅改 [title_background_preview_smoke.gd](../../../tests/godot/title_background_preview_smoke.gd) 七处淡入淡出终态的读取时机。沿用 `dd3f3eda` 的剧情补间检查方式，在原定时器超时后等下一次 process_frame，让本帧 Tween 先完成。保留 0.6 / 0.65 秒计时、所有断言、长按和 0.1 秒中断操作。[TitlePage](../../../scripts/ui/spd/TitlePage.cs) 的过渡仍为 0.5 秒。可独立撤回 `98e73f78`。

- 首轮在 (480, 313.3333) 松开后页面仍在，恢复断言读到 0.993560。用 `--headless --fixed-fps 60` 运行临时副本，在首次恢复时令时钟倍率为 0.99356，点击返回后过 28 帧将倍率调到 8 一帧再恢复。原脚本按同样数值退出 1。修订版当帧读数相同，下一帧达到 1 并通过。另在原、新副本暂停补间且固定透明度为 0.993560，两者均在原断言退出 1。
- 在测试归档用 `bash tools/cloud/dev.sh run "$GODOT" --headless --path . --fixed-fps 60 --script res://tests/godot/title_background_preview_smoke.gd` 重放，固定 60 和 8 FPS 均退出 0。再以 `98e73f78` 干净归档和新数据目录执行 `bash tools/cloud/dev.sh smoke`，构建零警告零错误，导入和七项无头场景全部通过，退出 0。逐份检查引擎日志未见错误或泄漏。

证据仅存本机 `artifacts/p6/P6-01-paint-14535e1f/`，`sha256sum -c SHA256SUMS` 校验。主任务日志、脚本、TRX 和引擎日志见 `dev.tar.gz`，实施者反例见 `implementation.tar.gz`，标题诊断和复验见 `title-rework.tar.gz`、`title-verify.tar.gz`，其余为独立复核材料。新实例需按提交重建。未运行 Windows 正式包、安卓真机或远端 CI。未覆盖正式物品续流、实体放置全链或全部动态气体。P6-01 仍为 **Blocked**。
