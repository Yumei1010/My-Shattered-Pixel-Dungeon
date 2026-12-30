# P6-01-B · P4-03 第五层战斗与出口

2026-12-30 北京时间，Dot 主任务。按[原单人验收](../../acceptance/reports/P4-03.md)提取历史源码及场景，未修改产品。Linux、.NET 10.0.100、Godot 4.7.2 Mono。参见[独立重放](../../acceptance/reports/P6-01-goo.md)。

1. 分别从 `9dd38d88` 和 `f611894` 独立导出，在临时目录还原。`dotnet test tests/managed --no-restore -m:1 -c Debug --filter FullyQualifiedName~P403_R1` 重现原七条失败，退出 1。初始战斗计时、盐晶下限、普通层和钥匙存读规则分别核对。
2. 修订版 Debug 按 FullyQualifiedName 含 P403、GooBoss、P306_Salt 或 A_AllMappedItemsRoundTrip，30/30。含 21 个 P403 样本、3 个 GooBoss、1 个盐晶和 5 层逐物存读。Release 不含最后一组，25/25，均退出 0。两份 TRX 逐项校验。Debug 原件以 gzip 留存，解压逐字节比对。
3. 同版项目独立导入，分别运行 application_cqrs、dungeon_view_session，以及 desktop_ui 的 encounter、return、ghost、goo，6 项无头全过。Goo 再用独立 Xvfb、OpenGL 兼容、Dummy 音频、60 帧上限复跑。两组各 413 行，均出现蓄力存档与出口标记。末两步为 408 回合 1062 格、409 回合 1020 格。各进程退出 0，未见引擎错误，保留容器冻结和 V-Sync 警告。未用当前版 364 步输入替换这组历史样本。
