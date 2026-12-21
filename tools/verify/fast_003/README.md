# FAST-003 正式包回放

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

从标题点击进入地牢、战士、选项、自定义种子，在输入框输入十进制种子，点击设置、开始、继续。1–9 表示小键盘方向，5 表示点击时钟等待。表中 E 上下楼、F 搜索是动作标记。P5-06 起用点击脚下楼梯和连按两次 E 执行。Q 表示主键区数字 2 使用水袋，P 表示点背包第四格再选饮用。在地牢菜单选择主菜单保存返回标题，取该槽的中间快照，点击右上角退出。续玩从标题进入第一槽，再点继续。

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
