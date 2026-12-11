# FAST-001：地牢视图一致性与交付基线

**状态：Ready；主实现 Gemini neon，独立验收 Codex。** 这是现有实现的维护包，不授权新区域、新内容或重写业务系统。依据已验收 M1-01 身份 / 通知基础和 [基线复核](../acceptance/reports/BASELINE-d815c81-20261211.md)的源码事实；不要求先重做全部 M1 / M3。

## 基线与输入

- 从包含 `d815c81` 和本 Ready 规格的计划分支开工；记录实际 HEAD / status。
- 当前工作树 `C:/Users/0/.codex/worktrees/spd-rapid-plan-20261211/My-Shattered-Pixel-Dungeon`，分支 `codex/rapid-plan-20261211`。不覆盖原主目录未提交的 `project.godot`，不复用已移除的旧 worktree 路径。
- 先读 AGENTS、docs/README、execution/README、development、[快速计划](../execution/rapid-development-plan.md)、[投影契约](../contracts/dungeon-view-session-v1.md)、既有表现 / 共享接口契约。

## 允许修改

- `scripts/ui/spd/DungeonPage*.cs`，必要的本目录内部接收 / 去重辅助类型及对应 `.uid`；不得读取 / 修改 Model 或直接调用业务 System。
- `tests/My-Shattered-Pixel-Dungeon.Tests/presentation/`：纯接收决策测试，不伪造生产逻辑副本。
- `tests/godot/dungeon_view_session_smoke.gd`；必要的 `tools/acceptance/dungeon_view/` C# / Godot 事件注入宿主，仅由验收脚本加载、不接入 autoload / 产品流程，不修改权威业务状态。
- `.github/workflows/ci.yml`：新增桌面和本包负向脚本，保留现有检查和版本；`docs/development.md` 的相应命令。
- `docs/execution/submissions/FAST-001.md`；可新增 `docs/execution/submissions/current-implementation.md` 汇总 d815c81 的旧提交 / 入口 / 自验 / 原版差异。该报告不能自填 Accepted。

禁止修改 Model、System、CQRS 消息 / 注册、玩法规则、保存格式、生成器、素材和依赖版本。发现必须越界时给具体证据和最小建议，先修正规格；不为本包把整个 1800 行页面机械拆成固定文件数。

## 交付与验收场景

| ID | 必须观察的生产行为 |
| --- | --- |
| FV-01 | 同局地牢内容 N→N-1→N：最终保持 N；重复事件不重复应用投影 / 反馈 |
| FV-02 | Run 状态头 N 先到，首次地牢内容 N 后到：仍正常显示；不能因共享版本变量丢首帧 |
| FV-03 | 当前请求 A，快照响应 B：忽略且不清 A；有效 A 正常完成；无 pending 时旧响应不重新生效 |
| FV-04 | 已排队响应后页面退出 / 重入，或新 RunId 激活：旧回调不更新新页、不清新请求、不播放旧反馈；延迟初始化也受会话令牌保护 |
| FV-05 | 旧内容的未消费有效 feedback 只消费一次；查询快照不重放历史；匹配旧版本响应可结束自己的请求 |
| FV-06 | 真实桌面新局 / 等待 / 移动 / 保存 / 挂起 / 续局 / 结束链路保持；新负向脚本在 CI 真正执行，检查退出码、PASS 标记和引擎错误 |

事件注入必须进入真实生产订阅和主线程 deferred 路径；只有辅助类单元测试或源码文本匹配不足以证明 FV-04。注入只使用本次真实运行得到的不可变事件 / 快照副本，不直接修改游戏 Model。记录实际注入顺序与首次差异。

## 必须运行

```powershell
dotnet test My-Shattered-Pixel-Dungeon.sln --verbosity minimal
$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --headless --path . --script res://tests/godot/dungeon_view_session_smoke.gd
& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd
& $godot --headless --path . --script res://tests/godot/smoke_test.gd
```

新脚本成功标记 `DUNGEON VIEW SESSION SMOKE PASS`，失败非零退出，不能用等待超时后继续算成功。CI 同时检查引擎错误。触及节点生命周期，本包必须有实际 Godot 运行证据。

按职责提交中文 conventional commits，报告所有命令 / 退出码、基线、实现提交、FV 覆盖、未做项和越界检查。状态 Submitted 后交 Codex；不启动 FAST-002、不合并 main、不推送或改写历史。
