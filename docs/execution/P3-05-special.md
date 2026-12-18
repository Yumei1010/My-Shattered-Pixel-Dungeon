# P3-05 · 神圣法典、万能钥匙、干枯玫瑰和无序魔典

2026-12-18 · Codex · [任务范围和 A/B 用例](../work-packages/phases/p3.md#p3-05) · [专项测试](../../tests/managed/items/SpecialArtifactTests.cs)

原版为 Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Java 路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`，四个神器类均在 `items/artifacts/`。下文区分源码规则、开发用例的预期断言和未覆盖项。执行命令和结果由整包交付记录统一列出。

[动作分派](../../scripts/system/dungeon/DungeonGameplaySystem.SpecialArtifacts.cs)按物品定义和动作共同匹配。资源上限及升级见 [ArtifactRules](../../scripts/world/items/ArtifactRules.cs)，回充见 [ArtifactRules.Charge](../../scripts/world/items/ArtifactRules.Charge.cs) 和 [ArtifactPassives](../../scripts/system/dungeon/DungeonGameplaySystem.ArtifactPassives.cs)。四件的内部等级 L 均为 0–10。m 表示距自然上限还缺的整格数，M 表示能量戒倍率。表内回充为允许回充时每拍的增量，魔能为每份额外充能。

| 物品 | 初始 | 容量 | 自然回充 | 魔能 |
| --- | --- | --- | --- | --- |
| `holy_tome` | 3/3 | min(10, 3+L) | M/(45−m−5×max(0,L−7)/3) | 0.25 |
| `skeleton_key` | 3/3 | 3+floor(L/2) | M/(120−7.5m) | 0.133 |
| `dried_rose` | 100/100 | 100 | 无幽灵时 0.2M，幽灵在场时恢复其生命上限的 M/500，累积严格大于 1 才进位 | 无幽灵时 4，有幽灵时治疗 round(1+L/3) |
| `unstable_spellbook` | 2/2 | 2+floor(0.6L) | M/(120−5m) | 0.1 |

专项测试复用 [EquipmentCommandFixture](../../tests/managed/items/EquipmentCommandFixture.cs)，在第一层布置可控地形，保留正式装备、指令调度和保存加载入口。法典用牧师开局，其他动作使用战士。下文“恢复”指销毁原架构后重新装配并加载存档。

## 神圣法典

原版依据为 `HolyTome.java` 的 `canCast`、`spendCharge`、`TomeRecharge`，`actors/hero/HeroClass.java` 的 `initCleric` 和 `actors/hero/spells/` 的 `GuidingLight`、`HolyWeapon`、`HolyWard`。攻击与护甲结算另见 `items/weapon/Weapon.java`、`items/armor/Armor.java` 的 `proc`。

- **A** 指引之光花 1 格、1 拍，魔法射线命中造成 2–8 点伤害，幸存者获得照明。圣武、圣护分别花 2 格和 1 格，瞬发并各累加 50 拍，基础附加魔法伤害为 2，基础减伤为 1。令 d=英雄等级−1−2L−max(0,L−6)，单次经验为消耗格数×10 再乘 d 非负时的 1.1^d 或负值时的 0.75^(−d)，四舍五入。达到 50(L+1) 扣除阈值升一级。
- **A/B** `TomeSpendsOnlySuccessfulCastsAndCarriesExperienceAcrossResume` 拒绝自瞄和余额不足的施法。圣武后接指引之光，恢复后应有 0 格、30 经验，照明仍在。补入 2 格连用两次圣护，升至 +1、容量 4、经验清零，恢复后圣护剩 100 拍。
- **边界** 只接入基础三法术。离身施法、进阶职业及天赋不在此样本中。照明用长持续状态表示，专项用例未逐一核对附魔、刻印、魔力戒倍率和所有命中来源。

## 万能钥匙

原版依据为 `SkeletonKey.java` 的 `targeter`、`gainExp`、`placeWall`、`KeyWall`、`KeyReplacementTracker`，`actors/hero/Hero.java` 的 `onOperateComplete` 和 `items/keys/Key.java` 的 `doPickUp`。项目的[钥匙动作](../../scripts/system/dungeon/DungeonGameplaySystem.SkeletonKey.cs)只接受已造访或已测绘的非自身格，每次成功耗时 1 拍。

| 相邻目标或方向 | 消耗 | 经验 | 结果 |
| --- | --- | --- | --- |
| 铁门 | 1 | 3 | 非封层时开锁 |
| 上锁宝箱 | 2 | 4 | 释放箱中原物品 |
| 水晶门或水晶宝箱 | 5 | 7 | 开门或开箱 |
| 普通门或敞开的门 | 2 | 2 | 推离占位者后封门，无可用落点时拒绝 |
| 自己封的门 | 0 | 0 | 还原普通门 |
| 其他可施放方向 | 2 | 2 | 持续 10 拍，直向最多 3 格，斜向最多 5 格 |

- **A/B** `KeyCanRelockForTwoAndReopenForFreeAndOnlyLevelsAboveThreshold` 拒绝锁住的出口。两次封门累计 4 经验仍为 +0，恢复后开铁门达到 7，严格大于 4+L 才升级，余 3 经验。神器替代实钥后只按本层剩余锁数回收多余钥匙，保留其他深度的钥匙。
- **A/B** `KeyOpensChestAfterCheckingCost` 分别以少一格和恰足余额开两类宝箱，恢复后核对原奖励编号。`SpectralWallCoversAndRestoresActualTerrainAfterResume` 保存直向和斜向墙，按恢复后的剩余拍数等待，水面应复原。
- **边界** 项目以原地形和倒计时保存墙，地形仍为墙才恢复。施放和读档共用 [CanCover](../../scripts/world/items/SkeletonKeyRules.cs)。出入口、井、植物和陷阱不覆盖，以免丢失独立状态。原版动态阻挡层、特殊支线层和推挤的全部排列未逐一对照。原版受诅咒时使用实钥有 5/6 概率失败，耗 2 拍并额外消耗 4 饥饿值，专项用例未统计概率。

## 干枯玫瑰与花瓣

原版依据为 `DriedRose.java` 的 `execute`、`roseRecharge`、`GhostHero`、`WndGhostHero` 和 `Petal.doPickUp`，`actors/mobs/npcs/DirectableAlly.java` 的 `directTocell` 以及 `actors/mobs/Mob.java` 的 `holdAllies`、`restoreAllies`。项目将[幽灵行动和换层](../../scripts/system/dungeon/DungeonGameplaySystem.DriedRose.cs)放在地牢系统，装备归玫瑰实例持有，召唤实体只读取装备属性。

- **A/B** 完成悲伤幽灵任务后开放召唤、指挥和配装。召唤要求佩戴、无咒、充满且有邻格可用，耗 1 拍并清空充能。幽灵生命上限 40+10L，基础攻击技巧为英雄等级+9，防御技巧为英雄等级+4，力量 S=13+floor(L/2)，徒手伤害为 1 至 S−8。指向英雄为跟随，指向可见敌人为攻击，其余为驻守，均不耗时。卸下或驱魔时每次幽灵行动扣 1 点生命。受诅咒的玫瑰每拍有 1/100 概率尝试召唤怨灵。
- **A/B** `RoseDirectsOnePersistentGhostAndUnequippingCausesAttrition` 从 +2 召唤 60 生命的幽灵，重复召唤无效，驻守目标可恢复。改为跟随后下楼，恢复时核对同一实体编号，卸下后检查生命下降。
- **A/B** `RoseRequiresQuestChecksStrengthAndTransfersEachItemExactlyOnce` 检查任务前置、超重板甲和带纹章护甲拒绝。匕首、皮甲交给幽灵后离开英雄容器，恢复后可取回原编号。[CanWear](../../scripts/world/items/GhostEquipmentRules.cs)同时约束已知无咒、非专属、无纹章、实际力量需求及未鉴定时的基础力量需求。
- **A/B · `rose_petal`** [拾取入口](../../scripts/system/dungeon/DungeonGameplaySystem.Artifacts.cs)检查英雄是否持有玫瑰，允许放在背包。每片升一级，已有幽灵时同步上限并回复 8 点生命。满级仍消耗花瓣。`RosePetalRequiresOwnershipUpgradesOnceAndConsumesAtCap` 先检查无玫瑰时花瓣留在地面，再从 +9 拾取两片，恢复后仍为 +10，背包和地面都没有多余花瓣。
- **边界** 开发用例显式设置任务完成标志。正式任务流程、幽灵对话、全部装备特效与寻路排列未验证。原版 `levels/RegularLevel.java` 的 `createItems` 在任务完成且玫瑰已鉴定、无咒时，按 ceil((floor(深度/2)−已投放数)/3) 补投花瓣，累计最多 11 片。正式投放不由本包样本证明。

## 无序魔典

原版依据为 `UnstableSpellbook.java` 的 `setupScrolls`、`doReadEffect`、`itemSelector`、`ExploitHandler`，`items/Generator.java` 的 `Category.SCROLL` 及 `items/scrolls/` 下的 `Scroll`、`InventoryScroll`。项目的[页序和抽取规则](../../scripts/world/items/SpellbookRules.cs)共用默认权重。鉴定 6、祛邪 4、镜像、充能、传送各 3，催眠、地图、盛怒、惩戒、恐惧各 2，嬗变 1，合计 30，升级权重为零。

- **A/B** 初始页序按权重无放回抽取并剔除嬗变。只能加入前两页对应的已鉴定普通卷轴，每次消耗一张、2 拍，升一级。`SpellbookOnlyConsumesIdentifiedFrontPairAndPreservesPageOrder` 拒绝第三页，向第二页交一叠中的一张，恢复后核对余量和页序。`PageValidationRejectsDuplicatesAndUnsupportedScrolls` 拒绝重复、升级和嬗变页，满级允许空表。
- **A/B** [阅读](../../scripts/system/dungeon/DungeonGameplaySystem.Spellbook.cs)要求非失明且有充能。抽到嬗变重抽，鉴定、祛邪和地图各有一半概率重抽。先扣 1 格，若已加入该卷且还有充能，可再花 1 格选异域效果。两种效果都不消耗背包卷轴，也不解锁卷轴知识。
- **A/B** `EmpoweredReadingCannotRerollLearnOrConsumeTwice` 定位单局随机流的充能卷抽样区间，等待和非法选项均不得改变抽取结果。恢复后普通与异域分支分别剩 7 格、6 格，重复提交无效。`AnonymousRemoveCurseHasNoSecondCostOrKnowledgeLeakWhenCancelled` 在祛邪选物时恢复再取消，结算 1 拍，保留第一次扣费。`CursedBookBlocksOrdinaryScrollButCanBeCleansed` 检查诅咒阻止普通读卷且允许祛邪。
- **边界** 初始页序在实验室用样本种子，直接创建时默认用实例编号，嬗变生成和阅读使用单局流，未对齐原版整局抽样顺序。原版退出选择时转为普通效果，项目保存已付费的待选结果，恢复后可继续选择。专项用例覆盖充能和祛邪的代表路径，未遍历所有普通、异域卷轴及跨层分支。
