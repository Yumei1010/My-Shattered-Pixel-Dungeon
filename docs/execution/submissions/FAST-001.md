# 任务交付报告：FAST-001（地牢视图一致性与交付基线）

**[独立验收](../../acceptance/reports/FAST-001.md) · Accepted**

**交付时状态：`Submitted`（执行者自验完成，交由 Codex 独立验收；未自填 `Accepted`）。**

## 基线与范围

- **任务 / 规格版本**：`FAST-001` / [FAST-001-view-consistency.md](../../work-packages/FAST-001-view-consistency.md)、[dungeon-view-session-v1.md](../../contracts/dungeon-view-session-v1.md)、[presentation-and-persistence.md](../../contracts/presentation-and-persistence.md)、[shared-api-v1.md](../../contracts/shared-api-v1.md)
- **执行者 / 工具**：Gemini neon（主实现与自测）；独立验收归属 Codex
- **分支 / 代码基线 / 交付提交**：
  - 本地分支：`dev`（未合并 `main`，未推送，未改写历史）
  - 起手基线：`ef05610`（`docs(agents): 明确 Codex 与 Gemini 接力分工、独立验收和当前交接`，包含 `d815c81` 与七阶段规划基线）；工作区原有未跟踪文件 `export_presets.cfg` 保持原样未纳入任何提交
  - 实现与验证提交：
    1. `d10ee4b` `feat(ui): 落实地牢视图会话令牌、分离计版与一次性反馈去重`
    2. `53c4183` `test(presentation): 补充地牢视图接收决策单测与 Godot 负向冒烟宿主`
    3. `2d448d5` `ci(verify): 接入地牢视图一致性负向冒烟并同步开发说明`
    4. 本交付文档与交接状态提交
- **允许路径及依赖验收**：
  - 上游已验收基础：`M1-01`（`81083e3`，单局身份 / 信封 / 串行会话契约），参考基线复核 [BASELINE-d815c81-20261211.md](../../acceptance/reports/BASELINE-d815c81-20261211.md)。
  - 实际改动路径全部落在 `FAST-001` 允许路径及 `AGENTS.md` 交接约定内：
    - `scripts/ui/spd/DungeonViewSessionState.cs` + `.uid`
    - `scripts/ui/spd/DungeonPage.cs`、`DungeonPage.Hud.cs`、`DungeonPage.Items.cs`
    - `tests/managed/presentation/DungeonViewSessionStateTests.cs`
    - `tools/verify/dungeon_view/DungeonViewSessionProbe.cs` + `.uid`
    - `tests/godot/dungeon_view_session_smoke.gd` + `.uid`
    - `.github/workflows/ci.yml`、`docs/development.md`
    - `docs/execution/submissions/FAST-001.md`、`docs/execution/README.md`（按 `AGENTS.md` 更新当前交接与交付记录索引）

## 行为与依据

