# 源码地图与证据索引

基线统一为 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。下表 C 路径前缀为 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`，S 前缀为 `SPD-classes/src/main/java/com/watabou/`。链接固定到提交，行号服务定位，最终以符号和代码为准。

## 结构扫描

| 区域 | Java 文件数 | 主要职责 |
| --- | ---: | --- |
| C `items/` | 366 | 物品、生成器、背包、炼金与装备派生 |
| C `actors/` | 265 | Actor、角色、Hero、Mob、Buff、Blob |
| C `levels/` | 245 | 楼层、房间、生成器、绘制器、陷阱 |
| C `sprites/` | 90 | 动画帧、角色表现及完成回调 |
| S | 79 | Noosa、网格/随机/Bundle 等共用设施 |
| C `ui/` / `windows/` | 73 / 54 | 常驻 UI 与窗口交互 |
| C `effects/` / `tiles/` | 58 / 12 | 粒子、特效、地图显示 |
| C `scenes/` | 17 | 启动、标题、游戏、换层等应用流程 |
| C `plants/` | 14 | 植物类型，数量不等于玩家可用种子种类 |

其余包括 `Dungeon`、统计、挑战、排名、日志、语言与平台接入。完整路径身份见 [JSON 清单](source-inventory.json)，不将统计数字当作全量复刻的验收目标。

## 核心证据

| 编号 | 文件与核对符号 | 深度 / 主要结论 |
| --- | --- | --- |
| S01 | [`Dungeon.java` L217–430](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java#L217) `initSeed/init/newLevel/seedForDepth` | 主链路；新局识别表、生成状态和楼层种子，不只有英雄和地图 |
| S02 | [`Dungeon.java` L464–517](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java#L464) `switchLevel` | 主链路；位置校验、Actor 重建、观察与保存 |
| S03 | [`Dungeon.java` L624–840](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java#L624) `saveGame/saveLevel/saveAll/loadGame/loadLevel` | 主链路；全局运行与逐层存储分开 |
| S04 | [`actors/Actor.java` L37–415](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Actor.java#L37) | 全文件阅读；时间、优先级、暂停、注册与标识 |
| S05 | [`actors/hero/Hero.java` L845–965](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java#L845) `act/ready` | 关键分支；等待输入、休息、麻痹与动作分派 |
| S06 | [`actors/hero/Hero.java` L1025、1469–1531、1840–2019](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java#L1932) `actMove/actAttack/getCloser/handle` | 关键分支；格子输入解析为多种动作，路径与移动代价分层 |
| S07 | [`actors/Char.java` L368–687](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Char.java#L368) `attack/hit` | 核心流程分段阅读；先掷命中，再按固定顺序处理伤害和 proc；全部特殊效果未穷尽 |
| S08 | [`actors/Char.java` L830–1075](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Char.java#L830) `damage` | 部分分支阅读；生命联结、护盾、伤害源和死亡，详细修饰顺序仍需逐效果研究 |
| S09 | [`actors/mobs/Mob.java` L263、790、1359](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/mobs/Mob.java#L263) `act/doAttack/Hunting` | 主循环与追击分支；其余状态已定位，未完整逐支验证 |
| S10 | [`actors/mobs/Rat.java`](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/mobs/Rat.java) | 全文件阅读；M2 最小怪物基线 |
| S11 | [`actors/buffs/Buff.java` L67、162–205](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/buffs/Buff.java#L162) | 附着与 helper；append / affect / prolong 不同语义 |
| S12 | [`levels/Level.java` L219–353](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Level.java#L219) `create/setSize` | 完整生成外层；重试、标志、怪物与物品的先后关系 |
| S13 | [`levels/Level.java` L865–1008](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Level.java#L865) `buildFlagMaps/set/updateCellFlags` | 核心分支；边界、Blob 修正和局部派生更新 |
| S14 | [`levels/Level.java` L1321–1405、1541–1583](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Level.java#L1321) | FOV 初始处理与坐标；特殊感知后半段待继续研究 |
| S15 | [`levels/RegularLevel.java` L106–190](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/RegularLevel.java#L106) `build/initRooms/builder` | 房间、连接、绘制外层；具体房间/Builder/Painter 另立任务 |
| S16 | [`levels/Terrain.java`](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Terrain.java) | 全文件阅读；编号、位标志、发现转换 |
| S17 | [S `utils/Random.java` L32–170](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/SPD-classes/src/main/java/com/watabou/utils/Random.java#L32) | 随机栈、seed scramble、数值区间与三角分布；集合方法入口扫描 |
| S18 | [S `utils/PathFinder.java` L53–129、204–245、382–411](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/SPD-classes/src/main/java/com/watabou/utils/PathFinder.java#L53) | BFS 距离图与路径选择；逃跑/多目标方法尚需专项研究 |
| S19 | [`mechanics/ShadowCaster.java` L30–165](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java#L30) | 阴影投射主体；圆形裁剪、八象限与距离 2 特例 |
| S20 | [`items/Item.java` L110–141、218–364](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Item.java#L110) | 拾取、收纳、堆叠、拆分和移除；投掷与各子类另研究 |
| S21 | [`items/bags/Bag.java` L180–208](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/bags/Bag.java#L180) | 嵌套归属与满包可堆叠语义 |
| S22 | [`items/ItemStatusHandler.java` L42–150](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/ItemStatusHandler.java#L42) | 类型标签、已知集合与存档恢复 |
| S23 | [`items/Generator.java` L221、620–700、870 以后](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/items/Generator.java#L620) | 类别与牌堆重置、神器唯一性和保存入口；各表逐项待审核 |
| S24 | [`scenes/InterlevelScene.java` L622–747](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/scenes/InterlevelScene.java#L622) | 上下楼、坠落、回返、继续流程；复活另研究 |
| S25 | [`scenes/GameScene.java` L800–901](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/scenes/GameScene.java#L800) | Actor 线程、暂停保存、渲染与逻辑节奏边界 |
| S26 | [`GamesInProgress.java` L38–69](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/GamesInProgress.java#L38) | 存档槽位及 depth / branch 的文件身份 |
| S27 | [`actors/hero/HeroClass.java` L85–92](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/HeroClass.java#L85) 与 `Challenges.java` L30–40 | 六职业/十二子职业入口、九挑战位；不是全部技能研究 |
| S28 | [`sprites/HeroSprite.java` L42–73](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/HeroSprite.java#L42)、`RatSprite.java`、`tiles/DungeonTilemap.java` | 帧与地图单位；表现入口，未做全部图集映射 |

## 后续研究如何补证据

每个结论记录：源码 ID / 文件 / 符号 → 前置条件 → 分支或状态变化 → 对外结果 → 对应验收 ID。发现同名 helper 的实际语义不同，必须拆开规格。源码事实与主动改进不能写在同一段中让执行者自行猜测。
