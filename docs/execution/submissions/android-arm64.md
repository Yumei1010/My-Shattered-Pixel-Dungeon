# Android ARM64 试装记录

2026-12-24 · Codex 应维护者要求实现并自测。分支 `codex/android-device-test`，从 `dev@ca2a665` 开始。Linux 隔离存档修复 `301b727` 与桌面分支共用，Android 实现为 `fb7ef93`。这是独立的移动设备试装任务，P5-07 状态保持 Submitted。

## 手机测试

应用显示为「地牢测试版」，包名 `io.github.yumei1010.dungeon.test`。横屏随设备翻转，单指点按和拖动复用已有输入分发。测试签名适用于本次侧载。后续覆盖安装需沿用包名与签名，卸载会清除应用私有存档。切到其他应用前，建议先在暂停菜单保存并返回标题。

| 检查 | 操作与预期 |
| --- | --- |
| A1 启动 | 在 ARM64 手机上安装并冷启动，检查中文标题、横屏两侧和挖孔附近的按钮。旋转 180° 后重新点按。 |
| A2 触摸 | 选战士，填种子 `20260401`，进入一层。点等待一次，向右相邻格移动一次。拖动地图只移动镜头。 |
| A3 返回 | 打开设置弹窗，用系统返回手势逐层关闭。选人页返回标题。地牢静止时返回打开菜单，标题根页返回走退出按钮清理流程。 |
| A4 读档 | 暂停菜单保存并返回标题。关闭应用，重新启动并继续，确认原位置与回合。另测切到后台再恢复时的残留触摸。 |

## 实现与取舍

- 工程使用 .NET 10 SDK 和 C# 14。Godot 4.7.2 的预编译 Android 模板要求 net9.0，工程仅在 Android 下切换目标框架，并显式引用 System.Text.Json 10 以保留重复属性校验。桌面目标为 net10.0。Android C# 导出仍属实验支持。
- `GameEntryPoint` 将应用私有的 `user://saves` 注入现有存档库，保持模型和存档格式。系统返回映射为一次 Escape 按下与释放。首启按屏幕尺寸选择整数倍率，用户设置优先。
- 预设只打包 arm64-v8a，关闭一键部署，避免无设备的编辑器导入因 ADB 退出检查报错。资源来自本仓库，加入自绘测试图标和按路径读取的 JSON，保留许可与声明。未新增上游代码或素材。
- 当前复用单指和鼠标主键语义。双指缩放、右键替代、后台自动存档及专用竖屏布局留待实机反馈。

## 复跑

使用 Godot 4.7.2 .NET 与同版 Mono 导出模板、.NET SDK 10.0.100、JDK 17、Android SDK Platform 36、Build-Tools 36.1.0 和 Python 3。在编辑器配置 JDK 和 SDK 路径，将 Build-Tools 加入 PATH。为命令行导出在本地安全设置 `GODOT_ANDROID_KEYSTORE_RELEASE_PATH`、`GODOT_ANDROID_KEYSTORE_RELEASE_USER`、`GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD`，使用独立测试密钥。密钥、口令和 APK 均留在仓库外或忽略目录。

在仓库根目录运行，环境变量 `GODOT` 指向 .NET 版可执行文件。

```bash
set -e
dotnet build My-Shattered-Pixel-Dungeon.csproj -m:1 -p:UseSharedCompilation=false
"$GODOT" --headless --editor --path . --import --quit
"$GODOT" --headless --path . --script res://tests/godot/android_touch_smoke.gd
mkdir -p build/android
apk="$PWD/build/android/DungeonTest-arm64.apk"
"$GODOT" --headless --path . --export-release "Android ARM64" "$apk"
python3 tools/verify/android_apk.py "$apk"
```

## 自测与证据

| 验证 | 结果 |
| --- | --- |
| Debug 构建与无窗口导入 | 退出码 0。NuGet 对间接依赖 YamlDotNet 16.3.0 提示 NU1903，另行跟踪。 |
| 桌面回归 | `dotnet test tests/managed/*.csproj -m:1 -c Release -p:UseSharedCompilation=false` 退出码 0，2,928 项通过。使用上述 Godot 命令替换脚本为 `desktop_ui_smoke`、`dungeon_view_session_smoke`、`menu_layers_smoke`、`title_background_preview_smoke`，各退出码 0。 |
| A2、A4 同进程续局 | 退出码 0。2400×1080、5 倍菜单。触屏事件走标题、选人、等待、移动、拖动、保存和续玩。读档落点 1038，回合增量 2。 |
| Android Release 导出与包校验 | 退出码 0。签名 v2/v3、16 KB ZIP 对齐、ARM64 运行时、游戏程序集、27 个语言文件和 6 个目录数据文件通过检查。另核对 11 个原生库的 ELF 加载段对齐。 |
| 负向样本 | C# 编译失败仍可产生已签名 APK。对该包执行校验脚本返回 1，报告缺少 GFramework.Core.dll。 |

本次 APK 为 `0.1.0-test.1`，136484744 字节，SHA-256 为 `2045786be6332f1c8d874969e45e95a2dec73d8602d295c2e7c8cd640b63ab3e`。签名和构建时间变化会改变此值。

## 待独立验收

云端未连接 Android 设备。A1、A3、A4 跨进程恢复、真实渲染和输入法仍待实机复验。记录设备、Android 版本、验收提交和首次异常的操作顺序。
