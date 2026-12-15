# 下水道生成证据与差异清单（P1-01）

固定原版基线：Shattered Pixel Dungeon **4.0.3**（versionCode 932），只读提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。
本页按 **初始化、选房、布局、绘制、填充、跨层** 六个阶段（另附瓦片映射），索引 `tools/reference/generation/` 全部 10 份 `jvm-executed` 样本、原版源码符号与 Git blob、现行 C# 实现与托管测试、真实/固定输入与未比较字段边界，以及经实测复现的首个偏差与责任包。

本任务工作范围为只读研究与参考工具（`R`），不修改产品逻辑与原始样本；所有差异归入对应下游包（`P1-03`–`P1-07`、`P2-01`、`P2-04`、`P3-10`）。

## 1. 固定来源、重放命令与输入/输出哈希（P1-01-A）

复现命令（仓库根目录，Python 3.11+、Git、Temurin JDK `21.0.13.1`；5 个 SHA-256 固定依赖 JAR 缓存于 `artifacts/map-probe/`）：

```powershell
# 全量双次独立 JVM 重放，打印输入/输出 SHA-256 并只读核对 10 份原始样本
python tools/reference/generation/replay.py --print-hashes --report-json artifacts/p1-01/replay-run1.json
python tools/reference/generation/replay.py --print-hashes --report-json artifacts/p1-01/replay-run2.json

# 离线差异定位单测（覆盖全部 10 份样本格式）
python -m unittest discover -s tools/reference/generation -v
```

### 输入摘要（`REF-01` / `REF-02`）

| 输入项 | 值 / SHA-256 |
| --- | --- |
| 原版固定提交 `REV` | `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`（从 Git 对象导出 `core`/`SPD-classes`/`services` 共 `1,306` 个 `.java`） |
| 导出原版 Java 源码树哈希 | `b608b04f86a04b8a0f9a247945faaff4c4fb9102ab491b27f72c41a4bfda31d4` |
| `RoomChecks.java` | `aa8d305686f433ab32aaf68fde6816a61675250c1b1c17f3a39d91abbe5352c2` |
| `SewerProbe.java` | `926c6b341a2758e42042796caba980059104dc9cadf1e7e12e541da8abd24620` |
| `RegionalPaintChecks.java` | `e5052a411b0ff7ad6c6189a736b42316d75d7daabefb12aa25e649b4255444a0` |
| `SideRoomChecks.java` | `742b83a421fc9fbe0c10c98412f5d77f756af834255d640ce00098e9e5509833` |
| `SewerBossChecks.java` | `8b88345d2761d2e00768f75a029180299dc06cb75ae7c56c79e409b5af37a0f9` |
| `TileSheetChecks.java` | `c422eecb04f32ec0d10a9cde1131ac084409660834ebc5659aed3cbcd7ce0917` |
| 依赖 JAR（5 份） | `gdx-1.14.2` (`a835710b...`), `gdx-freetype-1.14.2` (`b046fa59...`), `gdx-jnigen-loader-2.5.2` (`df81f23c...`), `gdx-controllers-core-2.2.4` (`04da6762...`), `json-20170516` (`813f37e4...`) |
| 组合输入摘要 `combined_input_sha256` | `91dc3b1149be85d03cfc96e81271e0898800543d04a2232d146457307a3c94c1` |
| 组合输出摘要 `outputs_combined_sha256` | `4d421cd3303fecef30c91856280e9d8e5a6bfc8224b65c78a97ce77f4dcbb58c` |

### 全部 10 份 JVM 样本总索引（来源类别均为 `jvm-executed`）

所有样本均使用 LF ASCII 编码，在 `replay.py` 两次独立执行（每次内部再对全部 10 个探针双次 JVM 重放）中 `run1_sha256 == run2_sha256 == expected_sha256`。