- **生产入口、状态拥有者和改动原因**：
  - 生产入口：`scenes/ui/spd/dungeon_page.tscn` -> `scripts/ui/spd/DungeonPage.cs`（及其分部 `DungeonPage.Hud.cs`、`DungeonPage.Items.cs`）。
  - 业务权威状态仍完全由 `RunModel` / `DungeonModel` 拥有，本包未读取或修改任何 Model，也未调用任何业务 System 或改动 CQRS 消息定义。
  - 新增纯 C#、Godot-free 视图接收状态机 `DungeonViewSessionState`（`scripts/ui/spd/DungeonViewSessionState.cs`），统一治理 `DungeonPage` 的视图侧接收边界：
    1. **会话令牌与延迟初始化保护**：每次 `_Ready()` / 同实例 `_EnterTree()` 启动会话均递增单调 `SessionToken`；异步等待 `_initializationTaskProvider()`（生产默认 `GameEntryPoint.InitializationTask`）后以及全部 6 个 GFramework 事件回调进入 `Callable.From(...).CallDeferred()` 主线程执行时，同时校验 `IsInstanceValid(this) && IsInsideTree() && _viewSession.IsCurrentActiveSession(sessionToken)`。`_ExitTree()` 时显式注销全部 6 个 `IUnRegister` 句柄、终止入场淡出 Tween、使会话令牌失效并清空全部 pending RequestId / 瞄准 / 自动行走 / 悬停提示与反馈去重表，不在 `_ExitTree()` 内调用 `GetNode`。
    2. **状态头与地牢内容分离计版**：移除共享 `_lastRevision`，分离跟踪 `LastHeaderRevision`（由 `RunSnapshotReadyEvent` / `RunStateChangedEvent` 更新）与 `LastProjectedContentRevision`（仅在实际建立/推进地牢内容投影时更新）。由此状态头先到 revision `N`（或 `N+1`）不会阻塞首次地牢内容 `N`；同一 `RunId` 内内容版本严格递增，同版本不重绘、旧版本不覆盖。
    3. **严格身份与请求相关性**：首次与后续 `RunSnapshotReadyEvent` 仅认当前 `PendingRunSnapshotRequestId`；非游玩生命周期（`NoRun` / `Ended` / `Faulted`）不建立 `ActiveRunId`，防止无活动局接收无请求推送。`DungeonSnapshotReadyEvent` 仅认当前 `PendingEnterDungeonRequestId` 或 `PendingDungeonSnapshotRequestId`；非空快照要求明确非空且匹配的 `RunId`，拒绝以 `null` RunId 绕过隔离；匹配但 `Snapshot == null` 仅结束对应请求并显示诊断提示，不清空现有有效投影、不推进内容版本。`SuspendRunToMenu` 按真实生产语义（重置至 `NoRun` 后回包携带 `RunId = null`）凭匹配 `PendingSuspendRunRequestId` 放行，同时拒绝异局 `RunId` 与不匹配请求；`EndRun` 的 `Accepted` 仍要求明确匹配 `ActiveRunId`。切换至新 `RunId` 时重置所有局级版本与去重状态，防止旧局最大版本阻塞新局。
    4. **一次性反馈事实去重与请求解耦**：`DungeonStateUpdatedEvent` 中匹配 `PendingIntentRequestId` 的结束逻辑与内容版本判断解耦（旧版本匹配响应可结束自身请求且不误清其他 in-flight 请求）；使用会话内四元组 `(RunId, RequestId, StateRevision, FeedbackIndex)` 独立去重。查询快照（`DungeonSnapshotReadyEvent`）传入画布前清空 `Feedback` 且不播放音效，确保永不补播历史动作；旧内容增量更新若含未消费有效 feedback，保持当前最新快照与画布快照不倒退的前提下仅消费一次音效与同层画布特效，重复事件既不重应用也不重播反馈。
- **原版文件 / 符号 / 固定提交**：本包为本项目架构与视图一致性契约（`project-contract`：`docs/contracts/dungeon-view-session-v1.md`、`docs/contracts/presentation-and-persistence.md`），不引入或修改原版玩法算法或素材（原版固定参考提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 素材与本地化校验保持原样通过）。
- **验收 ID 与对应测试或重现步骤**：

