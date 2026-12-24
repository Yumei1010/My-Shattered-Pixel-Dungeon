# 云端开发环境

2026-12-24 · 维护者指定的开发工具任务。Codex 在 `codex/android-device-test` 从 `fec7a4d` 接续，工具提交 `88d2287ea006e7f8294ba06b3212b9eaf7853820`。沿用项目既有规则、素材和 Android 预设。P5-07 仍待独立验收。

## 准备可复用环境

2026-12-25 · Codex 从 `5ff1d30` 接续，工具与 CI 提交 `59eddc985b7ac416d2d89e1c1a901c79383aa084`。使用含此提交的干净 Git 检出。准备期间不要在同一检出运行开发命令。若选用 [Codex Cloud 环境](https://learn.chatgpt.com/docs/environments/cloud-environments)，将可见范围设为 **Only me**，保留空的签名配置，使用下面的安装命令。

| 需求 | 在仓库根目录执行 |
| --- | --- |
| 编译、托管测试依赖、Godot 场景检查 | `python3 -B tools/cloud/prepare.py` |
| 加入 Linux 和 Windows x64 导出 | `python3 -B tools/cloud/prepare.py --desktop` |
| 桌面及 Android ARM64，已具备下文的 SDK 条件 | `python3 -B tools/cloud/prepare.py --desktop --android` |
| 检查已准备的双端缓存 | `python3 -B tools/cloud/prepare.py --check --desktop --android` |

1. 首次运行使用空的 `CLOUD_HOME` 或默认新目录。脚本在临时检出中预热，只选取 .NET、Godot、NuGet、导出模板及内置 JDK 和 Android SDK。采用外部 SDK 时，环境需保留输出提示的 `JAVA_HOME` 或 `ANDROID_HOME` 和相应目录。
2. 脚本在第二份临时检出中设置独立的 HOME 和 NuGet HTTP 缓存，清空该副本的 NuGet 包源，禁止安装器补下载。复验按目标还原依赖、编译独立随机内核、导入工程和检查七个场景。启用 Android 后还会用一次性签名导出并验证 APK。原检出和其中的 NuGet 配置保持原样。
3. 通过后才将新工具目录移到目标位置。已有非空目录只做复验。遇到缺包、目标平台变化、旧缓存含日志或签名文件时，改用新的空目录重新准备。脚本检查已知敏感文件、模板摘要和越界链接。发布前另检查整个环境中的文件、凭据、访问权限和网络配置，见到平台发布成功提示后再从新任务验收。
4. 新任务使用下文的 `dev.sh`。可先运行 `bash tools/cloud/dev.sh run dotnet --version` 核对 10.0.100。开发任务会产生用户状态和编译产物，需要重新发布时从干净检出重新准备。签名备份与口令仅在独立的签名任务中提供。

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
| `python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` | 验证签名检查和资料恢复的失败路径 |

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

## 迁移资料

有资料时执行 `python3 tools/cloud/restore_artifacts.py "$MIGRATION"`。传入普通 ZIP 或解压后的工程、artifacts、p5 目录。分卷归档需先合并或解压。仅恢复 `artifacts/p5/` 下 Steam-Sewers-01、Audit-01 两个目录及原始 P5-07-R9.zip。先在暂存区检查两个 HTML 入口和 [R9 记录](P5-07.md) 的 SHA-256，再核对已存在文件。遇到冲突会停止，重复执行时跳过相同资料。其他内容留在原始包内，常规开发无需该包。

## 自测与复验

2026-12-25 · Linux x86_64。两份 shell 脚本的 `bash -n` 和 `python3 -B -m unittest discover -s tools/cloud -p 'test_*.py'` 返回 0，14 项通过。开发中从既有工具按上表筛出约 2.6 GiB 依赖，用新工作树运行 `python3 -B tools/cloud/prepare.py --check --desktop --android` 返回 0。三种目标还原、随机内核编译、七组场景及 Android 临时签名导出通过，APK 包含 33 个数据文件，临时目录已清理。GitHub Actions 从新检出运行基础准备流程。远端账号发布、发布后新任务和 Android 真机另验。

2026-12-24 · 初次工具链验证。

在独立的 Linux 工程副本中使用已缓存的官方归档和既有 Android SDK，从空 NuGet 目录还原。工具安装、重复运行、随机内核编译、七项 Python 测试和七组场景检查均返回 0。分别验证未提供密钥时清理一次性安装包，以及用恢复的密钥导出 ARM64 测试包的流程。旧包与新包的唯一签名证书一致，v2/v3、运行时与 33 个数据文件验证均通过。迁移工具使用合成样本，实际历史归档与手机真机覆盖安装待复验。

Release 检查请使用上表命令。当前解决方案的 Release 配置将主工程映射到 Debug，直接对解决方案运行 Release 测试会在 `SewerLabTests.B_DisabledProductionRun` 发现调试类型。云端入口改为使用托管测试工程的项目引用，构建日志中主工程应来自 `bin/Release/`。Godot 导出仍使用 ExportRelease。
