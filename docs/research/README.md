# 原版研究

只读源项目：`E:/project/GitHub/shattered-pixel-dungeon`。固定版本 **4.0.3 / code 932**，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。

R-001 已通过最小 JVM 宿主执行原版 Random / PathFinder / ShadowCaster。[FAST-004](../work-packages/FAST-004-sewer-generation.md) 在受控房间输入下执行原版生成。具体证据见各专题与验收报告。

| 文档 | 内容 |
| --- | --- |
| [P5-10 桌面组合回归](p5-10-desktop.md) | 十二组双端实测、连续局与分支、首个差异和[逐组复核](p5-sewers-groups.tsv) |
| [P5 一区画面与交互审计](p5-sewers-audit.md) | [逐组索引](p5-sewers-groups.tsv)、隔离补采、Godot 样图、源码定位和未配对项 |
| [Steam 一区战士实录](steam-sewers-01.md) | 首次教学至六层入口，603 组输入与观察、1,403 帧图像、幽灵任务与首领战索引 |
| [战士与下水道行为规格](warrior-sewers.md) | P2-01 开局、天赋、纹章、战斗、轮换、幽灵与粘咕的源码推导样本 |
| [源码地图](source-map.md) | 源码编号、模块入口和固定链接 |
| [生命周期与调度](lifecycle-and-turns.md) | 新局、换层、Hero 输入、Actor 时间和动画等待 |
| [世界与随机](world-and-random.md) | 随机栈、楼层种子、路径、生成和 FOV |
| [随机补充参考](random-activation.md) | Java 数值语义、安全点恢复与 floor / Float 向量 |
| [战斗与物品](combat-items-ai.md) | 命中伤害、AI、背包、识别和 Buff |
| [存档与表现](persistence-and-content.md) | 保存、区域、职业、挑战及资源帧 |
| [首批素材](asset-slice.md) | Warrior / Rat 的帧、时序、锚点和音频 |
| [标题视觉](title-page-visuals.md) | 标题布局、字体、背景和交互依据 |
| [局外截图对照](desktop-menu-screens.md) | 2026-12-14 局外页面的原版截图与差异 |
| [桌面 UI 与交互差异](desktop-ui-gaps.md) | 页面路径、输入结果、截图核对项与业务依赖 |
| [P5 桌面 UI 与输入源码复查](p5-desktop-source-audit.md) | 90e9e54 的六条优先复测路径、背包和目标选择、窗口返回、九组快捷栏边界测量 |
| [参考数据清单](fixture-manifest.md) | JVM 案例、输入、哈希和比较范围 |
| [下水道生成证据与差异清单](sewer-generation-evidence.md) | P1-01 六阶段生成样本、输入/输出哈希、源码符号、未比较字段与首个偏差 |
| [物品与配方清单](item-catalog.md) | P1-02 全量 372 类分区、17 个 Catalog 外类、68 项排除依据、334 条可游玩条目、41 配方、22 非炼金转化、48 修饰器、88 个 C# ID 映射与 P3 归属（另见 [item-catalog.json](../../tools/reference/items/item-catalog.json)） |
| [源码文件清单](source-inventory.json) | 1,302 个 Java 文件的路径、Git blob 和大小 |

## 研究方法

- 沿调用顺序核对状态、时间和随机消费，记录文件、符号及固定提交。
- 分别研究底层算法和领域调用。例如 PathFinder 的结果还要经过英雄行动规则解释。
- 原版的静态全局状态迁移为单局 Model；Java 线程和 Sprite 回调通过 Godot 的异步入口与主线程适配承接。
- 比较相同输入序列时，同时核对算法、随机流、消费顺序、集合次序和数值语义。

近期研究按[开发路线](../roadmap.md)聚焦战士基础天赋、全物品与炼金、一区任务和 Boss 行为。挑战与胜利返程保留为长期专题。
