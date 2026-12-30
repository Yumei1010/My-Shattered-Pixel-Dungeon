# P6-01-B · P4-01 战斗、搜索和返层

2026-12-30，北京时间。Dot 主任务依[历史验收](../../acceptance/reports/P4-01.md)在隔离 Git 导出重放，未改产品和历史报告。旧单人结论仍属于原作者。[独立复核](../../acceptance/reports/P6-01-encounter.md)单列。

## 命令与结果

- Linux x86_64、.NET 10.0.100、Godot 4.7.2 Mono。每版独立还原后 `dotnet test tests/managed --no-restore -m:1 -c Release --filter …`。`d1ea591` 的 FullyQualifiedName~P401_R1 失败 3/4，`aabb38c` 的 FullyQualifiedName~RunPersistenceTests.P401 失败 1/2，均退出 1。逐项核失败和绿对照。
- `50641c6` 使用原报告专项，Release 86/86，Debug 调整为含单局边界的专项 115/115，均退出 0，无跳过。保留 commands、程序集摘要、四份 TRX。未重跑历史全量。
- 使用同版资源、Debug 产物，在单独项目无头导入。`application_cqrs_smoke` 和 `desktop_ui_smoke` 的 `--sewer-encounter`、`--sewer-return` 均通过。在 Xvfb、OpenGL 兼容、Dummy 音频下，60 帧上限另跑默认和上述两条，30 帧上限再跑两条。5 次均通过，无引擎错误。真实显卡和声音不在本次范围。
- `dungeon_view_session_smoke` 无头三次打印通过并返回 0，另有 5、2、5 次 Handle is not initialized。外层三次判为失败，退出 1。首轮及末轮能追溯到 FV-04 的页面实例化，第 2 轮仅有托管和终结栈。另用 `98cef674` 的 4.8 工程两次通过，无同类异常，不能覆盖旧记录。
