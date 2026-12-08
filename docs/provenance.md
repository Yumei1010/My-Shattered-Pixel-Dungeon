# 来源与固定基线

记录日期：2026-12-08。

| 来源 | 固定快照 | 本轮使用范围 |
| --- | --- | --- |
| [Bladesmith-2048](https://github.com/Yumei1010/Bladesmith-2048) | `5edb5889410c8dfbe64b5d2997e8cb39cfea86c7`，本地 `feat/ui-infrastructure` | 已确认架构方向、启动接线和命令分发的参考；复用两份日志提供者源码及 Ark Pixel 字体 |
| 旧 My-Shattered-Pixel-Dungeon | `ed8ac492004ef830c32e27d0d408a43c45a8db34` | 仅作归档；未将旧游戏算法、未完成功能或旧知识库复制为新实现 |
| [Shattered Pixel Dungeon](https://github.com/00-Evan/shattered-pixel-dungeon) | 本地研究副本 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，版本 4.0.3 / code 932 | 已静态研究核心链路并记录源码身份；未移植其 Java 源码或游戏素材，尚未运行 JVM oracle；正式复刻目标版本仍待产品决策 |

Bladesmith 工作区存在尚未提交的 UI / 样式修改。本轮读取其文档与基础设施，复用文件取自上述提交已跟踪且无本地修改的文件，没有改动来源仓库，也没有复制其棋盘业务或未提交样式。

## 基础设施

`scripts/framework/logging/CompositeLoggerFactory.cs` 和 `SessionFileLoggerFactoryProvider.cs` 改编自 Bladesmith 同路径文件，仅更换命名空间；保留其 [Apache License 2.0](../LICENSES/Apache-2.0.txt)。其余启动、命令、页面和测试代码为本轮按当前范围重新编写；命令最终异常观察的设计参考 Bladesmith `scripts/framework/command/CommandDispatchExtensions.cs`。

NuGet 的 Godot.NET.Sdk、GFramework 及测试依赖版本见 `.csproj`；它们各自的上游许可仍适用，不因本仓库许可证改变。

## 字体

Ark Pixel Font，由 TakWolf 制作，12px 比例宽度简体中文子集，版本 2026.11.10；从 Bladesmith `assets/fonts/` 原样复制字体及许可。

- 文件：`assets/fonts/ark-pixel-12px-proportional-zh_hans.ttf`
- SHA256：`0db0854c854ac586bc20cfc64b53e7f1bd7dabc15ab7156d1f78c7398b86c1bc`
- [来源](https://github.com/TakWolf/ark-pixel-font)、[SIL Open Font License 1.1](../assets/fonts/LICENSE.txt)

## 后续原版移植

原版 Java 源文件保留 Pixel Dungeon / Shattered Pixel Dungeon 的版权与 GPL-3.0-or-later 声明。后续移植时记录原文件路径、固定提交和修改说明；引入美术、声音、文本时保留相应来源与许可，不把第三方字体或原版资源称为自有资源。

旧版资源当前保留在归档分支与外部工作区备份中；需要某项资源时按固定版本重新导入并记录，避免一次复制全部资源掩盖实际使用范围。
