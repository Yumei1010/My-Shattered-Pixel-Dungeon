# P6-01-B 第 4 项 · P2-05 开发入口与正式隔离

2026-12-30 北京时间，`refactor`。[任务与边界](../../work-packages/phases/p2.md#p2-05) · [原交付](P2-05.md) · [历史单人记录](../../acceptance/reports/P2-05.md) · [本次独立复核](../../acceptance/reports/P6-01-lab.md)。

## 基线与责任

Dot 主任务核对分支、历史、命令、证据和下游范围，resume_consumables 独立复核 P2-05，未参与所验产品和原测试实现。其 R13、R14 是后续药剂、卷轴参考资料修订，不在本次三个指定提交内。仅补证据，未改产品。撤回本批交接资料不影响 `ddbb62cb`。

| 版本 | 归档与输入 |
| --- | --- |
| 初版 `3b6f80c4feecf1622f0cdbec2368495d1390d47e` | 核验 3,649 份文件，仅替换为 R1 的 [SewerLabTests](../../../tests/managed/run/SewerLabTests.cs) 重放反例。保留原 CLI 行为。 |
| 历史 R1 `ec3f2daa2210ba0a756c6a569028f573d158ddf7` | 3,650 份文件，Godot.NET.Sdk、GodotSharp、Debug 的 GodotSharpEditor 均为 4.7.2，GFramework.Core 0.7.1。 |
| 当前产品 `ddbb62cbe9c0b0888073269bd893bc0d0ea0b918` | 4,442 份文件，Godot 同组 4.8.0，GFramework.Core 3.8.0。以该提交自己的 Debug 内嵌清单为准。 |

Linux x86_64、.NET SDK 10.0.100。历史版两次离线 Debug 还原缺少 GodotSharpEditor 4.7.2，NU1605 阻止混用 4.8。独立目录从 NuGet 官方源取得精确 4.7.2，检查包签名和依赖，SHA-256 `5f6f6bc263de6c343cc174364e828ef3d13ba845dd14e049fa83677b6a075acb`。仅私有包源重试。未改项目依赖或个人环境。

## 重放入口

- 用 `git archive` 分版本解包，分别隔离 HOME、CLOUD_HOME、TMPDIR、SPD_SAVE_DIR 和合成哨兵。初版在替换单个测试文件后按 `RejectCompositeTerrain`、`RejectLossyMerge`、`A_ContinueFromSave` 过滤。R1 与当前产品分别运行 `dotnet test tests/managed -m:1 -c Debug --filter FullyQualifiedName~SewerLabTests` 以及 `-c ExportRelease`。配置直接传给项目。现版补跑双向定义及宿主状态 6 项。
- 对两个配置分别执行 `dotnet build tests/sewer_lab`，Debug 运行示例，再用其生成的 case.json 在空目录回放。逐条输入、退出码、目录前后差异及合成存档见归档的 cli-*、REPLAY.md、scripts 与 proof-final.log。正式配置按设计拒绝构建该工具。
- 本机隔离归档 `artifacts/p6/P2-05-ddbb62cb/` 的 SHA256SUMS 摘要为 `b3c7acbb4ff539ccd6722f91e78c7919a85017b9e5baf9e364dfece64b35162b`。先运行 `sha256sum -c SHA256SUMS`，在新临时目录解开 independent.tar.gz 后再核 195 项，内层清单摘要 `b2775f5233f2917987d9925528e9ee881f69c4bb3178a2a8e875c039b5c8f523`。归档不随仓库推送，异机按上述版本重建。
- 已有全量 3846 / 3304 仅用于按名称核对专项集合。这里未复跑历史 Windows 图形宿主，未使用发布签名、导出安装包或访问个人存档。P6-01 其余条件见[退回清单](P6-01.md#p6-01-b-退回清单)。
