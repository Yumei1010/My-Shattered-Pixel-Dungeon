# FAST-002 业务一致性与存读单人复验

2026-12-16 · **Accepted（R1）**。用户指定 Codex 单人验收，原实现、反例、修复与复验均由 Codex 完成，无第二位验收人。dev 基线 66c2de7，前置 [FAST-001](FAST-001.md) 已通过。[原交付](../../execution/submissions/FAST-002.md) 实现至 fc2a9ea，6b40780 仅增交付文档。最终复验 36c5ada。范围限 [D/S 与 A/B](../../work-packages/phases/p2.md#fast-002)。

## A · 串行与调度通过

核对原版 0fbf411d7e785c4cd99e2459d5361e2c534d65f6 的 Actor.java 65–85、179–196、280–291 与 Hero.java 871–888。时间优先、同时间优先级降序，完全同键按项目注册顺序。原版麻痹清动作支付 TICK，休息支付固定时间，无动作时 ready。本包验证单次等待及麻痹消耗，沿用触发回合展示、下次输入处理麻痹的项目差异，不含连续休息和原版完整状态顺序对齐。

复跑 [地牢入口](../../../tests/managed/dungeon/DungeonGameplaySystemTests.cs)和根操作测试。等待、延迟查询、搜索按相对 revision 1、1、2 发布，查询不写入，体内嵌套被拒，订阅者发起的查询不插入当前通知。[调度](../../../tests/managed/simulation/TimelineAndSchedulerTests.cs) TURN-01 至 09 覆盖排序、时间修正、等待、动态移除、表现完成、清队列及零代价保护。预算 1、20 对照 256，零进展保护在 1、3、20 下均于连续第五次触发。SAVE-01 对比默认预算与恢复后预算 1 的逐步快照、模拟时间和随机栈。

## B · 首验 Rework，R1 通过

Hero 清过门标记与 Floor 揭示暗门后分别触发异常，均进入 Faulted，阶段 execute_hero_intent，后续等待被拒，无成功投影。换层候选装配溢出未污染旧局。SAVE-01 至 03 的恢复、分支隔离、版本拒绝、临时档截断和写入中断通过。

SAVE-04 新增 [Save04_RejectsInconsistentInputBoundary](../../../tests/managed/persistence/RunPersistenceTests.cs)。种子 112233，战士进入首层保存，每次只做一处修改。删除一个活怪调度项、禁用该项、当前 Actor 改为怪物、移除当前 Actor、英雄时间改为 1、怪物时间改为 -1。预期全部 ValidationFailed，原实现在六例均返回成功。遗漏活怪会让实体留在地图却不再行动。

Codex 转为修复者，36c5ada 在 RunSaveCodec 双向核对当前层活怪与调度项，要求调度项有效且时间不早于模拟时钟，当前 Actor 必须是时钟位置上的英雄。六例均在接入模型前拒绝。此结论限当前 Schema v6 稳定输入边界。

## 执行记录

Windows、.NET 10、Godot 4.7.2 Mono。本机 artifacts/fast002-review/。未运行远端 CI、物理断电、像素比对或旧格式迁移。

| 命令 | 退出码及结果 | 日志 |
| --- | --- | --- |
| dotnet test My-Shattered-Pixel-Dungeon.sln --no-restore --filter FullyQualifiedName~Save04_RejectsInconsistentInputBoundary | 首验 1，六例失败。修复后 0，六例通过 | initial.log、retest.log |
| dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --filter "FullyQualifiedName~DungeonGameplaySystemTests\|FullyQualifiedName~TimelineAndSchedulerTests\|FullyQualifiedName~RunPersistenceTests\|FullyQualifiedName~RunOperationBoundaryTests\|FullyQualifiedName~RunContractDispatcherTests\|FullyQualifiedName~RunMutationFailureTests" | 0，54 通过 | focused.log |
| dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal | 0，738 通过，零跳过 | all.log |
| Godot --headless --editor --path . --import --quit | 0 | import.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | 三项均 0，均 PASS | dungeon_view_session_smoke.log、desktop_ui_smoke.log、application_cqrs_smoke.log |

三项冒烟均有既有 MicrosoftDiContainer 退出清理警告。无脚本错误。P2-02 与 P2-05 保持 Planned，领取前另核基线与范围。
