# FAST-004 下水道生成对照

2026-12-15 · 用户指定的 FAST-004A / B 手动重构，待独立复核。项目基线 `dev@9f97cc3`，原版 v4.0.3 / `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。C（Painter）和 D（游戏接入）仍为 Planned。

## 下水道 1–4 层的房间选择

[SewerRoomFactory](../../scripts/world/generation/SewerRoomFactory.cs) 接收深度和大型楼层标志。调用方在楼层随机流上执行下列入口。必须先确定布局形状再抽房间，因此传入工厂方法。每次 Build 只抽一次房间集合，重试时继续使用已推进的随机流。

```csharp
var factory = new SewerRoomFactory(depth, largeFloor);
var result = SewerLayoutBuilder.Build(random, factory.Create);
```

| 深度 | 入口候选 | 出口候选 | 普通房型数 |
| --- | --- | --- | ---: |
| 1 | 水桥、区域装饰 | 水桥、区域装饰 | 10 |
| 2 | 水桥、区域装饰 | 加入环形、圆池 | 15 |
| 3–4 | 水桥、区域装饰、环形、圆池 | 水桥、区域装饰、环形、圆池 | 15 |

- 楼梯前两种权重为 4、3，扩展后为 4、3、2、1。普通配额按 1、3、1 抽 4、5、6，大型楼层直接取 9。普通房构造时先抽一次尺寸档，再根据剩余配额重抽。没有可选档时重选房型，累计拒绝达到 256 次抛出异常。
- 普通房按尺寸扣 1、2、3，连接权重取其平方。入口和出口不扣普通配额，作为分支起点时仍按尺寸加权。双环共用房选择主路上最小边长要求最高的房间，同值取首个。
- RoomLayout.Spec 保留房型、角色与尺寸档。圆池边长限制为奇数。几何邻接仍按共边判断，TryDoorRange 另外排除管道房靠角的格子，连边和最终设门共用该范围。
- [分层样本](../../tools/reference/generation/regional-layouts.txt) 的 seed 行依次记录实验种子、深度和 normal / large。每层两种规模分别取 0–15、17、22，后两项覆盖环形与圆池入口。144 组共 1,016 间初始房，含连接房后 1,831 间、2,099 条无向边、366 次失败重试。另以 101–225 各测 8 种上下文，额外 1,000 组对照通过。第 1 层 large 仅用于检验给定标志时的规则，未验证该组合能否在实局出现。
- 这批实验从 RegularLevel.build 的随机流入口开始，使用原版出入口和普通房工厂，跳过商店、特殊房、秘密房与绘制。大型楼层标志由实验提供。第 5 层 Boss 不接受该入口。

## FAST-004B 从随机流生成布局

[SewerLayoutBuilder.Build](../../scripts/world/generation/SewerLayoutBuilder.cs) 接收调用方的 IRandomStream。固定空房集合只保留在第 3 层基线测试中。入口从 Builder 选择开始，成功时留下未选门的 RoomLayout 和已推进的随机流。InitialOrder 按洗牌槽位记录原始编号，图中的房间 ID 对应槽位，追加的连接房从 InitialOrder.Length 开始编号。

- 单环以入口为锚点。双环在普通房中选共用房间，重试保留身份并重抽尺寸。两环共用连接房数量配额。环形路径完成后再放置分支，最后按房间顺序尝试附加连边。无向边保留插入顺序，后续选门应按各房间的 Connections 遍历。
- [RoomPlacement](../../scripts/world/generation/RoomPlacement.cs) 以射线与父房边界的交点定位共边。每次优先排除最近障碍，比较两个方向裁掉的面积，同面积才抽随机数。种子 57 验证了同一轮内初始房间连接失败后仍用上次试放矩形做碰撞裁剪。临时矩形不占配额，也不成为已连接房间。新一轮重建全部几何状态。
- 默认最多尝试 256 轮，单环闭合补房时路径上限 128。超过整轮上限返回 Succeeded=false 和空布局，FailedAttemptLinkCounts 记录各次失败的初始房间度数之和。取消抛出 OperationCanceledException。调用方负责随机作用域，重试继续当前流。种子 86 在限制 15 轮时耗尽，允许 16 轮时成功。

[逐种子用例](../../tests/managed/generation/SewerLayoutBuilderTests.cs) 只把种子交给生产代码，对比 [JVM 布局](../../tools/reference/generation/layouts.txt) 的分支、配额、初始洗牌、各轮失败连接计数、成功房间类型和坐标、每个房间的有序连接、尝试次数及下一次 Long。默认重放命令同时检查该文件。layoutOnly 模式跳过 SewerLevel.painter 的构造和实际绘制，避免陷阱数量抽样提前推进随机流。

```powershell
python tools/reference/generation/replay.py
dotnet test tests/managed --filter FullyQualifiedName~SewerLayoutBuilderTests
```

2026-12-15 冻结种子 0–100 覆盖 52 个单环、49 个双环、124 次失败尝试、1,351 个房间和 1,501 条无向边。另在临时目录用同一测试方法检查 101–1100，1,000 组通过。后者未收入固定样本。加入分层样本后，全量托管测试 362 项通过。Godot 导入与桌面冒烟验证既有游戏路径，尚未验证新布局的地形、可走性或画面。

## FAST-004A 生产接口与验证

- [DungeonRoom](../../scripts/world/generation/DungeonRoom.cs) 使用包含右下界的坐标。旧普通层改用 FromSize 构造矩形，保留原有随机顺序和间距。共享墙线至少三格，排除两端角点后按坐标递增排列候选。
- [SewerRoomSpec](../../scripts/world/generation/SewerRoomSpec.cs) 限定普通、出入口和五种连接房。标准尺寸档由调用方提供，按档扣配额。空间不足直接拒绝，空间足够时按完整尺寸区间抽宽高再裁剪。新工厂提供下水道 1–4 层的普通房型及尺寸档。
- [RoomLayout](../../scripts/world/generation/RoomLayout.cs) 每次尝试新建，外部持有随机流。几何关系由矩形推导，每对房间只保存一条无向连接。无连接、已连接待选门、已选门三种状态分别表达。撤销房间同时释放配额和相关边。IsTopologyComplete 仅检查配额、出入口、最少连接与整图连通。GetFrame 从布局边界计算网格和偏移，不改写原房间。门类型与实际地形留给绘制阶段。
- [托管对照](../../tests/managed/generation/RoomLayoutTests.cs) 以 5 张 JVM 成功布局的坐标和边为输入，检查 70 个房间的平移结果、80 条边及门位置。另用 [5 组独立采样](../../tools/reference/generation/room-rolls.txt) 比较预算、连接房型、6 × 8 限制下的宽高和下一次 Long。每行依次记录种子及上述五项，默认重放命令同时验证它们。

A 包验证已有布局的几何与连接约束。B 包另从随机流生成这些布局。

## 首批输入与重放

以第 3 层、主分支、Feeling.NONE、无挑战为固定上下文。跳过前两层的教程条件。直接把十进制有符号 long 传给原版 `Random.pushGenerator`，从 `RegularLevel.build` 开始，止于 Painter 返回。种子是该实验的随机流输入，不能直接填进新游戏界面复现。

[探针](../../tools/reference/generation/SewerProbe.java) 在基础样本模式下继承 SewerLevel，替换 initRooms，依次构造基础 EntranceRoom、ExitRoom、按普通配额填满的 EmptyRoom。原版仍负责 Builder 选择、洗牌、重试、连接房间生成和绘制。委托包装器在每次尝试前检查原始房间的邻居与连接均为空，成功后检查全图连通、入口出口无直连、双向连接共享门对象。256 次上限是探针保护。

在仓库根目录用 Python 3.11+、Git 和 JDK 21 运行。默认原版仓库为同级 shattered-pixel-dungeon，可用 `--source` 指定。首次从 Maven Central 下载 5 个 SHA-256 固定的依赖到 `artifacts/map-probe`，可用 `--cache` 指向预置目录。

```powershell
python tools/reference/generation/replay.py
python tools/reference/generation/replay.py --survey
```

[重放工具](../../tools/reference/generation/replay.py) 校验 HEAD，从固定 Git 对象导出 core、SPD-classes、services 的 Java 源码到临时目录，分别启动两个 JVM。默认还逐行对照[已保存样本](../../tools/reference/generation/sewer-depth3.txt)，只有显式 `--generate` 才覆盖。survey 按 0–100 顺序检查重复性。两次运行使用相同探针，属于 jvm-executed 研究数据，尚未纳入 R-001 独立验收协议。

| 输入 | Builder | 普通配额 | 尝试次数 | 宽 × 高 | 入口 / 出口格 |
| --- | --- | ---: | ---: | --- | --- |
| 0 | FigureEight | 5 | 1 | 46 × 21 | 499 / 239 |
| 1 | FigureEight | 5 | 4 | 28 × 44 | 199 / 748 |
| 4 | Loop | 4 | 2 | 36 × 24 | 226 / 675 |
| 11 | Loop | 6 | 1 | 28 × 30 | 583 / 202 |
| 86 | FigureEight | 6 | 16 | 27 × 42 | 233 / 1040 |

101 个输入中有 47 个发生重试。输入 86 第一次失败时，原始房间 connected 项数之和为 13。用它检查重试清理，比只比较成功地图更容易定位旧连接残留。该比例仅描述这组受控输入。

## 可分段复核的规则

源码相对 [levels 目录](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels)。按以下顺序比较，保留第一个差异。

1. **房间与配额**。RegularLevel.build 先选 Builder，再建房间。SewerLevel.standardRooms 按权重 1 / 3 / 1 取 4 / 5 / 6。StandardRoom 构造时抽尺寸档，普通房加入前再按剩余配额抽一次，失败重选房型。NORMAL、LARGE、GIANT 边长分别为 4–10、10–14、14–18，默认扣 1、2、3。实验中的 EmptyRoom 只取 NORMAL，入口出口最小边长 5，另计。Room.setSize 对宽高依次调用 NormalIntRange，右下界包含在房间内。核对 budget 与 shuffle，原始编号从入口 0、出口 1 开始。
2. **布局和失败清理**。RegularLevel.builder 以 Int(2) 分支。0 取 Loop，形状参数为 2、Float(0,0.65)、Float(0,0.50)。1 取 FigureEight，参数为 2、Float(0.3,0.8)、0。两者都在首批。只洗牌一次，每次尝试浅复制列表，复用房间、Builder 和当前随机流。retry 记录失败序号和原始房间连接项总和。layout 按成功返回顺序记录原始编号、类型、四边，新增连接房间编号为 -1。保留负坐标。若 Painter 返回 false，Level.create 在外层重建容器并重新进入 build，探针对此直接报错，未覆盖外层重试。
3. **连接与门**。Room.addNeigbour 要求共边且交叠跨度至少 2。基础 Room 每侧最多 4、总计 16，子类可收紧。连接还要求双方均允许的非角点和方向余量。RegularPainter 按外框平移，NONE 留一格边距，再打乱绘制次序。placeDoors 从共同候选点随机选门，房间绘制后 paintDoors 尝试合并和暗门判定。第 3 层普通门暗门候选概率为 3/20，断开必要路径时回退。room 编号取 layout 行序，从 0 开始。edge 只列一次无向边，记录两端编号、门坐标和类型。合并可消除门砖，须另比地形。
4. **地形与随机续流**。SewerLevel.painter 先取 nTraps，第 3 层为 NormalIntRange(2,3)。画门后用 Random.Long() 创建子流，依次绘制水 (0.30,5)、草 (0.20,4)、陷阱和 SewerPainter.decorate，再弹栈。map 记录宽高及入口出口，trap 记录格号与类型，随后每行是 Terrain 原始整数，格号为 y × width + x。next 是返回后父流再取一次 Long 的观测值。它能发现父流偏移，无法单独验证子流消费。

## 房间边界与连接房型

默认重放先运行 [RoomChecks](../../tools/reference/generation/RoomChecks.java)。对 8 种房间检查宽高上下限、尺寸拒绝后原值不变、最少连接数。另验负坐标、共边 1 / 2 / 3 格、排除角点、重复连边、双向清理及单侧第 5 条连接被拒。入口与出口可以相邻，连接仍会失败。连边成功到绘制前，双方字典均有键，门值为空。不能用门值非空判断有无边。

第 1–4 层的 ConnectionRoom.createRoom 权重来自 `rooms/connection/ConnectionRoom.java`。下表尺寸与最少连接数经过 JVM 检查，画法来自各类 paint 方法的静态核对。

| 房型 | 权重 | 宽和高 | 最少连接 | 绘制要点 |
| --- | ---: | --- | ---: | --- |
| TunnelRoom | 20 | 3–10 | 2 | 从门内一格向连接区折行，大房多连接时可能补对角格 |
| BridgeRoom | 1 | 3–10 | 2 | 短边大于 3 时先填深渊，再画隧道 |
| WalkwayRoom | 2 | 3–10 | 2 | 同样判断深渊，路径沿内周边 |
| RingTunnelRoom | 2 | 5–10 | 2 | 缓存 3 × 3 连接区，中心为墙 |
| RingBridgeRoom | 1 | 5–10 | 2 | 先填深渊，再绘制环形隧道 |

PerimeterRoom 权重为 0，WalkwayRoom 继承其路径规则。三种桥面房还会处理相邻桥面房共边的非端点格。绘制验收需覆盖相邻但未连接的情况。

## 可变尺寸验证

[托管用例](../../tests/managed/persistence/RunPersistenceTests.cs) 取样本 0 和 1 的尺寸、入口和出口，在当前楼层注入合成地形，英雄放在右下角内侧一格。通过生产命令保存，销毁架构，在同一进程中新建架构并读档。核对 SnapshotReady 的尺寸、坐标、地形、贴图变化和可见位。模型分别保留 Visited 和 Mapped，DungeonModel.BuildViewSnapshot 将两者取并集作为视图 Visited。每种尺寸分别从五个数组删去末项，均应返回 ValidationFailed。

```powershell
dotnet test tests/managed --filter FullyQualifiedName~RectangularFloor
```

2026-12-15 两种尺寸和十次截短检查通过。SpdDungeonCanvas 按快照宽高裁剪，以 y × width + x 取格，尚未运行图形实测。RunSaveCodec 限制每边最多 256 格。它先构造 GridSize 再校验上限，非正数或乘积溢出的异常路径仍需单独复核。

## 与项目实现的差异及后续门槛

[SewerFloorGenerator](../../scripts/world/generation/SewerFloorGenerator.cs) 的普通层固定 32 × 32，先取 7–9 间目标，按角落放入口出口，再挖走廊并保底连通。样本 0 宽 46，样本 1 高 44。先核对可变尺寸在网格、视图和保存恢复中的传递，再接入布局，避免裁剪或重挖通道掩盖偏差。

- GEN-01 / 03 已对比受控输入的配额、洗牌和两种 Builder 的有序连边。下一步在相同流上核对门、合并、逐格地形和陷阱。
- GEN-02 / 04 补充外层失败、异常与超限注入，检查实体容器、随机栈深度和父流，失败时不交付半张图。GRID-03 另验 flags、openSpace、Trap 归属和缓存失效。
- 完整楼层还需恢复 Level.create 前序消费、特殊与秘密房间跨层状态、feeling、掉落、生怪和物品。第 5 层 Boss 与 A-003 图集映射单独处理。现有 C# 自身确定性测试不能证明这些行为对齐。
