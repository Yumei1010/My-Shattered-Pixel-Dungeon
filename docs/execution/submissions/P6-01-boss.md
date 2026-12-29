# P6-01-B 第 4 项 · 第五层生成与存读

2026-12-30 · refactor · [P1-07](../../work-packages/phases/p1.md#p1-07) · [独立报告](../../acceptance/reports/P6-01-boss.md)

## 范围与提交

按[退回清单](P6-01.md#p6-01-b-退回清单)复核[原交付](P1-07.md)和[历史复验](../../acceptance/reports/P1-07.md)。直接前置 [P1-05](../../acceptance/reports/P6-01-paint.md) 已补核。原实现 `9f7cf2c`、`e72b39c`，历史修订 `7f0eb5c`。本轮起点 `63a48f47`，上一产品 `3dc49768`。boss_a、boss_b 分别独立复核 A 和 B。boss_b 退回等面积错行、额外楼梯和楼梯位置漂移。boss_v 实施返层测试与校验修订，Dot 主任务编写损坏档回归、集成和开发验证。

| 提交 | 内容与回退 |
| --- | --- |
| `13fb801250006f848e826e38fb5e7d24ee836b89` | V · [SewerEncounterTests.Goo](../../../tests/managed/dungeon/SewerEncounterTests.Goo.cs) 新增 P107_BossFloorSurvivesReloadUpstairsWithKeyStillOnGround。可单独撤回该测试。 |
| `1d4a28e01f5f6f15f2529937a0134e824a3709d8` | S、V · [RunSaveCodec](../../../scripts/persistence/RunSaveCodec.cs) 与 [GooBossAndPersistenceV4Tests](../../../tests/managed/traps/GooBossAndPersistenceV4Tests.cs)。单独撤回此提交恢复到 `13fb8012` 的产品行为。 |

## 生产路径与判定

- **A · 地图和返层**。原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 SewerBossLevel.seal 和 unseal 改变原入口地形。本项目由 DungeonModel 保存各层。战斗封锁时入口变为水，击杀后复原。当前版本击杀掉落磨损钥匙，用钥匙开出口。
- **A · 战后未取钥匙**。种子 301004，沿用 Arena 夹具布置局部地形、英雄位置及战斗属性。以步进命令击杀粘咕，留钥匙在地，返回四层后保存、销毁并重建。再次下楼应复用读回的第五层。核对地图、变体、楼梯和掉落物身份，死去的粘咕没有重新调度，后续拾取钥匙开门只消耗一次。未注入钥匙或修改槽文件。
- **B · 损坏档**。保留原有的楼梯格类型和数量检查，将特殊入口和普通出口一并计入第五层的楼梯数量。读取存档时复用原有的主线楼层生成重放，核对第五层宽高、入口和出口格号。没有额外生成一层。入口被水淹时依旧能核对原始位置。普通层、分支、存档格式、随机消费和地形生成不变。
- **B · 新反例**。种子 0 的 32×34 改为 64×17，或单独把空格 156 改为 EntranceSp、Exit，或把锁住的出口从 869 移到 156 并同步格号。另把封层入口改为其他水格。五次均应在激活前返回 ValidationFailed。空格 156 改为草地应允许。

## 开发验证

Linux x86_64、.NET 10.0.100、Godot 4.8.stable.mono.official.6b1d9928d。用 `git archive` 私有副本、隔离 CLI、XDG、临时目录和合成存档。两套全量托管验证逐文件匹配修订提交的 4,428 份归档文件。Godot 导入后，仅 153 个 .import 文件各增加三项压缩与 mipmap 默认值，未提交。以下命令除标明的失败均退出 0。

| 核查 | 运行与结果 |
| --- | --- |
| 开发回归 | `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release`。原产品叠放新增损坏档检查，GooBossAndPersistenceV4Tests 3 项中 2 项失败，五次实际均为 None，退出 1。修订版筛选 GooBossAndPersistenceV4Tests、SewerEncounterTests、SewerBossLevelTests、SewerFloorGeneratorTests、RunPersistenceTests、P403_WarriorExit、FAST003_DesktopRoute，189/189。 |
| 实施者自测 | 返层测试相关 59/59，校验修订相关 77/77。另由修订前的程序集生成战前、封层、战后三槽，新进程读取成功。 |
| 托管全量 | `dotnet test tests/managed -m:1 -c Release --no-build --no-restore` 3,283/3,283。另一副本 `dotnet test tests/managed -m:1 -c Debug` 3,825/3,825。两组均无跳过。TRX 逐名核对，189 项定向用例均在全量中，Debug 包含 Release 的所有用例。 |
| Godot | 初审与修订版各执行 `bash tools/cloud/dev.sh smoke`，构建、导入与 7 项无头冒烟通过。各以 `bash tools/cloud/dev.sh run "$GODOT" --headless --path . --resolution 960x600 --max-fps 120 --audio-driver Dummy --quit-after 60000 --script res://tests/godot/desktop_ui_smoke.gd -- --sewer-goo` 跑 364 步。第 274 步蓄力保存，读回并完成第 364 步，核对封层、首领条与出口。每步输入、层数、回合、英雄格和饥饿值均相同。两轮日志无引擎错误或泄漏提示。 |
| 范围审计 | `python3 -B tools/verify/p6_scope.py`、`python3 -B -m unittest -v tools.verify.test_p6_scope` 通过。原 39 份记录仍以 `334b0cb8` 追溯。另从 `aff97ff`、`334b0cb8` 和 `3dc49768` 比较 scripts、scenes 和 project.godot。自指定起点累计 5 份产品脚本变动，本次仅 RunSaveCodec。 |

### 跨版本观察

在历史测试副本的原战士新局及战斗夹具增加中间保存和复制步骤，未改产品。用 `SaveActiveRunCommand` 产生战前、刚封层、战后和战后升至四层的四份合成槽。先核对每个原槽和转交副本的字节，再以另一个进程的 `LoadSavedRunCommand` 加载。取样用例为 GooBossAndPersistenceV4Tests，两个来源各 3/3。

- **指定起点** `334b0cb8`。修订前后运行 P107_Transfer 各 4/4。核对第五层地形、变体、楼梯、锁定和胜利标志、粘咕存活与钥匙数量，等待一回合后重存读、再等待一回合。四份状态记录逐字节相同。
- **历史开发版** `7f0eb5c`。转交至 `63a48f47` 的兼容性探索 0/4，退出 1。三个战斗样本在第四层，战前样本在第三层被幽灵任务校验拒绝。保留原失败和[独立对照](../../acceptance/reports/P6-01-boss.md#旧档兼容边界)。没有放宽校验或推断缺失的任务与奖励。早期开发版的迁移缺口保留给后续兼容性审计，未计入跨版成功。

原始证据仅在本机 `artifacts/p6/P6-01-boss-63a48f47/`，用 `sha256sum -c SHA256SUMS` 复核。dev.tar.gz 包含命令、脚本、TRX 和引擎日志，return-dev.tar.gz 和 fix-dev.tar.gz 为实施自测。新实例按指定提交重建，不依赖原始槽。当前为 Linux 无头和模拟触控，未核对 Windows 正式包、真机或远端 CI。P6-01 仍为 **Blocked**，未进入基线冻结或 P7。
