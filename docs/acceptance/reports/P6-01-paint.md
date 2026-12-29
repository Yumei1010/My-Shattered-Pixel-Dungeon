# P6-01-B 第 4 项 · P1-05 独立复核

2026-12-30 · refactor · [交付与复现](../../execution/submissions/P6-01-paint.md) · [历史单人记录](P1-05.md) · [前置 P1-04](P6-01-layout.md)

p105_paint_check 负责 A，p105_grid_check 负责 B 和新增测试。两人均未参与对应实现，分别从 Git 归档复验 `508f2b14d0bfb4ee6ca72e6019aa54dcdab6d3c0`、`14535e1f6387e4fa6e72caecf42ef54178d12487`。Dot 主任务汇总回执。Linux x86_64、.NET 10.0.100、Temurin 17。历史版本还原提示 YamlDotNet 16.3.0 的 NU1903。下列正常运行退出 0。

## P1-05-A · Accepted

复核者从原版 4.0.3 `0fbf411d` 独立生成两轮参考，逐字节核对两版固定文件，再向两份 Release 测试输出副本注入换种子样本。核对内容包括分段地形、合并和门型、陷阱显隐、静态标志、内容请求顺序和父流。固定组另有 76 个区域层，含 110,089 格、958 条边和 702 个陷阱。

- 41 组区域图中，保持完整构造次序，仅将 plants、aquarium、grave、suspicious 前缀的 10 组种子加 1,000。在探针 runRooms 初始化 Hero 以允许拟态抽样。39 组环境和两组基础绘制通过。区域文件和检查点的 SHA-256 分别为 `66d063f206c2b71bfcee96f57bba5e8a8c608b4f00027dfc73ab99a4e03dda83`、`ae1bc573f4159bf3e93016375d5e317de6b9274846e955981b50e04d00f0cd12`。
- CrystalVault 四个方向各 33 次，起始种子为 `2000 + 方向 × 500 + 序号 × 14`，递增到侧房先绘制。方向 1 的 2738 重复一次，132 次对应 131 个不同输入。迷宫种子 100–115 分别生成普通连接和秘密房，共 32 组。侧房文件 SHA-256 为 `29bf924aa74d16afd5f5c53bd4045582e522a3c26db94404f6f5efd003e225ea`。
- 以 `python3 -B probe.py` 生成对照，通过 `dotnet test tests/managed -m:1 -c Release` 筛选 RegionalSewerPainterTests、SewerPainterTests、SewerSideRoomTests，历史 266/266、候选 268/268。再用 `dotnet vstest` 筛选区域图、侧房和迷宫三种断言。两版留出样本均为 43/43。另在候选副本把 plants_small 的植物格 59 改为 60、改变方向 0 种子 2001 的水晶房内框首格、将种子 100 的连接迷宫续值加一。VSTest 退出 1，恰好这三项失败，另 40 项通过。见本机 `paint.tar.gz`。

## P1-05-B · Accepted

p105_grid_check 从原版标志表另写独立程序引用两版产品 DLL。按 GRID-03 对比整图重建。外圈禁行、九邻域按线性数组边界截断。Level.buildFlagMaps 允许可通行的关闭门参与 2×2 角落，Level.updateOpenSpace 仅判固体，局部更新也未重复全部外圈规则。结论按任务指定的全量口径，未认定两种 Java 路径等价。

