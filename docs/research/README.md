# 原版研究索引

## 固定基线与研究范围

- 本地源项目：`E:/project/GitHub/shattered-pixel-dungeon`，只读。
- 固定提交：`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。
- `build.gradle`：`appVersionName = 4.0.3`，`appVersionCode = 932`。
- 该快照作为本轮研究和 R-001 参考数据的基线；是否作为最终全量复刻版本仍列为产品决策，不跟随上游 HEAD 自动更新。
- 静态专题与实际参考执行分开记录：完整游戏尚未构建运行；R-001 已实际运行原版 Random / PathFinder / ShadowCaster 的最小 JVM 宿主并验收。源码阅读和后文的验收设计不能代替生产实现验证。

## 研究材料

| 文档 | 研究内容 |
| --- | --- |
| [源码地图与证据索引](source-map.md) | 模块分布、源码编号、阅读深度与固定链接 |
| [生命周期、行动与调度](lifecycle-and-turns.md) | 新局、换层、Hero 输入、Actor 时间和动画等待 |
| [随机、网格、生成与视野](world-and-random.md) | 随机栈、楼层种子、寻路、地形标志、生成管线、FOV |
| [M1-02A 激活依据](random-activation.md) | Java 数值语义、安全点保存决策及额外楼层 seed / Float 参考，生产内核待实现 |
| [战斗、物品与状态效果](combat-items-ai.md) | 命中伤害顺序、鼠、AI、背包、识别、Buff |
| [存档、内容与表现](persistence-and-content.md) | 存档边界、区域/职业/挑战、帧尺寸、完整范围的研究缺口 |
| [首批素材依据](asset-slice.md) | 已迁入图像尺寸、Warrior/Rat 帧序列、fps、tier、锚点与首批音频 |
| [源码文件清单](source-inventory.json) | `core` / `SPD-classes` 中 1,302 个 Java 文件的路径、Git blob 和大小 |

清单中 `core` 为 1,223 个 Java 文件，`SPD-classes` 为 79 个。这里只是文件覆盖，不是功能数量，也不表示逐个完成语义研究。后续内容任务必须继续钻取具体派生类。

## 阅读原则

1. 以执行分支、数据修改和调用顺序为依据，注释只作辅助。例如 Actor 优先级的实际常量和比较逻辑优先于笼统的“每轮怪物行动”。
2. 把通用算法和领域调用分开：`PathFinder` 不等于玩家完整寻路规则；`ShadowCaster` 不等于全部视觉效果；`Char.attack` 不等于所有伤害入口。
3. 静态 `Dungeon` / `Actor` 全局对象是原版实现手段；迁移时保留语义和状态，使用单局 Model 隔离。
4. 原版使用 Java 线程、Sprite 回调和 libGDX / Noosa；Godot 迁移不逐字复制这些运行时手段。
5. 相同算法、相同随机源、相同随机消费、相同集合次序和数值语义共同决定结果；不能由“使用同一个 seed”推出整局一致。

## 尚需继续的研究

Boss 分阶段、职业天赋与特殊技能、每种物品/附魔/雕纹、炼金配方、任务、挑战组合、复活与返程、成就排名和全部 UI 交互，当前仅完成入口定位或范围扫描。对应任务开工前，Codex 继续补充原版行为规格与验收表。
