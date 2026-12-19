# P3-09 逐项覆盖审计 · 首轮自测

首轮五表按 `git show 2453fba:docs/execution/p3_09/文件名.tsv` 查看。文中同名表链接随修复更新，最终结果见[交付](submissions/P3-09.md)和[单人复验](../acceptance/reports/P3-09.md)。

2026-12-19 · dev · Codex · **A 未通过，B 完成受控复跑。** 保持 Ready 已领取，未提交验收。P3-10 仍为 Planned。

接手 bd1a07d，工作区干净。[P3-07 R1](../acceptance/reports/P3-07.md) 的复验基线 fb9b2d1 到接手点只有文档变化。7d04769 领取，72ca875 新增用例，bb4ab42、5886056 实现审计工具与自测。V 限 tests/managed、tools/verify/items 和本包文档。未改产品、原版或冻结清单。以下为执行者自测，无独立验收结论。

## P3-09-A

| 核对对象 | 结果 | 可复查材料 |
| --- | --- | --- |
| 原版分区 | 372 类，目录内 287、目录外可用 17、排除 68。304 个可用类另有 30 个行为变体 | [排除依据和 blob](p3_09/excluded.tsv) · [P1-02 R2](../acceptance/reports/P1-02-R2.md) |
| 定义与归属 | 334 个不同 ID 全部有主归属。旧映射 90，另外 244 条。328 个运行时定义双向匹配，普通与注魔魔杖共用定义 | [逐 ID 记录](p3_09/items.tsv) · [工厂、投放与存读](../../tests/managed/items/ItemAuditTests.cs) |
| 行为 | 334 条关联到两构建通过的用例。另查 74 条装备生命周期、48 项修饰器、39 个具体配方的正反例，排除 2 个抽象配方 | [原版动作和变体条件](../research/item-catalog.md) · [配方输入与使用](P3-07-progress.md) |
| 开发投放 | 329 项可直接投放，5 项按清单 ID 投放会拒绝 | [逐 ID 记录](p3_09/items.tsv) 中的 StateRequiresHost |
| 正式获取 | 599 条来源中 471 条有规则或样本证据，128 条 OPEN，涉及 118 个 ID。56 个 ID 尚无完整来源证据 | [来源表](p3_09/sources.tsv) |
| 非炼金转化 | 23 种规则展开为 296 条输出关联，279 条有证据。17 条缺口均属饰品嬗变，已包含在来源缺口中 | [转化表](p3_09/transforms.tsv) |

运行时定义数按 ItemCatalog.All 计算。P1-02 的 csharp_implemented 字段仅描述冻结时点。动作声明在原版继承链核对，当前执行证据按用例的实际断言计。装备逐件数值和神器逐件生命周期有专项，不能据此推断每个原版动作、职业能力或 UI 分支均已等价。

### 开发投放

战士 301004，一层，ground，none。SewerLab.ReplayAsync 记录格号与投影，销毁后用正式模块加载 sewer 存档，再提交 MoveTo。326 项从地面移除。已有绒布袋、缺少玫瑰的花瓣和缺少沙漏的沙袋留在地上，无重复归属。首轮强制断言全部拾取导致三例失败，修正预期后通过。合法条件分别由 P301_AutoSortSplitTransferAndStaleReferences、RosePetalRequiresOwnershipUpgradesOnceAndConsumesAtCap 和 P305_AB_SandBagNeedsUncursedHourglassAndStopsAtCap 覆盖。

以下五个 ID 均以 NotSupportedException 拒绝。已有宿主动作证据，直接投放要求仍待处理。修复宜让开发入口准备合法宿主及必要前置，避免向正式物品表加入可套娃的背包或无位置的返回锚点。

| ID | 实际状态 | 对照用例 |
| --- | --- | --- |
| backpack | HeroBelongingsState 根容器 | Starter、P301_FullContainersMergeFallbackAndAtomicFailure |
| lost_backpack | 复活遗包及内部真实物品 | P303_ResurrectionSelectionAndBagRecovery |
| broken_seal__glyph | 纹章实例上的刻印 | WarriorMirrorInscription、PrimaryItem |
| beacon_of_returning__set | 返回晶柱与 Hero.Alchemy.Beacon | P307_FromIngredientsThroughUse、BeaconReturnsToOriginalFloorAndCell |
| reclaim_trap__stored | 陷阱晶柱与 Hero.Alchemy.Trap | P307_FromIngredientsThroughUse，配方 reclaim_trap_recipe |

### 可复现的产品差异

均对照 [4.0.3 固定提交](../provenance.md) 0fbf411d7e785c4cd99e2459d5361e2c534d65f6。原版只读。样本见 [AcquisitionAuditTests](../../tests/managed/items/AcquisitionAuditTests.cs) 与 [双构建观测](p3_09/observed.tsv)。

