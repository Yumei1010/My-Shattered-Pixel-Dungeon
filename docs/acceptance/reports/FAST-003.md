# FAST-003 战士一区正式构建通关 · R1

**Accepted（单人验收）** · 2026-12-19 · dev · [任务 A/B](../../work-packages/phases/p4.md#fast-003) · [交付](../../execution/submissions/FAST-003.md) · [复跑](../../../tools/verify/fast_003/README.md) · [逐档清单](FAST-003-states.tsv)

复验对象 cdab1daba32efe7fffe3e548bccd230dba341c75。8f0c6e6 至此只增加领取文档、V 工具与托管测试。cb523e7 补交付材料，346e99a 登记标题问题。用户明确授权 Codex 单人验收。上游实现、工具、自测和本次复验有同一人参与，无第二位独立复核者。

## FAST-003-A · 战士从标题抵达出口

种子 295 的[整局输入](../../../tests/godot/sewer_goo.tsv)共 413 条，含四次不计回合的下楼。连续局进程 4948 没有中途手动保存或读档。另一局在输入 300 后保存返回，从标题退出进程 14200。启动进程 20500，按原槽加载，重放余下 113 条。重启前后主档字节一致，恢复的是原 RunId。两局终点相同，五层、409 回合、1020 格、5 HP、饥饿 314、经验 10。

| 输入 | 回合 | 英雄格 | 验收事实 |
| ---: | ---: | ---: | --- |
| 31 / 99 / 144 / 182 | 30 / 97 / 141 / 178 | 270 / 493 / 405 / 439 | 依次进入二至五层，自动档与业务对照一致 |
| 296 | 292 | 488 | 封层，Goo 100 HP |
| 300 / 301 | 296 / 297 | 446 / 404 | Goo 97 HP，蓄力从第一拍继续到第二拍，未重置封层 |
| 391 | 387 | 366 | 战士 3 HP，Goo 死亡，地面一把磨损钥匙，钥匙环无本层钥匙，出口仍锁 |
| 392 | 388 | 365 | 地上钥匙消失，钥匙环增加一把 |
| 412 / 413 | 408 / 409 | 1062 / 1020 | 开门耗尽钥匙，下一步实际站上出口。日志确认一区完成，未生成第六层 |

连续局与重启局分别用 6、12 份存档比对。先核对局号归属，再去除写盘时间、局号，续玩后扣除加载产生的一次版本增量。保留全部模拟字段，经 RunSaveCodec 格式化后统一 LF。终点 SHA-256 均为 `80B030C77B5750E07CAF5D14428ECCDDED64935F7422820F631422D503F2F3F1`。窗口按每条输入核对命令与版本，完整状态按保存点核对。托管分叉另逐步比较 621 条输入和后续随机值。

## 分支与上游证据

| 来源 | 本次复核与边界 |
| --- | --- |
| [FAST-002 · 36c5ada](FAST-002.md) | TURN 调度、串行门与 SAVE-01 至 04。逐条核对请求唯一性、版本和接受状态，读档只增加一次激活版本 |
| [P4-01 · 50641c6](P4-01.md) | 种子 11 共 109 条。满血用水袋返回 invalid_target，版本保持 5。四层搜索后返三层，105 回合、258 格。逐类 AI 见上游 |
| [P4-02 · a54dbc8](P4-02.md) | 种子 51 第 67 条接取，第 85 条击杀腐臭老鼠，第 98 条回谈，奖励待选。第 99 条实际领奖仅业务回放。其他分支与 33 类房间见上游 |
| [P4-03 · f611894](P4-03.md) | 两条通关路线与死亡分支。种子 295 输入 301 后改等八拍，旧档与备份清空。死亡与返回选人各请求一次幂等删除，EndRun 只执行一次。重选后 RunId 改变，首层 20 HP，第一步到 880 格 |
| [P4-04 · eb864c5](P4-04.md) | 种子 138 正常拾取并饮用浮空药剂，走到 647 格深渊，等待浮空消失。第 31 回合落在二层 1037 格，剩 3 HP，带残废、流血。另复跑坏档与受控复活测试 |

原版 4.0.3 固定于 0fbf411d7e785c4cd99e2459d5361e2c534d65f6，符号与差异见[交付依据](../../execution/submissions/FAST-003.md#验证设计)。保留上游 AI、物品和随机对照边界。未验证整局原版 JVM 逐拍随机一致。

## FAST-003-B · 干净导出复验

Windows 10 19045、Godot 4.7.2 .NET、.NET SDK 10.0.400、Python 3.14.6、GTX 1650 OpenGL 3.3。启动命令为 `python -u tools/verify/fast_003/verify.py artifacts/fast003-r1`，运行时 HEAD 为 cdab1da。输出根目录下的 revision.txt 锁定源码，复跑时显式传 `--revision cdab1da`。

从 git archive 创建空工程并导出 Windows x64 Release。游戏目录仅含 EXE、PCK 和发布依赖。未挂载编辑器脚本、覆盖配置或开发场景。窗口接收 Win32 消息，子进程只用 SPD_SAVE_DIR 指定独立存档目录。发布程序集不含 SewerLab、SewerCase、PrepareSewerCase 或实验清单。EXE 与本机官方 Release 模板的 SHA-256 相同。导出日志与 PCK 均无开发场景、实验命令路径或测试脚本。

| 产物 | SHA-256 |
| --- | --- |
| Sewer.exe | 16e0ec3cfd398b938f514de95ff2474b532b5061ada78f92226dba3f7584d55d |
| Sewer.pck | eee3928c25c42636dc427e5737a81e55a5796a33b7a12fa9511c8879e6856ab6 |
| My-Shattered-Pixel-Dungeon.dll | 86f2d1284845bfa51aefacbff3cfe906124a10e7de26b19a8b66021f80ceb343 |

## 执行记录

| 验证 | 结果与退出码 | 证据 |
| --- | --- | --- |
| verify.py 的 dotnet build、Godot --headless --editor --import --quit 和 --export-release FAST-003 | 各 0，无引擎错误 | artifacts/fast003-r1 下的 build.log、import.log、export.log |
| 隔离源码中 dotnet test tests/managed -c Release，筛选 P404_SameRunAtEveryInput、FAST003 和 B_DisabledProductionRun | 5 项通过，0 | managed.log、route.trx |
| replay.py 在正式窗口执行六条路线 | 七进程各 0，1,374 条输入，40 份关键档全部匹配，FAST-003 ROUTES PASS，无引擎或脚本错误 | replay.log、evidence/ 下的 actions.tsv、states.tsv、原始 json、game-*.log 和 hashes.json |
| 在仓库运行 dotnet test tests/managed -c Debug 和 Release，均加 --no-restore 与 TRX 日志 | Debug 3,327 项、Release 2,823 项，全通过，各 0 | artifacts/fast003/full-Debug.trx、full-Release.trx |
| 导出目录 Sewer.exe --headless --verbose --quit-after 90，每次独立空槽 | 复验 10/10 退出 0，每次完成六槽查询 | artifacts/fast003-r1/boots.log、boots/ |

两轮分别核回输入表、请求号、版本连续性、七个新局身份和 40 个原始文件的 SHA-256。两组摘要与同一业务对照匹配。首轮两份终点档的 12 组内存反例均能检出差异，见[自测](../../execution/submissions/FAST-003.md)。A/B 在上述范围通过，P4 共 5/5 包通过。

本机 artifacts/fast003-r1/FAST-003-win64.zip 含复验包、源码归档和许可文件，解压后在同一目录运行 Sewer.exe。FAST-003-evidence.zip 含输入、40 份原始存档、摘要、测试和日志。两份压缩包均保留在本机，仓库跟踪复跑工具、输入表和逐档清单。

## 限制与后续

首轮验证工具探测 --script 时 .NET 初始化曾发生一次栈溢出。重试未复现，原因未确定。正式通关使用标准启动路径，另对两份导出各跑十次无头启动。窗口保留 NVAPI_ACCESS_DENIED 和既有 MicrosoftDiContainer 冻结清理警告。使用 Dummy 音频，未测声卡、历史客户端、远程 CI 或多语言布局。

程序集仍有 AssetPreviewPage、AssetPreviewStage 元数据。标题“新闻”含素材验收台和工程状态按钮，前者指向未随包导出的场景。用户明确要求只验战士通关，已[登记到 P5-01](../../work-packages/phases/p5.md#标题新闻中的开发工具入口)，未修改标题。幽灵选奖 UI 也未在本轮补接。
