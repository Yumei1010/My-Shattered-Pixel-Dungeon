# FAST-003 战士一区正式构建回放

2026-12-19 · dev · Codex 交付 V 与开发自测。[任务与 A/B](../../work-packages/phases/p4.md#fast-003)，直接前置 [P4-04](../../acceptance/reports/P4-04.md) 已通过。接手 8f0c6e6，领取 7c7f1ed，托管对照 eed99df，正式包回放 cdab1da。允许路径为 tools/verify/fast_003、tests/managed/persistence/SewerCheckpointTests.cs、tests/godot 相关输入与说明文档。沿用三张输入表，未修改游戏代码、默认导出设置、资源或存档格式。

## 验证设计

[回放操作与命令](../../../tools/verify/fast_003/README.md) · [托管对照](../../../tests/managed/persistence/SewerCheckpointTests.cs) · [存档契约](../../contracts/presentation-and-persistence.md)

标题、角色选择、背包、暂停、保存和继续由真实窗口处理，方向键经 DungeonPage 送交 SubmitHeroIntentCommand。每个动作对应一条完成记录，有唯一 RequestId。只读检查由 SaveActiveRunCommand 和 AtomicFileRunSaveStore 生成的槽位文件。开发投放、改档、无敌、跳层和替换主场景均未使用。

原版 4.0.3 固定提交 0fbf411d7e785c4cd99e2459d5361e2c534d65f6。沿用[调度与换层研究](../../research/lifecycle-and-turns.md)、[战士与一区规格](../../research/warrior-sewers.md)及上游报告，参照 Dungeon.init、switchLevel、SewerBossLevel.seal、Goo.doAttack、Chasm.heroLand、Hero.die。项目终点是第五层已解锁的出口，不生成第六层。运行时对照来自本项目业务回放，未做整局原版 JVM 战斗差分。

## FAST-003-A 自测

正式包来自干净的 8f0c6e6。启动七个窗口进程，共六条路线、1,374 次输入、40 份关键存档。开局和换层读自动档，其余观察点通过菜单保存。对照保留整个文档的模拟字段、调度、随机栈和日志。另用最终测试生成的 full-Release.trx 核回全部 40 份摘要。

| 样本 | 结果 |
| --- | --- |
| straight · 295 | 不暂停、不读档连续输入 413 步。第 409 回合抵达第五层出口，格 1020，5 HP，饥饿 314，经验 10 |
| cold · 295 | 第 300 步保存，退出进程。另起进程，从标题选第一槽，恢复同一 RunId。第 301 步蓄力 2/2。391 击杀、392 拾钥匙、412 开门、413 抵达。终点摘要与连续局相同 |
| death · 295 | 第 301 步后等待八次，主档、备份均清空。重选战士后 RunId 改变，首层 20 HP，新局与第一步分别匹配干净对照 |
| ghost · 51 | 第 67 步接取，85 击杀，98 回谈，选奖提示与待领取状态一致。桌面选奖尚待 P5，业务命令另验第 99 步 |
| return · 11 | 109 条输入，满血用水袋被拒且不计时。第四层搜索后返回三层 258 格，第 105 回合 |
| fall · 138 | 自然拾得浮空药剂，走到深渊上。第 31 回合落在二层 1037 格，3 HP，附残废、流血。与受控十字架样本分开 |

## FAST-003-B 交付前检查

- 从安装的官方 Godot 4.7.2 .NET Windows x64 Release 模板导出，EXE 与模板 SHA-256 相同。程序集无 SewerLab、SewerCase、PrepareSewerCase、SewerLab.Catalog。首轮导出日志仍列出两个开发 C# 路径，cdab1da 在验证预设中也排除了这两个路径，并要求复验导出日志不得包含开发目录。
- 调试回放工具时，外部 --script 启动探测有一次 .NET 初始化栈溢出，退出 3221225725。重试未执行脚本。随后直接启动同一包，无头启动十次均退出 0，每次六槽查询完成。正式流程仅使用正常主场景。最初直接发送数字键未设对种子，已改为输入框字符消息并检查实际 RootSeed。
- 仅在内存副本改变两条终点档的 HP、回合、登记顺序、随机状态、击杀标记或加载计数，12 个样本摘要均失配。未修改游戏正在使用的文件。
- Windows 10 19045，.NET SDK 10.0.400，Python 3.14.6，GTX 1650 OpenGL 3.3。保留 NVAPI_ACCESS_DENIED 和 MicrosoftDiContainer 冻结清理警告。未验证真实声卡、其他语言、分辨率、旧客户端或远程 CI。

## 命令与证据

以下为首轮本机 artifacts/fast003 下的记录。初次构建使用未展开的 *.csproj 参数，MSB1009 退出 1。明确项目文件后重跑。首轮采用隔离源码目录，并将临时验证预设复制为 export_presets.cfg。

| 命令 | 退出码与记录 | 组别 |
| --- | --- | --- |
| dotnet build My-Shattered-Pixel-Dungeon.csproj，Godot --headless --editor --import --quit，Godot --headless --export-release FAST-003 ../bin/Sewer.exe | 均 0，build.log、import.log、export.log | B |
| dotnet test tests/managed -c Release --no-restore --filter 'P404_SameRunAtEveryInput\|FAST003' --logger 'trx;LogFileName=route.trx' --results-directory artifacts/fast003 | 0，4 项通过，route.trx | A |
| python tools/verify/fast_003/replay.py artifacts/fast003/bin artifacts/fast003/route.trx artifacts/fast003/a --only fall cold death straight ghost return | 0，a.log、a/ 下逐局输入、快照、原始档和日志，七进程退出 0 | A、B |
| dotnet test tests/managed -c Release --no-restore --logger 'trx;LogFileName=full-Release.trx' --results-directory artifacts/fast003 | 0，2,823 项通过，full-Release.trx | A、B |

用户授权 Codex 单人验收。首轮回放在工具完善期间执行。[R1 复验报告](../../acceptance/reports/FAST-003.md)记录指定提交重新导出、重新生成业务对照和复跑的结论。无第二位独立复核者。