| 样本文件 | 阶段 | 规模 | SHA-256（前 16 位 / 完整值见 `replay-run1.json`） | 真实输入 | 固定 / 受控输入 | 未比较字段 / 测试放宽 | 消费测试 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| [`room-rolls.txt`](../../tools/reference/generation/room-rolls.txt) | 选房 | 5 种子 (`0,1,13,24,25`) | `109e4bffd01e8405` (`...ef0cab3ef1`) | 5 组 `Random.pushGenerator(seed)`，原版 `standardRooms(false)`、`ConnectionRoom.createRoom()`、`setSizeWithLimit(6,8)` | `depth=3`、`forceMax=false`、固定裁剪盒 `6×8`；未含 `MazeConnectionRoom` 之外的层上下文 | 仅验 5 组预算/连接房型/宽高/`next`；`RoomChecks` 内的 8 房上下界/邻接/容量断言为进程内校验未落盘 | [`RoomLayoutTests.cs`](../../tests/managed/generation/RoomLayoutTests.cs) |
| [`sewer-depth3.txt`](../../tools/reference/generation/sewer-depth3.txt) | 选房 / 布局 / 绘制 | 5 种子 (`0,1,4,11,86`) | `cf93b368e936acd2` (`...813146af9c`) | 原版 `builder()`、`Loop`/`FigureEight` 重试、`SewerPainter`（含水草陷阱装饰） | `depth=3`、`branch=0`、`Feeling.NONE`、无挑战；覆写 `initRooms` 仅放基础 `EntranceRoom`/`ExitRoom`/`EmptyRoom`；直接传实验种子而非 `seedForDepth` | 无特殊房/秘密房/区域房/内容房；未覆盖 `Level.create` 前序消费、怪物、物品与外层 `Painter=false` 重试；`trap` 行不含 `visible`/`active` 布尔 | [`RoomLayoutTests.cs`](../../tests/managed/generation/RoomLayoutTests.cs)、[`SewerPainterTests.cs`](../../tests/managed/generation/SewerPainterTests.cs) |
| [`layouts.txt`](../../tools/reference/generation/layouts.txt) | 选房 / 布局 | 101 种子 (`0..100`) | `68ae09c371906d81` (`...80b605973f8`) | 原版 `builder()`、洗牌、单/双环布局与重试清理、连接房抽样 | 同 `sewer-depth3` 基础空房集；`-DlayoutOnly=true` 用空 `Painter` 跳过绘制与陷阱数抽样 | 无门坐标/门型/地形；无区域房、无特殊房与秘密房分支布局 | [`SewerLayoutBuilderTests.cs`](../../tests/managed/generation/SewerLayoutBuilderTests.cs) |
| [`regional-layouts.txt`](../../tools/reference/generation/regional-layouts.txt) | 选房 / 布局 | 144 组（1–4 层 × normal/large × 18 种子） | `29c2fafa1828da44` (`...68e42d1b169`) | 原版 `EntranceRoom.createEntrance`、`ExitRoom.createExit`、`StandardRoom.createRoom` 与双 Builder | `-DlayoutOnly=true -Dregional=true`；`depth` 与 `normal/large` 由脚本固定（含 1 层 `large` 人工组合）；跳过商店/特殊房/秘密房/绘制 | 无门位/地形/环境层；**未覆盖含特殊房与秘密房的布局重试与 `MazeConnectionRoom` 接入** | [`SewerLayoutBuilderTests.cs`](../../tests/managed/generation/SewerLayoutBuilderTests.cs) |
| [`base-paint.txt`](../../tools/reference/generation/base-paint.txt) | 绘制 | 101 种子 (`0..100`) | `af45f892456e60ba` (`...1a9025a164dd`) | 原版基础房布局 + `nTraps()` + `RegularPainter.paint` 至 `paintDoors` 与环境子流首 `Long` | `-DbasePaint=true`：`depth=3`、基础空房、`waterFill=0`/`grassFill=0`/`nTraps` 仅计数不刷环境；`decorate` 仅打印 `environmentFirst` | 不含水、草、陷阱、装饰与区域房样式；仅覆盖 `Terrain` 0..35（36 进制） | [`SewerPainterTests.cs`](../../tests/managed/generation/SewerPainterTests.cs) |
| [`regional-paint.txt`](../../tools/reference/generation/regional-paint.txt) | 选房 / 布局 / 绘制 | 76 组完整区域楼层（1–4 层 × 8 `Feeling` + 稀有房补齐） | `e2e36462240c2e20` (`...22f974fe675d`) | 原版区域出入口、10 种纯地形普通房、5 连接房、8 种 `Feeling` 与完整环境层 | 跳过 `Level.create` 前序消费；固定 `intro=false`、`guideFound=true`；**跳过全部特殊房、秘密房及 5 种内容房**（遇内容房直接 `continue` 丢弃） | 0 例含 `Plants`/`Aquarium`/`GrassyGrave`/`Study`/`SuspiciousChest`；0 例含特殊房/秘密房/任务；无怪物、物品、标志图与 `TileVariance` | [`RegionalSewerPainterTests.cs`](../../tests/managed/generation/RegionalSewerPainterTests.cs) |
| [`regional-rooms.txt`](../../tools/reference/generation/regional-rooms.txt) | 绘制 / 填充 | 41 组受控图（29 组有 `next` + 12 组内容房无 `next`） | `51c67be0629971b4` (`...2137fe7a9dd`) | 原版单房/合并/教学暗门/`Secrets`/相邻未连桥面/`TrapRevealChance=0.3` 绘制 | 固定房间矩形与拓扑（不走 Builder）；`study_*`/`suspicious_*`/`ring_large` 人工预塞 `TrinketCatalyst` 到 `itemsToSpawn`；内容房前以 `seed=0` 执行 `Generator.fullReset()` | **12 组内容房无 `next` 行**；托管测试对该 12 组跳过全图地形、门型、陷阱与续流核对（`Aquarium` 亦跳过外环），仅校验目标房内静态地形与实体计数 | [`RegionalSewerPainterTests.cs`](../../tests/managed/generation/RegionalSewerPainterTests.cs) |
| [`side-rooms.txt`](../../tools/reference/generation/side-rooms.txt) | 跨层 / 选房 / 绘制 | 128 章房池（512 `deck`+128 `next`）+ 33 `size` + 132 `paint` + 32 `maze` | `8aff61f626b8998f` (`...5ba2bab11b95`) | 原版 `SpecialRoom`/`SecretRoom` 跨层抽房、33 种侧房尺寸与绘制、`Maze` 墙体与最远格 | `deck` 固定 `large=false/true` 且从 `seed` 直接起跑（非 `seed+1`、无前序识别表）；`paint` 固定 3 层、四房图且先消耗 `NormalIntRange(2,3)` 与洗牌使侧房排首位，且以 `seed=0` 调 `Generator.fullReset()` | `paint` 仅输出门型与无环境层内框地形，**未输出 `next`、陷阱、堆、怪、植物、Blob、自定义瓦片与奖励物品**；`CrystalVault` 4 例测试放宽跳过台座朝向；16 组 `SecretMaze` 未输出 `next` | [`SewerSideRoomTests.cs`](../../tests/managed/generation/SewerSideRoomTests.cs) |
| [`sewer-boss.txt`](../../tools/reference/generation/sewer-boss.txt) | 选房 / 布局 / 绘制 / 填充 | 32 种子 (`0..31`，覆盖 4 种 `GooBossRoom`) | `638cabf20778ffe0` (`...687a2ce43eae`) | 原版 `SewerBossLevel.build()`、4 变体粘咕厅、鼠王房金币与 `nextRng` | `depth=5, branch=0, challenges=0`；直接传实验种子而非 `seedForDepth(5,0)`；覆写 `createMobs()`/`createItems()` 为空 | 未覆盖 `Level.create` 的 `buildFlagMaps`/`cleanWalls`、`SewerBossLevel.createItems()`（`Bones.get()`）与 `seal()/unseal()`；测试解析跳过 `room`/`edge` 行（仅通过 `terrain` 间接核对） | [`SewerBossLevelTests.cs`](../../tests/managed/generation/SewerBossLevelTests.cs) |
| [`tile-sheet.txt`](../../tools/reference/generation/tile-sheet.txt) | 瓦片映射 | 7 组（4 组手工静态拓扑 + 3 组完整生成楼层 `d1/d3/d4`） | `c34109ec88c408c9` (`...2e05021da8a`) | 原版 `DungeonTerrainTilemap`/`DungeonWallsTilemap` 在给定 `(map, variance)` 下的 `terrain`/`flat`/`walls` | 3 组生成楼层在 `seed=0` 初始化牌堆后以 `seed=0/4/11` 调用 `SewerLevel.create()`，但 `setupVariance` 使用人工种子 `seed + depth * 31L`（非原版 `seedCurDepth()`） | 仅验证给定 `map` 与 `variance` 下的瓦片索引映射；不验证 `map` 生成或 `TileVariance` 抽样 | [`DungeonTileSheetRulesTests.cs`](../../tests/managed/tiles/DungeonTileSheetRulesTests.cs) |

