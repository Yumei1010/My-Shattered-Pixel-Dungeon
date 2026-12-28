# Godot 4.8 双端升级与 Android ARM64 试装记录

## P5-07 双指缩放与脚下灰条

2026-12-25 · Codex 接续实现与自测。基线为 `codex/p507-phone-check@780163f`，本轮在 `codex/p507-pinch-zoom` 处理手机反馈，范围为 U 画布与 V 测试。沿用 [P5-07 地牢显示](../../provenance.md#p5-07-地牢显示) 的素材和镜头约定。无新增原作代码或资产，存档格式及回合规则保持原样。P5-07 保留 Submitted。

### 实现与验证范围

- 07-B-02 · `8df4a74`。原 `SpdDungeonCanvas.DrawActorShadow` 在英雄和非食人鱼怪物脚下绘制宽 0.60 格、高 0.18 格、不透明度 36% 的黑色矩形。去掉英雄和 `DrawMobSprite` 两处调用，死亡动画共用后者。精灵矩形、鼠标命中、血条和墙顶遮挡沿用原逻辑。
- 07-A-01 · `5aeea50`。`SpdDungeonCanvas._GuiInput` 只登记从画布起始的触点。用当前间距与起始间距之比调整倍率，复用滚轮的整数档位，范围为 1 至默认倍率的两倍。逐个拖动事件按两指中点和初始世界坐标反算镜头，计入画面抬升与震动，地图边缘沿用拖动限位。HUD 维持原尺寸。
- 07-B-01 · Godot 4.8 开启触摸模拟鼠标时，首指的模拟鼠标松开可先于原始触摸松开送达。第二指按下即终止待选格和单指拖动，全部抬起才恢复下一次点击。失焦、暂停及原有的手势取消路径重置触点。

### 复跑与真机检查

1. 运行 `bash tools/cloud/dev.sh smoke`。单跑触屏用例可在编译导入后执行 `bash tools/cloud/dev.sh run bash -c '"$GODOT" --headless --path . --script res://tests/godot/android_touch_smoke.gd'`。检查退出 0、唯一 `PASS android touch:` 含 `pinch` 以及无异常或退出泄漏。
2. 2400×1080，种子 20260401。等待一次后从 1038 起手，另一指在右侧 200 px。半间距依次为 100、136、220、12、100 px，倍率应为 5、7、10、1、5。逐档要求偏心锚点投影误差不超过 2 px，HUD 变换保持不变。两种抬指顺序及余指往返拖动后仍在 1037，回合不变。新一次点按才走到 1038，随后单指拖图、保存和读档均保持进度。
3. [代码提交的 CI](https://github.com/Yumei1010/My-Shattered-Pixel-Dungeon/actions/runs/51751761815) 通过。云端工具 39 项、Godot 冒烟 7 项、`bash tools/cloud/dev.sh test Debug` 3,452 项均通过，构建 0 警告、0 错误。另在开发工作区运行 `python3 -B -m unittest discover -s tests/godot -p 'test_p507_*.py'`，10 项通过，退出 0。

### 实窗对照与试装包 test.5

- 按[打断与追击复验](../../development.md#p5-07-打断与追击复验)导出 overlap 样本，Xvfb 中运行 `p507_interrupt_smoke.gd -- --overlap`，退出 0。老鼠 667 格血条 44/44 像素通过。以相同样本采集静止帧，旧版只还原基线的两个绘制文件。原矩形区域各 20×5 像素。老鼠脚下露出的 16 个像素全部变亮，平均亮度从 40.31 到 63.27。英雄 706 格的原区域被前景遮挡，两版一致。另在两版的临时样本中将南侧 745 格改成地面，英雄下方 100/100 像素恢复，平均亮度从 33.58 到 52.72。采集均退出 0。
- 隔离检出 `5aeea503be3139ebe72da0840000d211b8dac721`。仅临时修改导出版本为 5 和 `0.1.0-test.5`，不加载 test.4 的标题探针。触控冒烟退出 0，唯一 PASS 包含 pinch，无异常或泄漏。执行 `bash tools/cloud/dev.sh android --vault`，通过原证书唯一性、v2/v3、`io.github.yumei1010.dungeon.test`、版本、ARM64、.NET 10 及 33 份数据验证。成品 76,609,360 字节，SHA-256 为 `e9d34f1162574a7a9261a85793ee334befed6951739ae83f56b23d1f1a85428f`。私有交付摘要一致，已撤下本次签名变量请求。

### Pixel 7a 真机反馈

2026-12-25 · 维护者在 Pixel 7a 上试用 Android ARM64 测试包。两轮反馈记录如下。

| 版本 | 观察与反馈 | 处理结果 |
| --- | --- | --- |
| test.4 | 日常操作正常。英雄与怪物脚下有多余灰黑条，提出双指缩放需求。 | 定位到额外绘制的矩形投影，修复与缩放功能随 test.5 交付。 |
| test.5 · `5aeea50` | 围绕脚下灰条、双指缩放手感和松手后的镜头位置试用后，维护者反馈「没有问题」。 | 本轮真机体验复查完成，暂无新增问题。P5-07 仍待独立复核。 |

test.4 两张标题页截图都显示 `Title #1`，读数分别为 1810 ms / 425 MiB 和 1750 ms / 428 MiB。两组均按首次进入标题记录。同一进程反复读档后的内存变化仍需用带诊断探针的版本采集。test.5 已移除标题诊断条。

独立复验时可先保存并覆盖安装，在可见怪物附近选取偏离屏幕中心的地砖，分开、合拢双指，观察脚下地面与工具栏。轮流先松左手和右手，再试一次缩放中切后台并返回。核对站位、回合和下一次单指点击，分别记录结果。这些细项沿用上方自动化记录和复测步骤，真机反馈按整体体验登记。

## P5-07 手机复查包 test.4

2026-12-25 · Codex 从 `de41492` 接续，在 `codex/p507-phone-check` 增补开发侧验收工具。进程超时证据 `2a3a881`，标题页诊断与测试 `de260a3`。对应 R11 的启动与常驻成本、07-A-03 读档和 07-B-01 失焦恢复。游戏行为、资源、存档格式与常规导出配置保持原样。独立复核待进行。

### Pixel 7a 复查顺序

1. 旧版暂停，保存并返回标题。记下所在层、站位和回合。直接更新「地牢测试版」，保留旧应用数据。若安装器提示冲突，先保留原应用并记录提示。独立 R11 体验版的存档另算。
2. 完全退出后启动，在标题页等约 2 秒，看到顶部 PSS 的第二个数字后截图。横屏翻转 180 度，检查按钮和挖孔。点击进入并继续旧档，核对层数、站位、回合，第一次点击应有效。
3. 在同一进程内做三次「进入存档 → 保存并返回标题」，每次在标题停留至少 2 秒。最后截一次顶部读数。期间切一次后台，回来时旧拖动应结束，轻点暂停一次即可打开菜单。系统返回应逐层关窗。
4. 退出应用再进一次，继续同一存档，确认进度一致。需要固定路线时，仅使用空槽执行下方 A2，种子 20260401，等待和向右各一次，共增加两回合，拖动地图不增加回合。

记录系统版本、首个异常操作和实际结果即可。两张图必须来自同一进程才能比较。标题计数回到 1 时另记一组。截图裁到顶部即可，无需提供存档、账号或设备标识。

### 读数和复跑

- `Title #N` 是当前进程进入标题的序号。毫秒值取自 Godot 的 `Time.get_ticks_msec()`，记录引擎启动至首次观察到标题场景的时间。系统启动应用的前置开销、首帧呈现和读档完成另测。
- `PSS 初次 / 本次 MiB` 取 Android `Debug.getPss()`，每次进入标题后等待约两秒采样一次。省略号表示仍在等待读数，`n/a` 表示本次无可用数据。如果首轮提前离开，后续不会用其它轮次补填首轮。短期波动只作为复查线索。无后台上传或新增权限。
- 在隔离副本运行 `godot --headless --path . --script res://tests/godot/p507_phone_smoke.gd`，检查退出 0、唯一 `P507 PHONE PASS` 且无脚本异常。用合成数值检查首次与返回采样、延迟回调、不可用值、缩放及输入穿透。在真实 Android 上另验 Java 接口和屏幕显示。
- 仅在独立打包副本复制 `tests/godot/p507_phone.gd` 至项目根，使用新 UID。在 `project.godot` 的 `[autoload]` 段末追加 `P507Phone="*res://p507_phone.gd"`，保留原有入口。将导出预设临时改为版本码 4 和 `0.1.0-test.4`，包名仍为 `io.github.yumei1010.dungeon.test`。重新导入、复跑 A2/A4 触摸冒烟，再按[个人保险库按次签名](cloud-environment.md#个人保险库按次签名)导出并核对包内诊断脚本。不要将临时配置并入正式预设。下次覆盖测试使用更高版本码。
- 本地运行 `python3 -B -m unittest discover -s tests/godot -p 'test_p507_*.py'` 10 项、`python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` 39 项均退出 0。超时场景即使先输出 PASS 仍判失败，保留日志、测试槽及记为 `timeout` 的 `exit.txt`。Godot 4.8 独立场景通过 2400×1080、960×600、1280×720 三档布局模拟。
- 云端核对完整提交 `de260a33ae6b46d58b8f27153e87bc69c165752d`。在隔离检出执行上方诊断冒烟，再在已挂载诊断脚本的工程执行 `android_touch_smoke.gd`。两次均退出 0，各有一条预期成功标记，未命中异常或泄漏检查。以上使用模拟输入。
- 本次 `bash tools/cloud/dev.sh android --vault` 通过。核对包内 `assets/p507_phone.gdc` 和自动加载配置、原测试包名、版本码 4、唯一原证书、v2/v3、ARM64、.NET 10 和 33 个数据文件。交付 APK 为 76,613,595 字节，SHA-256 为 `fd86fbbb021dba66704e3b1a99568c49fb2dca8472b6249aec681abc42e489c1`。归档摘要一致，撤下打包任务的变量请求。尚无真实手机的时延和 PSS 数据。

## 双端升级基线 test.2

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
