# P3-03 消耗品与环境 · 开发记录

## 2026-12-18 · 食物、气体与地面物品

状态为 [Ready（执行中）](../work-packages/README.md)。Codex 负责实现与开发自测。基线 dev@72b0911，前置 [P3-01 R1](../acceptance/reports/P3-01.md) Accepted。领取 2c46623，用户授权 b718a94 将 S 限于本包存读、兼容和校验。未改变生成、桌面交互和其他任务的权限。整包尚未交付或独立验收。

| 实现提交 | 生产入口和设计约束 |
| --- | --- |
| 6bfd173 | [进食](../../scripts/system/dungeon/DungeonGameplaySystem.Food.cs)在消费前拒绝生果。食物先结算饥饿及自身效果，再触发进食天赋。熟果复用药效，保留自身名称，不登记药剂知识。[种子映射](../../scripts/world/items/SeedRules.cs)统一熟果、药剂及浆果和飞镖使用的默认抽样权重。 |
| c6c989e | [气体](../../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)由楼层持有，结算时先处理旧区域的角色，再扩散。快照仅提供可见格。离开某格不会把毒气变成随身中毒。 |
| 11eacbd | [地面堆](../../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)收到火冻效果时只处理散落物。冻结药瓶先移出地面，再按堆入队，每堆只碎一次。[碎裂](../../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)与投掷压格分开，避免饮用及连锁再次触发脚下机关。 |