## 2. 六阶段证据、源码符号、测试与替代实现

### 2.1 初始化（Initialization）

- **原版源码符号与 Git blob**：
  - `Dungeon.java`（`1c025059ec84...`）：`init()`（`Random.pushGenerator(seed+1)` 依次执行 `Scroll.initLabels` → `Potion.initColors` → `Ring.initGems` → `SpecialRoom.initForRun` → `SecretRoom.initForRun` → `Generator.fullReset` → `Random.resetGenerators`）、`seedForDepth(depth, branch)`、`posNeeded/souNeeded/asNeeded/enchStoneNeeded/intStoneNeeded/trinketCataNeeded`。
  - `Level.java`（`c49ae2c998ff...`）：`create()`（`Random.pushGenerator(seedCurDepth())`、非 Boss 且 `branch==0` 时依次执行 `Generator.random(FOOD)` + 6 项 `LimitedDrops` 必需掉落检查 + `depth>1` 的 `Random.Int(14)` 抽 `feeling`，且 `default` 分支预抽 `mossyChance` / `trapMechChance` 两个 `Random.Float()`）。
  - `ItemStatusHandler.java`（`ecbf502207ea...`）、`Generator.java`（`f662d52a6b9c...`）、`Random.java`（`38c1fe541f00...`）。