- 四种尺寸和总规模同[交付](../../execution/submissions/P6-01-paint.md#b--局部变更)，另选地形编号 1、4、5、6、12、16、17、18、19、29、33、34，使用同一个 `System.Random(120516)` 依次跑四图。各版每次变更后重算所有格的标志、开放格和可发现格，校验版本与陷阱引用。每版 4,000 次、653,000 格，含 1,568 次边界编辑、156 次陷阱保留和 709 次移除。另将地形扩展到 0–39 再跑同一规模。候选另核水格植物、钥匙墙和魔焰缓存。
- GEN-04 以父流 7777、子流 9999、房间编号 10/20/30 在内容回调及六个绘制阶段分别抛错。两版均无预留发布，重试只发布一次。地形、连接、陷阱、内容和环境种子与首轮成功对照一致，父流与调用方门位不变。TryBuildSewer 在 PaintFloor 成功后才调用 PopulateRoomEntitiesAndRewards。调用方自行产生的外部副作用不在回滚保证内。
- 两版 `dotnet test tests/managed -m:1 -c Release` 筛选 SewerPainterTests、GridTerrainAndPathfinderTests、ShadowCasterAndVisibilityTests，各 114/114。覆盖 22 条寻路和 14 张视野图，保留已登记的寻路队列溢出处理。历史版另跑全量 706/706。独立 `dotnet run --project Probe.csproj -c Release` 及 `python3 check.py` 通过。命令、探针、输出及 TRX 见本机 `grid.tar.gz`。

## V 测试 · Accepted

p105_grid_check 从 `a084455ff338e229b01eab8b18974daab201a466` 另取干净归档，以 `dotnet test tests/managed -m:1 -c Release` 精确筛选 TerrainCacheTests，4/4。首次外层会话曾返回 1，dotnet 记录 0，TRX 全过。按原选项和 `--no-build` 分别复跑，各 4/4，进程及外层会话均退出 0。另建观察项目，按 `make_observation.py` 和 `check.py` 记录逐步变更。每图命中全部 12 种地形，均为 1,000 次不同值替换。逐格比较数为 30,000、84,000、99,000 和 440,000。

在观察副本模拟外圈可通行、跨行邻格丢失、木桶不可燃、关门空间错误、换成暗门后邻格未更新和最后一步漏查末格。四图各 6 个故障均在指定步数及格号触发，故障组退出 1。原始归档保持不变。明细见本机 `verify.tar.gz`。

## 标题冒烟 · Rework

本轮集成首跑在标题菜单恢复断言失败。p105_paint_check 另取 `a084455f`，确认故障位于 [UI-001](../../execution/submissions/UI-001-title-preview.md) 的测试时序。在无头 60 FPS 的独立探针中，第 207 帧模拟 133.333 毫秒长帧，计时器原余 119.779 毫秒。timeout 在可见原页读到透明度 0.993560016，旧断言退出 1。仅多观察一次 process_frame 时，第 208 帧透明度已等于 1。另阻塞 160 毫秒，实测长帧 146.706 毫秒，timeout 读到 0.977777779，下一帧为 1。首跑没有逐帧跟踪，以上为两种独立复现。

退回范围仅限 `tests/godot/title_background_preview_smoke.gd` 活跃补间的终态采样。计时器先于当帧 Tween 更新，保留原判定条件。独立复现脚本、命令和日志见本机 `title-rework.tar.gz`。

## 标题冒烟复验 · R1 Accepted

p105_paint_check 从 `98e73f783edeb9b37d0f662b17f41f8a18492086` 重新取档。逐字节确认仅替换七处等待并增加一个函数，原有 25 个 `if not _check` 未动。Godot 4.8 .NET 无头运行常规、固定 60 和 8 FPS 均退出 0。再次模拟 133.333 毫秒帧并复跑 160 毫秒阻塞，两项均通过。独立对照在补间已推进 0.49678 秒时将其暂停，观察窗口后透明度仍为 0.993560，原断言退出 1。复现命令、探针与日志见本机 `title-verify.tar.gz`。此项只签收测试时序。

## 范围

墓室奖励、拟态在受控样本中按实测外部步数推进父流。静态检查发现当前 TryBuildSewer 已列出 17 类陷阱，并保留幻影食人鱼、水晶房和拟态的分支。历史报告的降级描述只适用于当时的版本。

本轮补核 [P6-01-B](P6-01.md#p6-01-b-未决项和复验顺序) 第 4 项的 P1-05。受控绘制不替代正式物品续流、动态气体或后续实体放置验证。原单人报告保留。P6-01 仍为 **Blocked**，Windows 正式包、P3-10 原环境、其余历史复验及 P5 双端证据待补。