| 输入 | 原版预期 | 当前结果和责任入口 |
| --- | --- | --- |
| GooLoot，战士 301004，逐层下到 5 层，相邻 Goo 设为 1 HP、0 防御后击杀 | Goo.die 在死亡格掉落磨损钥匙，邻近可通行格掉落 2/3/4 个黏咕球，概率 60%/30%/10% | 检查全层新增散落物，格 489 有升级卷轴、治疗药剂、100 金和财富戒指。未掉钥匙或黏咕球，出口直接解锁。DungeonGameplaySystem 的 Boss 死亡结算，D/G |
| TrinketScroll，盐块和一张嬗变卷轴，UseItem 指向盐块 | ScrollOfTransmutation.changeTrinket 重新选不同饰品，保留等级、鉴定和诅咒 | 盐块未变，卷轴未消耗。ScrollRules.CanTransmute 未接受饰品，I/D。触媒四选一覆盖 17 件，无法替代此来源 |
| FloorSources，种子 0–47，1–4 层普通掉落 | Generator.Category.WAND 有 13 种候选 | ItemCatalog.AllWandIds 只注册 7 种，缺酸蚀、腐化、灵壤、再生、注魂、哨卫。TransmutePool 经正式命令抽到全部 13 种。G/I |
| Starter，六职业各一次新局后重载 | HeroClass.initHero 通用开局发绒布袋 | 仅战士持有，HeroBelongingsState.InitializeStarterEquipment，I/D。非战士完整成长仍按路线延后 |

### 其余缺口如何判定

OPEN 表示缺独立来源证据。缺失实现、受控测试不足、后期内容和清单关联过宽需分别处理。单个样本未抽中不能证明候选不存在。

- 37 条 generator 涉及 11 件神器、11 条食物、6 种法杖、9 条一阶装备。装备区域权重对一阶为零，须核对直接类别抽取及条件，不能为消除缺口提高普通楼层的权重。已有固定口粮投放不证明食物池和节日选择。
- 23 条商店来源，另有出售、房间、遗物、任务发放、挑战、职业天赋、怪物与 Boss 掉落等。已验证食人鱼掉生肉，清单把多只怪物合写成一条，保留 OPEN。受控交付、捡起或使用无法证明生成。
- 清单的 blandfruit 只列 cook_fruit，实际该配方使用生果并产出熟果。带刻印纹章、注魔魔杖和受祝福十字架继承基础来源。应复核变体形成条件，再决定对应初始或奖励证据。原版 ShopRoom 还会出售 Alchemize，清单中 alchemize 只列配方。599 是冻结来源行数，不能当作原版所有路径的上限。
- [任务规格](../work-packages/phases/p3.md#p3-09) 要求正式来源先有独立规则测试，P3-10 依赖 P3-09。需在上游单独安排缺失的来源规则及测试，再由 P3-10 处理整层串接与随机续流。不能用后继包计划抵扣当前缺口。

## P3-09-B

26 族均在 Debug 和 Release 复跑，逐项定位见行为列。B_DisabledProductionRun 在 Release 检查 SewerCase、SewerLab、PrepareCommand、嵌入清单缺席，两构建按同一正式新局指纹检查随机续值。测试宿主单独加载 JSON。两次 [664 条观测](p3_09/observed.tsv) 的来源、ID、样本集合一致。

装备使用初始流 123、抽样流 456，按深度 1、6、11、16、21 对应区域各 2,000 轮。另用种子 301004 生成 6、10、11、15、16、20、21、26 层，记录地面物品。后期仍是通用楼层，无法据此证明商店、各区专属房间、Boss、文献、遗物与结局。任务复用 P308_Ritual 的 8 层元素掉余烬、P308_MineAndSmith 的 12 层矿区取金、P308_Mirror 的 17 层奖励。完整流程留待区域接入。

## 复跑与交接

[标准命令和字段](../../tools/verify/items/README.md) 可用两个新 TRX 重建表格。本次本机 .NET 10、PowerShell、Python、JDK。原始日志和 TRX 位于忽略目录 artifacts/p309。未改场景、线程或产品生命周期，未运行 Godot、图形窗口与远程 CI。

| 操作 | 退出码与结果 |
| --- | --- |
| verify_catalog.py 使用 c06babd 的定义文件，audit_actions.py | 均 0。双次 JVM 与快照 SHA-256 均为 ac63ed1988808c5a85af5f9e7241b624ed7d28229801f1c41c01fb73bd8901aa，清单 9138ead9cde5a773596f783ad6a26e6df84d634998937b9cfc54370317ee2f4f。334 条动作声明对照无差异 |
| verify_catalog.py --skip-jvm 默认入口 | 1。旧验证器读取单文件 99 个常量，预期 90，基线已有差异 |
| dotnet test tests/managed --no-restore | 初版 Debug 全量 3090/3090，0。此后补双向映射、符石池、神器耗尽及扩大 Goo 取样范围 |
| 标准命令的 Debug 过滤器，Release 全量 | Debug 2258、Release 2590，均 0 |
| 两构建追加 --filter FullyQualifiedName~SourceBoundaryTests | 各 7，均 0，分别保存为 Debug-boundary.trx 和 Release-boundary.trx。与主报告无重叠 |
| python -m unittest discover -s tools/verify/items -v | 5/5，0 |
| python tools/verify/items/audit.py artifacts/p309 --split-boundary | 两次均 1，输出五表逐字节一致。输入为 Debug 2265、Release 2597。存在投放和来源缺口 |

下一步按来源表分派开发入口 T、物品和转化 I/D、投放与奖励 G/D 和清单 R 的修订。本包 V 不改产品，不代替上游独立复验。