- **已有 JVM 样本**：`tests/fixtures/shattered/4.0.3/rng/`（R-001，22 例底层 RNG）；`tests/fixtures/reference/random_activation_v1/`（`FloorSeedRules` 向量）。**`tools/reference/generation/` 尚无覆盖 `Dungeon.init()` + `Level.create()` 前序消费的样本**。
- **现行 C# 实现与替代实现**：
  - 已对齐：`FloorSeedRules.ForFloor(rootSeed, FloorId)`（与原版 `seedForDepth` 在 `rootSeed=0/1/20260401` 第 1–5 层逐值一致）。
  - 替代/偏差：`DungeonGameplaySystem.cs:88–100` 先生成第 1 层再调用 `HeroBelongingsState.InitializeStarterLoadout`，直接消耗 `RandomModel` 根流（未压 `seed+1`）且 `RunIdentificationTable.cs:115–117` 按 `Potion → Scroll → Ring` 倒序洗牌；`SewerFloorGenerator.GenerateRegularSewer` 完全跳过 `Level.create()` 的前序必掉与 `feeling` 抽样，硬编码 `SewerFeeling.Normal`。
- **关联托管测试**：`tests/managed/random/*`、`tests/managed/generation/SewerFloorGeneratorTests.cs`。

### 2.2 选房（Room Selection）

- **原版源码符号与 Git blob**：
  - `RegularLevel.java`（`728bb74063c9...`）：`initRooms()`（先 `EntranceRoom.createEntrance`、`ExitRoom.createExit`，再普通房配额与 `StandardRoom.createRoom` / `setSizeCat(remaining)`，再商店判断，再 `specialRooms` + `SpecialRoom.initForFloor` / `createRoom`（遇 `PitRoom` 配额 +1），最后 `SecretRoom.secretsForFloor` + `createRoom`）。
  - `SewerLevel.java`（`270bfa50c013...`）：`standardRooms(forceMax)`（`4 + chances({1,3,1})` 或 `6`）、`specialRooms(forceMax)`（`1 + chances({1,4})` 或 `2`）。
  - `StandardRoom.java`（`f983bfa1e859...`）、`EntranceRoom.java`（`3620dd114f13...`）、`ExitRoom.java`（`eecf70c4ee26...`）、`ConnectionRoom.java`（`497a60aa08c3...`）、`SpecialRoom.java`（`bc4e5f8df9ca...`）、`SecretRoom.java`（`0f170315c94f...`）、`SewerBossLevel.java`（`2c63743f34e8...`）`initRooms()`、`GooBossRoom.java`（`fc4d0152b2f5...`）。
- **已有 JVM 样本**：`room-rolls.txt`（5 例）、`regional-layouts.txt`（144 组普通+出入口房型与尺寸档）、`side-rooms.txt`（128 章 `deck` + 33 种 `size`）、`sewer-boss.txt`（32 组 Boss 初始房）。
- **现行 C# 实现与替代实现**：
  - 已对齐（受控）：`SewerRoomFactory.cs`（1–4 层出入口/普通房与第 5 层 `CreateBossRooms`）、`SewerRoomSpec.cs`（全部尺寸与连接上限）、`RunSpecialRoomDeckState.cs`（受控 128 章房池算法）。
  - 替代/偏差：生产入口 `SewerFloorGenerator.cs:89` 在楼层流外调用 `RunSpecialRoomDeckState.PlanForDepth(rootSeed, depth)` 预抽侧房并零消耗拼入 `SewerRoomFactory`，而非在楼层流中紧接普通房抽样；`depth >= 6` 退回旧 `PlaceRooms`（32×32 随机矩形，非原版体系）。
- **关联托管测试**：`RoomLayoutTests.cs`、`SewerLayoutBuilderTests.cs`、`SewerSideRoomTests.cs`、`SewerBossLevelTests.cs`。

### 2.3 布局（Layout）

- **原版源码符号与 Git blob**：
  - `RegularLevel.java`（`728bb74063c9...`）：`build()`、`builder()`；`SewerBossLevel.java`（`2c63743f34e8...`）：`builder()`（`FigureEightBuilder` + `setLandmarkRoom(gooRoom)`）。
  - `Room.java`（`62277b104646...`）、`Builder.java`（`fa74deb7be44...`）、`RegularBuilder.java`（`c67e78b8780c...`）、`LoopBuilder.java`（`b2c588d15e44...`）、`FigureEightBuilder.java`（`fbc955ca60a5...`）。
