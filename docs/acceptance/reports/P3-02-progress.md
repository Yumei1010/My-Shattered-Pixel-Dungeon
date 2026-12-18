# P3-02 分批单人复验记录

各节保留当次提交的边界。整包结果见[验收报告](P3-02.md)和[逐项证据](../../execution/submissions/P3-02-items.md)。

## 升级耐久 · 2026-12-17

2026-12-17 · dev · 用户授权 Codex 在本周单人复验。实现、检查和修复均由 Codex 完成。仅覆盖 P3-02-A 的升级耐久，整包仍在执行。

- 基线 e6ab4cb，反例 b32d4de。固定原版 4.0.3 的 MissileWeapon.java 第 148–170 行在正常升级时恢复满耐久。
- [P302Review_UpgradeRestoresWornMissiles](../../../tests/managed/items/EquipmentAndInventoryTests.cs) 用种子 302002 和战士初始三枚投石，将耐久设为 17。SubmitHeroIntentCommand 使用升级卷轴，卷轴消耗，投石 +1，数量仍为 3。预期耐久 100，实际 17。dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302Review 退出 1。交付后复跑复用了原日志名，改引从 b32d4de 临时源码归档重放的 artifacts/p302-b32d4de-replay.log，仍为期望 100、实际 17。
- 修复 022a56e 将纹章升级限制在护甲，投掷物恢复满耐久。复验通过。dotnet test tests/managed --no-restore --filter "FullyQualifiedName~EquipmentProgressionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~Warrior|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests" 退出 0，104 项通过，见 artifacts/p302-r1.log。
- 未覆盖原版按 setID 追踪的分散投掷物。直接补满数量会让已落地或黏附的旧件重复回收，需与组别追踪一起处理。本次修复未重跑全量与 Godot。

## 方石单人复验 · 2026-12-17

实现 e0a7f08，复验 3f10780，均由 Codex 完成。P302Review_CubeSelfThrowAndRecovery 通过正式命令对战士种子 301004 执行自身格拆投。A 对角一格警报触发、距离两格警报保持激活，等待拾回后原堆 ID 不变，数量 3、耐久 79.999%。B 以 1 HP、+6 方石和高力量构造致死命中，检查生命归零、整局结束和方石死因。

dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302 退出 0，11 项通过，日志 artifacts/p302-cube-review.log。仅覆盖名称含 P302 的用例。未复验其他机关组合、桌面选格和特效，未重跑全量和 Godot。整包仍在执行。

## 投掷分组与回旋镖 · 单人复验 · 2026-12-17

dev 基线 fbc0369。用户授权扩展 S，仅用于本包存读、兼容和校验。Codex 完成实现、反例、修复和复验，无第二位验收人。依据 [4.0.3 固定源码](../../provenance.md)的 MissileWeapon、HeavyBoomerang、ScrollOfTransmutation 和 QuickSlot.replacePlaceholder。用例位于 [EquipmentAndInventoryTests](../../../tests/managed/items/EquipmentAndInventoryTests.cs)。

- 3b5b167 · P302_UpgradeAcrossSaveKeepsOtherSets，种子 302002。A 将同组一枚投石放在另一组同名物品旁，强化母堆后恢复三枚，嬗变分支保留两枚。另起架构读档，等待拾回时旧件失效，另一组仍有两枚。B 修改升级阈值或组号后拒读。移除母堆组号和英雄升级记录模拟旧档，六枚旧堆强化后仍为六枚。无组号的旧堆无法反推拆分关系，首次升级不补数量，超过三枚时保持无组号。
- bece868 · P302_BoomerangFlight，种子 301004。A 对生物出手后在当前楼层计五次状态时钟，包含出手耗时。命中扣耐久，未命中返程不扣，空地直落。离层暂停，续局恢复。B 检查出手破损、满包落地、离位、被占格再攻击、飞行中升级、非法剩余时间与重复 ID。首轮 901 项通过，但未覆盖异组抢槽。
- bd20481 · 追加反例。续局时原回旋镖仍在飞行，拾取另一组同名回旋镖。槽 4 期望仍为 Placeholder，实际变为 Item。dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302_Boomerang 退出 1，8 过 1 败，p302-slot-repro.log。
- eda47c9 · 占位符记录组号，自动拾取和手动绑定使用同一匹配规则。续局后另一组可绑定槽 5，原组返程仍恢复槽 4。P3-01 的同组用例显式保留拆分组号，满包额外检查异组拒收。

复验结果如下，日志位于 artifacts。

| 命令 | 结果 |
| --- | --- |
| dotnet test tests/managed --no-restore --filter "FullyQualifiedName~EquipmentAndInventoryTests\|FullyQualifiedName~EquipmentProgressionTests\|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests\|FullyQualifiedName~WarriorTests" | 退出 0，116 过，p302-slots.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，901 过，p302-slot-full.log |
| dotnet test tests/managed --no-restore -c Release --filter FullyQualifiedName~B_DisabledProductionRun | 退出 0，1 过，p302-sets-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | dungeon_view_session_smoke、desktop_ui_smoke、application_cqrs_smoke 均退出 0 且 PASS，p302-sets-脚本名.log。退出仍有 MicrosoftDiContainer 清理警告 |

局部反例已修复。未对照 JVM 的小数耗时返程顺序，未用真实旧客户端整局存档复测，也未复验多枚同刻返程的全部组合。整包仍在执行。

## 涂药飞镖 · 单人复验 · 2026-12-17

dev@a95fb8f 起，Codex 实现、补反例并复验。本批为 P3-02 的局部记录。[固定源码与文案](../../provenance.md) · [种子定义](../../../scripts/world/items/DartRules.cs) · [动作与命中](../../../scripts/system/dungeon/DungeonGameplaySystem.Darts.cs) · [正式命令用例](../../../tests/managed/items/DartTests.cs)。

847cfd7 增加 12 种定义。战士种子 301004，TipCleanHitAndResume 对下表每一行执行相同序列。三枚普通飞镖和两颗种子全部涂药，耗时 1，清洗一枚后投掷一枚，耗时累计 3。检查 CanTip、CanClean、力量 11、基础伤害 1–2 以及 +2 十字弩公式 6–18。新的运行环境恢复怪物状态、附着物 ID 与剩余耐久，再清洗余量。普通药尖默认命中一次后变回普通飞镖，腐莓固定每次扣 20%。

