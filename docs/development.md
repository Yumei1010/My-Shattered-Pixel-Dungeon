# 开发说明

## 环境与运行

Godot **4.7.2 .NET**、.NET 10 SDK、GFramework 0.7.1；版本由工程文件和 `global.json` 固定。当前目标为桌面键鼠。

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal

$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --path .
```

也可用 Godot .NET 编辑器打开根目录 `project.godot`。产品入口为 `scenes/ui/spd/title_page.tscn`。

## 测试

| 目录 | 内容 |
| --- | --- |
| `tests/managed/` | xUnit 测试，复用生产 ApplicationModule 与 dispatcher |
| `tests/godot/` | 真实场景、按钮、事件、页面进退与主线程显示 |
| `tests/fixtures/` | 固定参考数据；原版样本在 `shattered/4.0.3/` |
| `tests/random_kernel_compile/` | 随机内核脱离 Godot / GFramework 的编译检查 |

两个纯 .NET 目录通过 `.gdignore` 排除 Godot 导入。

```powershell
dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj
& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd
```

其他场景测试使用同一命令替换脚本路径：

| 脚本 | 检查内容 | 成功标记 |
| --- | --- | --- |
| `tests/godot/desktop_ui_smoke.gd` | 标题、选英雄、地牢行动、保存挂起、续局与结束 | `DESKTOP UI SMOKE PASS` |
| `tests/godot/application_cqrs_smoke.gd` | 基础 CQRS、请求关联、页面重入和退出 | `SMOKE PASS` |
| `tests/godot/asset_preview_smoke.gd` | 角色动画、图集、整数缩放、音频与页面重入 | `ASSET PREVIEW SMOKE PASS` |
| `tests/godot/title_background_preview_smoke.gd` | 标题淡隐、恢复点击隔离、缩放与退出重入 | `TITLE BACKGROUND PREVIEW SMOKE PASS` |
| `tools/assets/verify_shattered_slice.gd` | 原图、音频和 SpriteFrames 帧序列 | `SLICE PASS` |

CI 在 main / dev 的推送与拉取请求中运行素材哈希、托管测试、随机内核编译、Godot 导入和四套场景冒烟。每项检查进程退出码、成功标记及引擎错误。FAST-001 的地牢投影负向脚本仍待实现。

## 素材预览与截图

```powershell
& $godot --path . res://scenes/ui/dev/asset_preview/asset_preview_page.tscn
& $godot --path . --resolution 960x600 --script res://tools/capture/asset_preview_capture.gd -- --output-dir artifacts/a-002
& $godot --path . --resolution 960x600 --script res://tools/capture/desktop_ui_capture.gd
& $godot --path . --resolution 960x600 --script res://tests/godot/title_background_preview_smoke.gd -- --capture
```

截图需要图形渲染器。标题对照可使用 `1920x1017`；依据见[标题视觉专题](research/title-page-visuals.md)。图形交互测试会移动鼠标，结束时恢复位置。截图默认写入 `artifacts/a-002/`、`artifacts/desktop-ui/` 和 `artifacts/title-background-preview/`。

## 工具、日志与生成文件

- 原版素材：`assets/shattered/`，来源与许可见[来源记录](provenance.md)。
- 素材校验：`tools/assets/verify_shattered_assets.ps1`；帧定义校验：`tools/assets/verify_shattered_slice.ps1`。
- 文案资源：`resource/localization/{eng,zhs,zht}/`；按 [本地化说明](../resource/localization/README.md)生成，`python tools/localization/convert_messages.py --check` 校验。
- 参考数据生成：[tools/reference](../tools/reference/README.md)；独立复验：[tools/verify/shattered](../tools/verify/shattered/README.md)。
- 每次运行写入 `user://logs/<UTC时间>_<随机标识>.jsonl`，控制台打印实际路径，记录命令开始、结果和异常。
- `.godot/`、`bin/`、`obj/`、`artifacts/` 和本地代理配置由 Git 忽略。Godot 脚本 UID、资源 `.import`、许可证跟随源文件提交。
