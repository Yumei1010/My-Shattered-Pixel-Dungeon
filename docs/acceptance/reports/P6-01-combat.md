# P6-01-B 第 4 项 · P2-02 独立复核

2026-12-30 · refactor · [交付与回退](../../execution/submissions/P6-01-combat.md) · [历史单人 R1](P2-02.md)

**分项 Accepted**。p202_a 负责 A，p202_b 负责 B。两人均未参与对应产品和仓库测试实现，分别从 `8a71c9d359edf69f276be6f3c8f68665efdcbbce` 独立还原、复跑并出具结论。Dot 主任务按两轮回执整理，保留最初的 Rework。包含仅增加双攻击测试的 `8d5ac497`。本次不改变历史验收归属和 [P6-01 的其余阻塞](P6-01.md#p6-01-b-未决项和复验顺序)。

## 复验环境与历史还原

Linux x86_64、.NET SDK 10.0.100、Temurin 17.0.21.1。原版 4.0.3 固定在 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。分别使用 git archive、独立临时目录和合成局。用接手副本的 `bash tools/cloud/dev.sh run dotnet test <副本>/tests/managed -m:1 -c Release --filter` 运行。四类为 DungeonGameplaySystemTests、TimelineAndSchedulerTests、HungerBuffsAndBallisticaTests 和 GooBossAndPersistenceV4Tests，筛选表达式用竖线连接各个 FullyQualifiedName~类名。私有探针仅加在隔离目录。除列出的反例外，各组均退出 0，无跳过。以下重复运行不累加。

| 版本 | 独立检查与结果 |
| --- | --- |
| 初版 `b69cfb6` | B 仅换入 R1 的 DungeonGameplaySystemTests，筛选 Review02 共 6 例，2 通过 4 失败，退出 1。冰冻 3 拍叠麻痹 0 或 1 拍均只等待 1 拍。英雄失明导致明眼鼠未追近。1 HP 双治疗后中毒死亡。隔墙、鼠失明两例通过。原单人报告按三类问题记数。 |
| R1 `b78b847` 和接手版 `6103c8c7` | 两人各自复跑四类 52/52、65/65。B 另跑 Review02 各 6/6，冰冻等满 3 拍，鼠按自身视野追近，两次治疗后余 1 HP。历史还原出现 YamlDotNet 16.3.0 的 NU1903 警告。 |
| 测试提交 `8d5ac497` | B 复跑四类 66/66，再单独重放 LateHeroAttackCompletionCannotReleasePendingCounterattack 1/1。英雄的旧信号不能提前完成反击。 |
| 修订版 `8a71c9d3` | 两人各自复跑四类 76/76。A 对照归档的 4,432 份跟踪文件，B 核对 923 份脚本和托管测试。 |

## A · 行动时序、命中及随机消费

p202_a 对照 [ACT、COMBAT、BUFF、TURN](../matrix.md)、战士规格 A-C5，以及原版 Char.hit、canSurpriseAttack、Mob.doAttack、Rat.damageRoll、Hero.drRoll。用原版 Random.java 和独立 Java 公式对照 512 个种子各三组普通、突袭与隐身攻击。1,536 条逐一核对命中、伤害和下一 long。两次生成的 samples.txt 均为 SHA-256 `9bc4dbb867dfdcd0a6d1d31f50ce088501322566afc50e7da1817fc24cfd5ff3`。另按预算 1、17、256，随机流 0、11、56，跑 27 次生产近战，检查时间、饥饿、反馈和投影顺序。再对照 3 个失明与遮挡样本。R1 和接手版这批探针各 31/31。

- **Rework**。相邻追猎鼠 0.5 拍行动，英雄可见并等待，重置随机流为 11。R1 和接手版 EnemyMelee 各 2/4，退出 1。普通鼠对照正常，隐身鼠两例均未触发表现且落空。期望有适配器时等待一次，无适配器时自动完成，随后均命中。
- **Accepted**。重新运行原探针含反例 35/35、新增延迟组 10/10，仓库回归与私有用例联合重跑 25/25。普通鼠落空后下一 long 为 `8649046557629993615`，隐身鼠净伤 1 后为 `-5262078173094552780`，与 JVM 对照一致。无限闪避优先，不消耗随机。取消或迟到信号不能多扣时间，同 ID 重新注册到 7 拍后旧攻击不能命中。攻击者与目标可见性按此顺序记位，01、11 用托管适配器实测，00、10 仅审阅分支。

## B · 目标失效、控制、死亡与重复完成

p202_b 核对[调度约束](../../contracts/simulation-and-world.md)、TURN-06 和原版 Frost、Healing、Hero、Mob、Actor。覆盖控制解除、目标消失、双重完成、毒死预定出手的鼠、英雄先死亡停止后续状态及死亡奖励去重。英雄 20 HP，种子 20260401，鼠必命中，伤害固定为 6。经 SubmitHeroIntentAsync 等待，在 AttackCue 未完成时注入攻击者失效。

- **Rework**。R1 和接手版分别 8/10，退出 1。预算 1 和 256 下同时删除仍活着的鼠和调度项，完成旧信号后英雄均从 20 降到 15，并产生攻击反馈和随机消耗。接手版再测仅移出调度、停用、同 ID 替换，共 0/3，退出 1。后两种还把 0.5 和 3 改写为 1.5。
- **Accepted**。原两组探针 13/13，合并迟到信号重放 14/14，仓库新增 11/11，交叉组合 6/6。五个退回样本均不扣血、不抽数、不发旧击反馈。有效隐身攻击即使取消表现仍只结算一次。相同对象和 ID 换注册序号后，取消或完成旧表现均保留 4.25 拍、20 HP、原随机栈和隐身状态。英雄等待支付一拍，版本增加一次，无待完成动作。

## 取证与边界

本机目录 `artifacts/p6/P6-01-combat-6103c8c7/` 可运行 `sha256sum -c SHA256SUMS`。四份独立归档均含 REVIEW.md、命令、日志、TRX 和探针。解包后核对内部 SHA256SUMS 的 SHA-256。

| 复核者 | 首轮 | 复验 |
| --- | --- | --- |
| p202_a | a-initial · `488178901757627ae46dbda46b38196a31bd3fde2c01a94425cdde731912d12b` | a-retest · `14105b4112bf15a2ca0c3e0942984b684e4130f19c082fb0053c72368b160ebe` |
| p202_b | b-initial · `3080bcd6d938b067cab7e730eab41abaa7fa6ee6867cc41a99756823b8299c4c` | b-retest · `7663cc354ec38e84fefe9e46e67ad3980dd5c2a05fbd89799d5075bce8c337ed` |

Java 对照只覆盖列出的局部公式及随机消费。表现回调用受控适配器。未签收 JVM 整局、派生怪全部 AI、全装备、跨层效果、Windows 正式包或 Android 真机。Godot 集成自测见交付记录，P5 双端材料仍待补。