| 种子 | 飞镖 ID | A 观察项 |
| --- | --- | --- |
| seed_swiftthistle | adrenaline_dart | 敌人残废 |
| seed_blindweed | blinding_dart | 失明 |
| seed_icecap | chilling_dart | 寒冷 |
| seed_mageroyal | cleansing_dart | 清除赐福 |
| seed_fadeleaf | displacing_dart | 离开原格并获得目标感知 |
| seed_sungrass | healing_dart | 解除中毒并持续治疗 |
| seed_starflower | holy_dart | 普通敌人赐福，怨灵、拟态怪额外受伤 |
| seed_firebloom | incendiary_dart | 燃烧，高草格起火后还原普通飞镖 |
| seed_earthroot | paralytic_dart | 麻痹 |
| seed_sorrowmoss | poison_dart | 中毒 |
| seed_rotberry | rot_dart | 腐蚀、耐久 80%，末次耗尽还原 |
| seed_stormvine | shocking_dart | 电击附加伤害 |

B 覆盖无效种子、错误数量、重复指令、满包涂药和清洗、未命中原形落地、击杀还原落地。普通飞镖与涂药飞镖均无组号，禁止升级。背包满时成品放在脚下。

单人复验 c643d84 使用三枚剩余耐久 40% 的腐莓飞镖与一张嬗变卷轴。原版 ScrollOfTransmutation.onItemSelected 对 TippedDart 只 detach 一枚。预期原堆余两枚，实际为零。dotnet test tests/managed --no-restore --filter FullyQualifiedName~TransmutationChangesOneTipOnly 退出 1，p302-dart-repro.log。50c9f7f 修复单枚转换和结果合堆时的绑定，按 Generator.SEED 默认权重排除腐莓并重抽同种。复验一枚和三枚两种情况，检查耐久、数量和读档后快捷槽。

| 复验命令 | 结果与 artifacts 日志 |
| --- | --- |
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~DartTests | 退出 0，22 过，p302-darts-r1.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，923 过，p302-darts-full.log |
| dotnet test tests/managed --no-restore -c Release --filter FullyQualifiedName~B_DisabledProductionRun | 退出 0，1 过，p302-dart-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | dungeon_view_session_smoke、desktop_ui_smoke、application_cqrs_smoke 退出 0 且 PASS，p302-darts-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

边界为当前战士、一区敌人与已有地形系统。未接入盟友分支、决斗家蓄势射击、莲花保护和持续火焰场。净化后的游荡沿用现有 AI，未重放原版调度顺序。十字弩验证为公式用例。涂药清洗提供 HeroIntent 与快照能力，桌面按钮和选种界面待 P5。未做 JVM 随机序列重放。

## 2026-12-17 装备强化 · dev@64fa17f

Codex 实现并按用户授权单人复验。基线 0b65f76，原版 4.0.3 @ 0fbf411。仅覆盖本节。用例见 [AugmentationTests](../../../tests/managed/items/AugmentationTests.cs)，共享 [EquipmentCommandFixture](../../../tests/managed/items/EquipmentCommandFixture.cs) 使用种子 301004、生产命令和文件存档，恢复前销毁原架构。

- P3-02-A 经 SubmitHeroIntentCommand 提交 AugmentEquipment。诅咒武器可改速度、转伤害并解除，每次消耗一枚强化符石和一回合。速度与伤害分别取基础伤害的 0.7 和 1.5 倍，攻击间隔为原来的 2/3 和 5/3。固定抽样验证突袭下限后取整，再加超额力量。实战验证两种近战耗时。
- P3-02-A 布甲防御强化后减伤上限 4、闪避修正 −4。改为闪避后减伤 0–0，+3 时减伤 1–2、闪避修正 +10，读档保留纹章。复查 Hero.drRoll 发现 0–0 仍需抽样，已在战斗及共用护甲减伤路径补齐，种子 92 核对战斗后下一次随机数。
- P3-02-A 速度投掷石耗时 2/3，5 次基础耐久换算为 8 次，命中后母堆余量 87.499。拆出的地面物与背包母堆读档保留强化。伤害强化投掷石升级、嬗变、读档后保留等级和强化。
- P3-02-B 拒绝相同方向、跨类别、越界值、飞镖、目标消失与错误来源，不耗物品与时间。篡改地面投石或背包护甲的强化值拒读，缺字段旧档通过。状态绑定实例，沿用投掷物原组别合并规则。
- 边界包括已登记的可升级装备。强化符石只接目录、持有和专用命令，商店与炼金来源留待后续包，桌面选择界面待 P5。未逐件实测武器变体、飞斧流血与回旋镖返程组合，未做 JVM 重放。附魔、刻印及职业专属装备另行处理。

| 64fa17f 复跑命令 | 退出码及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~AugmentationTests | 0，10 过，p302-aug.log |
| dotnet test tests/managed --no-build --no-restore | 0，933 过，p302-aug-final.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~AugmentationTests" | 0，11 过，p302-aug-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 均退出 0 且 PASS，p302-aug-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

初次增补测试时并发构建遇到 Debug 测试宿主占用 DLL，待其结束后串行重建并复跑通过。

## 2026-12-18 护甲刻印与移动 · dev@c55a3dc

基线 4ca2c6e，原版 4.0.3 @ 0fbf411。Codex 实现并按本周授权单人复验。种子 301004，见 [ArmorGlyphTests](../../../tests/managed/items/ArmorGlyphTests.cs)。本节只计入迅捷、涌流、臃肿三种效果。

- P3-02-A 通过 UseItem 对已知无诅咒、等级未鉴定的背包护甲连续使用奥术刻笔。每次消耗一支和两回合，排除原刻印。种子 30202 连续 512 次用独立数组核对 50/40/10 分档与档内顺序，覆盖 13 种正面刻印。另核对 8 种诅咒 ID 与品级。
- P3-02-A 迅捷按落脚点三步可达范围判断，睡眠敌人阻断，墙后敌人与隐藏宝箱怪不阻断。涌流在水中耗时 0.5，+0、+1、+2 跨文件读档后首个陆地步分别耗时 1、1、0.5，随后恢复。臃肿通过门耗时 3，奥术之戒修正为 3/1.175，换甲或祛邪后恢复。
- P3-02-A/B 升级前 +3、+4、+7、+8 检查刻印消失、诅咒三分之一移除和后续随机数。纹章转移 1 级携带涌流、保留原甲荆棘与臃肿，2 级可携带臃肿。跨读档确认归属唯一，冲突未选时不消费纹章。
- P3-02-B 错误目标、未知诅咒状态、绑定、诅咒刻印均拒绝刻写，不消耗时间与刻笔。未揭示诅咒不进入物品名称及快照。错品级、未知 ID 与负数涌流到期时间拒读。兼容旧测试短名 flow，统一恢复为 glyph_flow 与 Uncommon。原战士存读测试的虚构 ID a 改为真实迅捷，任意占位 ID 不再接受。
- 边界为当前战士与已有一区系统。其余 18 种护甲修饰器仅登记身份和品级，刻笔可抽到尚未接入效果的正面刻印。未完成装备随机生成、刻笔来源、硬化及诅咒注能，未逐条验证治疗之井、未重放 JVM 或测试桌面选甲界面。Godot 冒烟覆盖通用运行流程。

