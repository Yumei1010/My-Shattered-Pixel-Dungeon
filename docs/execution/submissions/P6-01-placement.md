# P6-01-B 第 4 项 · 一区实体放置与幽灵任务选格

2026-12-30 · refactor · [P1-06](../../work-packages/phases/p1.md#p1-06) · [独立复核](../../acceptance/reports/P6-01-placement.md)

## 交付范围

按[退回清单](P6-01.md#p6-01-b-退回清单)重放[原交付](P1-06.md)。已核直接前置 [P1-05](../../acceptance/reports/P6-01-paint.md) 和 [P2-01 R2](../../acceptance/reports/P6-01-creation-warrior.md#p2-01-r2--accepted)。本轮接手 `a137928d`，前一产品 `23cc4da3`。placement_a 和 placement_b 分别独立复核 A、B。两人均将幽灵任务目标格判定退回，范围涉及生成和游戏中的对话入口。placement_v 实施隔离测试和选格修复。Dot 主任务编写选格与存读回归、集成及开发验证。

| 提交 | 交付和回退 |
| --- | --- |
| `98a9e3e904cadd774888a7f62c360ae13f965234` | V · [放置隔离测试](../../../tests/managed/generation/SewerPlacementIsolationTests.cs)。种子 0 同时访问两个不同局，另一局可生成，同局重入仍被拒。另在二层最后一次 GhostWeapon 回调取消，验证首层对象、缓存读取前取消、重试及第三层内容。可单独撤回。 |
| `3dc497686b2bed5063ecfaaad96e4290b4ddd5ec` | G、D、V · 新产品候选。单独撤回此提交可退回 `98a9e3e9` 的产品行为。未改存档结构、普通怪布置、幽灵 NPC 出生、战斗规则、素材或节点。 |

## 选格差异和修复

依据[任务 A-Q3](../../research/warrior-sewers.md)和原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 Ghost.interact、RegularLevel.randomRespawnCell、PlantsRoom 和 StandardBridgeRoom。接任务时由幽灵按大型角色条件选取任务怪落点。旧判定遗漏了两项房间限制，可能将任务怪放在植物房的植株上，或水桥房已经变成草地的水道内。

- [GhostPlacement](../../../scripts/world/generation/GhostPlacement.cs) 在植物房查询现存植株。受控入口检查绘制内容，[TalkToGhost](../../../scripts/system/dungeon/DungeonGameplaySystem.SadGhost.cs) 传入当前楼层的 Plants 查询，支持踩踏或移除后的变化。普通房未增加植株限制。
- 水桥沿用[水道几何](../../../scripts/world/generation/SewerPainter.Waterways.cs)和 [OutsideBridge](../../../scripts/world/generation/SewerFloorGenerator.Placement.cs)。有原始桥区时排除内部，外侧不因 Water 或 EmptySp 被额外拒绝。无几何时保留原地形判断。保留水族房禁水、视野、占格、开阔、出口和 30 次上限。候选不合格时继续抽取，后续随机消费及目标位置可能随之改变。
- [放置回归](../../../tests/managed/generation/SewerPlacementTests.cs)覆盖三个原始误选点、桥内空地和桥外两种地形。[实玩入口回归](../../../tests/managed/dungeon/SewerInteractionTests.cs)使用种子 3 的战士进入第 2 层并存读，控制视野只隐藏格 162，固定任务流 100。修复前的候选错误创建目标，加载后怪物仍与植物同格。修订后首次对话未创建任务，也未留下占位。移除植株、读档再谈能落 162，再次存读保留原目标身份。

## 开发验证

Linux x86_64、.NET 10.0.100、Godot 4.8.stable.mono.official.6b1d9928d，隔离临时目录、XDG、测试槽和 CLI。除标出的失败，命令退出 0。两套托管归档均与 `3dc49768` 的 4,426 个文件逐一相符。图形测试在独立副本使用同一产品，不含本轮三份托管测试增量。初次逐文件比对另发现 153 个导入文件变化，逐一核对仅为 Godot 自动补写的三项压缩和 mipmap 默认值，均未入库。

| 用例 | 命令与结果 |
| --- | --- |
| B 隔离 | 实施者 `dotnet test tests/managed -m:1 -c Release --filter FullyQualifiedName~SewerPlacement` 16/16。六个临时故障均命中，故障组退出 1。实施者预编译及探针的 dotnet 退出 0，外层会话曾回报 1，单独复跑均为 0。 |
| A-Q3、B-Q2 | 开发临时探针首版访问内部成员编译失败，改用公开入口后 TRX 通过 1/1，外层会话曾报 1。正式回归用 `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release` 筛选 SewerPlacement 和 P402_QuarryUsesLivePlants。产品修复前 16 项通过、6 项失败，退出 1。修复后同一组 22/22。实施者另在私有产品副本筛选 SewerPlacement 和 Ghost，通过 21/21。 |
| 托管全量 | `dotnet test tests/managed -m:1 -c Release --no-build --no-restore` 3,282/3,282。另一空目录还原同一提交执行 `dotnet test tests/managed -m:1 -c Debug` 3,824/3,824。逐项核对 TRX，两组均无跳过，22 项定向用例均在两组内。Debug 多出的 542 项逐条对应 38 个 `#if DEBUG` 方法。 |
| 引擎 | `bash tools/cloud/dev.sh smoke` 干净构建、导入和七项无头冒烟通过，含桌面存读、安卓模拟触控和 FV-01 至 FV-05。 |
| 实玩路线 | 在独立测试目录通过 `bash tools/cloud/dev.sh run` 运行无头 `desktop_ui_smoke.gd -- --sewer-ghost --export-ghost`，121 行操作，幽灵奖励预览与导出通过。依次运行 `p502_canvas_smoke.gd`、`p502_room.py`、`p503_items.py`。Xvfb 下执行 `python3 -B tests/godot/p508.py --godot "$GODOT" --case ghost --case ghost-full --case liquid-metal --case cancel --case holster`，改用 `--audit` 重查同一目录。实跑和重查各 7/7，含液金及 `holster` 的重载。20 份日志无引擎错误或泄漏提示，仅图形驱动报告不支持切换垂直同步。 |
| 旧档 | placement_v 在 `a137928d` 与 `3dc49768` 的私有归档中分别筛选 `P106_SaveAcrossGhostPlacementFix`，写、读进程各 1/1。前版生成并重载的合成槽 238,474 字节，与新版接收摘要相同。新版用 `LoadSavedRunCommand` 读取，两次对话、重存读后再对话，六次观察均保留幽灵 10 号在 166、任务及腐臭老鼠 17 号在 162、同格 Stormvine、8 只怪和奖励 17/18。未重建任务、未额外耗时。仅此旧档兼容自测，未迁移既有目标。 |
| 追溯 | `python3 -B tools/verify/p6_scope.py`、`python3 -B -m unittest -v tools.verify.test_p6_scope` 通过。索引固定在 `334b0cb8`，保留原 2 份独立、37 份单人记录。另从 `aff97ff`、`334b0cb8`、`23cc4da3` 到本候选对照 scripts、scenes 和 project.godot。自 `334b0cb8` 起产品路径只涉及[备用口粮](P3-ration.md)和本次幽灵任务三份脚本。 |

本机证据 `artifacts/p6/P6-01-placement-a137928d/` 通过 `sha256sum -c SHA256SUMS` 校验。主任务日志与 TRX 见 dev.tar.gz。实施者的隔离测试、选格修订、跨版合成档的检查记录分别见 isolation.tar.gz、product-dev.tar.gz、old-save.tar.gz。独立复核材料另列。原始材料不随 Git 推送。新实例按指定版本重建。当前只有 Linux 与模拟触控环境，未跑 Windows 正式包或安卓真机。验证在本机执行，未核对远端 CI。没有冻结或启动 P7。