[原版依据](../provenance.md#p3-03-消耗品与环境)为 Shattered Pixel Dungeon 4.0.3 固定提交 0fbf411d7e785c4cd99e2459d5361e2c534d65f6。[P1-02 清单](../../tools/reference/items/item-catalog.json)的 127 条 P3-03 主归属中，首批核对 35 条食物，含已有口粮和神秘生肉。以下证据只覆盖本批。

### P3-03-A · 动作、效果、知识

[FoodTests](../../tests/managed/items/FoodTests.cs) 的 `P303_FoodMatchesFrozenCatalog` 核对清单集合、能量、默认鉴定、堆叠与快捷槽能力。`P303_ConsumeOrRejectAndResume` 对下列每个 ID 检查快照、无效投掷、食用、物品数量、动作时间、饥饿、知识和新架构读档。默认进食耗时 3，零食耗时 1。表中能量为饥饿上限截断前的数值。

| 食物 ID | 能量 | 动作与专项目标 |
| --- | ---: | --- |
| `ration` | 300 | 开局口粮合堆后消耗一份 |
| `small_ration`、`chargrilled_meat`、`stewed_meat`、`fish_leftover` | 150 | 烤肉可与地面火烤产物合堆，余鱼可由春节鱼产生 |
| `mystery_meat`、`frozen_carpaccio` | 150 | 各固定五种抽样结果，核对惩罚、收益和空结果。迟缓使进食耗时增至 6 |
| `phantom_meat` | 450 | 同时核对治疗、净化、隐形和树肤 |
| `berry`、`supply_ration` | 100、200 | 第二颗浆果掉落种子，备用口粮恢复生命。IronStomach 使零食耗时为 0 且不附加保护 |
| `meat_pie` | 900 | 饱腹起始 450，吃完余 447，搜索消耗额外 4。重吃刷新，饱腹期间每 18 回合额外回血 |
| `pasty`、`blandfruit_chunks` | 450 | 普通食用 |
| `pasty__lunar_new_year` | 300 | 其余 150 转为一份余鱼，满包落地 |
| `pasty__halloween`、`pasty__pd_birthday`、`pasty__shatteredpd_birthday` | 450 | 南瓜派恢复生命，两种生日蛋糕给予经验 |
| `pasty__winter_holidays`、`pasty__new_years`、`pasty__pride` | 450 | 法杖充能、临时屏障、相邻非首领魅惑 |
| `pasty__april_fools`、`pasty__easter` | 450 | 已接入进食，神器充能待 P3-05 联调 |
| `blandfruit` | 0 | 拒绝食用，无消耗，不可绑定快捷槽 |
| `blandfruit__firefruit`、`blandfruit__icefruit`、`blandfruit__sorrowfruit`、`blandfruit__earthfruit` | 450 | 默认投掷，分别对应火、冻、毒气、麻痹气体，普通落点留下果块 |
| `blandfruit__dreamfruit`、`blandfruit__stormfruit` | 450 | 食用获得气体免疫或浮空，投碎驱散气体或释放混乱气体 |
| `blandfruit__rotfruit`、`blandfruit__sunfruit`、`blandfruit__fadefruit`、`blandfruit__swiftfruit`、`blandfruit__blindfruit`、`blandfruit__starfruit` | 450 | 力量、治疗、灵视、极速、隐形、经验。投掷保持完整 |

`P303_ThrowFruitWithoutLearningPotion` 对照全部 12 组种子、熟果和药剂，检查落点、剩余数量、日志、类型知识和读档。[WarriorTests](../../tests/managed/dungeon/WarriorTests.cs) 覆盖治疗药剂投掷不加屏障、净化和浮空等投掷可加屏障、果实不触发药剂天赋。

### P3-03-B · 边界、连锁与存读

- [FoodTests](../../tests/managed/items/FoodTests.cs) 用目标 -1 验证投掷未扣时、未扣物。耗尽的旧实例不能再次触发零食。覆盖浆果跨读档计数、旧档缺字段、饱腹重复及剩余时间非法、非战士屏障续局。保留原序列化字段 `barrierFromGlyph`。未改存档版本。
- [GasTests](../../tests/managed/items/GasTests.cs) 分别验证可见与不可见碎裂、开阔地首轮五格和中心浓度 199、先离开再扩散、读档后继续结算、阻挡眩晕移动仍耗时、关门隔断净化和免疫。缺字段按空场恢复，拒绝边界格、越界格及非正浓度。
- [ConsumableHeapTests](../../tests/managed/items/ConsumableHeapTests.cs) 验证井和深渊的完整落物、未开箱内容隔离、火烤冰冻合堆、水中保护、升级卷轴和力量药剂豁免。冰霜果引发两堆冰霜药剂及一堆毒气药剂连锁，整次耗时 1，续局后果块仍只有一份。
- 首轮暴露开局口粮描述影响快照摘要，恢复既有描述并保留原摘要。修正对通用投掷与默认瞄准的混淆，区分地缚果进食耗时和后续麻痹等待。冰霜法杖用例加入阻挡弹道的角色，以实际碰撞格校验。投掷治疗药剂、毒气造成随身中毒的旧断言按原版调整。

### 本地复现

Windows，.NET 10，Godot 4.7.2 Mono。以下命令最终均退出 0，日志在本机 `artifacts/p303-*.log`，不入库。

```powershell
$filter = 'FullyQualifiedName~FoodTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore --filter $filter
dotnet test tests/managed --no-restore --no-build
dotnet test tests/managed --no-restore -c Release --filter $filter
foreach ($name in 'application_cqrs_smoke','dungeon_view_session_smoke','desktop_ui_smoke') {
    & $godot --headless --path . --script "res://tests/godot/$name.gd"
}
```

Debug 专项 192，Debug 全量 1462，Release 专项 190，均无失败或跳过。三条 Godot 冒烟通过，退出均记录 MicrosoftDiContainer 的 `Cannot clear frozen container` 警告。冒烟验证现有启动、交互、挂起和恢复流程，未在桌面逐项操作新增食物。

将以下每行单独保存为一个 JSON 文件，按 [下水道实验室说明](../development.md) 运行 `dotnet run --project tests/sewer_lab --no-restore -- <文件>`。两例均接受一个动作，核对输出目录的 `sewer.json`。

```jsonl
{"seed":301004,"depth":1,"terrain":"Empty","id":"blandfruit__stormfruit","quantity":2,"action":"throw"}
{"seed":301004,"depth":1,"terrain":"Empty","id":"meat_pie","quantity":1,"action":"use"}
```

暴风果剩 1 枚，格 868 有 1 份果块，混乱气体在 829、868、869、907 四格的浓度依次为 332、249、249、332。全肉大饼消耗完，`well_fed` 剩余 447。

### 待做与差异

1. 下一批核对 12 种种子，检查落点、替换旧株、踩踏、抵抗及中途存读。再核 24 种药剂、24 种卷轴、12 种符石、12 种炸弹及 8 个其他条目。部分已有行为，需逐项补齐 A/B。选取取消尚未做桌面验证。
2. 节日形态由 ID 指定，未按日期切换。虹色药剂按相邻合格目标中最小 ActorId 选择，未接界面焦点。愚人节和复活节神器充能、备用口粮与披风、饮食挑战、丰饶之角待联调。完整配方归 P3-07，正式生成归 P3-10。
3. 气体沿用项目整数时钟，火冻沿用即时范围结算。持续火场、完整抗性和跨层演算、与 JVM 的调度及随机续流对照仍待完成。未增加桌面气体绘制，未运行历史客户端迁移、远程 CI 或图形窗口实机复核。
