# P6-01-B 第 4 项 · 楼层创建和战士规格

2026-12-29 · refactor · Dot 主任务集成。按[退回清单](P6-01.md#p6-01-b-退回清单)补核两项，直接前置均为 [P1-01](../../acceptance/reports/P1-01.md)。起点 `11afea3c`，产品 `23cc4da3`，只读原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。原历史单人报告按原版本保留。[分项独立结论](../../acceptance/reports/P6-01-creation-warrior.md)单列。

## P1-03 · V 复现工具

[原交付](P1-03.md)的楼层创建由 `FloorCreation.Run` 管理子随机流，`SewerFloorPlan.Prepare` 生成计划，`GenerateNext` 产生候选层。正式下楼由 DungeonGameplaySystem 装配，DungeonModel 保留已提交楼层和生成状态。[旧报告](../../acceptance/reports/P1-03.md)的扩大样本依赖本地脚本。creation_replay 重建[隔离重放入口](../../../tools/verify/p103_creation.py)，Dot 主任务加固定摘要与报告检查，提交 `86155ef4`。不改产品或在库样本。

- **A**　从指定提交归档，在临时副本替换原探针种子、预期文本与[托管测试](../../../tests/managed/generation/FloorCreationTests.cs)的参数。每个根种子从 1 层连续生成到 5 层。原版 Level.create、RegularLevel.initRooms、SpecialRoom 和 SecretRoom 提供布局前的房型、房池、配额及下一 Long。第五层跳过普通选房。力量药水和升级卷轴按地面、堆与怪物携带汇总。后增 Loot 归一到计划时点。
- **B**　复用原测试的初始化、重试、取消、耗尽、替代区域和下楼装配溢出，核对父随机栈、原层、调度与计数。存读以恢复后状态和续流为准。扩大样本仅覆盖 A，完整生成后物品差分仍归 P3-10。

在仓库根运行，`UP` 指向上述只读原版。使用隔离的 CLOUD_HOME、TMPDIR 和 XDG 数据目录，`OUT` 指向空的测试输出目录。工具输出临时目录路径，原始 JVM 文本、dotnet.log 和 creation.trx 留在该目录。可省略缓存参数，依赖按固定摘要核对。

```bash
bash tools/cloud/dev.sh run python3 -B tools/verify/p103_creation.py "$UP" \
  --revision 11afea3c --cache artifacts/map-probe
```

## P2-01 · R2 规格返工

warrior_independent 在 `11afea3c` 退回 A、B。creation_replay 修订[四条规则](../../research/warrior-sewers.md)，Dot 主任务核对原版分支、重新生成[参考数据](../../../tests/fixtures/shattered/4.0.3/warrior/cases.json)并集成至 `f8aa1745`。保留 [R1](../../acceptance/reports/P2-01.md) 的其他 71 条、全部编号和 N/D 分类。新增 Challenges 来源，55 个文件对象、215 项符号引用。源码推导样本不参与游戏运行。

| 组别 | 原版及改动 |
| --- | --- |
| A-C5、B-C5 | Mob.doAttack、Mob.onAttackComplete 和 Hero.onAttackComplete。区分双方精灵可见性、无精灵注入与英雄目标已清空。单次完成付时一次，由调度防止重复派发。 |
| B-H1 | HeroClass.initHero、initWarrior 和 Challenges.isItemBlocked。关闭水袋快捷，分别核对无挑战及 NO_ARMOR 下的布甲和纹章。 |
| B-M8 | Thief.Fleeing.escaped、Mob.Fleeing 和 RegularLevel.randomRespawnCell。区分是否进入取点、成功移位与连续失败，分开记录携物死亡和逃脱结果。 |

## 开发自测

Linux x86_64、Temurin 17.0.21.1+2、Python 3.12.14、.NET 10.0.100、Godot 4.8 .NET `6b1d9928d`。下表正常入口均退出 0。先在 `11afea3c` 隔离副本运行，R2 和 V 各按对应变更复测。托管和 Godot 结果适用于未变更的产品。单测要求同级 shattered-pixel-dungeon 指向固定原版。

| 范围 | 命令与结果 |
| --- | --- |
| P1-03-A | `python3 -B tests/managed/generation/verify_creation.py "$UP"` 两次创建与布局一致。根 0、20260401 的 10 个创建点 SHA-256 为 `87547488bafdb933582e50893439e3a1bca41c1efafa71853e1ae8e1af71f511`。 |
| P1-03-A 扩展 | 上述 V 命令，64–191 共 128/128 项，双 JVM 各 640 行，ASCII LF SHA-256 为 `6891611432a75ac5c1634eae51c850594b3c1a45713d39e8f1ce307b5df38839`。临时副本中 5 类文本错和 7 类 TRX 或退出码异常全部拒绝，包括两次一致漂移。 |
| 生成参考 | `python3 -B tools/reference/generation/replay.py --source "$UP" --print-hashes --report-json "$OUT/gen.json"` 双 JVM 10 份一致。`python3 -B -m unittest discover -s tools/reference/generation -v` 17/17。 |
| P1-03-A/B、战士与遭遇回归 | 下列定向测试 Release 134/134、Debug 135/135。差额为开发等级测试 H2。另跑 Release 遭遇 123/123。 |
| P2-01-A/B | `python3 -B tools/reference/warrior/check.py --source "$UP"`。R2 在独立副本加 `--generate` 重建，再去掉该开关核对两次，75 条、24 档，SHA-256 为 `a234a5d0576ccb2b151e0f0e310d1aca06baf731112511067e2de606dace6ea8`。`python3 -B -m unittest discover -s tools/reference/warrior -v` 6/6。 |
| 场景和追溯 | `bash tools/cloud/dev.sh smoke` 干净导入及 7 项无头冒烟通过，无引擎错误。含桌面、模拟触控与页面重入。`python3 -B tools/verify/p6_scope.py` 和 `python3 -B -m unittest -v tools.verify.test_p6_scope` 3/3，索引仅追溯原 `334b0cb8`。 |

```bash
filter='FullyQualifiedName~.generation.FloorCreationTests.|FullyQualifiedName~.generation.SewerFloorGeneratorTests.|FullyQualifiedName~.persistence.RunPersistenceTests.|FullyQualifiedName~.DungeonGameplaySystemTests.|FullyQualifiedName~.GooBossAndPersistenceV4Tests.|FullyQualifiedName~SaveAtEachBoundaryAndRevisitKeepsTheSameGenerationHistory|FullyQualifiedName~P103_|FullyQualifiedName~P104_|FullyQualifiedName~.Warrior'
for cfg in Release Debug
do
  bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c "$cfg" --filter "$filter" \
    --logger "trx;LogFileName=$cfg.trx" --results-directory "$OUT"
done
bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release --no-build \
  --filter 'FullyQualifiedName~.SewerEncounterTests.' --logger 'trx;LogFileName=encounters.trx' --results-directory "$OUT"
```

本实例原始日志、检查程序、TRX、清单在 `artifacts/p6/P6-01-creation-warrior/`，进入该目录执行 `sha256sum -c SHA256SUMS`。六份归档的清单 SHA-256 为 `8692c8533fd3ab32c6beb987231428df2c707ee92d2d65dba33be4dd8566eedc`。新实例从提交重建。V 和 R2 可分别按提交回退，回退 R2 时同步恢复规格与数据。未改存档格式、资源或场景，未执行 Windows 正式包、真机、远端 CI 或阶段全量。