| c55a3dc 验证命令 | 结果及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~ArmorGlyphTests | 退出 0，20 过，p302-glyph.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，953 过，p302-glyph-all.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~ArmorGlyphTests" | 退出 0，21 过，p302-glyph-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 均 PASS，p302-glyph-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

## 2026-12-18 六种正面护甲刻印 · dev@885fb4c

基线 42e796e，原版 4.0.3 @ 0fbf411。用户授权 Codex 实现并单人复验。见 [ArmorReactionTests](../../../tests/managed/items/ArmorReactionTests.cs)，命令用种子 301004，概率对照用 30207。

- P3-02-A 电势、魅惑、荆棘各按 +0、+2、+8 每档 128 次固定序列对照，检查是否触发及末尾随机数。电势共用法杖充能逻辑，验证多杖、满充上限、小数及读档。魅惑和荆棘经敌人攻击触发，读档保留来源或流血强度。英雄再命中时魅惑缩短五回合。
- P3-02-A 磐岩在命中判定时将闪避置零，减伤时保留真实值。固定基础伤害 20、闪避 20、减伤 3，命中技能 0、10、20、40 时分别受伤 2、6、10、14。另验祝福倍率、未命中不抽取刻印概率。
- P3-02-A 迷彩 +1 踩高草按 3.5 向上取整，步末隐形剩余 3，已有较长隐形不缩短。狱火用同一目标格投掷液火药剂，验证穿戴时免燃、撤去后燃烧，以及既有燃烧在伤害前解除。
- P3-02-B 初测 13 过 1 失败。未学习液态意志时，狱火加奥术之戒获得屏障，原存档校验拒绝，重载报无文件。修复后显式记录刻印来源，屏障吸收完毕或自然衰减至零时清除。旧档缺字段按原天赋逻辑校验，未标来源且无天赋的屏障仍拒绝。共用测试夹具增加保存结果断言，先报告保存错误。R1 原 14 项通过，再补充衰减及解除测试。
- 范围限现有一区系统。概率、磐岩和充能边界含规则级对照，未逐一复跑拟态怪初击、震爆方石自伤、各类点燃来源及非战士存档，未做 JVM 重放。尚余晦暗、粘稠、缠绕、反斥、敌法五种正面刻印，刻笔仍可抽取这些条目。

| 885fb4c 验证命令 | 结果及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~ArmorReactionTests | 初测退出 1，p302-glyph2.log。R1 退出 0，p302-glyph2-r1.log。最终 15 过，退出 0，p302-glyph2-final.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，968 过，p302-glyph2-all.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~ArmorReactionTests" | 退出 0，16 过，p302-glyph2-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 均退出 0 且 PASS，p302-glyph2-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

## 2026-12-18 其余五种正面刻印 · dev@2bed452

基线 a9caa6d，原版 4.0.3 @ 0fbf411。用户授权 Codex 实现及单人复验。[ArmorDefenseTests](../../../tests/managed/items/ArmorDefenseTests.cs) 使用生产命令夹具，种子 301004，另含固定随机流规则对照。

- P3-02-A 晦暗按睡眠和游荡分别计算察觉率，+3 在四格距离分别为 1/6 和 1/4。已有追击目标仍能攻击，强化隐匿时相邻睡眠者可保持睡眠。沿用未装备晦暗时的原有 AI。
- P3-02-A 缠绕先产生根甲再抵挡本次攻击，随后结算普通护甲。三层、12 点原伤、2 点普通护甲时实扣 6。跨读档保留根甲，余 1 点仍按原版抵挡完整单次额度，移动和换层清除。
- P3-02-A/B 粘稠在普通护甲之后、攻击附加效果之前分摊伤害。验证 +0 至 +2、奥术倍率超出 100%、进食保护、叠加不推迟首次结算、切换刻印和半回合读档。21 点延迟伤害依次减至 19 和 18，最后一跳可致死。旧档缺字段取零，负根甲、无效余额及到期时刻组合拒读。
- P3-02-A/B 反斥沿攻击者背后的魔法弹道击退，验证空路、撞墙受伤和麻痹、撞击致死、坠落以及黏附投掷物跨层掉落。读档核对存活状态和调度归属。
- P3-02-A 敌法接入雷霆法杖连锁自伤及诅咒法杖反冲。相邻目标实测有无刻印的雷霆反噬，种子 30212 核对 64 次 +3 的 3–8 减伤抽样。
- 初测两项断言有误。英雄首个等待结束时追击者可能尚未轮到行动，改为按行动表跨过首次出手时间。击杀后楼层仍保存死亡记录，改查生命状态和调度表。修正后 15 项通过，新增坠落、实战粘稠、敌法对照后 18 项通过。
- 范围为当前战士和一区已有入口。未逐项实测拟态怪初击、震爆方石自伤、Boss 击退折半、落点陷阱及诅咒法杖反冲。未接后续区域魔法来源或特殊敌人察觉模型。缠绕沿用原版根甲规则，地缚根植物自身的既有祝福和治疗行为留给植物包。未做 JVM 重放。

| 2bed452 验证命令 | 结果及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~ArmorDefenseTests | 初测退出 1，p302-glyph3.log。复跑退出 0，p302-glyph3-r1.log。最终 18 过，退出 0，p302-glyph3-final.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，986 过，p302-glyph3-all.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~ArmorDefenseTests" | 退出 0，19 过，p302-glyph3-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 退出 0 且 PASS，p302-glyph3-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

## 2026-12-18 七种护甲诅咒 · dev@b794e61

基线 44aaab8，原版 4.0.3 @ 0fbf411。Codex 实现及用户授权的本周单人复验。只覆盖本节。复用 HeroIntent、战斗命中、楼层时钟及存档。共用类型 MobKind 在 DungeonRoomKind.cs 末尾追加镜像枚举值，未改生成算法。S 仅涉及镜像、毒气及旧档缺字段。

[ArmorCurseTests](../../../tests/managed/items/ArmorCurseTests.cs) 使用种子 30215 逐种比较 +0、+8 护甲各 128 次抽样，核对命中消耗一次抽样、未命中不触发。命令夹具种子 301004，以高等级奥术之戒保证触发。

