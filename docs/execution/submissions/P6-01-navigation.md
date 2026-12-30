# P6-01-B · P5-01 标题、选人、续玩与退出

2026-12-30 北京时间。Dot 主任务在 Linux 隔离导出 `3883b38` 和 `912c2e44894a36f328dcade463c62afb2135cd24`。未改代码或历史结论，详见[原验收](../../acceptance/reports/P5-01.md)和[本次独立复核](../../acceptance/reports/P6-01-navigation.md)。

1. .NET 10.0.100 按 `dotnet test tests/managed -c Debug --filter 'FullyQualifiedName~Persistence|FullyQualifiedName~RunSystem|FullyQualifiedName~DungeonView'` 验证 75/75，退出 0。Godot 4.7.2 .NET 按当时版本独立导入，私有 HOME、XDG、槽位与窗口。只用合成数据。
2. 在旧产品上换入终版 p5_navigation_smoke.gd 和 desktop_ui_smoke.gd 探针。导航脚本与 `c9f30ff` 一致。选人页恢复中双击错误开局，进程 1。两项退出探针均在图形与音乐前提检查失败，不能单凭这两次认定泄漏。实窗退回由复核者另证。
3. 终版执行 `--headless --path . --resolution 960x600 --script res://tests/godot/<入口>_smoke.gd`，各变体使用独立进程，指定续用的用例沿用测试槽。导航与冷启、主流程、多槽、删除、阵亡重开、阵亡返回标题、菜单、标题预览、应用启动、素材共 11 组。Xvfb 独立桌面另跑 `--quit-dungeon`、`--close-dungeon`、`--capture`。14 组进程、业务标记和日志均合格。独立多槽首轮异常保留，未并入上述数字。

复跑以包内 nav.py、commands、各场景 .cmd 与退出码为准。当前 Linux 虚拟桌面仅能验证本端，历史 Steam、Windows 材料不作补签。
