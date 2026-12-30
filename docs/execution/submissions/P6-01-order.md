# P6-01-B · 露珠和干枯花瓣的同格顺序

2026-12-30 北京时间 · `refactor` · 产品 `cd2b9a00d7b2ee748e491700c04c267fc98ac46d` · 回退点 `188412bb`。Dot 主任务实施，resume_refs 负责[独立复核](../../acceptance/reports/P6-01-order.md)。本次只改普通地面的放置规则与四项回归，未改物品生成、存档格式、读档排序、回合和界面。

## 重现

- 原版 `0fbf411d` 的 `Heap.drop` 把普通物品放到链表头，合并后也先移除再放置。`Dewdrop` 与 `DriedRose.Petal` 的 `dropsDownHeap` 要求沉底。露珠相并仍只保留一颗，花瓣累加。项目同格列表方向相反，末项是堆顶。原代码把新物及合并后的花瓣都放在末尾，遇到已有露珠则直接返回，遗漏重新放置。
- 战士 301004，满水袋，火把放在 909 高草，英雄从 908 踩过去。自然生成的露珠盖住火把，续局后指定拾取火把被拒。放下花瓣同样会盖住火把。增加各自有无同类旧堆的四种回归。花瓣使用测试夹具给入主包并执行放下，未声称覆盖后期关卡自然投放。
- 修订 `DungeonGameplaySystem.Environment.cs` 的 `AddToGroundHeap`。合并仍保留原实例。放置时，露珠与花瓣插在同格第一项之前，其他物品仍升顶。没有同格物品时追加，不重排其他格。同格已有的错误顺序只在这两类物品再次落下或合并时改变，不批量重排旧存档。商店、坠落中物品、天狗不可拾物和遗包有自身路径。

## 开发验证

Linux .NET 10.0.100，Godot 4.8 .NET。以 `96675936` 隔离副本测试，至 `188412bb` 只变文档，两个文件与提交逐字校验。`bash tools/cloud/dev.sh run dotnet test tests/managed --no-restore -m:1 -c Debug --filter FullyQualifiedName~P303Review_`。新增四项先全败，退出 1，实测均为火把在下。补修后 4/4 通过，退出 0。续局后拾取火把恰好耗时 1，露珠余一，花瓣数量为一或三。

同一构建再执行以下关联筛选，818/818，包含这四项。核 TRX 全部已执行、无跳过。含下水道三路逐输入存读和法杖、神器、投掷、装备等用例。本批的托管结果不代表桌面脚本或整包签收。

```bash
filter='FullyQualifiedName~P303_|FullyQualifiedName~P303Review_|FullyQualifiedName~Artifact|FullyQualifiedName~BombAndUtility|FullyQualifiedName~P304_Lotus|FullyQualifiedName~P404_SameRunAtEveryInput|FullyQualifiedName~P305_Text|FullyQualifiedName~P306Review|FullyQualifiedName~P301_|FullyQualifiedName~P203_|FullyQualifiedName~Throw|FullyQualifiedName~SewerContinuation|FullyQualifiedName~QuestItemTests'
bash tools/cloud/dev.sh run dotnet test tests/managed --no-restore -m:1 -c Debug --filter "$filter"
```

## 本地证据

`artifacts/p6/P3-03-cd2b9a00/` 外层清单 SHA-256 为 `f1589b4293b55ce5d2ba7f32bb88d7b42d7de1d4a716319084ae86185ada2c9e`。开发包含各轮 TRX、命令、补丁和校验。历史与指定提交各自有复核者的原始记录。本机材料不随 Git 上传。

| 复核包 | 件数 | 清单 SHA-256 |
| --- | ---: | --- |
| independent-history | 63 | `66672ff8ed476353ac4252451130a74fcb9df801afba61ff897f1381acd693aa` |
| independent-before | 328 | `e312bd15a48982480bbbbafe6e7891c89c06aeb54d0fdd328b0e4383d4f850ca` |
| independent-final | 84 | `e5fa70ff1732c00f452c56ea182a4f4b4707fbf1146ac2626009eedce448edf7` |

历史原包 63 项，清单摘要 `3cd1897177d7fe7064963cf83477e334f8ea879bbe1ad47f9c52082fbf2143a6`。全量验证后，归档保留源码并用原始清单代替临时探针 Extra.dll。复跑入口需重建私有路径和测试组件，不能把入口语法检查作为运行结果。