| P3-02-A/B | 基础概率 | 验证 |
|---|---|---|
| 反熵 | 1/8 | 邻敌熄火后冻结，陆地 10 回合、水中 30 回合。穿戴者仅在陆地自燃。 |
| 腐蚀 | 1/10 | 九格苛性淤泥重设为 10 回合，验证免疫及跨档。 |
| 定相 | 1/20 | 命中伤害归零，普通楼层传送，锁层无可达落点时留在原位，唯一落点触发星花。 |
| 代谢 | 1/6 | 每点恢复耗 10 饱食度，最多 4 点。满血、缺 1 点、缺 9 点与饥荒边界。 |
| 分身 | 1/20 | 跳过 0、3 次浮点抽样复制满血巨鼠，1、2 次生成友方镜像。跨档核对调度、黏附物唯一归属、镜像首次命中解除隐形。无空格不生成，伪造镜像经验拒读。 |
| 丛生 | 1/20 | 默认种子池即时激活植物，未消费脚下原有植物。 |
| 恶臭 | 1/8 | 脚下加入 250 单位毒气，按楼层保存浓度，验证墙壁阻隔、免疫、敌我伤害、消散、致死、可见格快照及非法浓度拒读。 |

边界为已接入的一区战士。旧档无毒气按空处理。扩散使用现有整数状态时钟，未独立复刻原版 Blob 调度。丛生复用当前植物规则，未逐种比对原版。分身排除 Boss、拟态怪、雕像和 NPC，替代怪物按当前一区种类抽取，未接史莱姆和稀有变种。镜像使用现有寻路和简化近战仇恨，未覆盖全部武器特效与跨层跟随。定相常规层沿用本项目可通行格筛选。未做 JVM 重放、诅咒生成分布或专属桌面表现验收，镜像目前走画布默认怪物裁片，毒气只提供可见格快照。

| b794e61 验证命令 | 结果及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~ArmorCurseTests | 退出 0，26 过，p302-curse-final.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，1012 过，p302-curse-all.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~ArmorCurseTests" | 退出 0，27 过，p302-curse-release.log |
| Godot --headless --path . --script res://tests/godot/脚本名.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 退出 0 且 PASS，p302-curse-脚本名.log。仍有 MicrosoftDiContainer 退出清理警告 |

## 2026-12-18 武器修饰器单人复验

基线 dev@77cc23b，产品与测试 61d8b25，固定原版 4.0.3 @ 0fbf411。Codex 实现并按本周授权单人复验，无第二位验收者。仅覆盖当前基础战士与一区的 P3-02-A/B。任务包继续执行。

### 入口和设计

- [修饰器规则](../../../scripts/world/items/WeaponModifierRules.cs)的 27 个 ID 与 [P1-02 清单](../../research/item-catalog.md)的 weapon_enchantment、weapon_curse 两组做集合差，双向均为空。正面按原版 5/8/4 分池，概率 50%/40%/10%。十种诅咒另池等权。附魔符石先校验可升级装备、再消费、按品级排除原效果。祛邪卷轴和治疗之井共用 EquipmentRules.Cleanse。升级前按原等级判定附魔损失，投掷武器若仍带诅咒则保留原绑定。
- SubmitHeroIntentCommand 接入近战、普通投掷、飞镖借弩、方石对怪和重型回旋镖返程。[命中规则](../../../scripts/simulation/combat/WeaponEffects.cs)只在命中后生成本击结果，[楼层系统](../../../scripts/system/dungeon/DungeonGameplaySystem.WeaponModifiers.cs)处理旁观者、地形和位移。索敌及妄为另在瞄准和命中前参与计算。击杀只由原调度身份结算一次。
- S 限装备、地面物品、持续状态和校验。魔晶与易爆状态跟随实例，拆堆不复制积热。重附魔时遍历已加载楼层，清理同组旧效果，回收时随母堆合并。没有新增第二份全局附魔登记。旧档缺少 modifier 按无修饰器读取。
- [专项用例](../../../tests/managed/items/WeaponModifierTests.cs)使用生产架构与临时文件存档，局种 301004。普通概率检查与 +20 奥术之戒强制触发分开。随机池另以 30227 对照 2048 次选择。下表列出实际检查，不代表每个概率都做过统计检验。

### P3-02-A 逐项证据

| 修饰器 | 断言 |
|---|---|
| 烈焰 | 命中附着燃烧并跨档。 |
| 寒霜 | 近战与弩射飞镖施加寒冷，飞镖不带走弩的附魔。 |
| 恒动 | 2 血承受 10 点，储存 8，首回合衰减到 7.8。连续击杀不重复储存，非致死命中耗尽。 |
| 电击 | 旁观者受连锁伤害。 |
| 猛毒 | 首次中毒延迟计数跨档，活体雕像和怨灵免疫。 |
| 招架 | 保护量可消耗，重复触发只保留一层，常规五回合失效。 |
| 繁茂 | 优先在命中格生成高草。 |
| 异质 | 旁观敌人恐惧，主目标排除。 |
| 弹性 | 近战沿攻击方向击退。 |
| 幸运 | 击杀巨鼠在原格追加掉落。 |
| 索敌 | 短剑距离 2 命中，投掷石隔墙命中，落点保留修饰器。 |
| 紊乱 | 随机池 15 种，排除自身和索敌。消耗恒动储伤，临时魔晶不覆盖紊乱。 |
| 锋锐 | 6 血受 6 点转为流血，受 7 点直接斩杀。无机物免疫。 |
| 腐化 | 致死生成新身份、零经验友军，强化时带激素涌动。跨档验证衰减、死亡、拟态怪掉落及雕像武器唯一归属。 |
| 魔晶 | 10 点伤害追加 4 点，磨损、临界保护、修复、碎裂及投掷耐久最多 30 次。 |
| 死神 | 伤后按已损生命比例平方判定，击杀 30/200 血目标。 |
| 血饮 | 验证满血与空血概率、低血量治疗和生命上限。 |
| 喧闹 | 旁观者目标改为攻击者。 |
| 转移 | 命中后换位，不与英雄重叠。 |
| 炫目 | 攻击者与可见目标均致盲，跨档保持。 |
| 易爆 | 计数跨档，零消耗不提前爆炸。拆分、回收、投掷石、重型回旋镖和方石分别检查热量和磨损。 |
| 友善 | 双向魅惑，后续攻击被拒且不耗时。 |
| 极化 | 种子 992 对照 80 次，5 点变为 8 或 0。 |
| 激流 | 命中格变水，目标位移。 |
| 血祭 | 攻击者流血并失去生命，跨档保持。 |
| 妄为 | 攻击系数降至 1/5，命中后解除。 |
| 奇迹 | 调用现有诅咒法杖入口，检查混沌效果日志。 |

### P3-02-B 反例与修复

