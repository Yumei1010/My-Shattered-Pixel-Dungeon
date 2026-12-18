# P3-05 · 沙漏、斗篷、锁链、袖章与护符

2026-12-18 · Codex · [任务范围与 A/B](../work-packages/phases/p3.md#p3-05) · [逐项清单](../../tools/reference/items/item-catalog.json)。本页列出固定源码规则、开发样本和预期断言。执行命令、结果及整合提交随整包记录。

## 对照入口

Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。下列 Java 路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`，神器类位于 `items/artifacts/`。`Artifact.java` 的 `visiblyUpgraded` 将内部等级 L 按上限换算为显示等级 0–10，`rechargeSpeedMultiplier` 使用能量戒倍率。自然回充受封层、驱魔和诅咒限制。`actors/buffs/ArtifactRecharge.java` 按剩余时间给予魔能回充，表中列单份魔能的增量。f 为英雄本次获得经验除以升级前的经验需求，m 为自然充能上限减当前整格充能。

[TimeArtifactTests](../../tests/managed/items/TimeArtifactTests.cs) 复用 [EquipmentCommandFixture](../../tests/managed/items/EquipmentCommandFixture.cs)，默认一层战士、种子 301004。测试以正式物品工厂准备实例，经 `SubmitHeroIntentCommand` 发起穿戴、动作和移动。下表用例名以 `P305_A_`、`P305_B_` 区分两组。文中“恢复”指保存后销毁原架构、重新装配并加载，随后从新模型读取断言。

[动作与计时](../../scripts/system/dungeon/DungeonGameplaySystem.TimeArtifacts.cs) 读取装备实例的 [ArtifactState](../../scripts/world/items/ArtifactState.cs)。冻结按英雄单次动作的实际耗时结算，斗篷与感知跟随逻辑时钟。冻结与迅捷蓟气泡共用[延迟踩踏](../../scripts/system/dungeon/DungeonGameplaySystem.PlantsAndEntities.cs)的释放路径。两者分别保存待处理格，避免同一笔移动同时扣两份时间。[锁链与偷窃](../../scripts/system/dungeon/DungeonGameplaySystem.ArtifactTargeting.cs)在修改位置或抽取奖励前检查目标，[护符](../../scripts/system/dungeon/DungeonGameplaySystem.Foresight.cs)复用扇形射线、地形揭示与视野。五件的基础容量和升级见 [ArtifactRules](../../scripts/world/items/ArtifactRules.cs)。

## P3-05-A · 专属机制和样本

| 主条目与源码 | 资源和成长依据 | 开发用例与断言 |
| --- | --- | --- |
| `timekeepers_hourglass` · `TimekeepersHourglass.java` 的 `hourglassRecharge`、`timeStasis`、`timeFreeze`，`actors/Char.java` 的 `spendConstant` | 初始 5/5，上限 5+L，内部满级 5。自然每拍 1/(90−3m)，魔能 +0.25。静止消耗至多 2 格，每格 5 拍；冻结启动扣 1 格并预付 2 回合，余时小于 −0.001 才再扣 1 格。 | `StasisResumesWithoutRepaymentOrNegativeEffects` 从 1、2、5 格分别静止 5、10、10 拍，恢复后不重复扣费。 `FreezeOnlyPaysAtStartAndWhenTimeCrossesZero` 从 2 格冻结，踩陷阱、等待，余时为零仍有 1 格。恢复后再走两拍，世界时钟未走，最后一拍释放陷阱。 |
| `cloak_of_shadows` · `CloakOfShadows.java` 的 `cloakStealth.act`、`cloakRecharge`，`actors/buffs/Invisibility.java` 的 `dispel` | 初始 3/3，上限 min(10,3+L)。未激活时每拍 1/(45−m−5×max(0,L−7)/3)，魔能 +0.25。每次扣费按英雄与目标等级之差 d 累积经验，目标等级为 1+2L+max(0,L−6)。d 非负取 10×1.1^d，负值取 10×0.75^(-d)，四舍五入。达到 50(L+1) 升一级。 | `CloakExpendsLastChargeForFourTicksAndLevelsExactlyOnce` 从 40 经验、1 格充能开启，1 拍后升至 +1，容量 4、剩余 0、计时 4。等待后恢复，搜索耗费两拍，再过一拍解除，随后才自然回充。 |
| `ethereal_chains` · `EtherealChains.java` 的 `caster`、`chainEnemy`、`chainLocation`、`chainsRecharge`，`actors/hero/Hero.java` 的 `earnExp` | 初始 5，自然上限 S=5+2L，内部满级 5。自然每拍 1/(40−2m)，低于 2S 时魔能 +0.5。获得英雄经验时回充 6f，超过 S 后按 S/当前整格数折减。经验增加 round(100f)，严格大于 100(L+1) 才升级。 | `ChainPullPassesAnIntermediateWallButNeedsAConnectedDestination` 先拒绝封闭区域、扎根和不足 2 格，再经侧向通路确认连通，穿过正中墙体落在陷阱，花 1 拍、扣 2 格，恢复后核对位置与余额。 `ChainPullsMobToFirstOpenCellEvenIfHeroRooted` 将 3 格外敌人拉到相邻格，再拉无落点，不扣费。 |
| `master_thieves_armband` · `MasterThievesArmband.java` 的 `targeter`、`Thievery.gainCharge`、`StolenTracker`，`actors/mobs/Mob.java` 的 `rollToDropLoot` | 初始 0，上限 5+floor(L/2)，经验回充 (3+0.15L)×f，严格大于 1 才结转，魔能 +0.1。偷窃瞬发，花 1 格。失明与残废持续 3+floor(L/2) 拍，突袭加 2 拍并附虚弱。每次增长 3 经验，突袭另加 2，门槛 10+round(3.33L)。 | `StealDebuffsInstantlyAndCannotDuplicateLootAfterResumeOrDeath` 水中食人鱼基础概率为 1，首击触发三个 5 拍状态，保存成功标志。恢复后再偷只增长经验和施加状态，升至 +1；离水死亡不再掉第二份肉。 |
| `talisman_of_foresight` · `TalismanOfForesight.java` 的 `scry`、`Foresight.checkAwareness`，`actors/hero/Hero.java` 的 `search`，`levels/Level.java` 的 `updateFieldOfView` | 初始 0/100，每拍 0.067+0.0067L，魔能 +2。搜索发现暗门 +10、暗陷阱 +2。主动至少 5 格，短瞄沿原方向延伸，最远 min(5+2L,充能)，按欧氏距离 d 取扇角 round(160×0.95^d)，余量取 floor(充能−d)。首次发现格至多 2d 经验，陷阱、物堆、视野外敌、暗门分别 +5、+10、+20、+100，门槛 50(L+1)。 | `TalismanWarnsOnceAndChargesFromSearch` 对视野内 3 格以内的暗陷阱记录预警，恢复后主动搜索揭示暗门和陷阱并撤销警告。 `TalismanExtendsShortAimAndTracksEnemyBehindWall` 验证 4 格拒绝、5 格向邻格施放，穿墙发现暗门并升级，恢复后感知跟随敌人，原计时 5 拍到期。 |

关联材料 `hourglass_sand_bag` 见 `TimekeepersHourglass.java` 的 `sandBag.doPickUp`。持有无诅咒沙漏时拾取使内部等级升 1，界面显示升 2，容量加 1；无沙漏或受诅咒时拒绝。拾取及材料存读归整包共用入口。

## P3-05-B · 失败、撤销和换层

- `InvalidActionDepletedCursedImmuneAndUnequipped` 逐一覆盖六种动作，含沙漏两种模式。检查空资源、受诅咒、驱魔、动作错配、额外物品目标及卸下后重发，时间与充能保持原值。
- `ReleaseDelayedPressOnCancelOrRemoval` 分别用主动结束、卸下和放下沙漏释放陷阱，恢复时待处理格应清空。`FreezeEndsBeforeAttackTimeAndReleasesPendingTrapOnlyOnce` 以近战解除冻结。`FreezeDisarmsOutgoingFloorAndKeepsPaidTime` 下楼再读档，原层陷阱失活，已付的 1 拍留在沙漏，延迟格不会带往其他层。
- `CloakTogglePreservesOrdinaryInvisibilityButAttackDispelsBoth` 关闭斗篷不花时间，普通隐身仍在。重新开启再近战，两种来源一并移除。
- `StolenLootFallsAtHeroWhenPackFullAndDoesNotRollAgain` 物品落到英雄脚下，二次尝试不再分配物品编号。`ArmbandInvalidCellAndOverlevelDoNotRollLoot` 排除自己和非邻格，英雄超过掉落限制时仍花 1 格并施加减益，保留未尝试标志。
- `CursedTalismanSuppressesWarningAndDoublesSearchHunger` 受诅咒时不预警，普通楼层搜索总计耗费 12 点饥饿，无搜索回充。

## 对照边界

袖章只覆盖相邻目标，商店偷取、苍蝇群治疗药水整局限额与原版整局抽样顺序未覆盖。护符按项目的已访问状态区分新物堆，感知随卸下清除；原版的独立堆可见性、天狗陷阱折算及自动搜索中断未作完整对照。锁链未覆盖矿洞特殊通行和后期大型生物。斗篷离身天赋、神器触发的职业进阶天赋、正式生成与跨语言完整计时另需相应场景验证。上表列出的被动公式来自固定源码，数值回归、诅咒概率、唯一性、桌面操作及重开证据与本页动作断言分开记录。
