# P3-02 首批单人复验记录

2026-12-17 · dev · 用户授权 Codex 在本周单人复验。实现、检查和修复均由 Codex 完成。仅覆盖 P3-02-A 的升级耐久，整包仍在执行。

- 基线 e6ab4cb，反例 b32d4de。固定原版 4.0.3 的 MissileWeapon.java 第 148–170 行在正常升级时恢复满耐久。
- [P302Review_UpgradeRestoresWornMissiles](../../../tests/managed/items/EquipmentAndInventoryTests.cs) 用种子 302002 和战士初始三枚投石，将耐久设为 17。SubmitHeroIntentCommand 使用升级卷轴，卷轴消耗，投石 +1，数量仍为 3。预期耐久 100，实际 17。dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302Review 退出 1，见 artifacts/p302-review.log。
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
