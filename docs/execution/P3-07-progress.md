# P3-07 炼金与转化开发记录

2026-12-19 · dev · 产品 25cfa7a，测试 4adb94b。Codex 开发自测。下表按 [P1-02](../research/item-catalog.md) 的 39 个已注册配方列出 [Debug 专项](../../tests/managed/items/AlchemyTests.cs) 实际通过的样本。两个抽象基类不参与制作。完整输入和断言保留在测试中，报告命令可重建本机 artifacts/p307.trx。

## P3-07-A 制作与使用

每行取真实背包实例号。除液金外，重复名称对应同一堆的多个槽位。成功时核对能量归零、制作不推进回合、扣料、实例号、产量和等级。存读后用正式命令消耗制成品并再次存读。触媒改查四选一和取得饰品，升级改查原实例与被动。制成品使用测试检查消耗或被动触发，各效果的额外断言见下节。

| 配方（省略 recipe__） | 实际输入 | 能量 | 产物 | 后续动作 | A/B |
| --- | --- | ---: | --- | --- | --- |
| alchemize | stone_of_shock seed_sungrass | 2 | alchemize ×8 | 冰冠花种子转能量，另测整批出售 | 通过 |
| aqua_brew_recipe | potion_of_storm_clouds | 8 | aqua_brew ×8 | 投掷到相邻格 | 通过 |
| arcane_resin | wand_frost | 5 | arcane_resin ×2 | 强化冰霜法杖，另验升级转正与拆解 | 通过 |
| beacon_of_returning_recipe | scroll_of_passage | 12 | beacon_of_returning ×5 | 设置位置再返回，另验跨层 | 通过 |
| blizzard_brew_recipe | potion_frost | 8 | blizzard_brew ×1 | 投掷，另验冰暴与炼狱相消 | 通过 |
| caustic_brew_recipe | goo_blob potion_toxic_gas | 1 | caustic_brew ×1 | 投掷 | 通过 |
| cook_fruit | seed_sungrass blandfruit | 2 | blandfruit__sunfruit ×1 | 食用煮熟的果实 | 通过 |
| curse_infusion_recipe | metal_shard scroll_remove_curse | 6 | curse_infusion ×4 | 注入已装备武器，另验法杖 | 通过 |
| elixir_of_aquatic_rejuvenation_recipe | goo_blob potion_healing | 6 | elixir_of_aquatic_rejuvenation ×1 | 饮用 | 通过 |
| elixir_of_arcane_armor_recipe | goo_blob potion_of_earthen_armor | 8 | elixir_of_arcane_armor ×1 | 饮用 | 通过 |
| elixir_of_dragons_blood_recipe | potion_of_dragons_breath | 10 | elixir_of_dragons_blood ×1 | 饮用 | 通过 |
| elixir_of_feather_fall_recipe | potion_levitation | 10 | elixir_of_feather_fall ×1 | 饮用 | 通过 |
| elixir_of_honeyed_healing_recipe | shattered_pot potion_healing | 2 | elixir_of_honeyed_healing ×1 | 饮用 | 通过 |
| elixir_of_icy_touch_recipe | potion_of_snap_freeze | 6 | elixir_of_icy_touch ×1 | 饮用 | 通过 |
| elixir_of_might_recipe | potion_strength | 16 | elixir_of_might ×1 | 饮用 | 通过 |
| elixir_of_toxic_essence_recipe | potion_of_corrosive_gas | 8 | elixir_of_toxic_essence ×1 | 饮用 | 通过 |
| enhance_bomb | potion_liquid_flame bomb | 1 | firebomb ×1 | 点燃并投掷 | 通过 |
| infernal_brew_recipe | potion_liquid_flame | 12 | infernal_brew ×1 | 投掷，另验冰火相消 | 通过 |
| liquid_metal | throwing_knife | 3 | liquid_metal ×10 | 修理耐久 50 的投掷石 | 通过 |
| magical_infusion_recipe | scroll_upgrade | 12 | magical_infusion ×1 | 升级已装备武器 | 通过 |
| meat_pie | ration phantom_meat frozen_carpaccio | 6 | meat_pie ×1 | 食用 | 通过 |
| phase_shift_recipe | scroll_teleportation | 10 | phase_shift ×6 | 对邻格生物施放 | 通过 |
| potion_to_exotic | potion_haste | 4 | potion_of_stamina ×1 | 饮用 | 通过 |
| reclaim_trap_recipe | metal_shard scroll_magic_mapping | 8 | reclaim_trap ×5 | 捕获警报陷阱，存读后释放 | 通过 |
| recycle_recipe | scroll_transmutation | 12 | recycle ×12 | 转换异域药剂，另验七类目标 | 通过 |
| scroll_to_exotic | scroll_magic_mapping | 6 | scroll_of_foresight ×1 | 阅读 | 通过 |
| scroll_to_stone | scroll_retribution | 0 | stone_of_blast ×2 | 投掷一枚 | 通过 |
| seed_to_potion | seed_sungrass seed_sungrass seed_sungrass | 0 | potion_healing ×1 | 饮用，另验混种 | 通过 |
| shocking_brew_recipe | potion_paralytic_gas | 10 | shocking_brew ×1 | 投掷，另验水面传导 | 通过 |
| stewed_meat_one_meat | mystery_meat | 1 | stewed_meat ×1 | 食用 | 通过 |
| stewed_meat_three_meat | mystery_meat mystery_meat mystery_meat | 2 | stewed_meat ×3 | 食用 | 通过 |
| stewed_meat_two_meat | mystery_meat mystery_meat | 2 | stewed_meat ×2 | 食用 | 通过 |
| summon_elemental_recipe | embers | 10 | summon_elemental ×6 | 召唤，另验四类注能和召回 | 通过 |
| telekinetic_grab_recipe | liquid_metal ×10 | 10 | telekinetic_grab ×8 | 远程拾取金币 | 通过 |
| trinket_catalyst | trinket_catalyst | 6 | 保留触媒，生成 4 个选项 | 续玩后选择第三个选项，检查饰品被动等级 | 通过 |
| unstable_brew | seed_icecap potion_haste | 1 | unstable_brew ×1 | 投掷 | 通过 |
| unstable_spell | stone_of_shock scroll_rage | 1 | unstable_spell ×1 | 释放随机卷轴效果 | 通过 |
| upgrade_trinket | salt_cube | 6 | salt_cube +1 | 原实例升至 +1，被动等级为 2 | 通过 |
| wild_energy_recipe | metal_shard scroll_recharging | 4 | wild_energy ×5 | 向相邻格施放 | 通过 |

