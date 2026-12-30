# P6-01-B 第 4 项 · P2-03 战士天赋与护盾返工

2026-12-30 北京时间，`refactor`。[任务边界](../../work-packages/phases/p2.md#p2-03) · [初版](P2-03.md) · [历史记录](../../acceptance/reports/P2-03.md) · [新反例与复验](../../acceptance/reports/P6-01-warrior.md)。

## 版本、职责与影响

resume_bomb 独立复验 `c06babd`、`1e9ec9b` 和 `ddbb62cb`，提交边界反例。resume_refs 基于 `14f04e10` 修订三个 C# 文件和一份托管回归。Dot 主任务在已含四袋修复的 `47bd5171` 隔离副本验证补丁。其后 `aa078575` 只改 6 份文档。四个目标文件在两个起点相同，补丁应用后逐项核对摘要，集成提交 `19dda7437e3d07480d122ba43b190a7f1b46cd0b`。回退点 `aa078575`。旧版只接受不超过 5 的激怒计时，回退前隔离含叠加状态的新档。

对照原版 `0fbf411d` 的 Barrier、ShieldBuff、Blocking、Buff、Actor、Item.cast、Mimic 及纹章规则。范围限基础战士及直接交互。

- 屏障衰减每次跨过阈值后清零小数。招架、纹章和屏障每破一个盾累加 5 拍，未破和自然消退不触发。下一次攻击只消费一次增益。`WarriorState` 采用项目中可叠加时钟的 1,000,000 上限，写入饱和，坏档越界拒绝。此上限为工程保护值。存档字段未变。
- 纹章返还冷却先除出剩余比例，再按原版浮点顺序计算减免，最后取整。
- 临时投掷在落地前保存原目标，落地后按该目标的阵营判断。友军不触发，击杀、免疫不免去应付的冷却。已有失明累加，沉睡雕像转追击，成功致盲隐藏拟态怪后走既有显形路径。没有向新召唤物转移本次效果。

## 实施自测

Linux x86_64，.NET 10.0.100，Godot 4.8 .NET。使用独立源码副本、目录和合成存档。实现者早期哨卫缺失召唤参数，首次修订尝试写入内部 setter 编译失败。修正造例后固定用例，旧版 `P203_` 36 项中 25 项断言失败、11 项通过，修订后 36/36。含新增项的 Debug 关联组 498/498，均无跳过。命令见实施证据 test.sh、related.sh。仅从该组剔除 `A_AllMappedItemsRoundTrip`。该组逐一定义投放地面并读回，不触发天赋或投掷。复用[四袋集成](P6-01-bags.md)的 `47bd5171` 五层 328 × 5 结果，物品目录、投放器、种子和断言均未变化。

## 集成回归

在 `47bd5171` 的完整独立归档中应用与 `19dda743` 一致的战士四文件，先后用实现者清单和 Git 内容重新核对。`bash tools/cloud/dev.sh run` 使用私有 CLOUD_HOME、SPD_SAVE_DIR 和 TMPDIR。以下均为开发集成结果。

- `dotnet test tests/managed -c Debug --no-restore -m:1` 按回执过滤。750/750，零跳过，退出 0。含 WarriorTests 82、SealTransferTests 9、DungeonGameplaySystemTests 57、SewerEncounterTests 124、SewerCheckpointTests 41、SewerContinuationTests 13、PotionTests 91、DartTests 22、ProjectileAimTests 14、TrinketAcceptanceTests 15 和 TrinketTests 53 等。逐项核对 TRX，每步保存与直通对照覆盖种子 11 的 104 步、51 的 121 步、295 的 364 步。开发与独立组有重叠，不合计。
- Godot 4.8.stable.mono.official.6b1d9928d，干净 `--headless --path . --editor --import --quit` 退出 0。用 `python3 -B tests/godot/p509.py --godot "$GODOT" --xvfb --jobs 1 --output "$out"` 及 `python3 -B tests/godot/p509_audit.py "$out"`，两个命令末尾同加 `--case hero --case talents --case turn-dial --case points`。4 个用例、4 个进程和 16 张截图核验通过，均退出 0。每个窗口一次不支持 V-Sync 提示，未见脚本和引擎错误。未据此签收其余窗口、移动设备或 Windows 正式包。
- `python3 -B tools/verify/p6_scope.py` 退出 0。索引反例工具、历史表和基线不变，沿用上一批的 3 组索引反例。索引只检查可追溯性。

## 本地证据与恢复

`artifacts/p6/P2-03-19dda743` 是 Git 忽略目录。执行 `sha256sum -c SHA256SUMS` 核对五包。外层清单 SHA-256 为 `aeb0d3ada8177a5a2b1b6ae66974ac4ffe43a1896f444db8ba96b06e7c6f726b`。开发集成包 dev 中保留 warrior/commands、integrated.trx、窗口日志及 PNG 摘要。其余四包均含回执、重放脚本或命令及内层清单。缺少本机文件时，以指定提交重新复演，不能用摘要替代。

| 归档 | 责任与范围 | 内层清单 SHA-256 |
| --- | --- | --- |
| independent-before | resume_bomb 历史与新边界 | `4ee98038864b2b573f0017f0b305d30dd05fe57d48f8aef74ea7ac1096dade65` |
| impact | resume_bomb 拟态与击杀 | `c5a6d312a4ca40e84214e8e23685c780f6df40eb0afe1ac02c869402589cad22` |
| implement | resume_refs 四文件修复 | `9e1f80847230020a0debf557732d6e815ce9beef3f971d1cb981fe965a6dcb42` |
| independent-final | resume_bomb 两配置复核 | `9cf7b634a5e69ceefb917423454e1ee30bff2ed3f5dfacc81aca9d5ed8a213b5` |
