# P6-01-B · 神器名称、日志与材料反馈修订

2026-12-30 北京时间，`refactor`。产品 `96675936`，回退点 `67a0b052`。resume_refs 在隔离树实施，Dot 集成，resume_consumables 独立复核。见[历史行为、首轮退回及复验](../../acceptance/reports/P6-01-names.md)。

## 改动与边界

对照 `0fbf411d` 的 `ChaliceOfBlood.java`、`DriedRose.java`、`TimekeepersHourglass.java` 和原版语言资源。修正模型简中名为蓄血圣杯、骷髅钥匙、干枯花瓣、一包魔力流沙。补齐沙袋在物品显示中的嵌套翻译键。花瓣此前已有翻译键，修的是模型回退名。

- 拾取花瓣和沙袋时记录缺失、强化、已满和诅咒拒绝的对应提示。玫瑰满级继续拾取走 no_room。沙漏 4 → 5 使用 maxlevel，额外构造已 5 级继续拾取的输入时，沿用本项目等级上限、容量 10 和消费材料规则并提示已满。原版没有这个保护分支。
- 血祭保留原受伤提示。最终死亡才写死亡提示，避免在十字架复活时误报死亡。未变动附魔、升级、扣时或读档结算。
- `AdventureAction` 末尾追加 8 项，保留原枚举值和存档字段，现版仍检验定义范围。旧客户端可能拒绝包含新增日志值的新版存档。回退到旧提交时应使用回退点副本，不能将当前测试结论解释成旧客户端前向兼容。

## 开发复现

1. `19dda743` 至 `67a0b052` 对 8 个涉及文件做等字节核对。以原版中文键和工程译文互查 13 件神器与两件材料，修订前四个模型名有差异，`96675936` 已为零。关联源文件路径见 `git diff --name-only 67a0b052 96675936`。
2. Linux .NET 10.0.100、Godot 4.8 .NET。`bash tools/cloud/dev.sh run dotnet test tests/managed -c Debug --filter FullyQualifiedName~P305_Text`。同名 17 项在旧逻辑下 15 败，2 个十字架对照通过。修订后 17/17，含这组的开发复测 155/155。首版 Python 辅助程序与标准库重名，改名后重验，保留失败日志。
3. Dot 对 `a8031a8b` 隔离归档应用同一份补丁，核对全部 8 个摘要。Debug 关联 396/396，含神器、消息、死亡、存档、战士和当时的 58 个莲花用例。因收到两次莲花返工，正式提交含新增 7 项，以独立复核的同名对照为准。

## 归档

本机 `artifacts/p6/P3-05-96675936/`，只保存验证材料，不随 Git 上传。`dev.tar.gz` 含集成测例的命令、退出码和 TRX。其余包逐一核对内容和归档前后摘要。嵌套包数量按原始记录计，其清单摘要取封装层 `SHA256SUMS`。

| 材料 | 件数 | 清单 SHA-256 |
| --- | ---: | --- |
| independent-history | 408 | `01811a1edcf60c20023604cc3a3a7c55d01decdc4ca452a38b1883a3aa328c1b` |
| independent-warrior | 34 | `74bcef829a820dd5af74c9db566034cc72a945c9557ec713ff76731ad2ddd837` |
| independent-before | 77 | `c7f6bffd85f19cad2e5203083a097d2680fd74d1043175e6993b5ee0669cae3d` |
| independent-edges | 127 | `55cfdf0f3ac012102fb8ac8a74648d09c9e3906efcd11190f2a7e35194c89449` |
| implement | 97 | `523dee66825c3171be2396f9c5a56ce1db75d2565b34dd899380bc8b5c5641d3` |
| independent-final | 279 | `c454bd1de3a5805372241040393f191bcd63d15c2a12b30b128ca9fe10b7c1f6` |

外层清单 SHA-256 为 `a7b5146a903b4ed1db05653f9b1fcf41f588258f55adf4463f90f2d7f2e0e31a`。末包 `REVIEW.md`、`raw.tar.gz` 和明细表对应原退回与本次复验。新增的通用穿戴日志跨语言检查另跟进，未算入此清单。新实例应按提交、输入和受检场景重跑。
