# P3-03 与 P3-05 · 备用口粮和暗影斗篷

2026-12-29 北京时间，`refactor`。[P6-01-B 补核](P6-01.md#p6-01-b-退回清单)中，ration_boundary 在 `82cc63f3` 明确退回 [P3-03-A](../../work-packages/phases/p3.md#p3-03) 与 [P3-05-A](../../work-packages/phases/p3.md#p3-05) 的一项联动。两包的直接前置 [P3-01](../../acceptance/reports/P3-01.md) 已按历史授权通过，独立性仍按原记录。本次仅处理该项与对应 B 回归。原缺口见 [P3-03 进度](../P3-03-progress.md)第 328 行及[历史边界](P3-03.md#差异和待复核范围)。

## 现场与实现

- `82cc63f369c5b2f631592d25361da75fdd8b4bb7` 的脚本同 `334b0cb8`。在受控的盗贼新局中，使用一份备用口粮后回血与饥饿变化正常，斗篷整数充能却仍为 0/3 或 2/3，预期分别为 1/3、3/3。主任务在旧版独立归档重放原 4 例，Release 退出 1，两个未满用例失败，满充和等待对照通过。
- ration_fix 负责实现与用例，Dot 主任务负责集成和自测。交付 `23cc4da317c69b64459bbcfa7a6abab7e6d8339d`，回退基点 `82cc63f3`。限 [ExecuteEat](../../../scripts/system/dungeon/DungeonGameplaySystem.Food.cs) 和 [FoodTests](../../../tests/managed/items/FoodTests.cs)。产品脚本 SHA-256 为 `4af12a79e7cdf230569f2d9398f5724889676ef20ce62c20704297635f72bd9c`。相对 `334b0cb8` 的生产脚本和场景中只改进食结算。P6-01 历史索引仍绑定原候选，后续产品复跑须包含本提交。
- 沿用 `SubmitHeroIntentCommand` 和 Model 内的原物品实例。仅在成功从背包消耗备用口粮后，查找装备栏或背包内的暗影斗篷，增加 1 点整数充能，达到容量时将小数进度清零。未满时保留进度，后续仍按原时钟自然回复。未改回合、随机调用、存档结构、信号、界面与其他食物。
- 固定原版 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。SupplyRation 64–67 调用 directCharge(1)，CloakOfShadows 195–196 截断至容量，Belongings 254–265 按可用持有物检索。ScrollOfRecharging 59–64 仅触发粒子。本次只核对数值联动。原版 directCharge 本身只调整整数，本项目依据 [RunSaveCodec](../../../scripts/persistence/RunSaveCodec.Artifacts.cs) 的有效性约束在满充时同步清除小数，防止背包中的满充斗篷无法读档。

## 开发自测

Linux x86_64，.NET SDK 10.0.100，Godot 4.8 .NET。独立临时目录和测试存档。以 [EquipmentCommandFixture](../../../tests/managed/items/EquipmentCommandFixture.cs) 的种子 301004 通过实际命令进食、保存、重建架构、读档并重试已消耗的 ID。仅口粮及初始充能等条件受控，没有证明自然生成链。

- A 组检查装备 0、2、3 点和背包 1、2 点，另以浆果做自然回复对照。未满时携带的进度为 0.25，装备中另有自然充能。B 组检查卸下、满充、存读、已消耗 ID 再次提交的时间和充能。没有斗篷时复用既有食物回归。
- 在旧脚本放入新增用例并按 `FullyQualifiedName~P303_SupplyRationChargesOwnedCloakOnce` 筛选，6 条中 4 条失败，退出 1。修后 Release 定向 111/111，退出 0，无跳过，含 73 条食物、25 条时间神器、12 条自然与额外充能和 1 条复活背包回收。

```bash
filter='FullyQualifiedName~.items.FoodTests.|FullyQualifiedName~P305_AB_NaturalAndExtraChargePerTick|FullyQualifiedName~P303_ResurrectionSelectionAndBagRecovery|FullyQualifiedName~.items.TimeArtifactTests.'
bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release --filter "$filter"
for cfg in Release Debug; do
  bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c "$cfg" \
    --logger "trx;LogFileName=full$cfg.trx" --results-directory "$proof"
done
bash tools/cloud/dev.sh smoke
```

## 集成复验

- 全量 Release 3,270、Debug 3,812。两份 TRX 执行数和通过数相同，退出 0，均无跳过。干净导入后 7 项 Godot 冒烟通过，含模拟 Android 触控、地牢会话订阅和桌面存读。构建无警告和错误。引擎日志排查无异常及泄漏标志。
- [P3-09 审核命令](../../../tools/verify/items/README.md)使用本提交的 fullDebug.trx 与 fullRelease.trx，分别复制为 Debug.trx 与 Release.trx。清单逐字节未变，复用 [R4 的双 JVM 报告](P1-02-R3-R4.md#开发自测)。audit.py 与 challenge.py 均退出 0，599 条来源、296 条转化均有证据，4 个反例全部拒绝。与 R4 的新生成六表逐字节一致。
- [P5-08 复跑](../../development.md#p5-08-背包与炼金复跑)使用单独的干净导入与 Xvfb，按命令加 `--case liquid-metal --case cancel --case holster`。液金快捷栏、取消与袋中投石共 5 次 VERIFIED，含 2 次重启，退出 0。导入、准备和各进程日志未见引擎错误。
- FAST-003 使用新 Release TRX 与 `503233d9` 归档的 managed-final 逐项比较。[桌面解析器](../../../tools/verify/fast_003/desktop_audit.py)读出 31 个摘要及 4 条意图序列，全部相同。旧 Windows 回放模块在 Linux 缺少 WinDLL，另按其 FAST003 记录格式直接读取 TRX，44 个旧摘要相同。仅复比托管记录，没有重跑七条桌面路线或 Windows 正式包。
- 完整历史的工作区运行 `python3 -B tools/verify/p6_scope.py` 及 `python3 -B -m unittest -v tools.verify.test_p6_scope`，索引与 3 项测试均通过。P6-01 原索引的产品号保持不变。

## 复核与留存

[独立复核记录](../../acceptance/reports/P3-ration.md)分列初次退回、受影响的 A/B 和跨版本旧档。复核仅覆盖备用口粮与暗影斗篷的数值联动。没有验证完整职业成长、天赋自然投放、真机或实播。本机证据位于 `artifacts/p6/P3-ration-23cc4da3/`，用 `sha256sum -c SHA256SUMS` 校验。测试存档、临时夹具和 TRX 未提交。其他实例可直接按生产提交的六条常驻用例先行复验。
