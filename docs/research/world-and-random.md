# 随机、网格、生成与视野研究

证据编号见 [源码索引](source-map.md)。本页描述原版；具体迁移约定见 [时间与世界契约](../contracts/simulation-and-world.md)。

## 随机源不是一个全局 System.Random

`Random` [S17] 保存 `java.util.Random` 的栈：顶层供当前规则使用，底层可通过带 `false` 参数的 API 访问；底层默认无固定种子，不能被正常弹出。

`pushGenerator(seed)` 先执行 `scrambleSeed`，再交给 Java Random。scramble 使用 64 位溢出乘法和无符号右移，不是 C# `long >>` 的同义写法。C# 默认 System.Random 不构成这种兼容实现。

| API | 已核对的原版语义 |
| --- | --- |
| `Float()` | `[0,1)`；对应 Java nextFloat 的数值语义 |
| `Float(min,max)` | `[min,max)` 的缩放结果 |
| `Int(max)` | 正常为 `[0,max)`；`max <= 0` 直接返回 0，不消费随机数 |
| `Int(min,max)` | 上界不含 |
| `IntRange(min,max)` | 上界包含 |
| `NormalFloat` | 两次均匀采样的平均，三角分布；不是正态分布 |
| `NormalIntRange` | 两次 Float 后按源码表达式转整数；不是“两次整数取平均” |
| `Long()` | 来自 Java nextLong；用于楼层种子等 |
| 嵌套生成器 | 子上下文消费不推进父上下文；弹栈后父源接着原状态 |

`Dungeon.seedForDepth` [S01] 以 run seed 压栈，跳过 `depth + 30 * branch` 次 Long，再取一个 Long，然后弹栈。按 depth 拼字符串或 `seed + depth` 不等价。

新局识别表和生成器初始化使用 `seed + 1`；楼层生成使用楼层 seed [S01、S12]。Generator 还保存类别 seed、已掉落计数和可变概率牌堆 [S23]。完整确定性不能只保存最开始的 seed。

## 坐标、距离与地形

`Level` [S14] 用行优先一维下标：`cell = x + y * width`。`distance` 是 Chebyshev 距离，`trueDistance` 是欧氏距离；`insideMap` 排除最外圈，不等于简单的 `0 <= cell < length`。

`Terrain` [S16] 编号包含 0–39 的地形标识；标志表容量 256 并不表示存在 256 种已实现地形。地形不是“墙 / 地板”二分：

| 例子 | 源码标志与含义 |
| --- | --- |
| 关闭的普通门 | 同时 PASSABLE、LOS_BLOCKING、FLAMABLE、SOLID |
| 水 | PASSABLE、LIQUID |
| 深渊 | AVOID、PIT；不与普通可走地板相同 |
| 显示的陷阱 | AVOID |
| 秘密门 | 墙标志加 SECRET；发现后变普通门 |
| 水晶门 | SOLID；不能凭“是否遮光”反推可走性 |

因此寻路阻挡、FOV 阻挡、燃烧、飞行和大体型空间不能共享一个 CollisionLayer 判断。

`buildFlagMaps` [S13] 从地形构建标志，再应用 Blob 修正，并强制外圈阻挡。`set` 还会清理不再适用的 Trap、更新单格和邻近大体型空间。局部更新包含区域特殊规则和 Blob 回调；必须验收，不能假设与全量重建无条件完全相同。

## 距离图和路径

`PathFinder` [S18] 是从目标反向扩散的无权 BFS。八方向每步成本相同，方向扫描顺序决定等价路径的选择。`dir` 和 `dirLR` 顺序不同，不能统一为随意排序的邻居集合。

需注意的低层行为：

- `from == to` 时对应距离构建直接返回 false，因此原接口 find 为 null、getStep 为 -1；迁移可以用显式 AlreadyAtTarget 表达，但不能当作游戏失败耗时。
- 目标在入队时距离直接置 0；不能据此假设低层算法会拒绝所有不可走目标。
- 搜索允许起点参与，即使其 passable 标志不为 true。
- 算法不自行追加“两侧正交格都阻挡则禁止斜走”的规则；这种修改会改变路径语义。
- 生成距离时有行边界和数组边界处理；路径回溯依赖地图边框条件，迁移 API 要定义并验证输入。
- 逃跑、多目标和有限范围重载尚未逐支研究，不能把普通 Find 的实现结果标作它们已完成。

R-001 的 JVM 执行与独立复放补充确认：`find` 保存的 distance 是提前停止的工作区；`n == from` 分支还会重复覆盖 `distance[from]`，因此该值可以大于返回路径长度。`from == to` 在清空工作区前返回，保留前一次值；不可达搜索会重新填充部分场。完全可走的无墙外圈地图还可能耗尽固定大小队列。具体探针见 [fixture 清单](fixture-manifest.md)。迁移时应按 [参考数据协议](../contracts/reference-fixtures.md) 区分原版工作区、底层异常探针与项目公开距离 API，不能凭数组名称推断全部格子的数学最短距离。

玩家实际寻路还叠加 visited/mapped、角色占用、体型、可见性和自动行走中断 [S06]。底层可达不代表玩家意图合法。

## 地牢生成管线

`Level.create` [S12]：压入楼层 RNG → 准备必需掉落与 feeling → 反复 build，并为失败重建容器 → 构建 flags → cleanWalls → 生怪 → 放物品 → 弹栈。

`RegularLevel.build` [S15]：生成入口/出口、普通/特殊/秘密/商店房间 → shuffle → Builder 失败重试，清空旧邻接/连接 → Painter 绘制。普通楼层会在 LoopBuilder 与 FigureEightBuilder 两个分支中选择，不能仅做一个“随机矩形房间连线”然后称完整复刻。

[FAST-004](../work-packages/FAST-004-sewer-generation.md) 已核对下水道 1–4 层出入口和普通房抽取、两种 Builder 的重试语义及绘制顺序。特殊与秘密房间跨层状态、必需掉落、区域 Painter、失败重试对 RNG 的消费，都是后续逐项迁移对象。本轮没有研究完 245 个 levels 文件；M1 的最小生成任务也不代表所有区域生成验收。

## FOV

`ShadowCaster` [S19] 使用八象限递归阴影投射，最大距离 20，圆形裁剪表采用源码中的浮点/取整表达式。距离 2 有特意补全角点的分支。它先清空输出、标记源点，扫描遮挡格本身后再阻止更后方。

原代码遇异常会报告并清空 FOV；迁移不能无声复制这种失败为正常“什么也看不见”。输入校验和失败协议需要明确，但有效地图上的可见位应以原版参考数据核对。

`Level.updateFieldOfView` [S14] 还处理失明/阴影、角色存活、草地、烟幕、职业/天赋、视距和特殊感知。`Dungeon.observe` 则负责玩家探索与地图表现联动。基本投射、角色可见、探索记忆、地图揭示应分开保存和验收，避免一张布尔数组承担四种语义。