- **已有 JVM 样本**：`layouts.txt`（101 种子单/双环基础房）、`regional-layouts.txt`（144 组区域普通房）、`sewer-depth3.txt`（5 种子含重试与连接计数）、`sewer-boss.txt`（32 组含 `RatKingRoom` 隐藏单连房）。**尚无 1–4 层带特殊房/秘密房及 `MazeConnectionRoom` 的 JVM 布局样本**。
- **现行 C# 实现与替代实现**：
  - 已对齐（受控）：`SewerLayoutBuilder.cs`、`RoomPlacement.cs`、`RoomLayout.cs`、`DungeonRoom.cs`（含 256 轮上限与取消保护，契约 `GEN-02`/`GEN-04`）。
  - 替代/偏差：1–4 层带特殊房/秘密房的分支放置与 `MazeTunnel` 连接未获 JVM 布局逐种子对照；`GenerateRegularSewer` 存在自研 32 次外层整层重抽（因入口到出口被陷阱/暗门阻断、`SideRoomsAccessible` 失败、`mobs.Count < 4` 或 `TryPlaceFloorBonuses` 失败触发），而原版 `Level.create()` 仅在 `painter.paint()` 返回 `false`（孤立 `SpecialRoom`）时外层重试；`depth >= 6` 仍用旧 `ConnectRooms` + `EnsureEntranceToExitConnected` 强制挖通道。
- **关联托管测试**：`RoomLayoutTests.cs`、`SewerLayoutBuilderTests.cs`、`SewerSideRoomTests.cs`、`SewerFloorGeneratorTests.cs`。

### 2.4 绘制（Painting & Derived Terrain）

- **原版源码符号与 Git blob**：
  - `RegularPainter.java`（`4e936b4cb950...`）：`paint`、`placeDoors`、`paintDoors`、`mergeRooms`、`paintWater`、`paintGrass`、`paintTraps`。
  - `SewerPainter.java`（`5864f7feee7f...`）：`decorate`；`Patch.java`（`dd288e4b157a...`）；`Maze.java`（`08007e7f0eb2...`）；`Terrain.java`（`c2f22ed58598...`）；`Level.java`（`c49ae2c998ff...`）：`buildFlagMaps`、`cleanWalls`；`SewerLevel.java`（`270bfa50c013...`）：`buildFlagMaps`（木桶 `flamable=true`）、`trapClasses/trapChances`。
  - 内容房与典型侧房：`PlantsRoom.java`（`2cca6ce8959a...`）、`AquariumRoom.java`（`e8aa55b1816a...`）、`GrassyGraveRoom.java`（`ae8d1ede67ba...`）、`StudyRoom.java`（`af716494f8fc...`）、`SuspiciousChestRoom.java`（`ab8cf144577b...`）、`CrystalVaultRoom.java`（`d88493ae76be...`）、`RatKingRoom.java`（`d53b7979a8ab...`）。
- **已有 JVM 样本**：`base-paint.txt`（101 种子）、`sewer-depth3.txt`（5 种子含环境层）、`regional-paint.txt`（76 组纯地形区域楼层）、`regional-rooms.txt`（41 组单房/合并/特例）、`side-rooms.txt`（132 组侧房内框 + 32 组迷宫）、`sewer-boss.txt`（32 组 Boss 层）。
- **现行 C# 实现与替代实现**：
  - 已对齐（受控纯地形）：`SewerPainter*.cs`、`TerrainPatch.cs`、`MazeGenerator.cs` 在 101 组基础图、76 组无内容房区域楼层、29 组非内容单房/合并、32 组 Boss 图、16 组连接迷宫逐格及续流一致。
  - 替代/偏差：1) `CrystalVault`（`SewerPainter.SideRooms.cs:100–109`）跳过两份宝物抽取与邻门排除，台座朝向偏离原版；2) 5 种内容普通房（`SewerPainter.Features.cs`）通过 `Reserve(pos, kind)` 延后实体生成，且 `AquariumRoom`/`SuspiciousChestRoom` 回调时序与原版随机消费顺序不同；3) `SewerFloorGenerator.cs:146–161` 将下水道 2–4 层 11 种陷阱中 8 种（`Chilling`/`Shocking`/`Toxic`/`Confusion`/`Flock`/`Summoning`/`Teleportation`/`Gateway`）强制替换为 `InactiveTrap`；4) `TerrainRules.cs` 缺少 `SewerLevel.buildFlagMaps()` 木桶可燃覆盖、`Blob.onBuildFlagMaps()` 与 `Level.cleanWalls()`（`discoverable[]`）。
- **关联托管测试**：`SewerPainterTests.cs`、`RegionalSewerPainterTests.cs`、`SewerSideRoomTests.cs`、`SewerBossLevelTests.cs`、`tests/managed/grid/*`。

### 2.5 填充（Population：怪物、任务、物品、容器与变体）

