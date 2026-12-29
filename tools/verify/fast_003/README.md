# FAST-003 战士一区回放

## 现行源工程

本节用于 [P6-01-B 退回的工具复验](../../../docs/acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序)。使用 Godot 4.8 .NET、.NET 10 SDK 和 Python 3.11+。按[云端开发说明](../../../docs/development.md)准备干净检出和仓库外的专用 CLOUD_HOME。以下命令从仓库根目录执行。

```bash
set -euo pipefail
work=$(mktemp -d)
bash tools/cloud/dev.sh smoke
VSTestTestCaseFilter='P404_SameRunAtEveryInput|FAST003|B_DisabledProductionRun' \
  VSTestLogger=trx VSTestResultsDirectory="$work/managed" bash tools/cloud/dev.sh test Release
trx=("$work"/managed/*.trx)
test "${#trx[@]}" = 1
tool=tools/verify/fast_003
bash tools/cloud/dev.sh run python3 -B "$tool/desktop.py" "${trx[0]}" "$work/routes"
python3 -B "$tool/desktop.py" "${trx[0]}" "$work/routes" --audit
python3 -B "$tool/check_desktop.py" "${trx[0]}" "$work/routes"
```

[驱动](desktop.py)默认无头。传 `--window` 使用图形显示，Linux 可在 `run` 后加 `xvfb-run -a`。传 `--only cold death` 仅重跑所列路线。每次实跑需新目录，`--audit` 只读已生成的证据。[反例脚本](check_desktop.py)需要完整七条路线，先核验原件，再在临时副本中分别改坏 TRX、快照、输入或日志并核对拒绝原因。

[场景脚本](../../../tests/godot/fast003_desktop.gd)从 TitlePage 启动，按实际流程选择战士、指定种子、进入 DungeonPage，走正式保存和继续入口。按键和点击由 Godot 注入，标题、选角和退出等部分使用按钮信号。仅使用脚本生成的测试玩家档案和隔离的 SPD_SAVE_DIR。每个分段末尾从菜单保存回标题并退出，下一段在新进程读取第一槽。图形窗口也使用源工程测试脚本，系统键鼠命中、正式导出和 Android 真机另验。

| 路线 | 种子 | 现行动作与观察点 |
| --- | ---: | --- |
| straight | 295 | [P5-10 表](../../../tests/godot/sewer_goo_p510.tsv) 连续 364 步，31、122、166、199 换层，终点 362 回合、1020 格、15 HP |
| cold | 295 | 274 首拍蓄力后退出，275 读档续战至 364 |
| boss | 295 | 258、275、338、339、340、363、364 分段。击杀落钥匙、拾取、消耗、解锁与出口分别核对 |
| death | 295 | 至 275，再点四次时钟。阵亡后检查删档和结算，重开战士，验证新局及首步 |
| ghost | 51 | [R11 表](../../../tests/godot/sewer_ghost_r11.tsv) 68 接取、93 击杀、121 回谈。关闭奖励预览，保持未领取 |
| return | 11 | 5F6Q5 后接 [R7 表](../../../tests/godot/sewer_return_r7.tsv)。计入前缀后第 4、5、109 步保存，满血用水袋被拒，四层返回三层 |
| fall | 138 | 21221221412CP2，再等 18 拍。11、12、14、32 分段，二层 321 格、4 HP、残废并流血 |

动作 E 点击脚下楼梯，F 连按两次 E，5 点击时钟，Q 用主键区 2，C 拾取，P 在背包第四格选饮用。方向后缀 `!` 在行走开始后按 Esc 取消到达动作。295 的第 339、340 步分别产生步行和拾取两条请求。

[托管参考](../../../tests/managed/persistence/SewerCheckpointTests.Desktop.cs)输出 31 个 `FAST003-DESKTOP` 快照摘要和四条 `FAST003-ACTIONS` 意图序列。旧 `FAST003` 直连参考独立保留。[审计](desktop_audit.py)核对每条表内位置、命令、版本、[会话与存取档](desktop_session.py)、进程退出码和结束标记后的错误。跨局对比前验证局号和时间格式，再清空这两项，统一换行，每次实际恢复抵消一次版本递增。实跑记录按路线分目录，含起始步编号的日志与退出码、自动档、分段末尾档和最终槽。

全量成功应输出 `FAST003 DESKTOP AUDIT PASS 7 routes, 8 runs, 1640 commands`。反例应输出 `FAST003 NEGATIVE PASS 7 clean routes, 49 rejected copies`。

## 历史 Windows 正式包

下面六条路线对应 [R1 历史记录](../../../docs/acceptance/reports/FAST-003.md)。复现时在 `cdab1da` 的独立检出中使用该版脚本、Godot 4.7.2 .NET 和同版模板。当前检出的导出工具使用 4.8，窗口驱动仍依赖旧表、旧键位和旧菜单坐标，尚需适配并独立实跑。请勿将历史结果计入现版正式包。

