# P3-02 逐项验收证据

dev@cbe6daa · 2026-12-18 · [交付报告](P3-02.md) · [专项记录](../../acceptance/reports/P3-02-progress.md)

样本号为 P3-02-A 或 P3-02-B 加表中 ID。以 [P1-02 清单](../../../tools/reference/items/item-catalog.json)的 p3_owner 和 secondary_p3_owners 筛选。原版类、获取条件、变体与源码位置按同 ID 查询。核对本地 p302-r1.trx 的 534 个通过结果，每个主 ID 匹配一条 [PrimaryItem](../../../tests/managed/items/EquipmentLifecycleTests.cs)，每个修饰器匹配一条 ModifierVisibilityAndOwnership。71 个数值条目另各匹配一条 [OriginalEquipmentStats](../../../tests/managed/items/EquipmentStatsTests.cs)。跨包项单列。

[测试夹具](../../../tests/managed/items/EquipmentCommandFixture.cs)使用种子 301004、第一层、独立临时存档。默认战士，职业护甲用相应职业，灵能弓用女猎手，镜像巨剑用决斗家。可控初始化后通过 SubmitHeroIntentCommand 操作，Resume 保存、销毁架构、重建并读档。UI 证据为 HeroSnapshot 和 ItemSnapshot，桌面射击另见 [Godot 脚本](../../../tests/godot/dungeon_view_session_smoke.gd)。

## 近战、防护与投掷

每行两列数值均为力量需求和伤害区间，护甲列减伤区间。显示 +0、+3 两档，实际对照覆盖 +0、+1、+3、+6、+10，不可升级者只比 +0。详见 [303 行原版输出](../../../tests/fixtures/reference/equipment/stats.tsv)。倍率依次为命中和延迟，最后一项为距离。耐久为每次命中消耗，无枪套、戒指和附魔。表内值为期望和实测相同的部分。

- 近战、护甲均对照低一力量与刚达标时的负重、物品裁片、属性快照和已装备值。诅咒时卸下与替换均失败且时间不动，升级后解除绑定。读档后穿戴快照相等，近战命中测试目标，卸下保留升级。镜像巨剑实用种子 456 的 +3 奖励。职业护甲另验 [六职业转化、护甲阶级与充能](../../../tests/managed/items/ClassArmorTests.cs)。这两组不适用投射耐久。
- 投掷组不占装备槽。力量不足一级再达标，检查默认投掷、快捷瞄准、越界不消耗、敌人命中与母堆磨损。读档核对地上、在敌身或返程中的唯一 ID，再击杀拾回或等待返程，确认数量、快捷槽及剩余耐久。位移后复位测试敌人到邻格，掉落与拾取仍走正式动作。涂药飞镖首击耗尽涂层，普通镖单独回收。特殊效果见 [飞镖](../../../tests/managed/items/DartTests.cs)和 [方石、回旋镖与投掷组](../../../tests/managed/items/EquipmentAndInventoryTests.cs)。

