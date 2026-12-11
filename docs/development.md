# 开发说明

## 环境

Godot **4.7.2 .NET**、.NET 10 SDK、GFramework 0.7.1。标准版 Godot 不运行 C#。`global.json` 允许已安装的 .NET 10 功能带；引擎与包版本固定在项目文件中。

当前验证目标为桌面；移动端输入、平台工作负载及导出配置留待对应阶段。没有复制 Bladesmith 的本机裁剪导出模板或私有路径。

## 构建与运行

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal

$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --path .
```

也可从 Godot 项目管理器导入根目录 `project.godot`，构建 C# 后运行。主场景与自动加载使用 `res://` 路径，首次克隆不依赖旧 `.godot` UID 缓存。

## 验证范围

托管测试在 Core 架构中装配生产 `ApplicationModule`，通过真实 dispatcher 验证：请求与回复关联、独立快照、只读查询不广播、无效请求不伪报成功。它们不验证 Godot 原生线程和节点。

Godot 冒烟测试加载生产场景和自动加载入口：

```powershell
& $godot --headless --path . --script res://tests/godot/smoke_test.gd
```

验证首次快照、实际按钮回调、事件投递后主线程更新、页面退出并重新打开、实际退出按钮。成功输出 `SMOKE PASS`，失败以非零退出；CI 同时检查成功标记和引擎错误日志。导入、构建或仅运行几帧不能替代该验证。

### 开发素材验收台（A-002）

独立运行开发预览场景（消费 A-001 目录与三份 `SpriteFrames`，不改动主场景与 M0 玩法边界）：

```powershell
& $godot --path . res://scenes/ui/dev/asset_preview/asset_preview_page.tscn
```

无头驱动真实按钮验证角色/动画切换、整数缩放、暂停单帧、完整图集边界、音频播停与播放中退出重入：

```powershell
& $godot --headless --path . --script res://tests/godot/asset_preview_smoke.gd
```

成功输出 `ASSET PREVIEW SMOKE PASS`，失败以非零退出。如需在桌面渲染模式下重拍三个角色/tier 与完整图集截图到 `artifacts/a-002/`（需图形渲染器，不可使用 `--headless`）：

```powershell
& $godot --path . --resolution 960x600 --script res://tests/godot/asset_preview_capture.gd -- --output-dir artifacts/a-002
```

### 标题页背景欣赏交互

以下脚本通过真实鼠标输入验证淡隐 / 恢复、背景继续滚动、恢复点击隔离、快速反向过渡和过渡中退出重入：

```powershell
& $godot --headless --path . --script res://tests/godot/title_background_preview_smoke.gd
```

成功标记 `TITLE BACKGROUND PREVIEW SMOKE PASS`。需要实际渲染截图时使用：

```powershell
& $godot --path . --resolution 960x600 --script res://tests/godot/title_background_preview_smoke.gd -- --capture
```

截图位于 `artifacts/title-background-preview/visible.png`、`background-only.png`、`restored.png`。该脚本隔离测试存档；不替代完整标题布局或地牢内容的验收。

标题页视觉依据见 [专题](research/title-page-visuals.md)。对照用户原版截图的客户端尺寸捕获时，可将上方 `--resolution` 改为 `1920x1017`；脚本也实际切换多个窗口尺寸，验证居中、铺满和离开标题页后恢复原视口缩放。图形测试会暂时移动鼠标进行输入验证并在结束时恢复。

## 运行日志与生成文件

每次启动写入 `user://logs/<UTC时间>_<随机标识>.jsonl`，启动控制台打印实际路径。日志保留命令调度、完成或异常；当前不自动清理会话文件，也不是存档或回放数据。

`.godot/`、`bin/`、`obj/`、`artifacts/` 和本地代理配置不入库。脚本 `.uid`、字体 `.import` 与许可证跟随源文件提交。

当前 CI 构建、运行托管测试，并用官方 4.7.2 .NET 引擎执行导入和旧 M0 场景冒烟；新桌面主链路和视图负向检查纳入 CI 是 FAST-001 的待实施项。当前无发布包、自动版本标签或自动发布流程；达到可玩里程碑后再建立发布规则。

## 当前桌面链路与基线复核

产品入口是 `scenes/ui/spd/title_page.tscn`。2026-12-11 在 d815c81 干净检出实测 95 项托管测试与三套 Godot 冒烟通过，范围及局限见[基线报告](acceptance/reports/BASELINE-d815c81-20261211.md)。下列桌面脚本覆盖真实保存挂起 / 续局，不代表五层或全部内容验收：

```powershell
& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd
dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj
```

桌面成功标记 `DESKTOP UI SMOKE PASS`。FAST-001 的 `dungeon_view_session_smoke.gd` 尚未实现，此时不能声称已运行其负向场景。