在 Windows 交互桌面使用 Python 3.11+、Git、tar、.NET 10 SDK、Godot 4.7.2 .NET 和同版官方 Windows 导出模板。Python 只用标准库。以下命令从仓库根目录执行，输出目录须为新路径。

```powershell
python tools/verify/fast_003/verify.py artifacts/fast003-check --revision cdab1da
```

[verify.py](verify.py) 只取指定提交，默认 HEAD。它从 git archive 创建独立工程，复制[导出预设](windows.cfg)，构建 C#、无头导入、执行 --export-release，再运行托管对照与正式包。Godot 安装位置不同时传 --godot 和控制台可执行文件路径。工具检查导出日志、官方 Release 模板哈希、发布程序集、进程退出码、引擎错误和成功标记。首次构建需可用的 NuGet 源或完整缓存。

重放同一包时，在与导出匹配的提交运行以下命令。省略 --only 可跑全部六条路线。

```powershell
python tools/verify/fast_003/replay.py artifacts/fast003-check/bin artifacts/fast003-check/route.trx artifacts/fast003-repeat --only straight cold
```

## 观察与操作

[窗口驱动](window.py) 仅向本次进程的 960×600 窗口投递 Win32 键鼠消息。游戏从原主场景启动，使用简中默认布局、OpenGL 和 Dummy 音频。窗口放在屏幕外，按窗口句柄点击，不移动系统鼠标。子进程清除继承的 GODOT_* 与 SPD_*，仅用 SPD_SAVE_DIR 隔离存档。每条路线从空目录开始，只有 cold 的第二个进程复用上一进程的目录。不要并发使用同一输出路径。

从标题点击进入地牢、战士、选项、自定义种子，在输入框输入十进制种子，点击设置、开始、继续。旧驱动把数字发到小键盘，5 原地等待，E、F 直接按键上下楼和搜索。现行绑定和动作映射见上节。Q 表示主键区数字 2 使用水袋，P 表示点背包第四格再选饮用。在地牢菜单选择主菜单保存返回标题，取该槽的中间快照，点击右上角退出。续玩从标题进入第一槽，再点继续。

| 路线 | 种子 | 输入与观察点 |
| --- | ---: | --- |
| straight | 295 | [413 条输入](../../../tests/godot/sewer_goo.tsv)，中途只读取开局与换层自动档，站上出口后才手动保存 |
| cold | 295 | 同表。296 封层，300 第一拍蓄力保存并退出。新进程读档后 301 第二拍，391 击杀，392 拾钥匙，412 解锁，413 到出口 |
| death | 295 | 走到 301，再等 8 拍，检查主档和备份消失。点重新选择英雄，选战士，沿用种子，重走第 1 步 |
| ghost | 51 | [98 条输入](../../../tests/godot/sewer_ghost.tsv)，67 接取、85 击杀、98 回谈。桌面停在提示选奖，托管另验领取 |
| return | 11 | 先输入 5F6Q5，再走[104 条输入](../../../tests/godot/sewer_return.tsv)。满血饮水被拒，版本不变。第四层搜索后返回第三层 |
| fall | 138 | 21221221412 拾得浮空药剂，P 饮用，2 走到深渊上，等 18 拍。二层 1037 格，3 HP，残废和流血 |

## 判定与排错

- 每次输入等待生产日志的指令结果，核对类型、RunId、接受或拒绝原因、版本增量。每进程结束核对实际请求数和完成数，每条路线核对请求号唯一。首个错误终止回放，保留当时的日志与已写快照。
- [业务对照](../../../tests/managed/persistence/SewerCheckpointTests.cs)由正式命令取得 RunSaveDocument，经 RunSaveCodec 序列化。跨新局先单独校验身份，再将 RunId 和写盘时间置空，换行统一为 LF。续玩后只抵消一次加载激活的版本增量。其余内容逐字节计算 SHA-256，包括日志、随机栈、时序、任务、英雄和所有楼层。工具只读取游戏文件，归一化在内存中进行。
- [回放器](replay.py)写出 evidence/路线名 下的 actions.tsv、states.tsv、原始 json 和 game-*.log。actions.tsv 从 1 编号，states.tsv 的 000 是新局自动档，restart- 前缀是死亡重开。异常按日志中的 RequestId 定位。原始档与归一化摘要分列，后者对应 route.trx 中的 FAST003 seed 和 step。
- 全量成功时 replay.log 末行含 FAST-003 ROUTES PASS 和六个路线名。--only 只覆盖指定路线。分辨率、语言、版式或存档格式变化后须复核坐标、输入表与对照规则。
