# P3-02 首批单人复验记录

2026-12-17 · dev · 用户授权 Codex 在本周单人复验。实现、检查和修复均由 Codex 完成。仅覆盖 P3-02-A 的升级耐久，整包仍在执行。

- 基线 e6ab4cb，反例 b32d4de。固定原版 4.0.3 的 MissileWeapon.java 第 148–170 行在正常升级时恢复满耐久。
- [P302Review_UpgradeRestoresWornMissiles](../../../tests/managed/items/EquipmentAndInventoryTests.cs) 用种子 302002 和战士初始三枚投石，将耐久设为 17。SubmitHeroIntentCommand 使用升级卷轴，卷轴消耗，投石 +1，数量仍为 3。预期耐久 100，实际 17。dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302Review 退出 1，见 artifacts/p302-review.log。
- 修复 022a56e 将纹章升级限制在护甲，投掷物恢复满耐久。复验通过。dotnet test tests/managed --no-restore --filter "FullyQualifiedName~EquipmentProgressionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~Warrior|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests" 退出 0，104 项通过，见 artifacts/p302-r1.log。
- 未覆盖原版按 setID 追踪的分散投掷物。直接补满数量会让已落地或黏附的旧件重复回收，需与组别追踪一起处理。本次修复未重跑全量与 Godot。
