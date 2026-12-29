# P6-01-B 第 4 项 · P2-04 环境与跨层交互

2026-12-30 · refactor · [范围 D/G/S](../../work-packages/phases/p2.md#p2-04) · [独立复核](../../acceptance/reports/P6-01-environment.md)

## 基线与归属

从 `5f067453ff738ddde0656e4f5087171dfd0a438d` 接手，产品为 `8a71c9d3`。核对[原交付](P2-04.md)、[单人 R1](../../acceptance/reports/P2-04.md)、前置 [P2-02](../../acceptance/reports/P6-01-combat.md) 和 [P1-06](../../acceptance/reports/P6-01-placement.md)。按[历史退回清单](P6-01.md#p6-01-b-退回清单)补独立复核。p204_a 退回两处跨层行为，p204_b 负责拒绝与重试。p204_v 实施两项修订并补失败后存读用例，Dot 主任务补物品回归、集成和自测。产品改动只涉及两件物品在跨层时的行为及一条目录说明。P3-03、P3-07 仍需各自复核。

| 提交 | 变更与回退 |
| --- | --- |
| `28f1b70111cd0a2593ba39f593a12c2e296e337c` | [失败后存读](../../../tests/managed/entities/KeysWellsBarricadeAndStatueTests.cs)新增 FailedFall_SaveAndReload_RetryMatchesUninterruptedRun。可单独撤回。 |
| `5008d7dd97cf6aacef8a0ed04f89598efe131dc0` | 修正下列两处行为及说明，补六个参数用例。撤回此提交可恢复接手时的产品行为并保留失败后存读测试。 |

## A · 原版依据与修订

固定原版 4.0.3 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。使用生产测试宿主，经 SubmitHeroIntentCommand 进入地牢结算，对应[矩阵](../../acceptance/matrix.md)中的 ACT-01/02、ITEM-02、BUFF-01、TURN-07 及 SAVE-01/02 的相关部分。

- **羽落秘药**。Chasm.heroLand 和 ElixirOfFeatherFall.FeatherBuff.processFall 规定，抵消一次坠落后扣除 10 回合，余额非正时才移除。[ApplyFall](../../../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs) 过去直接清除羽落，现保留未耗尽的效果，并同步[物品说明](../../../scripts/world/items/AlchemyItems.cs)。[PotionTests](../../../tests/managed/items/PotionTests.cs) 验证喝药后 49 拍，按剩余 49、11、10、1 拍测试，落地分别剩 39、1、0、0。存读后余额不变，前两例再次跳入三层，仍能保护英雄，剩 29、0。跳落不额外增加时钟和回合。
- **蜂蜜罐**。Honeypot.onThrow 允许整罐投下深渊，GameScene 处理 droppedItems 时再调用 Honeypot.shatter。[TransitionToDepth](../../../scripts/system/dungeon/DungeonGameplaySystem.cs) 原先直接放下完整罐，现在只在成功换层后复用 [ShatterHoney](../../../scripts/system/dungeon/DungeonGameplaySystem.Utilities.cs)。可生成守蜂时原物品 ID 变为碎罐，守蜂绑定落格并立即入队。落格被占且四邻没有空位时保留整罐。[BombAndUtilityTests](../../../tests/managed/items/BombAndUtilityTests.cs) 分别在新层和已访问层检查待落物存读、碎罐身份、守蜂存读及往返不重复生成。

## B · 换层失败后的恢复

种子 40406，战士先下二层再返回一层，关闭二层普通落点。将戒指置入待落队列，浮空到期后换层失败，核对原层、所在深渊、回补的一拍浮空和戒指 ID。保存后分别在当前实例、销毁后新建的实例开放同一格并等待。两条路径各支付一次等待，进入相同位置，队列清空，戒指仅投放一次，旧层角色退队，英雄调度与时钟一致。两组最终生命、回合、时钟及随机栈相同。

## 开发验证

Linux x86_64，.NET SDK 10.0.100，Godot 4.8 stable .NET 6b1d9928d。使用 git archive 建立独立副本，隔离 CLOUD_HOME、TMPDIR、SPD_SAVE_DIR 和合成测试槽。托管入口为 `bash tools/cloud/dev.sh run dotnet test tests/managed -m:1 -c Release`，切换 Debug 全量时只换构建配置。定向筛选用 `--filter`，类名或方法名以 FullyQualifiedName~ 开头并用竖线连接。以下复跑有交叠，数量不相加。

| 检查 | 结果 |
| --- | --- |
| 首轮与复现 | p204_v 先跑 KeysWells、TrapAndEcology 18/18，单跑新增 FailedFall 1/1。在原产品上，p204_v 复跑复核者的 P204AExtra，2/6 通过。主任务补六个物品用例，初稿和调整断言后均为 2/6。后三次均退出 1，复现羽落余额归零和蜂蜜罐未碎。 |
| 返工 | p204_v 组合 325/325，另测无守蜂位、单一守蜂位、羽落和读档 4/4，合并复跑 329/329。Dot 集成 KeysWellsBarricadeAndStatueTests、TrapAndEcologyTests、BombAndUtilityTests、PotionTests、SewerExplorationTests、AlchemyTests、RunPersistenceTests 376/376。集成副本 4,434 份文件与修订提交逐字节一致。 |
| 全量 | `5008d7dd` Release 3,304/3,304，Debug 3,846/3,846，跳过均为 0。按 TRX 逐项比对[上一批](P6-01-combat.md)，两套各增加 7 项、移除 0 项，含新层、返层与存读覆盖。 |
| 冒烟和往返 | 接手版和修订版分别运行 `bash tools/cloud/dev.sh smoke`，均通过导入、构建和七组脚本，含模拟触控。两版均以 `desktop_ui_smoke.gd -- --sewer-return` 回放种子 11。逐行核对 [104 条输入](../../../tests/godot/sewer_return_r7.tsv)及深度、回合、格号和饥饿，35、78、102、104 步依次进入二、三、四、三层，终态 [3, 105, 258, 120]。 |
| 跳落确认 | `5008d7dd` 在 p506 的 jump 合成槽副本中加入余 49 拍的羽落和一只待落蜂蜜罐。无头脚本复用点击和弹窗流程，依次测试返回、选择否、选择是，再核对受保护时的结果。位于 1037 格，目标 1038。前三次提示不改版本，Jump 仅成功一次。二层生命 20、回合与时钟为 0、羽落余 39。原罐 20 在 751 格碎裂，仅有守蜂 22。原有无保护用例仍验证残废与流血。 |
| 窗口脚本 | `5008d7dd` 依次准备 p502_canvas_smoke、p502_room、p503_items、p504_room。Xvfb、GL Compatibility 下 p504_feedback_smoke.gd 的 `--near`、p507_combat_smoke.gd 的 `--surprise` 通过，命中像素 106，淡出后 0。p508.py 的 liquid-metal、cancel、holster 和两次重载共 5 项通过并用 `--audit` 重验。p509.py 的 icons、catalog、badge-scroll 均通过。 |
| 范围索引 | `python3 -B tools/verify/p6_scope.py` 与 `python3 -B -m unittest -v tools.verify.test_p6_scope` 通过，3/3。只检查索引可追溯性。 |

## P5-06 长按样本修订

原样本在 `5008d7dd` 的 22 项输入回放中，21 项通过，hold 在首个休息回合后报错并退出 1。p204_b 在接手版本复现并退回，详见[独立报告](../../acceptance/reports/P6-01-environment.md#p5-06-a-01-与-b-01)。`4108e83a2969296523ae4d3f698926d5366a3b9f` 由 p204_v 修订 [p506_room.py](../../../tests/godot/p506_room.py)，Dot 主任务同步[开发说明](../../development.md)。可单独撤回此提交恢复旧样本。产品、输入脚本和通过条件不变。

- p204_v 比对 21 组生成物。仅 hold 的鼠从可见格 1044 恢复到源房间的 1050，加入初始视野断言。其余 20 份存档和配置逐字节相同。
- 在同产品的额外导入副本中换入该提交的样本和说明，前后均核对 4,434 份文件，只见 153 份导入器默认值变化。在 `python3 -B tests/godot/p502_room.py` 和 `python3 -B tests/godot/p506_room.py` 后，按开发说明以 Godot 无头 960×600、120 FPS 上限执行 `p506_input_smoke.gd` 全部 22 项，再执行 `python3 -B tests/godot/p506_evidence.py`。22/22，通过请求顺序、唯一性、版本及存档检查。hold 仅产生一次搜索和两次休息，终态第 3 回合、1037 格。另跑 `p502_hud_smoke.gd` 默认组验证见敌后停止休息。

## 复核材料及边界

以上开发验证除明确列出的失败复现外均退出 0。主任务留存 92 条命令与对应退出码，非零的三次为两组物品回归和原始 hold 重现。检查通过组日志未发现引擎错误和退出泄漏。图形驱动提示不支持切换垂直同步。本轮没有测量帧时。未执行 Steam 配对、实体键盘、Windows 正式包、Android 真机或双平台截图验收。保留 P6-01 的阻塞项，下一项见[交接](../README.md#当前交接)。

本机忽略目录 `artifacts/p6/P6-01-environment-5f067453/` 保存 10 份归档，清单 SHA-256 为 `d4ae864eb351dca29ca11a6820579e8b1b882d3bce921a9a6cbbff8f2eebd710`。先在该目录执行 `sha256sum -c SHA256SUMS`。dev.tar.gz 含实际命令、脚本、退出码、TRX 及日志，test-dev、fix-dev、hold-dev 对应 p204_v 三组开发检查。其余六份由独立复核者提供。原始档案仅本机可用，未随分支推送。
