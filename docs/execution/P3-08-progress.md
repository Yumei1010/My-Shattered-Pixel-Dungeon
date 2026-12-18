# P3-08 任务、专属与其他物品开发记录

2026-12-18 · Codex 实现和自测。以 [P1-02 清单](../../tools/reference/items/item-catalog.json) 的 playable_entries 为准。Debug 的 P308_OwnershipAndVariants 对比 34 条主归属 ID 集合、可入目录的 33 条堆叠标志，并解析 17 条关联的 base_entry_id。清单 SHA-256 为 `9138ead9cde5a773596f783ad6a26e6df84d634998937b9cfc54370317ee2f4f`。关联解析只校验定义存在。

## 主归属

下表测试名省略 [QuestItemTests](../../tests/managed/items/QuestItemTests.cs) 的 P308_ 前缀。每行列明可复核的状态变化和拒绝条件。

| ID | A 合法输入与结果 | B 限制及验证 |
| --- | --- | --- |
| iron_key、golden_key、crystal_key、worn_key | DepthKeys 分别拾取两把，续玩按层扣一。对应锁门、金箱、水晶门或箱、封印出口 | 异层不能扣。门箱另见 KeysWellsBarricadeAndStatueTests，封印出口保留 Boss 条件 |
| gold | DocumentsAndMoneyBypassFullBag 满包拾取 37 枚记到金币 | 金币和文献均不占背包格 |
| lost_backpack | 复用 BombAndUtilityTests.P303_ResurrectionSelectionAndBagRecovery 的复活遗包及取回链路。ResurrectionKeepsQuestOwnership 另测返程护符及金库水晶随遗包落地，读档取回同一实例，再上楼或离开金库 | 遗包持有真实物品，不可作为普通背包套娃。重复读档见 ConsumableAcceptanceTests.P303_ResurrectionCannotReplayAfterSecondLoad |
| guidebook、guide_page、alchemy_page | 整书解锁前七页，指南另七页、炼金九页按页领取 | DocumentsAndMoneyBypassFullBag 重复领取幂等。Malformed 拒绝页码越界 |
| region_lore_page_sewers、region_lore_page_prison、region_lore_page_caves、region_lore_page_city、region_lore_page_halls | 五本各六页。所有文献共 53 个固定位，落地页码及解锁列表可续玩 | ForbiddenAreasAndVaultThresholds 校验 53 个独立键。实验室拒绝非地面指定非零页号 |
| seal_shard、torn_page | Remains 以盗贼使用，分别增加最大生命的 20% 屏障和恢复 10% 生命 | 六件遗物均拒绝附带目标，消耗一回合，续玩后不能重放 |
| broken_staff、cloak_scrap | 随身法杖及已注魔魔杖充能 1，未诅咒的在用神器获得 4 单位魔力充能 | Remains 检查法杖和斗篷实际充能 |
| bow_fragment、broken_hilt | 九格生草，至多五格长高草。后两次物理攻击加 max(2, 等级整除 3) | Remains 续玩后第二击仍加成，第三击恢复基础值 |
| tengus_mask | Mask 六职业十二条路线。消耗面具，记录专精，日志展示对应三项天赋 | 其他职业、已选后再次使用无效。窗口测取消再选 |
| kings_crown | 复用 ClassArmorTests 六职业的护甲转化和能力选择，窗口测英勇跳跃 | 依赖已穿护甲、职业和未选能力，取消保留王冠 |
| amulet | AmuletChoice 首次拾取零耗时抉择，可留下或胜利结束。Ascent 在第 25 层主线入口接受挑战，回到预载 24 层 | 抉择前拦截其他动作，错误楼层不能开始，返程中不可放下、扔出或直接结束 |
| goo_blob、metal_shard | CarryOnly 验证三件堆叠，单价 30、50，各可折算 3 能量，放下一件再拾回 | 不能直接使用。交易和炼金执行不在本包 |
| corpse_dust | DustAndDelivery 诅咒，视野内远处召唤怨灵，间隔按下一只序号平方封顶 49，交付清理本层对应怨灵并领取预设法杖 | 无法丢弃或投掷，读档后不能再次换杖 |
| ceremonial_candle、embers | Ritual 四向点燃，存三盏再补第四盏，新生火元素死亡掉余烬。Wandmaker 以余烬或腐莓种子换杖 | 未齐不召唤，中心被占改用空邻格。无效奖励编号、非邻接交付拒绝 |
| pickaxe、dark_gold | MineAndSmith 在矿洞凿矿，交镐存原实例，矿每块 50、上限 2000，已击败首领取额外 1000。PickaxeStrike 验证决斗家装备后消耗充能、施加易伤 | 普通楼层、已开采地形、矿洞内丢镐、镐击错目标和充能不足均拒绝 |
| dwarf_token、imp_statue | Vault 十枚起交清开门，雕像得 4000 分。Mirror 六职业领奖，之后拾取徽记不再入包 | 九枚不开门，镜子不能重复领取 |
| escape_crystal | Vault 临时包和寄存包分别存读，选一件带出，恢复装备、快捷槽、金币和能量。一般堆叠带一件，投武保留数量 | 禁止丢弃、带出水晶、无寄存离开或寄存时实例重号。带出分数门槛见下文 |
| vault_beacon | BeaconAndWrongArea 本层传回入口，消耗一枚及一回合 | 不接受物品目标。原版信标本身无金库分支限制 |

## 关联归属

| 主包 | 关联 ID 与边界 |
| --- | --- |
| [P3-02](submissions/P3-02-items.md) | broken_seal、broken_seal__glyph、mirror_sword、spirit_bow 复用纹章、投射与镜中奖励。warrior_armor、mage_armor、rogue_armor、huntress_armor、duelist_armor、cleric_armor 复用王冠转化 |
| [P3-03](P3-03-progress.md) | berry、supply_ration 仍走食物。seed_rotberry 可选择交给杖匠，另保留种植 |
| [P3-04](P3-04-progress.md) | mages_staff、mages_staff__imbued 共用魔杖实例，带出只还原已注魔的法杖 |
| [P3-05](P3-05-progress.md) | cloak_of_shadows、holy_tome 复用神器槽、充能与唯一性，金库镜子按职业提供临时奖励 |

## 后续复核

- [QuestSite](../../scripts/model/dungeon/QuestSite.cs) 校验主线杖匠 7–9、铁匠 12–14、分支金库 16–19 层。测试构造区域、奖励和任务输入，走正式命令与存读。完整 NPC、地形生成、任务获取、矿洞首领和铁匠服务留待对应区域。仪式无空格暂不召唤，新生火元素使用通用近战行为，远程蓄力与完整 AI 待验。
- 金库探索比例、元素剩余生命比例、门和返回位置由区域提供。探索最高 1000，门未开每枚 100 且上限 1000，已开 1250。按 EscapeCrystal 的存活元素剩余生命比例乘 750，死亡得 750，合计向下取整到 50。50 分可离开，250 分可带普通物品，500 分起可选装备，1000、2000、4000 分提升等级上限。满包放在返回格，尚未接入小恶魔代管。完整探索统计、战斗及入口另验。
- 日志只随本局存读。跨局文献、完整专精天赋训练与职业被动、护甲能力施放、返程挑战各层效果、结局演出和全局排名另验。正式掉落和整局随机续流归 P3-10，配方归 P3-07。