- 首轮 53 项中易爆用例失败。计数为 1 时首次抽中零消耗，修正了“下一击必爆”的测试预期。复验先保持 1，再验证下一击爆炸一次。
- 对照 Char.damage 补上锋锐替代直接伤害和严格过量例外。对照 MissileWeapon.damage 与 decrementDurability 将易爆额外九次磨损从母堆移至飞出件，最低留 1，常规磨损另扣。新增方石落地回写和回旋镖在途读档断言。
- 验证无效飞镖不耗符石和时间，目标位置失效不磨损，未知诅咒不泄露名称，祛邪可选投掷物，魔晶升级修复与高等级丢失，重附魔后无旧效果复活，伪造地面 ID、魔晶显示耐久及零容量招架盾拒读。

### 已知差异

- 新建普通楼层时沿用当前下水道生成器已有的近战武器绑定标记。已绑定的抽诅咒，未绑定的用楼层种子派生流抽 10% 正面效果。完整生成分布、原版随机流位置、容器与特殊掉落的修饰器生成留待后续。没有对旧档重新抽样。
- 幸运按现有物品表抽取，中档用双份普通消耗品，高档保留附魔符石、经验药剂、嬗变卷轴及双份中档。未接入异种药卷、炸弹和蜂蜜罐。奇迹复用当前四分支诅咒法杖逻辑，完整效果池留待 P3-04。
- 腐化使用现有友军寻路和战斗，未逐种复现特殊 AI。激流使用现有可通行地形与推移，爆炸验证角色伤害与耐久，未核对全部物品和地形破坏。方石自伤、镜像或敌方持械的全套附魔组合、跨层随从、专属职业与硬化附魔未验。未执行 JVM 对局重放和专属桌面特效验收。

| 61d8b25 本地复验 | 结果及 artifacts 下日志 |
|---|---|
| dotnet test tests/managed --no-restore --filter FullyQualifiedName~WeaponModifierTests | 退出 0，67 过，p302-weapons-trophy.log |
| dotnet test tests/managed --no-restore --no-build | 退出 0，1079 过，0 跳过，p302-weapons-all-final.log |
| dotnet test tests/managed --no-restore -c Release --filter "FullyQualifiedName~B_DisabledProductionRun&#124;FullyQualifiedName~WeaponModifierTests" | 退出 0，68 过，p302-weapons-release.log |
| Godot 4.7.2 Mono --headless --editor --path . --import --quit | 退出 0，p302-weapons-import.log |
| Godot --headless --path . --script res://tests/godot/各套件.gd | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 各退出 0 且输出 SMOKE PASS，p302-weapons-各套件.log。退出时仍有既有 MicrosoftDiContainer 冻结清理警告。 |

## 2026-12-18 装备抽样与纹章单人复验

基线 dev@a9ad5bf。纹章修复 ccce3d2，生成、投掷物鉴定与回归测试 9951f8a，原版探针 8eada53。用户授权 Codex 实现并单人复验，无第二位验收者。G 仅限装备抽样和传递。S 复用原有鉴定进度字段，只调整校验。P3-02 继续执行。

### 开发与自测

- [EquipmentGenerator](../../../scripts/world/items/EquipmentGenerator.cs) 负责各阶武器与投掷物的消耗式抽取、护甲选阶、等级、效果及特殊奖励。普通区域 0 的二至五阶权重为 75/20/4/1，+0 至 +2 为 75/20/5。无饰品时绑定诅咒 30%，未绑定的正面效果占全部武器或投掷物的 10%、护甲的 15%。
- [SewerEquipment](../../../scripts/world/generation/SewerEquipment.cs) 按单局初始化顺序接续装备类别种子。新建一至四层另取楼层种子派生流，原落点流按旧顺序保留抽数。固定装备位、雕像和武器库消耗各阶余量。换层只重放前面至多三层的计划，无需重新绘图或从背包反推余量。已落地或消耗的旧装备不重新生成。
- [GroundItemSpec.CreateInstance](../../../scripts/world/generation/SewerSpawnSpecs.cs) 统一地面、容器和怪物持物的实例化。附魔和刻印在生成阶段确定，运行时分配实例编号。[投掷命中](../../../scripts/system/dungeon/DungeonGameplaySystem.Throw.cs) 在命中时揭露诅咒，每次推进 1 次鉴定，初始可用 5 次，总计 10 次。背包经验补充可用次数，拆投和回收按同一组保留较深进度，避免重复计数。
- 先跑 16 项楼层测试和 145 项既有装备、战士等回归。开发中首份 3,000 条样本与预期摘要相符，实际只覆盖 41 种定义，补到 6,000 条。首次全量 1,098 过、4 失败，修复下述组号断言并新增回旋镖和落地合堆用例后复跑。

### P3-02-A 与 P3-02-B 复验

| 范围 | 输入和观察 |
|---|---|
| A · 普通装备 | [Java 探针](../../../tests/fixtures/reference/equipment/EquipmentProbe.java)在固定 4.0.3 原版创建空装英雄，以 123 调用 Generator.fullReset，以 456 重复 2,000 轮 randomWeapon(0)、randomArmor(0)、randomMissile(0)。两次独立 JVM 输出逐字节相等。[托管抽样](../../../tests/managed/items/EquipmentGenerationTests.cs)的定义、等级、效果逐行按 UTF-8 和 LF 计算 SHA-256，均为 `11c2f10571f4a880ed5647ebd30ed85dcbace0407de00284273aaaaff7b7128a`。覆盖 26 种近战、4 种护甲、12 种投掷物及全部 48 种修饰器，另查数量和初始未知状态。 |
| A/B · 生成隔离 | [固定回归](../../../tests/managed/generation/EquipmentPlacementTests.cs)以修改前的种子 0、301004、20260401 逐层取 1–5 层，核对地形、房间、外观差异、怪物、陷阱、植物、井、装备位置和非装备掉落。改动后 3 组摘要相同。301004 单层预览与按序换层装备一致。 |
| A/B · 生产存读 | 20260401 从战士新局出发，将英雄置于出口后用 Descend 换层。每层比较生成规格、运行实例与保存后销毁再加载的实例。含首层极化手里剑、箱中恒动弯刀、二层腐蚀皮甲、四层雕像腐化短剑。专项另查雕像正面附魔、墓室诅咒绑定与正面刻印共存、水池与哨卫奖励去咒并独立于常规牌组。 |
| A/B · 纹章 | [SealTransferTests](../../../tests/managed/items/SealTransferTests.cs)逐一核对 21 种刻印 × 天赋 0/1/2 级。原先直转在 0/1 级时用拆下后的空刻印拒绝诅咒护甲。按 BrokenSeal.affixToArmor 先看原刻印再决定转移，未达 2 级的诅咒仍留在原甲。未知目标、普通章贴绑定甲和异刻印未选都保留来源。同刻印无需选择。满包两种选择均只转移一次 +1，拆章落地，读档保留唯一归属。 |
| A/B · 投掷组 | [MissileIdentificationTests](../../../tests/managed/items/MissileIdentificationTests.cs)验证实际拾取、空投、命中、鱼叉黏附、方石落地、重型回旋镖在途和读档。鉴定或祛邪后的同组回收不分裂，另一组保持未知。篡改地面可用次数为 5.01 或剩余次数为 10.01 均拒读。 |
| B · 旧测试反例 | 301004 首层已自然生成另一组重型回旋镖。旧测试在 miss、resume、stairs、upgrade 回收后要求整层无同名物，误报 4 次。改查本组无残留，同时比较原有各组的实例号、组号、位置、件数和耐久。9 个回旋镖场景全部通过。 |

