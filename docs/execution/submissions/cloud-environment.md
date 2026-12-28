# 云端开发环境

2026-12-24 · 维护者指定的开发工具任务。Codex 在 `codex/android-device-test` 从 `fec7a4d` 接续，工具提交 `88d2287ea006e7f8294ba06b3212b9eaf7853820`。沿用项目既有规则、素材和 Android 预设。P5-07 仍待独立验收。

## 准备可复用环境

2026-12-25 · Codex 从 `5ff1d30` 接续，工具与 CI 提交 `59eddc985b7ac416d2d89e1c1a901c79383aa084`。使用含此提交的干净 Git 检出。准备期间不要在同一检出运行开发命令。若选用 [Codex Cloud 环境](https://learn.chatgpt.com/docs/environments/cloud-environments)，将可见范围设为 **Only me**，保留空的签名配置，使用下面的安装命令。

| 需求 | 在仓库根目录执行 |
| --- | --- |
| 编译、托管测试依赖、Godot 场景检查 | `python3 -B tools/cloud/prepare.py` |
| 加入原版桌面对照，先准备[图形依赖](#原版桌面对照) | `python3 -B tools/cloud/prepare.py --reference` |
| 加入 Linux 和 Windows x64 导出 | `python3 -B tools/cloud/prepare.py --desktop` |
| 桌面及 Android ARM64，已具备下文的 SDK 条件 | `python3 -B tools/cloud/prepare.py --desktop --android` |
| 检查已准备的双端缓存 | `python3 -B tools/cloud/prepare.py --check --desktop --android` |

1. 首次运行使用空的 `CLOUD_HOME` 或默认新目录。脚本在临时检出中预热，只选取 .NET、Godot、NuGet、导出模板、内置 JDK、Android SDK 和按需启用的桌面对照包。采用外部 SDK 时，环境需保留输出提示的 `JAVA_HOME` 或 `ANDROID_HOME` 和相应目录。
2. 脚本在第二份临时检出中设置独立的 HOME 和 NuGet HTTP 缓存，清空该副本的 NuGet 包源，禁止安装器补下载。复验按目标还原依赖、编译独立随机内核、导入工程和检查七个场景。启用 Android 后还会用一次性签名导出并验证 APK。原检出和其中的 NuGet 配置保持原样。
3. 通过后才将新工具目录移到目标位置。已有非空目录只做复验。遇到缺包、目标平台变化、旧缓存含日志或签名文件时，改用新的空目录重新准备。脚本检查已知敏感文件、模板摘要和越界链接。发布前另检查整个环境中的文件、凭据、访问权限和网络配置，见到平台发布成功提示后再从新任务验收。
4. 新任务使用下文的 `dev.sh`。可先运行 `bash tools/cloud/dev.sh run dotnet --version` 核对 10.0.100。开发任务会产生用户状态和编译产物，需要重新发布时从干净检出重新准备。签名备份与口令仅在独立的签名任务中提供。

## 在只读缓存上复验

2026-12-25 · 工具修复 `ff81356`。使用包含修复的干净检出，在项目根目录运行：

```bash
export PATH="$HOME/.local/bin:$PATH"
python3 -B tools/cloud/prepare.py --check --desktop --android --reference
```

已有缓存按需链接到私有临时目录，工程、配置、日志和一次性签名都在临时目录中生成。默认读取 `~/.local/share/dungeon-dev`。若可写空间有限，将 `TMPDIR` 指向仓库与缓存之外、空间充足的短路径。脚本依次尝试该变量、`/tmp`、`/var/tmp` 和检出父目录。首次安装仍在目标缓存的父目录准备候选目录，通过后同盘移入。直接运行开发命令时的可写目录要求见下节。

原脚本在缓存父目录创建 `.dungeon-prepare-*`，只读挂载下直接退出 1。目录回归在只读权限下分别验证成功与中途失败清理、缓存文件身份、临时路径的软链接解析、缺件离线拒绝和首次安装同盘约束。使用 `python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` 复跑。

### 发布复核（2026-12-25）

- `9007908` 在只读运行实例和准备实例各完成一次上述完整验收，退出 0。7 组 Godot 场景、两个参考页、Android v2/v3 签名、.NET 载荷与 33 个数据文件均通过。工具单测 26 项、P5-07 证据测试 5 组通过。保留 .NET 工作负载验证提示，全程未执行在线更新。
- 新发布实例初始分支为 `codex/cloud-readonly-p507-audit`，直接继承 `9007908`。未指定 `TMPDIR`，脚本在 `/tmp` 建立临时检出。原缓存只读，含根目录共 23,465 条记录，路径、大小和纳秒级 mtime 联合摘要前后一致。临时目录自动清理，Git 含忽略项的状态为空。
- 新实例首轮完整验收退出 1。前三项通过，第四项 `dungeon_view_session_smoke` 虽打印成功标记，但日志含八条 `System.InvalidOperationException: Handle is not initialized.`。余下三个场景、参考页与 APK 检查未执行。缓存复验路径已修复，场景异常另外追踪。见 [P5-07 读档复现](P5-07.md#读档异常与复现)，相同异常文本尚无充分依据归为同一根因。

## 新任务启动

使用 Linux x86_64，准备 Git、Bash、Python 3.12、curl、CA 证书、tar、unzip、GNU coreutils、grep 以及 .NET 和 Godot 的系统运行库。所有命令在仓库根目录执行。首次联网安装从固定版本的官方归档读取，解包前核对 SHA-256，后续复用已安装工具和 NuGet 缓存。

```bash
bash tools/cloud/dev.sh setup
bash tools/cloud/dev.sh test Debug
bash tools/cloud/dev.sh smoke
```

| 命令 | 用途 |
| --- | --- |
| `bash tools/cloud/dev.sh setup --desktop` | 额外准备 Linux 和 Windows x64 Release 模板与运行库 |
| `bash tools/cloud/dev.sh setup --android` | 额外准备 Android 模板、ARM64 Mono 运行库、JDK 和 SDK，前提见下文 |
| `bash tools/cloud/dev.sh run dotnet --info` | 在同一工具链中运行命令，子进程继承环境变量 |
| `bash tools/cloud/dev.sh test Release` | 直接从托管测试工程构建并测试 Release 游戏程序集 |
| `bash tools/cloud/dev.sh smoke` | 编译、导入并运行七套无窗口场景，日志在 `artifacts/cloud/` |
| `python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` | 验证安装、缓存、桌面对照、签名和资料恢复 |

## 原版桌面对照

2026-12-25 · Codex 从 `codex/p507-closeout@df29b27` 接续。工具提交 `c2f2580090a9e09133ae580e61e80a02f68312f9`。对照使用 [Shattered Pixel Dungeon v4.0.4](https://github.com/00-Evan/shattered-pixel-dungeon/releases/tag/v4.0.4) 的 Java 桌面发行版，保留项目现有的 4.0.3 研究基线。仅在个人环境启用，默认构建不下载对照包。

### 首次准备

用包含上述提交的干净检出，选新的空 `CLOUD_HOME`，让后续任务沿用该目录。已有环境可保留原来的 `--desktop`、`--android` 选项，在安装命令末尾加 `--reference`。已有非空缓存只做验证，缺少对照包时请换新目录。保留 **Only me**。

Linux 需可执行的 Java、Mesa 软件渲染、Xvfb、xauth、xdotool 和 ImageMagick 的 `import`。可复用 Android 的 JDK 17，单独启用对照也可使用系统 Java 21。在具备包管理权限的 Debian / Ubuntu 环境，缺少依赖时可在准备阶段执行以下命令。若已有 Java，可省去 `openjdk-17-jre`。

```bash
apt-get update
apt-get install -y openjdk-17-jre xvfb xauth xdotool imagemagick libgl1-mesa-dri libglx-mesa0 libxi6 libxcursor1 libxrandr2 libxinerama1
python3 -B tools/cloud/prepare.py --reference
```

`prepare.py` 从官方发行包读取两个固定区间，跳过音乐与音效。要求 HTTPS、HTTP 206 和准确的 Content-Range。两个区间各自通过 SHA-256 校验后，按固定时间戳和存储方式写入临时 JAR，最终摘要匹配才移入缓存。若代理返回整包、版本布局变化或摘要错误，安装会停止。源码、版本、摘要见[来源记录](../../provenance.md)与[安装脚本](../../../tools/cloud/reference.py)。

### 复验与启动

| 目标 | 在仓库根目录执行 |
| --- | --- |
| 干净检出复验已准备的缓存 | `python3 -B tools/cloud/prepare.py --check --reference` |
| 已有普通开发工作区，单独补装工具 | `bash tools/cloud/dev.sh setup --reference` |
| 只做窗口检查 | `bash tools/cloud/dev.sh reference-smoke` |
| 在已有 X11 桌面手动查看 | `bash tools/cloud/dev.sh reference` |

自动检查默认新建禁用 TCP 的 Xvfb 显示器，按 Java 进程和窗口标题定位，连续两帧确认 960×600 欢迎页，再点击“进入地牢”，检查选角页标题和右侧面板。仅在已经提供隔离测试显示器时设置 `REFERENCE_TEST_DISPLAY`，并提供对应 `XAUTHORITY`。请勿指向个人桌面。手动查看使用当前 `DISPLAY`，可在同一显示器另开 Godot 窗口对照。

每次启动新建临时用户目录，简体中文、2 倍缩放、关闭声音。退出后清理档案和运行状态。画面仅在内存中检查，缓存的 `reference/` 只允许一个已校验 JAR。运行包、存档、截图均留在仓库外。该检查只覆盖两个入口页面，P5-07 的独立验收和 Android 真机测试仍按各自记录推进。

## 复用与缓存

- 默认工具目录为 `$HOME/.local/share/dungeon-dev`。可预先导出 `CLOUD_HOME`，指向仓库外私有目录。固定 .NET SDK 10.0.100、Godot 4.8 stable .NET。GFramework 3.8.0 由工程及 NuGet 还原。更换任务时再次执行 setup，现有工具和正确版本的模板可复用。
- 首装需访问 `builds.dotnet.microsoft.com`、`github.com`、`release-assets.githubusercontent.com`、`api.nuget.org`，新装 Android 组件还需 `dl.google.com`。也可将官方归档按原文件名放到 `$CLOUD_HOME/downloads/`。校验失败时检查对应归档，移走损坏的文件后重试。模板全集约 1.2 GB，按目标平台选择解压。
- 普通开发命令会生成 Godot 自动调试密钥、用户目录、配置和日志。发布准备使用上表的 `prepare.py` 隔离这些数据。实际签名解包使用仓库和工具缓存以外的临时目录。
- GitHub Actions 也从干净检出开始，调用同一入口，另验素材哈希、语言表和随机内核。常规 CI 不读取 Android 密钥。若有平台特有的网络限制，请先配置系统证书链或可信 CA 文件。

## Android 手机试装

如有现成的 JDK 17 和 Android SDK，设置 `JAVA_HOME` 和 `ANDROID_HOME` 即可进行只读检查。使用 Android Platform 36、Build-Tools 36.1.0、Platform-Tools 以及 `cmdline-tools/latest`。如需首次安装 SDK，在阅读并接受 [Android SDK 许可](https://developer.android.com/studio/terms) 后为该次安装设置 `ANDROID_SDK_LICENSE_ACCEPTED=1`。已有 SDK 无需设置。环境自带其他版本的 Java 时可指定 JDK 17 或清除旧的 JAVA_HOME，再交由脚本准备。

```bash
bash tools/cloud/dev.sh setup --android --desktop
bash tools/cloud/dev.sh android
```

第二条命令用一次性密钥导出并检查 APK，退出后清理临时包。用于手机覆盖安装时，先核对当前分支的代码和版本号，只在可信任务里提供私人签名备份和单行口令文件。两份文件都放在仓库和工具目录之外，命令行只传路径。保留原包名，后续发版递增 `export_presets.cfg` 的 `version/code`。

```bash
bash tools/cloud/dev.sh android "$BACKUP_ZIP" "$PASSWORD_FILE"
```

备份 ZIP 根目录内的 `DungeonTest.p12` 使用 PKCS#12 格式，别名 `dungeon-test`。Godot 与 MSBuild 只接触一次性签名。导出完成后脚本检查程序集、数据与 16 KB 对齐，再由 apksigner 使用恢复的私钥重签。仅当唯一证书与 test.1 和 test.2 的公开指纹一致、最终包再次通过验证时，才将带摘要的 APK 写入 `build/android/`。证书指纹见 `tools/cloud/android_export.py`。口令请另存密码管理器。真实设备复验步骤见 [Android 试装报告](android-arm64.md)。

### 个人保险库按次签名

只在可信的专用打包任务中启用。任务本身可以读取直接注入的变量，脚本对子进程的限制只覆盖脚本启动的工具。普通开发、CI、安装脚本和可复用模板保持无签名变量。保留独立的恢复备份。

1. 在 [Codex Cloud 个人保险库](https://chatgpt.com/settings/codex-cloud?tab=personal-vault) 将两个环境变量的适用范围限定到本项目。已有条目可直接引用。`DUNGEON_TEST_SIGNING_ZIP_B64` 对应完整备份 ZIP 的单行标准 Base64，`DUNGEON_TEST_SIGNING_PASSWORD` 对应单行口令。Base64 只用于传输编码。
2. 确认工具已准备就绪，核对可信提交、包名和 `export_presets.cfg`。已安装 test.3 的设备应使用大于 3 的版本码。只读缓存可用 `prepare.transfer(cache, tools, link=True)` 将工具链接到临时的可写 `CLOUD_HOME`。启动前完成所有依赖准备。
3. 在打包聊天的 Summary → Environment → 项目名 → Manage environment variables 中按名称添加两项，范围均选 Personal，保留已保存的值。保存后点 **Apply to this chat**。保持发布模板原样。
4. 在新开的默认登录 shell 运行 `bash tools/cloud/dev.sh android --vault`。本次实例在非登录 shell 中缺两项，在默认登录 shell 中均可用。遇到缺项只检查变量是否存在和非空，避免输出值。核对成功输出中的 APK 路径和摘要。无参数的 `android` 仍使用一次性签名。保险库模式缺项或校验失败时停止，禁止用旧包替代失败的构建。
5. 无论成功或失败，都在同一聊天的环境面板移除两项请求并再次点 **Apply to this chat**。核对变更已应用，保留个人保险库中的两项。后续开发另开任务。

脚本在 SDK 检查、构建和资源导入前取消导出两项变量。显式签名入口在启动任何子进程前取出变量，仅在 APK 初检成功后将 PKCS#12 写入私有临时目录，口令经标准输入送给 apksigner。签名退出后删除临时密钥。要求 v2、v3、单签名者、固定证书、预设中的包名和版本、ARM64、.NET 载荷及源数据全部通过。

## 迁移资料

有资料时执行 `python3 tools/cloud/restore_artifacts.py "$MIGRATION"`。传入普通 ZIP 或解压后的工程、artifacts、p5 目录。分卷归档需先合并或解压。仅恢复 `artifacts/p5/` 下 Steam-Sewers-01、Audit-01 两个目录及原始 P5-07-R9.zip。先在暂存区检查两个 HTML 入口和 [R9 记录](P5-07.md) 的 SHA-256，再核对已存在文件。遇到冲突会停止，重复执行时跳过相同资料。其他内容留在原始包内，常规开发无需该包。

## 自测与复验

2026-12-25 · Android 按次签名。Codex 在 `codex/android-vault-signing` 从 `38a6b6f` 接续，APK 校验提交 `628bdc8`，保险库接入提交 `fdb87e3`。只涉及构建、验证工具及本文档。无游戏逻辑和资源变更，P5-07 维持 Submitted。

- 签名输入与隔离。Linux 上执行 `bash -n tools/cloud/dev.sh`、`python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'`，均退出 0，39 项通过。合成凭据覆盖普通命令、默认导出、显式签名、准备阶段、跟踪日志、变量缺失、损坏备份、错误证书、签名失败与清理。
- 云端实签。私有 Android 打包任务按上述步骤临时申请两项变量。首次进程缺少两项，改用默认登录 shell 复核后均已注入。核对 `fdb87e37414047901d52b74d90130ef31b666012` 后在隔离检出将预设临时改为版本码 4、`0.1.0-test.4`，离线运行 `bash tools/cloud/dev.sh android --vault` 通过。原测试包名、版本、v2/v3、唯一原证书、.NET 10 和 33 份数据均通过。验收后清理 APK 和临时检出，应用移除两项请求，保留原保险库条目。未发布此 APK。
- 真机覆盖安装和独立复验待进行。仓库预设仍为 test.2，交付新包前需在打包副本中递增版本。

2026-12-25 · 桌面对照环境。工具实现与自测由 Codex 完成，参见[原版桌面对照](#原版桌面对照)的提交和命令。

- Linux x86_64、Java 21。两份 shell 入口的 `bash -n` 与 23 项 Python 测试均返回 0。覆盖错误分段、损坏或缺失缓存、额外档案、符号链接、环境变量隔离和空白帧。
- 候选工具从空目录执行 `prepare.py --reference`，随后在实现提交的干净检出执行 `prepare.py --check --reference`，均返回 0。随机内核编译、Godot 导入、七组场景和原版两页窗口检查通过。对照缓存只有一个 90,217,584 字节的 JAR，6,295 个唯一条目，CRC 与固定摘要通过，未发现音频条目。
- 本次宿主限制 Unix 域套接字，复用单独启动的 Xvfb，设置 `REFERENCE_TEST_DISPLAY`。无窗口管理器时连续三次运行 `reference-smoke` 均返回 0，另用 JWM 复验。手动入口接收 SIGTERM 后返回 143，子进程和临时档案均已清理。
- 这次未在该宿主跑通默认 `xvfb-run` 启动方式，未重跑桌面和 Android 导出组合，个人环境重新发布与新任务检查另验。

2026-12-25 · Linux x86_64。两份 shell 脚本的 `bash -n` 和 `python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` 返回 0，14 项通过。开发中从既有工具按上表筛出约 2.6 GiB 依赖，用新工作树运行 `python3 -B tools/cloud/prepare.py --check --desktop --android` 返回 0。三种目标还原、随机内核编译、七组场景及 Android 临时签名导出通过，APK 包含 33 个数据文件，临时目录已清理。GitHub Actions 从新检出运行基础准备流程。远端账号发布、发布后新任务和 Android 真机另验。

2026-12-24 · 初次工具链验证。

在独立的 Linux 工程副本中使用已缓存的官方归档和既有 Android SDK，从空 NuGet 目录还原。工具安装、重复运行、随机内核编译、七项 Python 测试和七组场景检查均返回 0。分别验证未提供密钥时清理一次性安装包，以及用恢复的密钥导出 ARM64 测试包的流程。旧包与新包的唯一签名证书一致，v2/v3、运行时与 33 个数据文件验证均通过。迁移工具使用合成样本，实际历史归档与手机真机覆盖安装待复验。

Release 检查请使用上表命令。当前解决方案的 Release 配置将主工程映射到 Debug，直接对解决方案运行 Release 测试会在 `SewerLabTests.B_DisabledProductionRun` 发现调试类型。云端入口改为使用托管测试工程的项目引用，构建日志中主工程应来自 `bin/Release/`。Godot 导出仍使用 ExportRelease。
