# P6-01-B · P4-02 幽灵任务与房间交互

2026-12-30，北京时间，Dot 主任务。以[原单人报告](../../acceptance/reports/P4-02.md)的提交和筛选器重放，不改历史产品。由[独立复核者](../../acceptance/reports/P6-01-interaction.md)另验源码、程序集与实际结果。

- `4dafe3c` 及 `fa41d15` 从 Git 分别导出，Linux、.NET 10.0.100，独立存档和临时目录。Release 前者 3 败、1 项对照通过，后者 3 败，进程均为 1。复现分身错误地对任务怪生效、海妖之歌日志与实际魅惑不符、待领奖装备被篡改仍可加载，以及财富之戒三类任务小首领只计一次。
- `a54dbc8` 的 Release 使用 `dotnet test tests/managed -c Release --no-restore -m:1`，按 FullyQualifiedName 含 P402、RingLifecycleTests、ArmorCurseTests 或 ScrollTests 筛选，176/176 通过。Debug 扩展 Sewer、ArmorCurse、RingLifecycle、Scroll、Wand、WeaponModifier、RunSave、RunPersistence、Combat、DungeonGameplay 和 Quest。
- 4.7.2 Mono，独立无头导入、Dummy 音频。application_cqrs、desktop_ui 的 encounter、return、ghost，以及 Xvfb OpenGL 兼容 60 帧上限 ghost 均通过。两次幽灵各 98 行，终点二层 428 格，见 GHOST PREVIEW PASS。dungeon_view_session 首次打印通过、退出 0 但有两条无效句柄错误，外层退出 1。同参数两次重放均干净，保留首轮失败。
- 扩展 Debug 实跑 1,215/1,215，退出 0。TRX 逐项核验无跳过，原件 `547c6b0a5884d7b860d44f8c48196ddbeecbbcf4da9d7b8a1365aa74d238419d`，已校验压缩副本。
