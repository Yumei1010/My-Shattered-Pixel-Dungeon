# P6-01-B 第 4 项 · P3-01 物品归属与四袋收纳

2026-12-30 北京时间，`refactor`。[任务](../../work-packages/phases/p3.md#p3-01) · [原交付](P3-01.md) · [历史报告](../../acceptance/reports/P3-01.md) · [本次独立复核](../../acceptance/reports/P6-01-bags.md)。

## 退回与修复

resume_consumables 独立重放历史 A/B，在 `ddbb62cb` 复现扩展物品不能放进正确的袋子。原 P3-01 尚无这些 ID。原版 `0fbf411d` 的 `items/bags` 下 VelvetPouch 38–44、PotionBandolier 37–42、ScrollHolder 40–46 和 MagicalHolster 40–45 定义了接收条件。`levels/rooms/special/ShopRoom.java` 365–393 也按主包内物品堆是否可收纳评分。

- resume_refs 在 `311a7c28` 独立副本实施四处产品改动与三处托管测试。到 `14f04e10` 仅九份文档有变化。Dot 主任务补实窗回归、校验并集成到 `47bd5171772988c2d36ddc03a840b4d6e151f7aa`。回退点 `14f04e10`，十个文件为一组。若需回退，先隔离新收纳状态产生的测试档，旧校验器会拒绝部分新归属。
- `HeroBelongingsState.Fits` 接受完整物品定义。绒布袋增加黏咕球和金属碎片，药剂带增加液金，卷轴筒增加刻笔和奥术树脂，魔法枪套接收炸弹类。只对明确的材料和任务物品放行。自动拾取、先有物品再收袋、手动转移、背包和地面装袋存读、商店评分、详情卡共用同一判断。未改存档结构、容量与耗时。
- 新增 `metal-pack` 从物品详情标题栏的背包图标收纳。进程退出再继续，从药剂带移回主包。`p508.py` 复查命令、存档和绑定。全套清单随之变为 53 个检查点，含 6 次重启。本批只跑受影响的 9 个检查点。

## 实施自测与复演

Linux x86_64，Godot 4.8.stable.mono.official.6b1d9928d，.NET SDK 10.0.100。用 Git 归档、单独的用户数据目录和 `SPD_SAVE_DIR`。两套产品自测和独立复核分别建目录。下列结果允许重叠，不将用例数相加。

1. 实施者初次裁剪缺少 global，补回同版目录后重编。旧产品加新测试 Debug 20 项有 19 项失败，禁止整类放行的对照通过。修订后 20/20，含新增项的关联组 428/428。命令见实施回执 `test.sh` 和 `targeted.sh`。
2. 在 `311a7c28` 原产品上先备 P502 画布和房间、P503 物品输入。初版夹具忽略了水袋转移后占用位置，修正物品格和根容器默认值后重跑。已绑定的液金找不到收纳动作，退出 1。再应用七文件补丁，校验十个交付文件散列和提交相同，Debug 编译退出 0。使用真实鼠标事件模拟和键盘输入，Xvfb 1600×1000，软件渲染、Dummy 音频，游戏窗口 960×600。
3. 从隔离副本按[开发说明](../../development.md)生成房间及物品输入。执行 `bash tools/cloud/dev.sh run bash -ec 'xvfb-run -a -s "-screen 0 1600x1000x24 -nolisten tcp" python3 -B tests/godot/p508.py --godot "$GODOT" --case metal-pack'`，另一次改用 `--case liquid-metal --case cancel --case holster --case pages --case window`。每次对生成目录用 `python3 -B tests/godot/p508.py --audit <目录>` 加同组参数重审。两组运行及重审均退出 0，2/2、7/7，28 张 PNG 留存摘要。九个进程各有一次 V-Sync 不受支持警告，无引擎错误。
4. 液金 ID 20 共 10 份，先进入 21 号药剂带再回主包，快捷键 4 保持指向 20，回合和模拟时间均为 0。内存副本分别篡改两端的 ID、数量、归属、回合、时钟、绑定或对局，14 项全拒绝。图形输入限 Linux 桌面，未代替触屏或实机。
5. 在同一十文件候选另跑 Debug 200/200，零跳过。AcquisitionAuditTests 53、BagEligibilityTests 8、BagShortcutTests 14、RunPersistenceTests 20、SewerCheckpointTests 41、SewerLabTests 36、SewerRunTests 1、SourceRuleTests 27。含每个 ID 五层逐项投放（328 × 5）、种子 11 返层 104 步、51 幽灵 121 步、295 Goo 364 步。逐步存读只对应托管路线。过滤器与 TRX 逐项核对见 dev 归档的 commands 和 log/totals.log。
6. `python3 -B tools/verify/p6_scope.py` 和 `python3 -B -m unittest -v tools.verify.test_p6_scope` 均退出 0，后者三项通过。索引核查不改变阶段状态。复用[上一批](P1-02-R9-R15.md)的参考清单和液金修复耗时证据，变动只涉及资格判定及其调用路径，已另跑与收纳相交的窗口及存读。

## 证据位置

本地忽略目录 `artifacts/p6/P3-01-47bd5171` 下执行 `sha256sum -c SHA256SUMS`。清单 SHA-256 为 `fc320963edb72834d728356e09351c323028079d9eae5683709a24680756dda4`。四份压缩包均与源文件逐项比对。仅留合成输入和本批证据，不随分支发布。若本地材料丢失，按指定提交和上述入口重新获取，不能凭摘要替代执行。

| 压缩包 | 责任与入口 | 包内清单 SHA-256 |
| --- | --- | --- |
| independent-before | resume_consumables 初验，REVIEW.md 和 REPLAY.md | `5adbb158ef8364571a2dc01a4ab5b6c7076e28c274aa3f86ee4622970808348d` |
| implement | resume_refs 修复与托管自测，RECEIPT.md 和 replay.sh | `e2b82f554de1bb0ebf8eafd06e18bcb9ba61ad9f45b9b02e72f5d06758a82a38` |
| dev | Dot 集成，bags/commands、bag-files.sha、adjacent.trx、窗口日志 | 依外层清单 |
| independent-final | resume_consumables 固定提交复验，REVIEW.md 和 REPLAY.md | `80dbb50804d2309f163ff9edc1a4c6b8b8d0fad191043f8374c1123d1648ad10` |
