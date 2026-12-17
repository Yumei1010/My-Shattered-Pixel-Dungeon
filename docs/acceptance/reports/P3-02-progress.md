# P3-02 首批单人复验记录

2026-12-17 · dev · 用户授权 Codex 在本周单人复验。实现、检查和修复均由 Codex 完成。仅覆盖 P3-02-A 的升级耐久，整包仍在执行。

- 基线 e6ab4cb，反例 b32d4de。固定原版 4.0.3 的 MissileWeapon.java 第 148–170 行在正常升级时恢复满耐久。
- [P302Review_UpgradeRestoresWornMissiles](../../../tests/managed/items/EquipmentAndInventoryTests.cs) 用种子 302002 和战士初始三枚投石，将耐久设为 17。SubmitHeroIntentCommand 使用升级卷轴，卷轴消耗，投石 +1，数量仍为 3。预期耐久 100，实际 17。dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302Review 退出 1，见 artifacts/p302-review.log。
- 修复 022a56e 将纹章升级限制在护甲，投掷物恢复满耐久。复验通过。dotnet test tests/managed --no-restore --filter "FullyQualifiedName~EquipmentProgressionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~Warrior|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests" 退出 0，104 项通过，见 artifacts/p302-r1.log。
- 未覆盖原版按 setID 追踪的分散投掷物。直接补满数量会让已落地或黏附的旧件重复回收，需与组别追踪一起处理。本次修复未重跑全量与 Godot。

## 方石单人复验 · 2026-12-17

实现 e0a7f08，复验 3f10780，均由 Codex 完成。P302Review_CubeSelfThrowAndRecovery 通过正式命令对战士种子 301004 执行自身格拆投。A 对角一格警报触发、距离两格警报保持激活，等待拾回后原堆 ID 不变，数量 3、耐久 79.999%。B 以 1 HP、+6 方石和高力量构造致死命中，检查生命归零、整局结束和方石死因。

dotnet test tests/managed --no-restore --filter FullyQualifiedName~P302 退出 0，11 项通过，日志 artifacts/p302-cube-review.log。仅覆盖名称含 P302 的用例。未复验其他机关组合、桌面选格和特效，未重跑全量和 Godot。整包仍在执行。
