# FAST-001 地牢视图一致性独立验收

2026-12-16 · **Accepted** · Codex 在 dev@a8b8e78 独立复核 Gemini neon 的[交付](../../execution/submissions/FAST-001.md)。依据[任务书](../../work-packages/FAST-001-view-consistency.md)、[投影契约](../../contracts/dungeon-view-session-v1.md)和 [M1-01](M1-01-81083e3.md)。

## 范围

ef05610 包含 d815c81。d10ee4b 实现接收逻辑，53c4183 增加测试和注入宿主，2d448d5 接入 CI，17da376 提交报告。P1 收尾交接仍写 Ready，但上述提交均已进入 dev，17da376 至本次基线的地牢页面、接收器、专项测试、宿主与 CI 无差异。按已交付包验收。变更限任务允许路径及协作交接，无业务层、存档、资源或依赖变更。

DungeonPage 在初始化完成后先注册六类事件再请求快照，deferred 执行时复查节点、在树状态和会话令牌。DungeonViewSessionState 分别判断请求完成、版本推进、反馈消费。查询使用空反馈，旧更新补播时向同层画布传入当前投影。此处依据项目异步投影契约，无原版玩法变更。

## 实测顺序与结果

DungeonViewSessionProbe 通过 SendEvent 投递本次真实局捕获的事件副本。首局两次更新为版本 3、4，回合 1、2，位置 1038、1039。以下编号对应日志中 24 次注入，未发现断言差异。

| 用例 | 输入与观察 |
| --- | --- |
| FV-01 | #01–02 回送 3、4，保持 4。#04–07 依次送 7、6、6、7，保持 7，重复不重绘或重播。 |
| FV-02 | 新页面先收到状态头 4，再收到内容 4，首次投影显示第 2 回合。 |
| FV-03 | #10–15 错请求 B 和空局身份均保留 A。匹配 A 的空快照仅诊断，A2 正常完成，无 pending 的高版本响应与错误 Run 快照请求均被拒绝。托管专项另测 B 后直接返回有效 A。 |
| FV-04 | #16–18 排队后同帧离树重入、释放换页，旧更新和拒绝结果失效。延迟初始化跨重入与销毁，重入后仍为六个订阅。#19–22 旧局版本 104 含后台投递，未改变新局请求、投影或反馈。#23–24 无局拒绝推送。 |
| FV-05 | #03 查询版本 5 携带一条反馈，未重播。#05–06 版本 6 的三条旧反馈按索引只消费一次。#08–09 版本 4 的查询和意图分别结束自身请求，保持版本 7。 |
| FV-06 | 桌面真实新局、等待、搜索、移动、保存挂起、续局核对回合和位置、继续行动、结束回标题通过。CI 的 Bash 循环包含三个脚本，检查超时、管道退出码、成功标记和引擎错误。 |

## 本地复跑

Windows · Godot 4.7.2 stable mono。按[任务书命令](../../work-packages/FAST-001-view-consistency.md#必须运行)顺序执行，日志位于本地 artifacts/fast001/。

| 命令或脚本 | 退出码 | 结果 |
| --- | --- | --- |
| dotnet test My-Shattered-Pixel-Dungeon.sln --verbosity minimal | 0 | 722 通过，0 跳过 |
| Godot --headless --editor --path . --import --quit | 0 | 导入完成 |
| dungeon_view_session_smoke.gd | 0 | DUNGEON VIEW SESSION SMOKE PASS |
| desktop_ui_smoke.gd | 0 | DESKTOP UI SMOKE PASS |
| application_cqrs_smoke.gd | 0 | SMOKE PASS |
| dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --filter FullyQualifiedName~DungeonViewSessionStateTests --verbosity minimal | 0 | 上述套件中 12 项单独复跑通过 |

导入与三份冒烟日志均无 SCRIPT ERROR 或 ERROR。三项退出时均有 MicrosoftDiContainer 的 Cannot clear frozen container 警告。未运行远端 Linux CI、图形像素或音频输出比对。反馈检查到页面消费和画布传参。FAST-002 仍为 Planned，根操作串行、发布顺序与故障恢复留待该包验证。