| ID | 类别 | +0 | +3 | 命中 / 延迟 / 距离 | +0 耐久消耗 | A/B 续局结果 |
|---|---|---|---|---|---|---|
| `assassins_blade` | 近战 | 16 · 4–20 | 14 · 7–35 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `battle_axe` | 近战 | 16 · 4–20 | 14 · 7–35 | 1.24 / 1.0 / 1 | — | 命中、卸下 |
| `crossbow` | 近战 | 16 · 4–20 | 14 · 7–32 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `cudgel` | 近战 | 10 · 1–8 | 8 · 4–14 | 1.4 / 1.0 / 1 | — | 命中、卸下 |
| `dagger` | 近战 | 10 · 1–8 | 8 · 4–14 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `dirk` | 近战 | 12 · 2–12 | 10 · 5–21 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `flail` | 近战 | 16 · 4–35 | 14 · 7–59 | 0.8 / 1.0 / 1 | — | 命中、卸下 |
| `gauntlet` | 近战 | 18 · 5–15 | 16 · 8–24 | 1.0 / 0.5 / 1 | — | 命中、卸下 |
| `glaive` | 近战 | 18 · 5–40 | 16 · 8–64 | 1.0 / 1.5 / 2 | — | 命中、卸下 |
| `gloves` | 近战 | 10 · 1–5 | 8 · 4–8 | 1.0 / 0.5 / 1 | — | 命中、卸下 |
| `greataxe` | 近战 | 20 · 5–45 | 18 · 8–63 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `greatshield` | 近战 | 18 · 5–18 | 16 · 8–30 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `greatsword` | 近战 | 18 · 5–30 | 16 · 8–48 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `hand_axe` | 近战 | 12 · 2–12 | 10 · 5–21 | 1.32 / 1.0 / 1 | — | 命中、卸下 |
| `katana` | 近战 | 16 · 4–20 | 14 · 7–35 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `longsword` | 近战 | 16 · 4–25 | 14 · 7–40 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `mace` | 近战 | 14 · 3–16 | 12 · 6–28 | 1.28 / 1.0 / 1 | — | 命中、卸下 |
| `mirror_sword` | 近战 | 18 · 5–30 | 16 · 8–48 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `quarterstaff` | 近战 | 12 · 2–12 | 10 · 5–21 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `rapier` | 近战 | 10 · 1–8 | 8 · 4–14 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `round_shield` | 近战 | 14 · 3–12 | 12 · 6–18 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `runic_blade` | 近战 | 16 · 4–20 | 14 · 7–38 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `sai` | 近战 | 14 · 3–10 | 12 · 6–16 | 1.0 / 0.5 / 1 | — | 命中、卸下 |
| `scimitar` | 近战 | 14 · 3–16 | 12 · 6–28 | 1.0 / 0.8 / 1 | — | 命中、卸下 |
| `shortsword` | 近战 | 12 · 2–15 | 10 · 5–24 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `sickle` | 近战 | 12 · 2–20 | 10 · 5–29 | 0.68 / 1.0 / 1 | — | 命中、卸下 |
| `spear` | 近战 | 12 · 2–20 | 10 · 5–32 | 1.0 / 1.5 / 2 | — | 命中、卸下 |
| `sword` | 近战 | 14 · 3–20 | 12 · 6–32 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `war_hammer` | 近战 | 18 · 5–24 | 16 · 8–42 | 1.2 / 1.0 / 1 | — | 命中、卸下 |
| `war_scythe` | 近战 | 18 · 5–40 | 16 · 8–58 | 0.8 / 1.0 / 1 | — | 命中、卸下 |
| `whip` | 近战 | 14 · 3–15 | 12 · 6–24 | 1.0 / 1.0 / 3 | — | 命中、卸下 |
| `worn_shortsword` | 近战 | 10 · 1–10 | 8 · 4–16 | 1.0 / 1.0 / 1 | — | 命中、卸下 |
| `armor_cloth` | 护甲 | 10 · 0–2 | 8 · 3–5 | — | — | 减伤保留、卸下 |
| `armor_leather` | 护甲 | 12 · 0–4 | 10 · 3–10 | — | — | 减伤保留、卸下 |
| `armor_mail` | 护甲 | 14 · 0–6 | 12 · 3–15 | — | — | 减伤保留、卸下 |
| `armor_plate` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `armor_scale` | 护甲 | 16 · 0–8 | 14 · 3–20 | — | — | 减伤保留、卸下 |
| `cleric_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `duelist_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `huntress_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `mage_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `rogue_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `warrior_armor` | 护甲 | 18 · 0–10 | 16 · 3–25 | — | — | 减伤保留、卸下 |
| `bolas` | 投掷 | 13 · 4–9 | 11 · 4–15 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `dart` | 投掷 | 9 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 0.0 | 回收合堆 |
| `fishing_spear` | 投掷 | 11 · 4–10 | 9 · 7–16 | 1.0 / 1.0 / 1 | 12.501 | 回收合堆 |
| `force_cube` | 投掷 | 17 · 10–25 | 15 · 13–40 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `heavy_boomerang` | 投掷 | 15 · 8–16 | 13 · 11–25 | 1.0 / 1.0 / 1 | 20.001 | 返程归堆 |
| `javelin` | 投掷 | 15 · 8–20 | 13 · 11–32 | 1.0 / 1.0 / 1 | 12.501 | 回收合堆 |
| `kunai` | 投掷 | 13 · 6–12 | 11 · 9–21 | 1.0 / 1.0 / 1 | 12.501 | 回收合堆 |
| `shuriken` | 投掷 | 11 · 4–8 | 9 · 7–14 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `throwing_club` | 投掷 | 11 · 4–8 | 9 · 7–14 | 1.0 / 1.0 / 1 | 8.334333 | 回收合堆 |
| `throwing_hammer` | 投掷 | 17 · 10–20 | 15 · 13–35 | 1.0 / 1.0 / 1 | 8.334333 | 回收合堆 |
| `throwing_knife` | 投掷 | 9 · 2–6 | 7 · 5–12 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `throwing_spear` | 投掷 | 13 · 6–15 | 11 · 9–24 | 1.0 / 1.0 / 1 | 12.501 | 回收合堆 |
| `throwing_spike` | 投掷 | 9 · 2–5 | 7 · 5–8 | 1.0 / 1.0 / 1 | 8.334333 | 回收合堆 |
| `throwing_stone` | 投掷 | 9 · 2–5 | 7 · 5–8 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `tomahawk` | 投掷 | 15 · 6–16 | 13 · 9–25 | 1.0 / 1.0 / 1 | 20.001 | 回收合堆 |
| `trident` | 投掷 | 17 · 10–25 | 15 · 13–40 | 1.0 / 1.0 / 1 | 12.501 | 回收合堆 |
| `adrenaline_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `blinding_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `chilling_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `cleansing_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `displacing_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `healing_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `holy_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `incendiary_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `paralytic_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `poison_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |
| `rot_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 20.0 | 回收普通镖 |
| `shocking_dart` | 涂药 | 11 · 1–2 | 不可升级 | 1.0 / 1.0 / 1 | 100.001 | 回收普通镖 |