## 变体与关联

[变体测试](../../tests/managed/items/AlchemyTests.Variants.cs)和[边界测试](../../tests/managed/items/AlchemyTests.Boundaries.cs)使用同一个正式命令宿主。34 条主归属包括 32 个目录定义和两种英雄状态。已设置返回晶柱、已储存陷阱分别由 Alchemy.Beacon 和 Alchemy.Trap 表示，不能作为独立物品生成。能量晶体以拾取入账。唤魔晶柱另有 4 种注能形态。

| 样本 | 输入与检查 |
| --- | --- |
| FrozenCatalog | 核对 39 个配方标识及 34 条物品的单件能量值。上述两种持有状态按基础物品核对。 |
| MappedOutputs | 12 种普通药剂转合剂、12 种普通卷轴转秘卷和符石、12 种同种种子酿药与烹果，共 60 组。对应输入均按已知类型构造。 |
| BombVariants | 10 种催化材料逐一核对产物与费用。 |
| EveryTrinketAndMaximum | 17 件饰品各升三级，第 4 次尝试保持等级和能量，重建后核对。 |
| InfuseAndRecall | 火焰药剂、冰霜药剂、充能卷轴和嬗变卷轴注能。读档后召回原友军，不重复消耗。 |
| RecyclePreservesFamilyAndRarity | 普通及异域药剂和卷轴、种子、符石、涂药飞镖。拒绝魔药。转换分支对应 tx__recycle_consumable。 |
| WaterConductsAndFieldsResume、FireAndIceCancelAfterReload | 雷鸣魔药沿水传至初始半径外。读档保留剩余 19 回合，强制等待结束后电场清空。另在同格设置等量冰火，续玩一拍后相消。 |
| BeaconReturnsToOriginalFloorAndCell | 一层设置，二层续玩后返回原格，末枚消耗后清除锚点。 |
| ResinUpgradeInfusionAndDismantle | 树脂升两级、注魔转正一级，诅咒注能后存读，拒绝直接分解，祛邪后产出四份树脂。 |
| SaleAndEnergyAreExclusive、EnergyCrystalThenEnergyConversion | 整批 8 瓶水爆魔药卖 60 金币，单件药剂转 6 点能量。晶体入账、越量和错格拒绝、整堆转能量续玩。 |

