# 存档、内容范围与表现研究

证据编号见 [源码索引](source-map.md)。

## 原版持久化边界

`Dungeon.saveGame` [S03] 的全局运行数据包括：初始/当前版本、seed / custom seed / daily、挑战、Hero、depth/branch、金币/能量、跨层掉落、快捷槽占位、有限掉落、章节、四类任务状态、特殊/秘密房间状态、统计/笔记、Generator、已生成楼层列表、卷轴/药水/戒指识别、Actor nextID 和本局成就。

`saveLevel` 分别保存具体 Level。`Level.storeInBundle` 保存尺寸、terrain、visited、mapped、transitions、locked、heaps、plants、traps、custom tiles、mobs、blobs、feeling、待生怪列表、respawner 和 targeted cells。不是仅序列化一张 tile 数组。

`saveAll` 先检查英雄存活或处于可复活窗口，再 fixTime、更新探索、写游戏与楼层。`loadGame` 清理 Actor、恢复 nextID，先恢复类型识别等全局状态，再恢复 Hero 和后续 Generator；`loadLevel` 读取逐层文件，之后 switchLevel 重新接线。

`GamesInProgress.depthFile` [S26] 由 depth 和 branch 区分文件。新项目必须保留 `(depth, branch)` 身份，不能把支线覆盖到主线相同 depth 的存档。

S03 列出的保存过程没有保存整个运行时 Random 栈；原版底层生成器在 resetGenerators 时默认无固定种子。新项目要求规则随机状态可恢复，是为可测试重放增加的工程约定，不能反向写成原版已经提供了完整整局重放。

### 迁移前必须区分的承诺

| 承诺 | 当前规划 |
| --- | --- |
| 本项目保存后能一致恢复 | M2 必须实现，并覆盖随机状态和待执行时序 |
| 自动迁移本项目旧 schema | 显式版本与迁移器，按实际版本增量实现 |
| 直接读取原版 Java Bundle | 未纳入当前承诺，需单独决策与格式研究 |
| 任意时刻/动画中间保存 | 不默认承诺；首先在稳定的模拟边界保存 |
| 日志完整还原业务状态 | 不成立；日志和存档是不同产物 |

## 完整内容不能只数类

从 `HeroClass` [S27] 核对六职业：Warrior、Mage、Rogue、Huntress、Duelist、Cleric，各两个子职业。具体天赋、技能、装备、解锁仍需逐项研究。九挑战使用 1–256 的位标志；挑战组合不等于九个孤立开关测试。

| 内容域 | 原版定位入口 | 后续研究 / 实现范围 |
| --- | --- | --- |
| 楼层与支线 | Dungeon.newLevel、levels/*Level | 五区域 / Boss、LastLevel、Mining、Vault、转移及封锁 |
| 房间与环境 | levels/rooms、builders、painters、traps、actors/blobs、plants | 生成配额、条件、传播、发现、踩踏与相互作用 |
| 敌人与盟友 | actors/mobs、npcs | 状态、敌我阵营、仇恨、召唤、掉落、Boss 阶段、任务伙伴 |
| 职业能力 | actors/hero、abilities、spells | 天赋、子职业、护甲技能、专属交互与资源 |
| 装备与消耗 | items 各子目录、Generator | 装备、投掷、药水/卷轴及变种、法杖、戒指、神器、饰物、符石、食物 |
| 炼金与任务 | items/Recipe 及派生、items/quest、NPC quest | 配方、消耗、能量、步骤状态、不可逆结果 |
| 长期进度 | Badges、Rankings、journal/* | 本局/全局成就、图鉴、排名、解锁和失败/胜利/返程 |
| 交互与辅助 | scenes、windows、ui、messages | 设置、背包/选择器、快捷槽、说明、语言、键鼠/触屏/控制器 |
| 外部平台 | android / ios / desktop / services | 发布标识、存储位置、更新/新闻/平台服务按本项目需要重做 |

以上是范围定位，不是逐项已实现或已彻底研究的功能清单。正式内容清单须细化到可验收的玩家行为，并关联具体定义表和例外条件。

## 逻辑与图像尺寸

[S28] 中地图 tile 为 16×16，HeroSprite 的基本帧为 12×15，RatSprite 为 16×15，动画帧率和序列分别定义。不能因地图格为 16 而把所有精灵裁成 16×16，更不能沿用旧 Demo 的 16×32 假设。

Godot 表现层需单独记录 atlas 路径、裁切矩形、原点/脚底锚点、帧序列、速度、是否循环和动作完成事件。人物视觉可超出格子，空间占用仍由业务格子决定；不能用 Sprite 包围盒充当规则碰撞。

原版 `GameScene` [S25] 把 Actor 线程和渲染线程协调，暂停时等待必要处理并保存。迁移保留“处理完成边界、主线程更新、退出安全”的行为，不复制 Java wait/notify 到 Godot 主线程。

## 还没有证据的事项

当前未启动原版运行、截图对照或长局重放；未验证全部内容、原版存档文件格式的兼容性、完整地图逐 seed 相等或移动端导出。本轮任务包以这些差距为输入，不能把规格中写出的目标当作已完成验收。