## 专属动作与跨包职责

| ID | 动作、失败与快照 | 续局结果与边界 |
|---|---|---|
| `spirit_bow` | 自射取消不耗时，射击命中且不分配箭矢 ID。CanShoot 区分扔出和射击 | 保持背包实例与栏位 0。随角色成长，无普通升级、装备或弹药回收 |
| `broken_seal` | 拆章、升级一次后 Upgradable 关闭，续局贴回并拒绝重复贴附 | 原 ID 与一级升级回归护甲，无独立攻击或防护值 |
| `broken_seal__glyph` | 8 级战士、一级符文转移、迅捷。拆出和升级均显示刻印 | 续局贴回同一枚带刻印纹章，无重复归属。其余刻印见 SealTransferTests |
| `mages_staff` | P3-04 主责，SecondaryMeleeItem 复验本包近战全流程，含诅咒拒换与升级快照 | 续局命中、卸下保留等级。法杖充能与施法另验 |
| `mages_staff__imbued` | 原版实建灌注魔弹的杖。只比对两形态共享的近战属性 | 托管近战与上一行共用同一个定义。没有独立灌注状态，灌注及其存读归 P3-04 |
| `pickaxe` | P3-08 主责，SecondaryMeleeItem 同上。允许在下水道作为嬗变输入，拒作产物 | 续局命中、卸下保留等级，另验嬗变后恢复。挖掘与任务另验 |

[跨包近战测试](../../../tests/managed/items/SecondaryWeaponTests.cs)核对原版 156 组等级、精通、注能组合。以上跨包项只签收装备侧。未覆盖的前置获取条件和材料消耗见[交付边界](P3-02.md)。

## 48 项修饰器

每行在巨剑或板甲上装配相应类型，已核对原版 ID 及诅咒标识。装备前核对未知诅咒不显示前缀或对象，正面效果可见。装备后核对中文前缀和效果 ID，读档要求整份装备快照不变。下表“拒卸”指绑定状态下尝试卸装，时间不动且对象不变。“回包”指正常卸装后原 ID 与效果一同回包。修饰器依附宿主，独立穿脱、拾取与数量不适用。具体触发、失败与差异见[专项记录](../../acceptance/reports/P3-02-progress.md)同名行或小节。

| ID | 前缀 | 宿主 | 专项测试类 | 续局后 |
|---|---|---|---|---|
| `curse_arm_anti_entropy` | 反熵 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_bulk` | 臃肿 | 板甲 | ArmorGlyphTests | 拒卸 |
| `curse_arm_corrosion` | 腐蚀 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_displacement` | 定相 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_metabolism` | 代谢 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_multiplicity` | 分身 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_overgrowth` | 丛生 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_arm_stench` | 恶臭 | 板甲 | ArmorCurseTests | 拒卸 |
| `curse_wep_annoying` | 喧闹 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_dazzling` | 炫目 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_displacing` | 转移 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_explosive` | 易爆 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_friendly` | 友善 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_polarized` | 极化 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_pressurized` | 激流 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_sacrificial` | 血祭 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_wayward` | 妄为 | 巨剑 | WeaponModifierTests | 拒卸 |
| `curse_wep_wondrous` | 奇迹 | 巨剑 | WeaponModifierTests | 拒卸 |
| `ench_blazing` | 烈焰 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_blocking` | 招架 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_blooming` | 繁茂 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_chilling` | 寒霜 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_corrupting` | 腐化 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_crystal` | 魔晶 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_elastic` | 弹性 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_eldritch` | 异质 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_grim` | 死神 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_kinetic` | 恒动 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_lucky` | 幸运 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_projecting` | 索敌 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_shocking` | 电击 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_unstable` | 紊乱 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_vampiric` | 血饮 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_venomous` | 猛毒 | 巨剑 | WeaponModifierTests | 回包 |
| `ench_vorpal` | 锋锐 | 巨剑 | WeaponModifierTests | 回包 |
| `glyph_affection` | 魅惑 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_anti_magic` | 敌法 | 板甲 | ArmorDefenseTests | 回包 |
| `glyph_brimstone` | 狱火 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_camouflage` | 迷彩 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_entanglement` | 缠绕 | 板甲 | ArmorDefenseTests | 回包 |
| `glyph_flow` | 涌流 | 板甲 | ArmorGlyphTests | 回包 |
| `glyph_obfuscation` | 晦暗 | 板甲 | ArmorDefenseTests | 回包 |
| `glyph_potential` | 电势 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_repulsion` | 反斥 | 板甲 | ArmorDefenseTests | 回包 |
| `glyph_stone` | 磐岩 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_swiftness` | 迅捷 | 板甲 | ArmorGlyphTests | 回包 |
| `glyph_thorns` | 荆棘 | 板甲 | ArmorReactionTests | 回包 |
| `glyph_viscosity` | 粘稠 | 板甲 | ArmorDefenseTests | 回包 |