- **原版源码符号与 Git blob**：
  - `RegularLevel.java`（`728bb74063c9...`）：`mobLimit`、`createMobs`（入口 8 格 FOV + 8 步 BFS 禁刷区、`StandardRoom.mobSpawnWeight`、同房第二怪 1/4 概率、踩扁高草）、`createItems`（`3 + chances({6,3,1})`、`Generator.random()`、20 面骰容器/拟态、`itemsToSpawn` 与 `TrinketCatalyst` 锁箱+金钥匙、8 组独立 `Random.pushGenerator(Random.Long())` 子流）。
  - `SewerLevel.java`（`270bfa50c013...`）：`createMobs()`（先调 `Ghost.Quest.spawn(this, roomExit)` 再 `super.createMobs()`）。
  - `Ghost.java`（`039e98f8bcaa...`）：`Quest.spawn`（2–4 层按 `1/(5-depth)` 触发悲伤幽灵与装备奖励抽取）。
  - `MobSpawner.java`（`8c7d218944b6...`）：`getMobRotation(depth)`（1–4 层含 `Rat`/`Snake`/`Gnoll`/`Swarm`/`Crab`/`Slime` 及稀有变体如 `CausticSlime`）。
  - `SewerBossLevel.java`（`2c63743f34e8...`）：`createMobs`（空，Goo 与 RatKing 在房间绘制期生成）、`createItems`（独立子流 `Bones.get()`）。
  - `DungeonTileSheet.java`（`098cac28c6a7...`）：`setupVariance(size, Dungeon.seedCurDepth())`（由 `GameScene.java:262` 调用）。
- **已有 JVM 样本**：`sewer-boss.txt`（仅覆盖房间绘制期生成的 `Goo`、`RatKing` 与鼠王房金币）；`regional-rooms.txt`（仅覆盖单房绘制期生成的 `plant`/`heap`/`mob` 格位）。**尚无覆盖 `RegularLevel.createMobs`、`Ghost.Quest.spawn` 与 `RegularLevel.createItems` 的 JVM 样本**。
- **现行 C# 实现与替代实现**：
  - `SewerFloorGenerator.cs:739–1067`：`GenerateMobSpawns` 使用固定 `Math.Clamp(4+depth, 5, 9)` 与简化概率（缺 `Slime`、稀有怪、入口 8 格禁刷区、`Ghost.Quest`）；`GenerateGroundItems` 使用硬编码清单（固定口粮/治疗/按层力量升级鉴定/1武1甲1投掷/1药1卷/法杖或戒指/金币/露珠），未接入 `Generator` 牌堆与 8 个子流。
  - `SewerFloorGenerator.SideRooms.cs`：`PopulateSideContent` 以简化奖励/占位替代 `BlandfruitBush`（→口粮）、`DewCatcher`（→露珠）、`SeedPod`（→普通种子）、`DistantWell`/`SacrificeAltar`/`AlchemyPot`/`SentryTurret`（→空操作）；`TryPlaceFloorBonuses` 自研放置钥匙与解谜药剂。
  - `TileVariance`（`SewerFloorGenerator.cs:184–185, 349–351`）：在楼层流末尾消费 `size.Length` 次 `NextInt(100)`，而非独立以 `Dungeon.seedCurDepth()` 计算。
- **关联托管测试**：`SewerFloorGeneratorTests.cs`（结构可达与占格不重，非原版逐实体对照）、`SewerBossLevelTests.cs`。

### 2.6 跨层（Cross-floor State & Persistence）

- **原版源码符号与 Git blob**：
  - `Dungeon.java`（`1c025059ec84...`）：`generatedLevels`、`LimitedDrops`、`droppedItems`、`dropToChasm`、`saveGame/loadGame/saveLevel/loadLevel`。
  - `SpecialRoom.java`（`bc4e5f8df9ca...`）：`runSpecials`、`pitNeededDepth`、`storeRoomsInBundle/restoreRoomsFromBundle`。
  - `SecretRoom.java`（`0f170315c94f...`）：`runSecrets`、`regionSecretsThisRun`、`storeRoomsInBundle/restoreRoomsFromBundle`。
  - `Generator.java`（`f662d52a6b9c...`）：各类别 `seed`/`dropped`/`probs`/`usingFirstDeck` 持久化；`Ghost.java`（`039e98f8bcaa...`）：`Quest.storeInBundle/restoreFromBundle`。
- **已有 JVM 样本**：`side-rooms.txt`（128 章 1–4 层 `deck` 与 `next` 跨层抽房对照，独立于整局初始化与持久化）。
- **现行 C# 实现与替代实现**：
  - 已具备：`DungeonModel.TryGetFloor`（`DungeonGameplaySystem.cs:1414`）重访已存层不重抽；`RunSaveDocument`（Schema v5）保存各已访问层地形/实体/可见性与 `RandomModel` 根流快照。
  - 替代/偏差：`RunSpecialRoomDeckState` 未托管于 `DungeonModel` 且未写入 Schema v5 存档，每次生成新层均用 `PlanForDepth(rootSeed, depth)` 重放且固定 `largeFloor=false, secretFeeling=false`；Schema v5 未保存 `LimitedDrops`、`Generator` 牌堆、`Ghost.Quest`、`Feeling`、`GeneratedLevels` 与 `droppedItems`；`WeakFloor -> PitRoom` 仅有房型配对，无跨层坠落与落物转移（浮空到期暂由 `DungeonGameplaySystem.cs` 传送回最近已知平地）；切层硬编码 `branch = 0`。