| ID | 托管纯接收决策测试（`tests/managed/presentation/DungeonViewSessionStateTests.cs`） | Godot 真实订阅 / 主线程 deferred 负向脚本（`tests/godot/dungeon_view_session_smoke.gd`） |
| --- | --- | --- |
| **FV-01** | `FV01_OutOfOrderAndDuplicateUpdates_KeepHighestRevisionAndNeverReplayFeedback` | Phase 1A（活跃页重放 `#01` `rev=3` 与 `#02` `rev=4`）+ Phase 1B（新会话 `#04` `rev=7` → `#05`/`#06` `rev=6` → `#07` `rev=7`，验证 `LiveContentRevision`/`LiveTurnCount`/`CanvasSnapshotTurnCount`/`SnapshotApplyCount`/`FeedbackItemConsumedCount`） |
| **FV-02** | `FV02_HeaderRevisionN_ArrivingBeforeFirstContentN_StillDisplaysInitialFrame`、`FV02_RunStateChangedAtRevisionN_BeforeMatchingDungeonStateUpdateN_DoesNotBlockUpdate` | Phase 0（真实开局 `EnterDungeon` 中状态头先到后接首次内容 `rev=2`）+ Phase 1B（新 `DungeonPage` 挂载已激活单局：`RunSnapshotReady` 先置 `LiveHeaderRevision=4`，随后首次 `DungeonSnapshotReady` 以 `rev=4` 正常显示首帧） |
| **FV-03** | `FV03_MismatchedRequestId_IsIgnoredWithoutClearingPending_AndNoPendingIgnoresStaleResponses`、`FV03_NullSnapshotMatchingRequest_ClearsOnlyMatchedRequestWithoutWipingProjectionOrAdvancingRevision`、`SaveAndRequestResultEvents_RespectRunIdRequestIdAndSessionIsolation` | Phase 2（`#10` 不匹配 B 忽略且保留 A、`#11` `RunId=null` 非空快照拒绝、`#12` 匹配 A 的 `Snapshot=null` 仅清 A 并提示诊断且保留有效投影与版本、`#13` 有效 A2 正常完成、`#14` 无 pending 重放旧快照忽略、`#15` `RunSnapshotReady` 不匹配 B 忽略且保留挂起请求） |
| **FV-04** | `FV04_SessionExitReentryAndDelayedInitialization_RejectStaleTokenCallbacks`、`FV04_NewRunIdActivation_ResetsMaxRevisionAndIsolatesPreviousRunEvents`、`NonPlayableLifecycle_DoesNotEstablishActiveRunIdOrAcceptUnsolicitedPushes` | Phase 3（FV-04A：`#16`/`#17` 入队后同帧 `remove_child`→`add_child` 验证退出清理与旧令牌拦截；FV-04B：`#18` 入队后 `queue_free`+新页实例；FV-04C：延迟初始化 `TaskCompletionSource` 在退场重入与销毁两条路径下均受令牌保护；FV-04D：结束 Run 1 启动真实 Run 2 后在后台线程注入 `#19`–`#22` 旧局高版本事件，及结束 Run 2 后验证 `#23`/`#24` 非游玩态拒绝无请求推送） |
| **FV-05** | `FV05_StaleResponses_CompleteOwnMatchingRequestsWithoutRegressingOrClearingOtherRequests`、`FV05_MultiItemFeedbackDeduplicationKey_TracksEachIndexOnceAndClearsOnExit` | Phase 0 & 1B（首次查询快照与 `#03` 携带真实 feedback 的查询快照均零补播；`#05` 旧内容未消费真实 feedback 仅消费一次、`#06` 重放不再消费；`#08`/`#09` 匹配旧版本响应分别结束各自 pending 快照/意图请求且不误清另一请求、不回退内容） |
| **FV-06** | `ArchitectureGuard_DungeonViewSessionState_IsGodotFreeAndDoesNotAccessModelsOrSystems` + 全量 694 项托管测试通过 | `desktop_ui_smoke.gd`（含默认、删档 `--delete-test` 与多槽 `--multi-test`）、`application_cqrs_smoke.gd`、`asset_preview_smoke.gd`、`title_background_preview_smoke.gd` 全通过；`.github/workflows/ci.yml` 已接入 `dungeon_view_session_smoke` 并检查退出码、`DUNGEON VIEW SESSION SMOKE PASS` 标记及 `SCRIPT ERROR:|^ERROR:` |

- **实际注入顺序与首次差异说明**：
  - `tests/godot/dungeon_view_session_smoke.gd` 仅使用本次真实运行（seed `20260401` / `20260402`）经 `DungeonViewSessionProbe` 捕获的不可变事件/快照副本，通过 `GameEntryPoint.Architecture.Context.SendEvent(...)` 注入真实订阅链路与主线程 deferred 队列（含后台线程 `Task.Run` 投递），完整 24 步注入序号记录见 `artifacts/fast-001/dungeon_view_session_smoke.log`。
  - 开发自测中通过真实运行暴露并修正了两处真实边界：
    1. 首次运行 `dungeon_view_session_smoke.gd` 在 `#22` 后的非游玩态检查发现 `RunSnapshotReadyEvent` 返回 `RunLifecycle.Ended` 时旧实现仍写入了 `ActiveRunId`，已在 `d10ee4b` 修正为仅 `Starting`/`Active` 建立 `ActiveRunId` 并补充托管单测。
    2. 首次运行 `desktop_ui_smoke.gd` 在保存挂起阶段捕获到 `RunSessionSystem.SuspendRunToMenuAsync` 重置 `RunModel` 至 `NoRun` 后发出的 `Accepted` 结果携带 `RunId=null`，已在 `d10ee4b` 按真实生产语义对 `PendingSuspendRunRequestId` 凭匹配 `RequestId` 放行并保持对异局 `RunId` 与 `EndRun(RunId=null)` 的拒绝，随后全部回归通过（零差异）。
