# FAST-002 业务一致性与存读

2026-12-16 · **Submitted** · Codex 接续实现及自测，待 Gemini neon 独立验收。

## 基线与范围

dev@66c2de7，直接前置 [FAST-001](../../acceptance/reports/FAST-001.md) Accepted。按 [P2 任务书](../../work-packages/phases/p2.md#fast-002) 核对 D/S 和[矩阵](../../acceptance/matrix.md)后在 bef663b 领取。改动限调度与模拟模型、单局及地牢系统、持久化、相关托管测试和交付文档。未改资源、场景或存档版本。

| 提交 | 生产入口与设计 |
| --- | --- |
| 12b34d6 | SimulationScheduler.Pump 把连续无进展次数保存在 SimulationModel，预算耗尽时续接，输入等待时清零。稳定存档无需保存切片。 |
| 5d676e4 | RunSessionSystem 在同一租约内捕获、提交、发送通用结果及业务投影。DungeonGameplaySystem 让出 CPU 时保留租约，回到英雄输入边界后结算状态和饥饿。原地规则异常按可能部分写入封锁，换层候选装配成功后才标记提交。 |
| fc2a9ea | RunPersistenceSystem 在恢复根操作内装配并激活，取消中间 Starting 通知。AtomicFileRunSaveStore 对临时档回读比对并用 RunSaveCodec 校验，通过后才替换主档。代价是保存时额外读取和构建一次候选。 |

依据 [S04 Actor.process、S05 Hero.act](../../research/source-map.md)（4.0.3，0fbf411d7e785c4cd99e2459d5361e2c534d65f6）、[共享接口](../../contracts/shared-api-v1.md)、[模拟](../../contracts/simulation-and-world.md)和[持久化](../../contracts/presentation-and-persistence.md)。稳定注册顺序、请求版本、故障封锁和 JSON 格式均为本项目约定。

## FAST-002-A

- DungeonGameplaySystemTests 并发排队等待、查询、搜索。相对版本依次为 1、1、2，回合为 1、1、2。逐条核对请求结果与投影。体内嵌套查询被拒绝，投影回调发起的查询在回调结束后执行。
- TimelineAndSchedulerTests 覆盖 TURN-01 至 03 的时间、优先级、注册顺序与小数公式。TURN-04 至 09 用预算 1、20 验证输入、表现、增删、fixTime、清队列及与 256 的轨迹对照。零时间保护另测 1、3、20。RunContractDispatcherTests CT-01/02 补身份与重复完成。
- 生产入口以预算 1、256 检查单次等待与麻痹。新触发麻痹先展示，下一次输入转为强制等待直到解除。未新增持续休息模式。SAVE-01 用默认预算记录，重建架构后以预算 1 逐步比快照、时钟和随机栈。

## FAST-002-B

- SearchFaultAfterFirstWriteBlocksFurtherInput 用非法坐标在清除过门标记后抛错，或用空陷阱在揭示暗门后抛错。两例均记录 execute_hero_intent，返回 PartialFailure，无成功投影，下一次等待遭 RunFaulted 拒绝。原地规则内部未知异常保守封锁，即使无法证明具体写入。换层分配溢出继续保持旧局 Active。
- RunPersistenceTests 覆盖 SAVE-01 至 04。恢复只发布一次 Active，分支与楼层隔离。拒绝版本缺失、版本不支持、坏引用、重复注册序号与空集合元素。临时写入抛错、静默截断及无效候选均不覆盖主档。Schema v6 沿用现行规则，未迁移旧版本。

## 验证

Windows · .NET 10 · Godot 4.7.2 Mono。日志目录为本机 artifacts/fast002/。

| 命令 | 退出码 | 证据 | 范围 |
| --- | --- | --- | --- |
| dotnet build My-Shattered-Pixel-Dungeon.sln --no-restore | 0 | 控制台，零警告零错误 | A/B |
| dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal | 0 | all.log，732 通过，零跳过 | A/B |
| Godot --headless --editor --path . --import --quit | 0 | import.log | A/B |
| Godot --headless --path . --script res://tests/godot/dungeon_view_session_smoke.gd | 0 | dungeon_view_session_smoke.log，PASS | A |
| 同上替换脚本为 desktop_ui_smoke.gd | 0 | desktop_ui_smoke.log，保存、挂起、续玩通过 | A/B |
| 同上替换脚本为 application_cqrs_smoke.gd | 0 | application_cqrs_smoke.log，PASS | A |

中途回归发现空地形数组误报 CorruptedFormat、风暴藤麻痹当次耗尽。已恢复 ValidationFailed 分类和触发回合展示，全量复跑通过。三项冒烟退出均有既有 MicrosoftDiContainer 清理警告。未实测物理断电、远端 CI 或图形像素对照。后续由用户指定 Codex [单人复验并完成 R1](../../acceptance/reports/FAST-002.md)。
