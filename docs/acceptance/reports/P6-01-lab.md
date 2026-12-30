# P6-01-B · P2-05 独立复验

2026-12-30 北京时间，`refactor`。独立复核人为 resume_consumables。Dot 主任务依据回执整理。[指定提交、角色、命令和证据](../../execution/submissions/P6-01-lab.md) · [历史记录](P2-05.md)。本次 P2-05-A、B 的开发入口、托管构建隔离和命令行分项 **Accepted**。

## P2-05-A · 投放与回放

- 初版 `3b6f80c4` 仅叠加 `ec3f2daa` 的反例测试。5 项中 4 项按预期失败，保存后续跑通过。复合地形被错解为 Empty，before、backpack 和 ground 三种冲突合堆丢失诅咒，数量 2、cursed 为 false。旧 CLI 也会写入错误结果。首次外部核验先拦住配置差异，调整私有检查的预期后另起目录重放。
- R1 `ec3f2daa` Debug 21/21，产品 `ddbb62cb` Debug 36/36，均退出 0。前者为 88 个定义 × 5 层，现版为 328 个定义 × 5 层，含前者全集。334 条目录中 5 个状态由宿主承载，329 个直接 ID 中两种魔杖形态共用一个定义。另核 6/6 双向定义与宿主状态。使用种子 20260505，神器样本 0。实际经 ApplicationModule、PrepareCommand、SubmitHeroIntentCommand、SaveActiveRunCommand 和 LoadSavedRunCommand，验证楼层、投放、等待与读回。
- 两版各自在新目录执行示例和配置回放，均退出 0。各自的随机栈、背包、全部楼层相等。五层目标 165，力量 11，药剂余 1，1 回合，Accepted。所选实例分别为 113 和 89，按同版比较。另有读档后饮用、七级水格、法师预穿诅咒板甲、零充能、拾取与丢弃样本。

## P2-05-B · 关闭和拒绝

- R1 与现版 ExportRelease 各 1/1，均退出 0。反射检查无 SewerCase、SewerLab、私有 PrepareCommand 和内嵌 SewerLab.Catalog。两个配置下的同版本普通开局、等待、地形、可见物、背包、楼层种子、随机栈及下一值符合各自测试固定摘要，现版还核了绒布袋快捷状态。独立字节查验最初误匹配 SewerLaboratoryPage，改查标识尾界后通过，原反射断言未改。
- 两版 CLI 正式配置构建均退出 1，含 `Sewer lab requires Debug`。R1 14 项非法输入、现版 12 项均退出 1 且无文件增加，合成哨兵未动。adrenaline_dart 已接入，现版可投放。战士初始背包已无旧版治疗药剂堆，三种原合堆输入改为保留单瓶及诅咒状态，当前合堆拒绝另有法师用例。
- 分项覆盖已有定义和上述动作、托管与 CLI 写入路径。未据此签收所有物品行为、Windows 正式包或其他平台。沿用[阶段退回边界](P6-01.md#p6-01-b-未决项和复验顺序)。