- **素材接入阶段、与原版差异及剩余工作**：
  - 本包不涉及素材改动或玩法规则扩展。
  - `docs/contracts/dungeon-view-session-v1.md` 明确本包仅约束视图接收边界，不替代服务端通知排序与根操作串行边界；`FAST-002`（业务一致性）继续保持 `Planned`，待 Codex 完成本包独立验收后再由维护者激活。
- **超出允许范围的变更及原因**：
  - 未触碰 Model、System、CQRS 消息/注册、`SpdDungeonCanvas.cs`、`project.godot`、玩法规则、存档格式、生成器、素材及依赖版本。
  - 额外仅更新 `docs/execution/README.md`（按 `AGENTS.md` 要求在交接时更新当前交接节与交付记录索引）。

## 验证

所有命令均在本地 `dev` 分支（.NET SDK `10.0.400`、Godot `4.7.2.stable.mono.official.ed1daf0bf`、Windows PowerShell）执行；日志保存在被 Git 忽略的 `artifacts/fast-001/` 目录。

| 命令 | 环境 | 退出码 | 报告位置 / 关键输出 | 验收 ID |
| --- | --- | ---: | --- | --- |
| `dotnet test My-Shattered-Pixel-Dungeon.sln --verbosity minimal` | .NET `10.0.400` | `0` | `artifacts/fast-001/dotnet-test.log`（694 通过 / 0 失败 / 0 跳过，含 12 项新增 `DungeonViewSessionStateTests`） | FV-01..FV-06 / 托管回归 |
| `dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj --verbosity minimal` | .NET `10.0.400` | `0` | `artifacts/fast-001/random-kernel-build.log`（0 警告 / 0 错误） | CI 回归 |
| `& $godot --headless --editor --path . --import --quit` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/godot-import.log`（`errors=0`） | 资源与 UID 导入 |
| `& $godot --headless --path . --script res://tests/godot/dungeon_view_session_smoke.gd` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/dungeon_view_session_smoke.log`（`DUNGEON VIEW SESSION SMOKE PASS`，24 条真实注入记录，`errors=0`） | FV-01..FV-05 |
| `& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/desktop_ui_smoke.log`（`DESKTOP UI SMOKE PASS`，`errors=0`） | FV-06 |
| `& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd -- --delete-test` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/desktop_ui_smoke_delete.log`（`SAVE DELETION SMOKE PASS`，`errors=0`） | FV-06 扩展回归 |
| `& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd -- --multi-test` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/desktop_ui_smoke_multi.log`（`MULTI SLOT SMOKE PASS`，`errors=0`） | FV-06 扩展回归 |
| `& $godot --headless --path . --script res://tests/godot/application_cqrs_smoke.gd` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/application_cqrs_smoke.log`（`SMOKE PASS`，`errors=0`） | FV-06 / M0 回归 |
| `& $godot --headless --path . --script res://tests/godot/asset_preview_smoke.gd` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/asset_preview_smoke.log`（`ASSET PREVIEW SMOKE PASS`，`errors=0`） | CI 回归 |
| `& $godot --headless --path . --script res://tests/godot/title_background_preview_smoke.gd` | Godot `4.7.2 .NET` | `0` | `artifacts/fast-001/title_background_preview_smoke.log`（`TITLE BACKGROUND PREVIEW SMOKE PASS`，`errors=0`） | CI 回归 |
| `pwsh -NoProfile -File ./tools/assets/verify_shattered_assets.ps1` | PowerShell 7 | `0` | `Result: PASS`（589 文件，80,135,724 字节，源提交 `0fbf411d...`） | CI 回归 |
| `python tools/localization/convert_messages.py --check` | Python 3 | `0` | `Localization CHECK PASS`（27 表，4996 键） | CI 回归 |

- **未运行项及原因**：
  - 未触发远端 GitHub Actions CI（按任务要求不推送远端分支，待验收或用户授权推送后在远端执行）。
  - 未执行图形渲染器截图对比或原版 JVM 数值样本重放（本包不改动渲染布局、像素素材或玩法数值规则）。

## 独立验收

待 Codex 在指定提交（`2d448d5` 及本交付提交）独立复跑与复核后填写结论（`Accepted` / `Rework` / `Blocked`）及后续依赖。