### 本地复跑

专项过滤器为 `FullyQualifiedName~EquipmentGenerationTests|FullyQualifiedName~MissileIdentificationTests|FullyQualifiedName~EquipmentPlacementTests|FullyQualifiedName~SealTransferTests|FullyQualifiedName~P302_BoomerangFlight`。以下日志位于 artifacts，命令均退出 0。

| 命令 | 结果 |
|---|---|
| `dotnet test tests/managed --no-restore` 加专项过滤器，再用 `--no-build` 复验 | 34 过，p302-generation-r1.log、p302-generation-verify.log |
| `dotnet test tests/managed --no-restore --no-build` | 1,104 过、0 跳过，p302-generation-all-final.log。首次失败见 p302-generation-all.log |
| `dotnet test tests/managed --no-restore -c Release` 加专项过滤器及 B_DisabledProductionRun | 35 过，p302-generation-release.log |
| `python -X utf8 tests/fixtures/reference/equipment/verify.py` | 双 JVM 6,000 条一致，p302-generation-equipment.log |
| `python -X utf8 tools/reference/generation/replay.py --report-json artifacts/p302-generation-reference.json` | 5 个种子及原有生成样本通过，p302-generation-reference.log |
| Godot 4.7.2 Mono `--headless --editor --path . --import --quit`，随后 `--headless --path . --script res://tests/godot/各套件.gd` | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 各输出 SMOKE PASS。p302-generation-import.log 与 p302-generation-各套件.log。退出时仍有 MicrosoftDiContainer 冻结清理警告。 |

### 验证边界

双 JVM 对照覆盖指定输入下的普通装备抽样。下水道仍保留本项目的装备槽数、奖励分支与落点规则。条件宝箱和拟态怪装备采用默认权重，墓室、水池和哨卫房仅在既有奖励表抽到装备时套用特殊规则。未验证真实整局的抽取次序和 JVM 续流、所有敌方持械触发、历史客户端存档或专属桌面交互。后续核对六种职业护甲与王冠转化、灵能弓、MirrorSword、跨包变体和整包逐项证据。

## 2026-12-18 职业护甲与皇冠转化单人复验

基线 dev@feacb36。实现与托管测试 6420ab9，原版探针 740c807。用户授权 Codex 实现并单人复验，无第二位验收者。I/D 接入物品、规则、模型、业务命令和快照，S 仅增加职业护甲与能力选择所需的可选字段和校验。未修改 G 或 UI。整包执行中。

### 开发与自测

- [ClassArmorRules](../../../scripts/world/items/ClassArmorRules.cs) 定义六种职业护甲和 18 项能力选择。以英雄保存所选能力，每件护甲独立保存实际阶级和充能。职业甲外观取第六档，实际阶级仍为 1–5。防护、力量需求、超重和纹章护盾使用实际阶级。新取得的职业甲默认五阶、零充能。
- [HeroIntent](../../../scripts/cqrs/dungeon/HeroIntent.cs) 提供 WearCrown、WearCrownRandomly、ChooseArmorAbility 和 TransferArmor。选定时复核英雄职业、当前护甲实例和皇冠归属。缺选项不会自动随机。转化保留本项目原甲实例号，沿用等级、阶级、强化、刻印、诅咒、纹章和等级已知状态，揭示诅咒状态。成功耗一回合，初始化 50% 充能。
- [HeroBelongingsState](../../../scripts/world/items/HeroBelongingsState.cs) 负责转移时消耗另一件护甲并清理原归属。职业甲保留自身充能和实例号，继承另一件甲的属性。若另一件甲带纹章，其等级已经包含纹章加成。若仅职业甲带纹章，原章加成重新计入一次，另一件甲有刻印时优先采用，无刻印时按符文转移天赋判断能否保留。两件各带一枚章在正常单章流程不会出现，开发构造下拒绝操作，避免丢章。
- [地牢状态时钟](../../../scripts/system/dungeon/DungeonGameplaySystem.cs) 每次读取当前装备，穿戴时每个允许恢复的整刻增加 0.2 个百分点并应用能量戒指倍率，最大 100%。没有独立订阅需要读档重建。转化一回合后的常规快照为 50.2%。
- 首批 19 项命令测试通过，补充诅咒、恢复、落地、拒读和双 JVM 样本后 [ClassArmorTests](../../../tests/managed/items/ClassArmorTests.cs) 共 24 项通过。开发环境登记数从 138 增至 145，沿用全目录地面投放回归。下水道自然掉落表不加入皇冠或职业护甲。

### P3-02-A 逐项核对

| 职业护甲 | 能力选择顺序 |
|---|---|
| 英雄板甲 warrior_armor | 英勇之跃、震地冲击、苦痛坚忍 |
| 英雄法袍 mage_armor | 元素风暴、狂野魔法、空间信标 |
| 英雄风衣 rogue_armor | 烟幕爆炸、夺命印记、暗影映像 |
| 英雄披风 huntress_armor | 灵魂飞刃、自然之力、灵能飞鹰 |
| 英雄胸铠 duelist_armor | 公平决斗、元素打击、虚晃一招 |
| 英雄祭服 cleric_armor | 超凡升天、三位一体、万物一心 |

[ClassArmorProbe](../../../tests/fixtures/reference/equipment/ClassArmorProbe.java) 在固定原版 4.0.3 直接执行 ClassArmor.upgrade。六职业 × 五阶 × 已知未绑定或未知绑定两种状态，共 60 组。原甲等级为阶级减一，强化防御，刻印涌流，战士带纹章。两次 JVM 输出一致，托管结果 SHA-256 同为 `56ff3c4bc5cc239a6eb43108e2219657362245087a9a69520c6f4ed0a512b0ec`。摘要覆盖物品 ID、能力顺序、实际阶级、外观、等级、力量需求、减伤上下限与已知标记。另在两端断言强化、刻印、纹章、诅咒和初始充能。

六种职业各用种子 301004 正式新局，按顺序复核候选并使用第二项转化，保存、销毁、加载后检查护甲和能力，等待一回合只充能一次。另验明确随机、直接取得职业甲后的无冠补选、能量戒指倍率、封锁暂停、卸甲暂停与充能封顶。没有施放高阶能力。