清单的 96 条次归属按以下入口追踪。次归属覆盖表示与本包的关系，不代表本次重新逐件验收关联物品的所有行为。

- P3-02（12） adrenaline_dart、blinding_dart、chilling_dart、cleansing_dart、displacing_dart、healing_dart、holy_dart、incendiary_dart、paralytic_dart、poison_dart、rot_dart、shocking_dart。
- P3-03（62） arcane_bomb、blandfruit、blandfruit__blindfruit、blandfruit__dreamfruit、blandfruit__earthfruit、blandfruit__fadefruit、blandfruit__firefruit、blandfruit__icefruit、blandfruit__rotfruit、blandfruit__sorrowfruit、blandfruit__starfruit、blandfruit__stormfruit、blandfruit__sunfruit、blandfruit__swiftfruit、firebomb、flash_bang_bomb、frost_bomb、holy_bomb、meat_pie、noisemaker、potion_of_cleansing、potion_of_corrosive_gas、potion_of_divine_inspiration、potion_of_dragons_breath、potion_of_earthen_armor、potion_of_magical_sight、potion_of_mastery、potion_of_shielding、potion_of_shrouding_fog、potion_of_snap_freeze、potion_of_stamina、potion_of_storm_clouds、regrowth_bomb、scroll_of_anti_magic、scroll_of_challenge、scroll_of_divination、scroll_of_dread、scroll_of_enchantment、scroll_of_foresight、scroll_of_metamorphosis、scroll_of_mystical_energy、scroll_of_passage、scroll_of_prismatic_image、scroll_of_psionic_blast、scroll_of_sirens_song、shattered_pot、shrapnel_bomb、smoke_bomb、stewed_meat、stone_of_aggression、stone_of_augmentation、stone_of_blast、stone_of_blink、stone_of_clairvoyance、stone_of_deep_sleep、stone_of_detect_magic、stone_of_enchantment、stone_of_fear、stone_of_flock、stone_of_intuition、stone_of_shock、woolly_bomb。
- P3-06（18） chaotic_censer、cracked_spyglass、dimensional_sundial、exotic_crystals、eye_of_newt、ferret_tuft、mimic_tooth、mossy_clump、parchment_scrap、petrified_seed、rat_skull、salt_cube、shard_of_oblivion、thirteen_leaf_clover、trap_mechanism、trinket_catalyst、vial_of_blood、wondrous_resin。
- P3-08（4） alchemy_page、embers、goo_blob、metal_shard。

## P3-07-B 拒绝、取消和存读

- 每个配方都提交不存在的首件实例，非零费用另测少一点能量。重复提交原命令不增加炼金序号。SameStackCancelDuplicateReload 补测两份肉占三格、确认前取消、库存足够再做一份时重放旧请求。
- RefuseUnidentifiedOrCursedAndSplitMetal 检查未鉴定卷轴、诅咒或未知诅咒法杖、九份液金不足与十一份只扣十份。PreviewDoesNotIdentifyOrLeak 与 InstanceFlagDoesNotDiscloseUnknownType 检查预览不公开未知产物，制符后识别，未鉴定药剂转异域后仍未知。
- ToolkitPaysFirstAndRetainsPendingChoice 检查工具箱 4 点加通用 2 点，付费后拒绝取消和越界选项，存读后四选一保持，重复选择无效。MalformedChoiceOrCount 拒绝负序号、负计数、重复选项、无效触媒号和非法陷阱。
- FullPackDropsProductAndRecovers 留一份原料占格，制成品落脚下，续玩后腾出背包再拾取。

## 验证边界

按现有地牢规则验证一区的命令与存档。元素复用新生火元素模型和友军近战调度，属性区分保存在 ElementalSpell，未还原每种远程 AI。水爆、冰火和失控效果复用已有推移、扩散与失控规则，未做逐帧或完整 JVM 随机对照。未逐项对照全部卖价、职业天赋加成、挑战模式、跨区传送和特殊地形组合。P5 接桌面选择与表现，P3-10 另核正式投放。
