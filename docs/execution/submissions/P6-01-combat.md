# P6-01-B 第 4 项 · P2-02 行动、战斗与状态结算

2026-12-30 · refactor · [P2-02 工作范围 D](../../work-packages/phases/p2.md#p2-02) · [独立复核](../../acceptance/reports/P6-01-combat.md)

## 基线与分工

从 `6103c8c7292929a914a81b2c1862f8102b6780ae` 接手，产品为 `3ca4097a`。核对[历史交付](P2-02.md)、[单人 R1](../../acceptance/reports/P2-02.md)、[前置 FAST-002](../../acceptance/reports/P6-01-fast002.md) 和 [P2-01](../../acceptance/reports/P6-01-creation-warrior.md)。按[退回清单](P6-01.md#p6-01-b-退回清单)补独立复核。p202_a 退回隐身攻击，p202_b 退回失效攻击者。p202_v 编写双攻击用例和两项产品修订。Dot 主任务补充十个参数用例，负责集成及自测。

| 交付提交 | 变更与回退点 |
| --- | --- |
| `8d5ac4973581177b81183054ce9c59c6221012de` | 仅在 [DungeonGameplaySystemTests](../../../tests/managed/dungeon/DungeonGameplaySystemTests.cs) 补英雄出手后紧接反击的迟到回调测试。可独立撤回。 |
| `8a71c9d359edf69f276be6f3c8f68665efdcbbce` | [DungeonGameplaySystem](../../../scripts/system/dungeon/DungeonGameplaySystem.cs) 和十个回归用例。回退这一提交即可恢复接手时的产品行为，保留双攻击用例。 |

## A · 命中与表现等待

对照原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 Mob.doAttack、onAttackComplete、Char.hit 和 canSurpriseAttack，以及[战士规格](../../research/warrior-sewers.md) A-C5。通过 SubmitHeroIntentAsync 让战士等待，相邻鼠在 0.5 刻进攻。修复前鼠隐身且英雄可见时跳过表现，随机流 11 还会按普通命中掷骰而落空。

RunMobTurn 现在只要攻击双方有一方可见就经过已有 AttackGate。有适配器时等待匹配的完成信号，无适配器时自动完成。ResolveMobAttack 传入隐身与突袭标志，令普通隐身怪跳过精度抽样，仍以无限闪避优先。保留原始精度供磐岩减伤读取。可见攻击和隐身攻击均由业务层结算，动画只解除等待。涉及 [COMBAT-01 至 03 与 TURN](../../acceptance/matrix.md)。

## B · 完成信号与实体有效性

依据[模拟契约](../../contracts/simulation-and-world.md)和 TURN-06。英雄突袭与怪物反击分别持有自己的 ActionId。首击重复完成或把首击编号交给反击都不能提前释放第二次等待。有效回调各结算一次，总计一次回合和一次状态更新。

在真实攻击等待点用托管适配器模拟怪物失效。原本仍有生命的离场鼠可能扣掉英雄 5 HP，消耗随机数，甚至把替换者的冷却覆盖为 1.5。现将出队时的注册序号传给 RunMobTurn。在命中前和写回行动时间前分别检查存活、当前楼层、对象身份、调度激活状态及注册序号。覆盖移除、单独移出调度、停用、同 ID 替换、原对象重注册。失效的攻击不命中、不发命中或落空反馈、不抽数、不改调度，英雄等待仍正常支付一刻。此为受控注入，未观察到玩家在真实设备上自行触发离场。

## 开发自测

Linux x86_64、.NET SDK 10.0.100、Godot 4.8 stable .NET 6b1d9928d。每套构建使用独立 git archive、CLOUD_HOME、TMPDIR 和合成存档。托管命令为 `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release`，筛选使用 `--filter`，类别按 FullyQualifiedName 包含匹配并用竖线连接。Debug 全量相应切换配置。各项互有重叠，计数不累加。

| 范围 | 执行记录 |
| --- | --- |
| 双攻击 | p202_v 在接手版本复跑已有回调测试 6/6，增加用例后四类 66/66，单选 1/1。 |
| 退回重现 | p202_v 首次只筛到 B，2/4 通过。更正筛选后 A、B 合计 4/8 通过。主任务用旧产品跑草稿 1/9 通过，再用最终十例 1/10 通过。以上四次均按反例预期退出 1。 |
| 修订版 | p202_v 专项 104/104，补充含磐岩减伤的检查 20/20。主任务在独立副本跑[复核记录](../../acceptance/reports/P6-01-combat.md)中的四类加 SewerEncounterTests、RunPersistenceTests 共 220/220。产品和用例均与交付提交逐字节相同。 |
| 托管全量 | Release 3,297/3,297，Debug 3,839/3,839。两份 TRX 与上批逐名核对，均新增 11 项，无遗漏、无跳过。各副本 4,432 份跟踪文件与交付提交一致。 |
| 桌面与模拟触控 | 接手版与修订版分别执行 `bash tools/cloud/dev.sh smoke`，均完成导入和七项冒烟。含 Android 模拟触控。导入仅使 153 份 .import 增加引擎默认参数，未带回主仓。 |
| 存读续流 | 修订版 headless 执行 desktop_ui_smoke.gd 的 `--sewer-goo --export-charge`。第 274 行保存蓄力并续玩，364 行到达出口。全部 P4-03 row 行与 [FAST-002](P6-01-fast002.md) 上批 dev.tar.gz 的 logs/goo.log 相同，逐行以 LF 结束，SHA-256 为 `7cc75de89bfcffb5d7fae654e2a0168c12823b6ba9d32df75e814bcf15bbdec8`。 |
| 战斗表现 | p502_canvas_smoke.gd 通过。按顺序运行 p502_room.py、p503_items.py、p504_room.py。修订版 p504_feedback_smoke.gd 跑默认、near、early-menu、menu、save、skip、skip-pad、exit，p504_audio_smoke.gd 跑默认、dart、muted、zero。合计 12/12。接手版和修订版 near 受击白像素均 146。 |
| 突袭和猛击 | p507_combat_smoke.gd 的 `--surprise` 接手版及修订版黄色像素分别 94、107，均达到 40 的门槛且消退后为 0。只判定显示及消退时机。修订版 `--slam` 读蓄力档，预警从 6 格扩大至 13 格，13 格猛击位置匹配并清理。检查七张 960×600 PNG。 |
| 快捷栏 | `python3 -B tests/godot/p508.py --godot "$GODOT" --case liquid-metal --case cancel --case holster` 通过，含两次重启共 5 个成功标记。改用 `--audit` 指向本次记录复核 5/5。 |
| 范围索引 | `python3 -B tools/verify/p6_scope.py` 和 `python3 -B -m unittest -v tools.verify.test_p6_scope` 通过，39 份历史记录仍按 `334b0cb8` 索引。比较 scripts、scenes、project.godot，自 `aff97ff` 变化 183 份文件，自指定起点变化 7 份脚本。本批只改一份产品脚本，未改资产、场景、接口或存档格式。 |

除列明的预期失败外，以上测试均退出 0。图形回放使用 Xvfb、GL Compatibility 和 Dummy 音频，核对成功标志和引擎日志。图形驱动提示不支持切换垂直同步，未检出引擎错误或退出泄漏。未测实际扬声器、Android 真机、Windows 正式包或 Steam，未采集性能基线。

本机证据在 `artifacts/p6/P6-01-combat-6103c8c7/`，可执行 `sha256sum -c SHA256SUMS`。清单的 SHA-256 为 `a90a0520c2725e50c7c30d4afa08ccddb01a9e1814c86abf74e12fe7ae70ed98`。test-dev、fix-dev 为 p202_v 自测，dev 包含命令、TRX、日志、对比脚本及战斗截图。四份独立归档详见复核报告。没有提交原始存档、构建物或临时证据。P6-01 维持 **Blocked**。