- **关联托管测试**：`SewerSideRoomTests.cs`、`tests/managed/persistence/RunPersistenceTests.cs`。

### 附：瓦片视觉映射（`tile-sheet.txt`）

- **原版源码符号与 Git blob**：`DungeonTileSheet.java`（`098cac28c6a7...`）、`DungeonTerrainTilemap.java`（`013236d63bcd...`）、`DungeonWallsTilemap.java`（`7da36878b3f7...`）。
- **现行 C# 实现与测试**：`scripts/world/tiles/DungeonTileSheetRules.cs` 与 `tests/managed/tiles/DungeonTileSheetRulesTests.cs` 逐格匹配 `tile-sheet.txt` 全部 7 组（4 组静态拓扑 + 3 组完整下水道楼层）的 `terrain`/`flat`/`walls`；仅 `TileVariance` 的生成种子来源见 2.5。

## 3. 首个偏差与复现种子汇总（P1-01-A）

下表记录在固定基线 `0fbf411d` 上经真实 JVM 与当前 C# 实现对比复现的首个分歧点（含受控样本内偏差与完整新局实跑偏差）：

| 编号 | 阶段 | 复现输入 / 种子 | 期望（原版 4.0.3 JVM） | 实际（当前 C#） | 原版依据 | 责任包 |
| --- | --- | --- | --- | --- | --- | --- |
| `DIV-INIT-01` | 初始化 / 跨层 | 完整新局 `rootSeed=0`（`d=1`） | `Random.pushGenerator(1)` 依次 `Scroll→Potion→Ring→SpecialRoom→SecretRoom→Generator`，首层特殊房 `[Runestone, Pool]` | 先生成 1 层再于根流 `0` 洗牌 `Potion→Scroll→Ring`；`PlanForDepth(0,1)` 在种子 `0` 重放得 `[Armory, Runestone]` | `Dungeon.init`、`SpecialRoom.initForRun`、`RunIdentificationTable` | `P1-03` / `P3-10` |
| `DIV-INIT-02` | 初始化 | 完整新局 `rootSeed=0, d=1`（`floorSeed=4437113781045784766`）与 `d=2`（`-6688467811848818630`） | `d=1` 先抽 `FOOD` + 6 项 `LimitedDrops` 得 `37×43, ent=278, exit=974`；`d=2` 抽得 `feeling=CHASM`（`rootSeed=20260401 d=3 SECRETS, d=4 LARGE`） | 跳过 `Level.create` 前序消费，直接送 `floorSeed` 进 `GenerateTerrain` 得 `30×41, ent=141, exit=1032`；`d=2..4` 恒为 `SewerFeeling.Normal` | `Level.create`（L225–301） | `P1-03` |
| `DIV-SEL-01` | 选房 | 完整新局 `rootSeed=0, d=1`（及 `d>=6`） | `RegularLevel.initRooms` 在楼层流内紧接普通房抽特殊/秘密房；每区使用区域配置 | `sideRooms` 在外部 `PlanForDepth` 预抽后零消耗注入 `SewerRoomFactory`；`d>=6` 退回旧 32×32 `PlaceRooms` | `RegularLevel.initRooms`（L148–165） | `P1-03` / `P1-04` |
| `DIV-LAY-01` | 布局 | 1–4 层含特殊/秘密房布局及重抽路径 | 特殊/秘密房在 `RegularBuilder.placeBranches` 接入并插入 `MazeConnectionRoom`；仅 `painter.paint()==false` 触发外层重试 | 尚无含特殊/秘密房的 JVM 布局对照；`GenerateRegularSewer` 自研 32 次外层重抽（含 `mobs<4`/可达性） | `Level.create`（L303–317）、`RegularBuilder` | `P1-04` / `P1-03` |
| `DIV-PNT-01` | 绘制 | 受控 `side-rooms.txt` `paint CrystalVault dir=1 seed=102`（另见 `dir=2/205`, `dir=3/308`） | 先抽两份宝物并避开邻门，内框 `eeeeee111eeb1bee111eeeeee`（水平台座 `11,13`） | 跳过宝物与邻门检查，内框 `eeeeeeb11ee111ee11beeeeee`（对角台座 `6,18`）；测试仅验对称性 | `CrystalVaultRoom.paint`（L60–72） | `P1-05` / `P3-10` |
| `DIV-PNT-02` | 绘制 | 受控 `regional-rooms.txt` `aquarium_large (seed=16)`、`grave_wide (seed=1)`、`plants_small (seed=11)`、`suspicious_mimic (seed=5)` | `aquarium_large` 鱼位 `[124, 174]`；`grave_wide` 墓位 `[67, 69, 91]`；`plants_small` 陷阱 `[38:Shocking, 82:Gateway]`；`suspicious_mimic` 陷阱 `[57, 63, 84]` | `aquarium_large` 鱼位 `[173, 195]`；`grave_wide` 墓位 `[67, 89, 91]`；`plants_small` 陷阱 `[44:Toxic, 78:WornDart]`；`suspicious_mimic` 陷阱 `[46, 59, 86]` | `AquariumRoom`、`GrassyGraveRoom`、`PlantsRoom`、`SuspiciousChestRoom` | `P1-05` / `P1-06` / `P3-10` |
| `DIV-PNT-03` | 绘制 | 完整新局 `rootSeed=0, d=4`（及 `SewerLevel.buildFlagMaps`） | 11 种下水道陷阱均生效（`d=4` 含 `ShockingTrap×2, ToxicTrap×1`）；`REGION_DECO/_ALT` 设为 `flamable=true` 且运行 `cleanWalls` | 8 种陷阱被 `SewerFloorGenerator.cs:146–161` 降级为 `InactiveTrap`（`d=4` 仅剩 0 枚活陷阱）；缺木桶可燃、`Blob` 标志与 `cleanWalls` | `SewerLevel.trapClasses/buildFlagMaps`、`Level.cleanWalls` | `P1-05` / `P1-06` |
| `DIV-POP-01` | 填充 | 完整新局 `rootSeed=0, d=1/3/4` | `d=1` 8 普怪 + 3 食人鱼且避开入口 8 格 FOV/步距；`d=3` 生 `Ghost@462`；`d=4` 生 `Slime×2`；物品走 `Generator` 与 8 子流 | `d=1` 仅生 5 普怪无禁刷区；无 `Ghost` 任务与 `Slime`；固定自研物品清单；多类侧房奖励/装置为简化替代或空操作 | `RegularLevel.createMobs/createItems`、`Ghost.Quest.spawn`、`MobSpawner` | `P1-06` / `P2-01` / `P3-10` |
| `DIV-POP-02` | 填充 / Boss | 完整新局 `rootSeed=0, d=5`（`floorSeed=6146794652083548235`） | 地形/尺寸 `32×34`/出入口 `186,869`/`Goo@465`/`RatKing@727`/17 堆金币均一致；另执行 `Bones.get()` 子流与 `setupVariance(len, seedCurDepth())` | 缺少 `SewerBossLevel.createItems()`、`buildFlagMaps` 木桶可燃与 `cleanWalls`；`TileVariance` 从楼层流末尾消费 `NextInt(100)` | `SewerBossLevel.createItems`、`GameScene.java:262` | `P1-07` |
| `DIV-XFL-01` | 跨层 | 存读续玩与 `WeakFloor → PitRoom` | 存档保存 `SpecialRoom`/`SecretRoom` 房池、`LimitedDrops`、`Generator` 牌堆、`Ghost.Quest`、`droppedItems` 与 `branch` | Schema v5 未持久化上述跨层状态；每次新层按 `PlanForDepth` 固定 `Normal` 重算；无真实跨层坠落与 `branch!=0` | `Dungeon.saveGame/dropToChasm`、`SpecialRoom`/`SecretRoom` Bundle | `P1-03` / `P1-06` / `P2-04` |

## 4. 负向篡改定位与原始样本保护（P1-01-B / REF-04）

`tools/reference/generation/replay.py` 与 `diff_locator.py` 在默认校验模式下严格只读，支持通过 `--expected-dir <临时目录>` 与 `--only <样本键>` 在不触碰任何原始样本的前提下复验篡改定位：

1. 将目标样本复制到 `artifacts/p1-01/tamper-*` 临时目录并修改单处预期字段（例如 `regional-paint.txt` 陷阱可见位、`side-rooms.txt` 房池条目、`sewer-boss.txt` 金币数量）。
2. 运行 `python tools/reference/generation/replay.py --only <样本键> --expected-dir <临时目录> --report-json <报告>`。
3. 验证进程返回退出码 `1`，标准错误与 JSON `first_mismatch` 精确输出 `stage`、`seed`、`field`、`line`、`expected`、`actual`，且 `tools/reference/generation/*.txt` 原始样本 SHA-256 校验前后完全不变。
4. 若将 `--source` 指向非固定提交的仓库克隆，校验在读取源码前以退出码 `2` 终止（`REF-01`）。