### P3-02-B 反例与边界

- 裸身、目标已换、错误来源、跨职业选择、漏选、重复提交和补选后再选均拒绝。手动选择不消费选择随机数。原甲等级未知且绑定时仍隐藏等级，绑定阻止换装。
- 五种普通护甲分别转移到带 +1 纹章的职业甲，拆章后只扣除一级。背包满时，背包中的职业甲可吸收穿戴中的带章护甲，装备位清空，读档再装备只保留一枚章。拒绝自身、非甲、消失目标和双章冲突。
- 投到地面后保存、重建、拾回和穿戴，阶级、纹章和充能保持。伪造能力、错职业、普通甲附加职业字段、缺失职业甲状态、缺失充能、充能越界、装备栏或地面阶级越界均拒读。无新增字段的普通装备存档仍可加载。
- 本轮只覆盖皇冠的装备转化，皇冠后期获取与其他任务用途归 P3-08。按路线，高阶能力施放、天赋及其他职业完整成长留到重构后。桌面选项界面与动画归 P5。未接入硬化、诅咒注能和精通药剂额外字段，后续需补转化传递。Boss 封锁复用当前楼层锁定状态，未复刻原版伤害延长恢复窗口。未实测历史客户端整局存档。

### 本地复跑

以下命令均退出 0，日志位于 artifacts。专项过滤器为 `FullyQualifiedName~ClassArmorTests|FullyQualifiedName~SealTransferTests|FullyQualifiedName~WarriorTests`。

| 命令 | 结果 |
|---|---|
| `dotnet test tests/managed --no-restore --filter FullyQualifiedName~ClassArmorTests` | 24 项，p302-class-jvm-check.log |
| `dotnet test tests/managed --no-restore --no-build` 加专项过滤器 | 提交后复验 73 项，p302-class-verify.log |
| `dotnet test tests/managed --no-restore --no-build` | 1,128 项，0 跳过，p302-class-all.log |
| `dotnet test tests/managed --no-restore -c Release` 加专项过滤器及 B_DisabledProductionRun | 73 项，p302-class-release.log |
| `python -X utf8 tests/fixtures/reference/equipment/verify.py` | 双 JVM 普通装备 6,000 条、职业甲转化 60 组均匹配，p302-class-reference.log |
| Godot 4.7.2 Mono `--headless --editor --path . --import --quit`，随后 `--headless --path . --script res://tests/godot/各套件.gd` | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 各输出 SMOKE PASS。p302-class-import.log、p302-class-各套件.log。退出仍有 MicrosoftDiContainer 冻结清理警告。 |

## 2026-12-18 灵能弓与镜像巨剑单人复验

基线 dev@5087d8b。物品与动作 387f030，桌面交互 aed8049，清单与原版探针 20cfa16。用户指定 Codex 实现并单人复验，无第二位验收者。I/D 负责物品、战斗、快照与受控投放，S 只校验本包弓的原始等级，U 限灵能弓射击交互。未改 G。结论覆盖这批改动，整包仍在执行。

### 开发与自测

- [女猎手开局](../../../scripts/world/items/HeroBelongingsState.cs)保留拳套，第一槽绑定已鉴定的灵能弓。沿用项目的其余开局物品，启用水袋快捷选项时移至第四槽。弓不占武器栏。原版未限制持弓者的射击职业，开局与奖励按职业发放。
- [射击与投掷](../../../scripts/system/dungeon/DungeonGameplaySystem.Throw.cs)共用弹道、命中和命中后的击杀结算。Shoot 在取出物品前分流，箭仅用作飞行反馈。ThrowItem 才转移弓的归属。弓不产生投掷组、弹药实例或回收物。魔晶损耗留在弓的附魔状态上。索敌预览和实射共享距离及落点规则，预览只使用快照可见信息。
- [灵能弓规则](../../../scripts/world/items/SpiritBowRules.cs)按当前英雄等级除以 5 向下取整。背包、地面、快捷栏、攻击与附魔都按需取值，原始物品等级保持 0。神射加到伤害，不改变力量需求和附魔等级。允许强化符石改变速度或伤害，拒绝升级卷轴。
- [镜子奖励](../../../scripts/world/items/VaultMirrorRules.cs)用外层一次长整数抽取建立独立随机流。决斗家获得已鉴定的 +3 附魔镜像巨剑，女猎手获得已鉴定的附魔灵能弓。镜像巨剑继承巨剑属性和外观，可作嬗变材料。专属武器不加入常规装备池和嬗变结果。通过 [Debug 实验室](../../development.md) 的 vault_reward 重放，普通下水道没有金库奖励入口。
- 首次存读和实验室回归 36 过、1 失败。旧用例仍要求拒绝 spirit_bow，换用未接入的 cloak_of_shadows。随后 10 项中 1 项失败，附魔符石用可升级性拦截灵能弓，实际未附魔。修正命令入口后 10 项全过。补充地面、巨剑和索敌反例后 13 项通过。对应 artifacts/p302-unique-first、focus、focus2、focus3 日志，文件前缀均为 p302-unique-。

### P3-02-A 核对

| 路径 | 复验结果 |
|---|---|
| [原版探针](../../../tests/fixtures/reference/equipment/SpiritBowProbe.java)与[灵能弓测试](../../../tests/managed/items/SpiritBowTests.cs) | 固定原版 4.0.3 的 SpiritBow、SpiritArrow 逐级核对 1–30 级，VaultMirror.createReward 两职业各一次。30 级弓 +6、力量 7、伤害 7–18。种子 456 两件奖励均为寒霜附魔，巨剑 +3、力量 16、伤害 8–48。双 JVM 和托管摘要均为 `5da540520bb364c60fa852cdaedd0d6d9a8b3412f83b41d284a7d36cfb11ee88`。 |
| [镜像巨剑](../../../tests/managed/items/MirrorSwordTests.cs) | 力量 15 超重一级，16 消除惩罚。实战命中、升级至 +4、存读、连续 12 次同阶嬗变，等级保留且无专属产物。另检查外层随机数消耗和错误职业拒绝。 |
| [桌面冒烟](../../../tests/godot/dungeon_view_session_smoke.gd) | 第二局由选角页进入女猎手。发出背包和快捷槽按钮按下信号，调用画布选格回调。再次点快捷槽或选择自身取消，均不耗回合。两次射击各推进一回合并保留绑定，单独扔出后清槽。 |
| [清单映射](../../../tests/managed/items/EquipmentCatalogTests.cs) | 从 P1-02 冻结清单核对 74 个主归属条目，含 73 个定义及带刻印纹章变体。核对可堆叠、可升级、非空阶级和专属武器标记。48 个修饰器核对 ID、家族及诅咒属性，护甲另比稀有度。这项只覆盖映射。 |

