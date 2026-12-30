# P6-01-B · P3-02 涂药镖合堆与回收

2026-12-30 北京时间，`refactor`。由 resume_consumables 在独立临时副本实施，Dot 主任务排查转化边界、集成和回归。产品 `46569b3269a297998d80679ec6a0f8caa5b16ad6`，回退点 `98cef674`。[独立复核](../../acceptance/reports/P6-01-dart.md)与[黄金莲命中结算](P6-01-lotus.md)分别记录。

## 反例

1. 战士 301004 两枚同类涂药镖，剩余耐久 40 + 40 或 40 + 60。放下合堆或拾回合堆后，应该剩一枚耐久 80 或 100 的涂药镖，并返还一枚普通镖。历史实现扣减数量却丢失普通镖。
2. 只有终点受 +5 或 +15 黄金莲保护时，从 2、4 枚堆中投出致盲镖，经存读、击杀、拾回和续玩，耗尽镖头的实际余量参与合堆。旧档的正标记只能区分是否耗尽，无法表达二次命中的余量。原版复算分开处理 PinCushion.stick 后一起落地与分次拾取。+5 至 +7 的两条路径分别得 66.664665 和 66.66467，+15 分别是 99.999 和 99.99899。逐次按单精度结算。
3. 最后一枚涂药镖转化后合并，两枚都只剩镖杆，已有普通镖堆数量为 `int.MaxValue`，返还物落地，背包没有可重新绑定的物品。首版修订在这里仍调用 BindItem，实测 ArgumentNullException，进程退出 134。最终版核对收取结果再绑定，补第 44 项回归。

## 改动与边界

- [物品实例](../../../scripts/world/items/ItemInstance.cs)按 MissileWeapon.merge 先合计耐久再减 100，每耗尽一枚返一枚普通镖，最多返两堆总数。原地堆、[背包与套袋](../../../scripts/world/items/HeroBelongingsState.cs)保留有效母堆身份，空堆退役并维护槽位。无落地上下文时预检空间和上限，失败不部分修改。拾取结束后才把无法入包的普通镖落在英雄位置。合成、回收、转化和地面堆序使用同一规则。
- 保留 `1e-20f` 标记，只有非标准耗尽余量才另写可空的 SpentTipDurability，空值省略。限定涂药类型、耗尽标记、有限且在 [-100.001, 0]，背包和落地物读档同验。直接设耐久时清除旧余量。存档版本不变。旧标记无附加字段按满耐久扣一次处理，无法追溯历史多次命中的具体负量。回退到旧程序也无法保证保留新余量。
- 不改变投掷命中次数、黄金莲判定、正式指令或显示层。变动路径及 [DartMergeTests](../../../tests/managed/items/DartMergeTests.cs) 共 13 项。以 `cd2b9a00` 为实施起点，至 `98cef674` 未动这些路径，集成前后核验文件摘要。补丁 SHA-256 为 `e138e7c17eea76e6225e84a37ba86bf6d44d434dcd10a49c70585f914a9ba296`。

## 主任务验证

Linux、.NET 10.0.100、Godot 4.8 .NET SDK。隔离 Git 导出与测试档，`bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Debug`。按 [历史入口](P3-02.md) 追溯。

- 开发过程中首组 43 项有 35 项失败、8 项对照，修复后关联 712 项通过。随后补验上述转化空值。最终 44/44，TRX 摘要 `33979510f4a2b6bb01edac4ef803b6e37c9e5f895b49c69d215f66e1fa60349b`。
- 关联 733/733，含上述 44 项。筛选 FullyQualifiedName 包含 Dart、QuickSlot、Transmut、ScrollTests、EquipmentAndInventory、RunPersistenceTests、SewerContinuationTests、SewerRunTests、P304_Lotus、P302、P301_、P303Review_、P404_SameRunAtEveryInput、EquipmentLifecycleTests、P305_Text、AlchemyTests、P307_VaultExit、BagShortcutTests 中任一。逐项检查 TRX。`SPD_SEWER_TRACE` 同步产出[45 层轨迹](P6-01-draws.md)，核对 `334b0cb8` 的原始托管输出。
- 完整 Debug 使用同一构建执行 `dotnet test tests/managed --no-build --no-restore -m:1 -c Debug`，4,032/4,032，无跳过，进程与报告检查均退出 0。TRX `3bdc01806a4d4f19785ac490a71bd524fd73d2409937520a80a058edea1ca278`。完整测试再次生成的 45 层托管轨迹与 733 项时逐字节相同。后两次改动只涉及 GDScript 测试工具，未修改托管代码、配置及输入。
- 43 项版补充 30 组 JVM 参照、42 组详情、16 组转移与溢出、18 组极值及 108 次非法余量拒绝。五份常规旧档序列化相同。开发覆盖与独立重放均不累加到全量数量。
