# P3-10 连续生成差分

在项目根目录运行。需要 .NET 10（已还原测试项目）、Python 3、JDK 21 和同级 Git 仓库 `shattered-pixel-dungeon` 的 4.0.3 对象 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。复用 [P1 的依赖校验](../../tools/reference/generation/replay.py)。

```powershell
python tests/sewer_run/compare.py --replay
```

1. [replay_run.py](replay_run.py) 将固定提交解到临时目录，给选房、布局、逐房绘制、生怪和物品生成插入观察点。原版目录保持只读。[RunProbe.java](RunProbe.java) 从 `Dungeon.init` 进入 `Dungeon.newLevel`，复制当前随机流再读下一次 Long。两次独立 JVM 的输出须逐字节相同。
2. 战士、无挑战、无遗骨，关闭新手教学，指南及徽章已解锁。固定种子 0、1、4、11、86、301004、431、137、2，每局连续 1–5 层。扫描 0–511 的房间类与楼层特性并核对固定集合的覆盖。原版秘密图书馆和实验室使用以 Class 为键的 HashMap，程序另打印实际遍历顺序。核验版本为 Windows Temurin 21.0.13.1。
3. [托管用例](../managed/generation/SewerRunTests.cs) 在 Release 调正式生成入口，核对逐层生成、单层预览、取消后重试、父流恢复、磁盘读档和上下楼往返。往返测试将英雄放到楼梯格，通过生产命令换层。Boss 层只核对生成及存读。
4. [compare.py](compare.py) 逐层核对阶段值、房池和实体多重集。同格多物品按条计数。物品类名用固定目录映射，统一容器与修饰名的拼写。JVM 的 isIdentified 包含战士已知的鉴定、狂怒卷轴和治疗药剂。普通层另核对布局尝试次数和逐房绘制续值，Boss 核对整层绘制边界。

结果位于 `artifacts/p310/`。保留 `jvm.txt`、`managed.txt` 后，可单独运行 `python tests/sewer_run/compare.py`。成功返回 0，`diff.tsv` 仅有表头。每个失败字段记录缺失和额外条数、各自第一条差异，地形用从 0 起的格号。先看最早出现差异的阶段，再查后续坐标和物品。若原版摘要变化，先核实版本、探针、HashMap 顺序与输出增量。

## 反例与实例复核

执行 `python tests/sewer_run/check_differences.py`。先确认现有两份快照相符，再在临时目录逐项删除字段行、重复物品、改坐标、宿主、属性及地形，核对差分表能否精确定位到种子、层号和字段。另检查重复楼层和残缺整局。共 32 组，保留原始快照与差分表。

存读测试另核对每层运行时的怪物属性、携带物、地面与容器物品。第 1 层触媒在开局装备之后分配实例号，地面物品按格号对齐，同格按实例号排列。指南及文献由生产入口追加，独立于已解锁文献的原版样本。种子 20260505 的两种额外输入检查换层前已取得同名神器及神器池耗尽，随后存读至第 5 层。它们是唯一性与持久化验证，不计入 45 层 JVM 样本。