### P3-02-B 反例与边界

- 拒绝装备弓、用其他物品射击、射自己、越界、扔出后重用旧号、伪造背包或地面弓等级。实射不增加实例号。墙后目标在普通射击时未受伤，索敌可穿墙命中。检查四格内、五格外和空墙落点。神射、附魔、强化、魔晶损耗、快捷绑定与地面显示经保存重建核对。
- [实验室测试](../../../tests/managed/run/SewerLabTests.cs)覆盖两职业奖励、错误职业和篡改初始等级。每种已登记物品各在五层投放读回，共 147 × 5 例。金库奖励使用受控入口，保留测试角色开局物品。真实金库事件、入场收包和离场筛选未接入，专属标记已可供后续筛选。未实现决斗家武技、狙击手特殊射击和其他高阶天赋。未比较动画像素、音频、历史客户端整局存档或完整 JVM 随机续流。

### 本地复跑

下表最终命令退出码均为 0。日志位于 artifacts，前缀 p302-unique-。关联过滤器取 FullyQualifiedName 包含 SpiritBowTests、MirrorSwordTests、WeaponModifierTests、EquipmentGenerationTests、ClassArmorTests 或 B_DisabledProductionRun，Debug 另含 EquipmentCatalogTests、MirrorWeaponReward 和 B_RejectBeforeSave。

| 命令 | 结果 |
|---|---|
| `dotnet test tests/managed --no-restore` 加关联过滤器 | 开发 111 项通过，提交后 dev@20cfa16 复跑 111 项通过。regression.log、review.log |
| `dotnet test tests/managed --no-restore --no-build` | 全量 1,142 项通过，零跳过。all.log |
| `dotnet test tests/managed --no-restore -c Release` 加关联过滤器 | 106 项通过，含实验室隔离检查。release.log |
| `python -X utf8 tests/fixtures/reference/equipment/verify.py` | 原版归档源码校验、双 JVM 32 组专属武器、6,000 条普通装备、60 组职业护甲摘要通过。reference.log |
| `dotnet run --project tests/sewer_lab --no-restore -- artifacts/p302-unique-职业名.json` | 按开发说明重放 huntress 和 duelist，均为 Item=21、Target=768、Turns=1、Action=Accepted。huntress.log、duelist.log |
| Godot 4.7.2 Mono `--headless --editor --path . --import --quit` 及 `--headless --path . --script res://tests/godot/各套件.gd` | desktop_ui_smoke、application_cqrs_smoke、dungeon_view_session_smoke 均输出 SMOKE PASS。import.log、各套件.log。退出仍有 MicrosoftDiContainer 冻结清理警告。 |

## 2026-12-18 硬化、诅咒注能、精通和逐项复验

dev@cf69370 继续，Codex 实现 be17ba6、bbc51c5，对照 6eae820、e9f2536，业务逐项复验 c92dd2d、cbe6daa。范围 I/D 及 S 中的装备字段与校验。本轮未调整抽样器或物品获取途径。

### P3-02-A

- [EquipmentBonuses](../../../scripts/world/items/EquipmentBonuses.cs)按 WndBlacksmith、PotionOfMastery 与 CurseInfusion 分别判定目标。硬化要求可升级、已鉴定且未绑定，空白装备也能硬化。精通一次降低两点力量需求，含普通和涂药镖。灵能弓可注能，不可硬化或精通。已有诅咒首次注能保留原诅咒，再注能排除当前效果。
- 基础等级归实例，注能在使用时加 1 和每 6 级的额外 1 级。灵能弓取角色等级除以 5 的整数部分作为基础，按原版另算箭矢上下限。精通后的需求仅作用于这一实例。实战、护甲、刻印、十字弩、投掷耐久和背包显示使用有效数值。投掷组淘汰和保存仍取基础等级。旧档无 bonuses 按全关处理。
- [升级测试](../../../tests/managed/items/EquipmentBonusTests.cs)按 Weapon.upgrade、Armor.upgrade、MissileWeapon.upgrade 对照鳞甲、巨斧和投石。带效果时，升级前有效等级 +6 至 +10 依次有 10%、20%、40%、80%、100% 概率击穿硬化。该次保留效果，空白硬化不抽随机数。4,992 组比较基础等级、有效等级、力量、硬化、注能、修饰器存留、绑定及随机续值。另对照 30 个角色等级的注能弓。
- 皇冠转化继承三项标记，职业护甲吸收普通护甲时保留接收方的硬化，接收供体的基础等级、精通与注能。拆章只带走可转移刻印和纹章本身的升级。合堆合并硬化与精通，同组修饰器优先级为注能、正面、空白、普通诅咒。分离件回收不重复累计易爆热量。
- 依 [P1-02 清单](../../../tools/reference/items/item-catalog.json)复验 74 个主条目、48 个修饰器和 3 个跨包条目的装备部分，详见[逐项证据](../../execution/submissions/P3-02-items.md)。跨包魔杖两种形态由原版分别构造，托管侧共享近战属性，尚未表示所灌注的法杖。

### P3-02-B

- 反例为种子 301004、战士、下水道第一层、精通镐子和 16 张嬗变卷轴，连续以同一实例号为目标。原版 Generator 的 WEP_T2 中 Pickaxe 权重为 0。预期镐子可作材料，产物为其他二阶武器。修复前清单专属标记检查和禁止产出镐子的断言都失败，p302-secondary-before.log 退出 1。bbc51c5 补入专属武器，16 次转换后复验阶级、精通及续局。
- 验证去诅咒与重附魔清除相应注能，未清除诅咒效果时区分绑定与注能。升级前投掷件不能靠注能后的较高等级越过组号失效检查。地面、装备、背包和回收后检查属性。缺字段旧档能恢复，不合法目标、无诅咒却有注能等错误输入拒绝。
- [实验室示例](../../development.md)用种子 20260505 在第二层投放 +6 巨斧，硬化、精通、注能后等待一次。实例 34，目标 1134，动作 Accepted，保存等级 6、三项标记和友善诅咒。快照用例检查有效等级 +8、力量 15。未鉴定硬化与戒指目标被拒。药剂消耗、法术配方及铁匠服务由相应任务提供，正式局无免费强化动作。

### 验证记录

首轮强化与跨包回归 234 项、Release 231 项、全量 1,171 项。补入逐项测试和原版属性后，cbe6daa 关联 534 项、Release 407 项、全量 1,367 项，均退出 0。命令、原版摘要、桌面问题和最终复验见[交付](../../execution/submissions/P3-02.md)和[整包报告](P3-02.md)。
