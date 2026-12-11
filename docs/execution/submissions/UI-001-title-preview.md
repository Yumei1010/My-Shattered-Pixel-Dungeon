# UI-001：标题页隐藏 / 恢复 UI（2026-12-11）

本次按用户在聊天中授权，Codex 暂时直接修正此项 UI；Gemini 默认主实现分工和其他任务范围不变。依据用户提供的原版两张截图及“底部三角隐藏、任意区域点击恢复”的交互描述。

## 交付

- 代码基线 `d815c81`；工作树继承规划提交 `2a5b388`，实现分支 `codex/title-background-preview`。
- `TitlePage` 的无框向下三角放在底部正中，保持原版 16×16 逻辑命中范围。
- 前景 UI 用 0.5 秒线性淡出 / 淡入，标题、火把、菜单、退出按钮、版本号一起隐去；背景节点和音乐继续运行。
- 用 Visible / FadingOut / Hidden / FadingIn 描述页面本地状态；反向过渡先取消旧 Tween，从当前 alpha 接续，退出时终止页面 Tween。
- 在 GUI 分发前消费隐藏 / 过渡期输入，松开鼠标时恢复；恢复手势不会穿透至菜单。保留原先的非重复键盘按键恢复行为，滚轮 / 鼠标移动不触发恢复。
- 不把前景可见性写进 Model，不重建或暂停背景，不引入业务命令。

固定来源为原版 `TitleScene.java` 的 `btnFade`、`fadeResetter`、`updateFade`，版本 / blob 与版权见 [provenance](../../provenance.md)。截图只是本次交互依据，不代表整个标题布局、背景构图已逐项完成对齐。

## 实际验证

执行目录 `C:/Users/0/.codex/worktrees/spd-title-ui/My-Shattered-Pixel-Dungeon`，.NET 10 / Godot 4.7.2 .NET。`$godot` 路径见开发说明。

| 检查 | 实际结果 |
| --- | --- |
| `dotnet build My-Shattered-Pixel-Dungeon.sln --verbosity minimal` | 退出 0，0 警告 / 错误 |
| `dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal` | 退出 0，95 通过、0 失败、0 跳过 |
| Godot `--headless --editor --path . --import --quit` | 退出 0，无引擎错误 |
| `title_background_preview_smoke.gd`，无头模式 | 退出 0，`TITLE BACKGROUND PREVIEW SMOKE PASS`，无引擎错误 |
| 同脚本，实际图形渲染 `--resolution 960x600 -- --capture` | 退出 0，同一 PASS 标记，无引擎错误；三张截图已查看 |
| `desktop_ui_smoke.gd` | 退出 0，`DESKTOP UI SMOKE PASS`，真实保存挂起 / 续局 / 结束回归 |
| `smoke_test.gd` | 退出 0，`SMOKE PASS`，旧 M0 回归 |

专项脚本通过真实 `Viewport.push_input` 输入路径检查：过渡中间态、完全隐去、背景持续移动、长按后松开恢复、设置按钮点击隔离及下一次正常点击、进入 / 退出按钮区域和空白恢复、过渡反向、滚轮不恢复、右键恢复、过渡中离场重入。

图形测试在中间态断言时暂缓动画时钟，避免首次绘制长帧跳过中间态；之后恢复正常时钟。脚本结束前释放测试场景并等待音频线程回收，避免在背景音乐仍播放时直接退出造成资源残留。以上均是验收宿主处理，不改变产品动画时长或音乐播放。

日志 / 汇总在 `artifacts/title-background-preview/`，TRX 在其 `managed/` 子目录，截图为 `visible.png`、`background-only.png`、`restored.png`。复跑命令见 [开发说明](../../development.md)。本报告记录实现与验证，不替代后续完整标题视觉验收或 FAST-001 地牢视图独立验收。
