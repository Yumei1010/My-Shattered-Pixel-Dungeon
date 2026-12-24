# Godot 4.8 双端升级与 Android ARM64 试装记录

2026-12-24 · Codex 应维护者要求实现并自测。分支 `codex/android-device-test`，从 `dev@ca2a665` 开始。Linux 隔离存档修复 `301b727` 与桌面分支共用，Android 初版为 `fb7ef93`。双端升级基线 `939e87e`，实现提交 `33a539660584846a7c2d37a9bb687acf4ed6a6ca`。本次为引擎与框架适配，沿用项目既有规则与资源，P5-07 状态保持 Submitted。

## 手机测试

应用显示为「地牢测试版」，包名 `io.github.yumei1010.dungeon.test`。横屏随设备翻转，单指点按和拖动复用已有输入分发。test.2 的版本号升到 2，沿用 test.1 的测试证书。旧版先在暂停菜单保存并返回标题，记下位置和回合，再覆盖安装。卸载会清除应用私有存档。自行重新签名的包需要对应的旧签名才能覆盖安装。

| 检查 | 操作与预期 |
| --- | --- |
| A1 启动 | 在 ARM64 手机上安装并冷启动，检查中文标题、横屏两侧和挖孔附近的按钮。旋转 180° 后重新点按。 |
| A2 触摸 | 选战士，填种子 `20260401`，进入一层。点等待一次，向右相邻格移动一次。拖动地图只移动镜头。 |
| A3 返回 | 打开设置弹窗，用系统返回手势逐层关闭。选人页返回标题。地牢静止时返回打开菜单，标题根页返回走退出按钮清理流程。 |
| A4 读档 | 暂停菜单保存并返回标题。关闭应用，重新启动并继续，确认原位置与回合。另测切到后台再恢复时的残留触摸。 |

## 实现与取舍

- Godot.NET.Sdk 与 GodotSharp 同为 4.8.0，桌面和 Android 都使用 `net10.0`。移除 test.1 的 Android 目标框架分支和额外 JSON 包，沿用 .NET 10 自带的重复属性检查。
- GFramework Core、Godot 与 Cqrs 同步升级至 3.8.0。`GameArchitecture` 安装模块，命令和查询通过 `ICqrsRuntime` 派发。按模块显式注册处理器，隔离开发命令与测试替身。测试枚举公开请求，确认每个请求恰好解析到一个处理器。会话 JSONL 与 Godot 控制台共用日志工厂。
- 4.8 下缩放层调整尺寸后保留中心，导致 2400×1080 时「继续」按钮出界，桌面物品点击偏移。`DungeonPage.Hud.cs` 在设定尺寸后将层位置归零。触摸脚本同时检查过场层和 HUD 的屏幕矩形与视口重合。
- `GameEntryPoint` 将应用私有的 `user://saves` 注入现有存档库，保持模型和存档格式。系统返回映射为一次 Escape 按下与释放。首启按屏幕尺寸选择整数倍率，用户设置优先。
- 预设只打包 arm64-v8a，关闭一键部署，避免无设备的编辑器导入因 ADB 退出检查报错。资源来自本仓库，加入自绘测试图标和按路径读取的 JSON，保留许可与声明。未新增上游代码或素材。
- 当前复用单指和鼠标主键语义。双指缩放、右键替代、后台自动存档及专用竖屏布局留待实机反馈。

## 复跑

使用 Godot 4.8 stable .NET 与同版 Mono 导出模板、.NET SDK 10.0.100、JDK 17、Android SDK Platform 36、Build-Tools 36.1.0、Command-line Tools（`cmdline-tools/latest`）、Platform-Tools 和 Python 3。在编辑器配置 JDK 和 SDK 路径，将 Build-Tools 加入 PATH。为命令行导出在本地安全设置 `GODOT_ANDROID_KEYSTORE_RELEASE_PATH`、`GODOT_ANDROID_KEYSTORE_RELEASE_USER`、`GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD`，使用独立测试密钥。密钥、口令和 APK 均留在仓库外或忽略目录。

在仓库根目录运行，环境变量 `GODOT` 指向 .NET 版可执行文件。

```bash
set -e
dotnet build My-Shattered-Pixel-Dungeon.csproj -m:1 -p:UseSharedCompilation=false
"$GODOT" --headless --editor --path . --import --quit
"$GODOT" --headless --path . --script res://tests/godot/android_touch_smoke.gd
mkdir -p build/android
apk="$PWD/build/android/DungeonTest-4.8-arm64.apk"
"$GODOT" --headless --path . --export-release "Android ARM64" "$apk"
python3 tools/verify/android_apk.py "$apk"
```

## 自测与证据

| 验证 | 结果 |
| --- | --- |
| 构建与导入 | Debug 构建、Godot 4.8 无窗口导入、`dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj` 和语言表校验均返回 0。当前工程和测试的解析依赖树均已移除 YamlDotNet。 |
| 框架迁移 | `dotnet test tests/managed/*.csproj -m:1 -c Release -p:UseSharedCompilation=false` 返回 0，2,931 项通过。Debug 另复跑公开请求唯一注册、日志格式与日志分发共 3 项，均通过。 |
| 场景回归 | 使用上述 Godot 命令依次替换脚本为 `application_cqrs_smoke`、`desktop_ui_smoke`、`dungeon_view_session_smoke`、`asset_preview_smoke`、`title_background_preview_smoke`、`menu_layers_smoke`，各返回 0。触摸场景另见 A2 和 A4。 |
| 桌面导出 | 在隔离副本使用临时 Linux x86_64 预设，先构建并导入，再执行 `--export-release` 和 `./Dungeon.x86_64 --headless --quit-after 190`，各返回 0。初始化架构并查询 6 个存档槽。运行时清单为 net10.0，GodotSharp 4.8.0，GFramework 3.8.0。 |
| 移动与中断 | 以 4.7.2 留存的存档样本运行 `p507_movement_smoke.gd` 23 例和 `p507_interrupt_smoke.gd` 7 例。每例退出码 0，`python3 tests/godot/p507_evidence.py` 返回 0。日志位于本地 `artifacts/p5/P5-07/`。 |
| A2、A4 同进程续局 | 退出码 0。2400×1080、5 倍菜单。触屏事件走标题、选人、等待、移动、拖动、保存和续玩。读档落点 1038，回合增量 2。 |
| Android Release 导出与包校验 | 退出码 0。签名 v2/v3、16 KB ZIP 对齐、android-arm64、net10.0、与工程一致的 GodotSharp 和 GFramework 依赖、游戏程序集、27 个语言文件和 6 个目录数据文件通过检查。另核对 11 个原生库的 ELF 加载段对齐。 |
| 负向样本 | 对 test.1 运行新版校验脚本返回 1，报告预期为 .NET 10。旧版编译失败时也曾生成带签名的空壳包，导出后需检查程序集与运行时清单。 |

本次 APK 为 `0.1.0-test.2`，76609261 字节，SHA-256 为 `4a281d7da77fdbc263b5f08fd889bca32153e4e9fd68ed17714e93588e604939`。签名和构建时间变化会改变此值。

## 待独立验收

云端未连接 Android 设备。A1、A3、A4 跨进程恢复、旧版覆盖安装、真实渲染和输入法仍待实机复验。桌面另待 Windows 窗口复验。记录设备、系统版本、验收提交和首次异常的操作顺序。
