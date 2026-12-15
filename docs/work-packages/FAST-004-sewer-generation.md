# FAST-004 下水道生成对照

2026-12-15 · 手动开发记录，待独立复核。起始基线 `dev@9f97cc3`，本页最新记录对应 `b590eeb`。原版 v4.0.3 / `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。

## 阅读顺序

正文保留各批次的输入、命令、限制和结果。按生成链路查阅时，先看下表。旧批次中的“尚未接入”以该批次为准。

| 环节 | 记录 |
| --- | --- |
| 输入与重放 | [生产接口](#fast-004a-生产接口与验证) · [样本重放](#首批输入与重放) · [分段规则](#可分段复核的规则) |
| 房间与布局 | [房间选择](#下水道-14-层的房间选择) · [随机布局](#fast-004b-从随机流生成布局) · [边界与连接](#房间边界与连接房型) |
| 绘制与房池 | [Painter](#fast-004c-房间与环境绘制) · [特殊房与秘密房](#第-14-层特殊房与秘密房接手记录) |
| 游戏集成 | [桌面接入](#fast-004d-桌面接入) · [尺寸与存读](#可变尺寸验证) · [后续对照](#后续对照) |

完整随机消费、跨层坠落和房间奖励的剩余差异见下方最新记录。关联进度见[实现台账](../execution/implementation-status.md)，阶段范围见[开发路线](../roadmap.md)。

## 第 1–4 层特殊房与秘密房接手记录

2026-12-15 · 分支 `feat/fast-004-sewer-parity`，基线 `11016ea`。本次接续未提交的房池、迷宫、尺寸与门位代码。以下为开发与自审记录。

- [跨层房池](../../scripts/world/generation/RunSpecialRoomDeckState.cs) 使用根种子创建独立随机流。按顺序重放前面楼层的抽房，保留每章实验室、薄地板与下一层坑房、同层水晶房和药剂房互斥、首层无秘密房及本章两间秘密房约束。桌面使用 Normal。每层计划在重试前冻结，房间工厂仅使用不可变列表。旧存档中已访问的楼层继续读存档，未生成楼层按新算法生成。旧存档中此前缺少的特殊房不会回填。
- [绘制](../../scripts/world/generation/SewerPainter.SideRooms.cs) 覆盖房池中的 19 种轮转房、实验室、坑房和 12 种秘密房。迷宫连接房在外侧设置暗门。哨兵房中心禁门规则同时用于连边、预设门和最终抽样。只保留现有 Boss 鼠王房路径。
- [运行时](../../scripts/world/generation/SewerFloorGenerator.SideRooms.cs) 将钥匙和解谜药剂放在开门前可达的普通房或入口房，避开楼梯、陷阱、怪物、物品及房内预留格。先检查主路径，再模拟发现暗门、开锁、拆木障和通过陷阱后的支房可达性。该检查不评估战斗、药剂使用和存活成本。
- [专项测试](../../tests/managed/generation/SewerSideRoomTests.cs) 每种房型覆盖 4 个种子，另测 256 组跨层抽取、16 局按层重放与游戏房间数量、哨兵门和异常输入。[游戏楼层回归](../../tests/managed/generation/SewerFloorGeneratorTests.cs) 在 1,000 组楼层检查两阶段可达性、铁钥匙数量与实体占格。

### 2026-12-15 第二轮对照与修订

[SideRoomChecks](../../tools/reference/generation/SideRoomChecks.java) 在固定版本源码上调用原版房池、尺寸与绘制方法。[样本](../../tools/reference/generation/side-rooms.txt) 由 replay.py 在两个 JVM 中重放。无头环境使用现有贴图尺寸替身，未检查渲染像素。原版房间绘制时启用物品生成，C# 仅比较下表约定字段。

| 样本 | 输入与对照范围 |
| --- | --- |
| deck / next | 0–63 各运行 Normal 与 Large。每组从房池初始化开始，按序比较四层房型与顺序、最后一次 Long。共 128 组。 |
| size | 21 种特殊房和 12 种秘密房的宽高上下界。 |
| paint | 33 种房型各取左右上下四个合法入口，混合最小和最大宽高。固定第 3 层，先消耗陷阱预算和四房洗牌，保证目标房最先绘制。比对 132 组门型、128 组室内地形。另 4 组水晶宝库比较内外地板与台座对称性，未对齐宝物生成后才抽取的朝向。仅比较环境层之前的房间内部，不含外墙与落物数值。 |
| maze | 16 组连接迷宫逐格对照墙体和续值，16 组秘密迷宫对照墙体和按最短路距离选出的最远宝箱格。同距取行优先首格。 |

- [以门为基准的绘制](../../scripts/world/generation/SewerPainter.SideGeometry.cs) 按进深与沿墙坐标复用同一布局。水晶路径只允许中央门，偶数边长有两个候选；哨兵房避开奇数边的中央门。水晶选择房两门共用一把钥匙，水晶路径房六门分配三把钥匙。秘密迷宫连接房的两端均为暗门，小迷宫按中心墙条件重抽。
- [浮空移动](../../scripts/system/dungeon/DungeonGameplaySystem.cs) 允许浮空时步入深渊并在已知地形上寻路。浮空到期时若当前格不能步行回到楼梯，暂按已探索空域的最短距离返回可达落脚点。仍在深渊上且没有空位时延长一回合，站在实地上不会因此续期。这是桌面临时处理，尚未实现原版跨层坠落。可达性检查只在有对应药剂的房间内计入跨越深渊或烧毁书架。金币与显形毒镖陷阱允许在秘密财宝房内重叠。
- 房池使用独立随机流，未复现整局初始化到物品生成的完整消费。薄地板与坑房只配对房型。炼金、献祭和哨兵仅有地形或标记。种荚、露珠草和无味果丛暂按种子、露珠和口粮投放。符石、蜂蜜罐、部分陷阱、气体和火焰谜题仍使用简化奖励或地形。商店和恶魔血巢不进入下水道房池。

本轮用 `python tools/reference/generation/replay.py` 重放固定源码，使用 `dotnet test tests/managed --no-restore` 运行全部 682 项托管测试。额外临时抽查根种子 250–2749 的四层，共 10,000 组。核对出口、铁钥匙和水晶钥匙可达、铁钥匙数量、怪物与物品及容器、植物、井的格位不重复。该抽查未冻结逐格样本。Godot 无头导入和桌面开局、存档、续玩、退出通过，仍有 MicrosoftDiContainer 退出警告。

## FAST-004C 房间与环境绘制

基线 `dev@ae7be88`。[SewerPainter.PaintBase](../../scripts/world/generation/SewerPainter.cs) 接收成图、Builder 返回时的同一随机流和深度。先验证拓扑和房型，再抽取陷阱预算、平移房间并打乱绘制顺序。每间房先确定未分配的共用门位，随即绘制本房，所有房间完成后再处理合并、隧道口、普通门和暗门。普通暗门要求去掉该边后仍有替代路径。前两层的教学强制暗门由调用方通过 hideEntranceDoors 明确给出。

### 生产入口与随机流

`SewerFloorGenerator.GenerateTerrain(floorRandom, options)` 从抽取布局形状前开始。调用方提供第 1–4 层深度、楼层特性、教学暗门开关和陷阱揭示概率。Large 影响初始房间配额。布局重试耗尽时报告形状、深度与次数。已有布局可以直接调用 `SewerPainter.PaintFloor(layout, random, options)`，此时 random 必须处于 Builder 成功返回时的位置。

- [区域房间](../../scripts/world/generation/SewerPainter.Rooms.cs) 处理楼梯和普通房样式，[水路](../../scripts/world/generation/SewerPainter.Waterways.cs) 与[连接房](../../scripts/world/generation/SewerPainter.Connectors.cs) 共用线段与周边绘制。布局保留原坐标和预设门，返回的房间、门位、地形和内容使用同一网格坐标系。
- [绘制结果](../../scripts/world/generation/PaintedSewerFloor.cs) 的 Base 保留环境处理前的地形、楼梯、绘制顺序、通道、陷阱预算和环境种子。Rooms 按房间 ID 排序并保留房型与尺寸档。Terrain 为最终地形，Traps 按格号记录种类、显隐与激活状态，Content 保留请求顺序。
- [房内特征](../../scripts/world/generation/SewerPainter.Features.cs) 在确定植物、鱼、墓地奖励、书房奖励和宝箱等位置时记录请求。OnRoomContent 允许调用方在该位置同步消费楼层随机流，回调应暂存结果，绘制成功后再发布。默认不生成实体或抽取具体物品，涉及这些抽样的样本可能从房间阶段起就与原版分歧；此外原版 `SuspiciousChestRoom` 在 `center()` 与拟态判定前抽取奖励、`AquariumRoom` 在抽格位前调用 `Piranha.random()`，与当前 `Reserve(position, kind)` 回调时序存在边界差异，后续接入物品/实体生成时需单独对齐。
- [环境层](../../scripts/world/generation/SewerPainter.Environment.cs) 以 EnvironmentSeed 创建独立随机流，依次绘制水、草、陷阱与装饰。[TerrainPatch](../../scripts/world/generation/TerrainPatch.cs) 负责生成和修正地形斑块。
- 2026-12-15 补充区域房型逐格 JVM 对照（[RegionalPaintChecks.java](../../tools/reference/generation/RegionalPaintChecks.java)、[regional-paint.txt](../../tools/reference/generation/regional-paint.txt)、[regional-rooms.txt](../../tools/reference/generation/regional-rooms.txt) 与 [RegionalSewerPainterTests.cs](../../tests/managed/generation/RegionalSewerPainterTests.cs)）：76 组 1–4 层完整区域楼层（覆盖全部 8 种 Feeling、4 种出入口、10 种纯地形普通房与大小 RingRoom、5 种连接房及 5 种通道类型）与 41 组受控单房/合并用例（含全部 5 种内容房、特殊合并规则、相邻未连接桥面房、教学暗门、Secrets 双簇暗门及 `TrapRevealChance=0.3`）均通过逐格对照。仍待 Codex 独立验收。

### 先前基础地形对照

以下数据仅覆盖扩展前的基础房版本。

- [JVM 样本](../../tools/reference/generation/base-paint.txt) 使用第 3 层基础输入。探针调用 nTraps，再以未配置水草与陷阱的 SewerPainter 绘制，decorate 只读子流的首次 Long。row 按行以单字符 36 进制编码 Terrain。environmentFirst 和 next 分别记录环境子流、楼层主流的下一次 Long。REGULAR 在该子集中标记已合并的共边。
- [托管对照](../../tests/managed/generation/SewerPainterTests.cs) 从种子运行 Builder 与 Painter。固定种子 0–100 覆盖 105,562 格、1,501 条通道。另用相同测试方法临时核对 101–1100，1,000 组通过。另验预设门、教学暗门、重复绘制隔离与不支持输入的随机流不变。

```powershell
python tools/reference/generation/replay.py
dotnet test tests/managed --filter FullyQualifiedName~SewerPainterTests
```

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

2026-12-15 两种尺寸和十次截短检查通过。已修正 `RunSaveCodec`：构造 `GridSize` 前先校验宽高位于 `1..256`，非正数、超上限与乘积溢出均返回 `ValidationFailed`（见 `RunPersistenceTests`）。`SpdDungeonCanvas` 已通过 `desktop_ui_capture.gd` 图形实测渲染可变尺寸区域楼层。

## 与项目实现的差异及后续门槛

### FAST-004D 桌面接入

[SewerFloorGenerator.Generate](../../scripts/world/generation/SewerFloorGenerator.cs) 在第 1–4 层的楼层种子作用域内调用 GenerateTerrain，使用 Normal 特性。运行时沿用生成的尺寸、楼梯与通道。第 5 层保留 Boss 竞技场，后续区域暂用旧生成器。

- 运行时启用陈旧飞镖、毒镖、淤泥、火焰与警报陷阱。其他类型在绘制结果保留，进入游戏时转换为失效地形。入口到出口没有可通行路线或初始怪物少于 4 只时沿当前随机流重抽，最多 32 次，不重挖通道。
- 普通怪物和物品避开连接房、不可达格、陷阱及房内预留格。墓地、书房与环形房按可达位置分配现有掉落，优先满足金币、药剂、卷轴类别。后续提交 `ea2ec10` 已接入植物、食人鱼、宝箱、墓地和拟态怪。
- 2026-12-15（`feat/fast-004-sewer-parity` 收口，基线 `dev@3b79f6a`）全量托管测试 587 项通过（含 117 项区域房型/合并 JVM 逐格对照与 GEN-02/04、GRID-03 补测），`RandomKernelCompile` 零警告通过，JVM 重放与 Godot 无头导入、7 项无头冒烟及图形截图均通过。退出时的 `WARNING [MicrosoftDiContainer] Cannot clear frozen container` 确认源自 GFramework 0.7.1 `AbstractArchitecture.DestroyAsync()`，非 Godot 引擎错误。

### 后续对照

- GEN-01 / 03 已完成 1–4 层受控输入的配额、洗牌、双 Builder、基础房与区域房型（76 组完整区域楼层 + 41 组单房/合并/相邻未连接桥面/陷阱显隐用例）的 JVM 逐格对照；待 Codex 独立复核。
- GEN-02 / 04 已补充外层重试耗尽、中途取消、`OnRoomContent` 异常注入与非法深度的随机栈/父流/布局保护用例；GRID-03 已补充地图外框 flags、`openSpace` 局部刷新、`FloorRuntimeState.SetTerrain` 的 Trap 归属与派生缓存失效用例，并接入 `DungeonGameplaySystem*.cs` 的地形写入。
- 完整楼层仍需恢复 `Level.create` 前序消费、原版跨层房池随机消费、feeling 抽样、原版掉落与生怪。第 5 层 Boss 与 A-003 图集映射分别见 `98cc4e8` 和 `0750ab3`。现有自测与本轮 JVM 对照不替代 Codex 独立验收。
