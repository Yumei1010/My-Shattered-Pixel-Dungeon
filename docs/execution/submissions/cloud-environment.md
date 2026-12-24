# 云端开发环境

2026-12-24 · 维护者指定的开发工具任务。Codex 在 `codex/android-device-test` 从 `fec7a4d` 接续，工具提交 `88d2287ea006e7f8294ba06b3212b9eaf7853820`。沿用项目既有规则、素材和 Android 预设。P5-07 仍待独立验收。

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
- 在 Codex Cloud 准备可复用环境时，选择包含上述工具提交的分支。先跑 setup 和 smoke，按需要加入导出模板。仅使用干净的准备目录，检查安装日志、仓库和配置后保存为私有环境。将私钥、恢复口令、用户档案和实录留在环境快照之外。新任务的工作树各自独立。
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

在独立的 Linux 工程副本中使用已缓存的官方归档和既有 Android SDK，从空 NuGet 目录还原。工具安装、重复运行、随机内核编译、七项 Python 测试和七组场景检查均返回 0。分别验证未提供密钥时清理一次性安装包，以及用恢复的密钥导出 ARM64 测试包的流程。旧包与新包的唯一签名证书一致，v2/v3、运行时与 33 个数据文件验证均通过。迁移工具使用合成样本，实际历史归档与手机真机覆盖安装待复验。

Release 检查请使用上表命令。当前解决方案的 Release 配置将主工程映射到 Debug，直接对解决方案运行 Release 测试会在 `SewerLabTests.B_DisabledProductionRun` 发现调试类型。云端入口改为使用托管测试工程的项目引用，构建日志中主工程应来自 `bin/Release/`。Godot 导出仍使用 ExportRelease。
