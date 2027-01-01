# 来源与固定基线

首次记录于 2026-12-09。

| 来源 | 固定快照 | 本轮使用范围 |
| --- | --- | --- |
| [Bladesmith-2048](https://github.com/Yumei1010/Bladesmith-2048) | `5edb5889410c8dfbe64b5d2997e8cb39cfea86c7`，本地 `feat/ui-infrastructure` | 已确认架构方向、启动接线和命令分发的参考；复用两份日志提供者源码及 Ark Pixel 字体 |
| [Bladesmith-2048 架构文档](https://github.com/Yumei1010/Bladesmith-2048/tree/745a54c12052e351619f8cf1af0e3c3af33c9179/docs/framework) | `745a54c12052e351619f8cf1af0e3c3af33c9179`，2026-12-15 引入 | [框架目录与 28 篇专题](framework/README.md)，修改状态、模块装配、并发、恢复、设置、存档、随机、视图与维护约定。[Apache 2.0](../THIRD_PARTY_NOTICES.md#apache-license-20) |
| 旧 My-Shattered-Pixel-Dungeon | `ed8ac492004ef830c32e27d0d408a43c45a8db34` | 仅作归档；未将旧游戏算法、未完成功能或旧知识库复制为新实现 |
| [Shattered Pixel Dungeon](https://github.com/00-Evan/shattered-pixel-dungeon) | 本地研究副本 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，版本 4.0.3 / code 932 | 原版研究、素材和 JVM 参考数据来源；已移植模块的路径与符号见下文 |
| [Shattered Pixel Dungeon 桌面发行版](https://github.com/00-Evan/shattered-pixel-dungeon/releases/tag/v4.0.4) | `ShatteredPD-v4.0.4-Java.jar`，版本 4.0.4 / code 937 | [个人云端桌面对照](execution/submissions/cloud-environment.md#原版桌面对照)，只用于运行时查看。游戏、参考数据和素材基线仍按上一行。 |

[安装器](../tools/cloud/reference.py)固定发行包中两个非音频区间的 SHA-256，仅在私有工具目录生成无音频的 `ShatteredPD-4.0.4-visual.jar`。其 SHA-256 为 `76932ae81dfd9b3382425675948d1358f72a1b3e82d193143720d06cd566d9bc`，对应本地生成的运行包。作品署名 Evan Debenham 和 Oleg Dolya（Watabou），详见[上游 4.0.4 源码与许可](https://github.com/00-Evan/shattered-pixel-dungeon/tree/v4.0.4)。Git 仅记录工具和来源。

Bladesmith 工作区存在尚未提交的 UI / 样式修改。本轮读取其文档与基础设施，复用文件取自上述提交已跟踪且无本地修改的文件，没有改动来源仓库，也没有复制其棋盘业务或未提交样式。

## 基础设施

`scripts/framework/logging/CompositeLoggerFactory.cs` 和 `SessionFileLoggerFactoryProvider.cs` 改编自 Bladesmith 同路径文件，仅更换命名空间；保留其 [Apache License 2.0](../THIRD_PARTY_NOTICES.md#apache-license-20)。其余启动、命令、页面和测试代码为本轮按当前范围重新编写；命令最终异常观察的设计参考 Bladesmith `scripts/framework/command/CommandDispatchExtensions.cs`。

NuGet 的 Godot.NET.Sdk、GFramework 及测试依赖版本见 `.csproj`；它们各自的上游许可仍适用，不因本仓库许可证改变。

## 通用组件

本次迁移取自 [Bladesmith-2048 的 745a54c12052e351619f8cf1af0e3c3af33c9179](https://github.com/Yumei1010/Bladesmith-2048/tree/745a54c12052e351619f8cf1af0e3c3af33c9179)，沿用 [Apache 2.0](../THIRD_PARTY_NOTICES.md#apache-license-20)。源文件按 Git blob 核对后改编。

- 保留 `scripts/component/` 下的 `hierarchical_state_machine`、`behavior_tree`、`action_queue`、`tween_tree` 和 `scripts/enums/behavior_tree/` 路径。替换命名空间、日志和旧框架特性，明确行为树运行器的创建时机，注册可供 Godot 4.8 编辑器添加的节点。
- `scripts/framework/events/`、`scripts/constants/ChannelConstants.cs`、`scripts/framework/godot/MainThread.cs` 适配 GFramework 3.8.0 的独立服务、节点退订、主线程投递和任务取消。
- 相关测试由上游 `tests/Bladesmith2048.Tests/`（含 `research/components/`）和 `tests/Bladesmith2048.GodotTests/` 迁入 `tests/managed/components/` 和 `tests/godot/components/`。仅保留对应组件用例，排除输入重绑定，新增本项目测试宿主及接线验证。见[运行方法](components.md)。

## 字体

Ark Pixel Font，由 TakWolf 制作，12px 比例宽度简体中文子集，版本 2026.11.10；从 Bladesmith `assets/fonts/` 原样复制字体及许可。

- 文件：`assets/fonts/ark-pixel-12px-proportional-zh_hans.ttf`
- SHA256：`0db0854c854ac586bc20cfc64b53e7f1bd7dabc15ab7156d1f78c7398b86c1bc`
- [来源](https://github.com/TakWolf/ark-pixel-font)、[SIL Open Font License 1.1](../assets/fonts/LICENSE.txt)

## 后续原版移植

原版 Java 源文件保留 Pixel Dungeon / Shattered Pixel Dungeon 的版权与 GPL-3.0-or-later 声明。后续移植时记录原文件路径、固定提交和修改说明；引入美术、声音、文本时保留相应来源与许可，不把第三方字体或原版资源称为自有资源。

## R-001 原版执行参考（2026-12-09）

Random、PathFinder、BArray、ShadowCaster 从上述固定提交的 Git blob 原字节导出到忽略的构建目录，保留版权与 GPL 声明；未修改源仓库、算法或私有访问级别。两个项目自有 stub 仅记录 `Game.reportException` / `ShatteredPixelDungeon.reportException`，以脱离 Android/libGDX 宿主编译。

58 个 JVM 案例的源码路径、blob、完整输入程序、raw 和比较限制见 [fixture 清单](research/fixture-manifest.md)。[生成工具](../tools/reference/README.md)与 [独立验收器](../tools/verify/shattered/README.md)采用分别维护的执行入口，均实际调用原版；不含兼容随机、路径或视野算法的 C# 生产实现。编译产物、时间和机器路径仅在 artifacts，不进入稳定 fixture。

## M1-02A 激活参考（2026-12-09）

M1-02A 的[补充数值参考](research/random-activation.md)位于 `tests/fixtures/reference/random_activation_v1/`。40 组公开 Random JVM 调用组合、3 组仿射数学推导和 4 个 Float 场景标为 source-derived；它们验证的是公开调用与推导组合，未编译完整 Dungeon。源码版本、blob 和推导方法见研究页。

## M1-02A 纯随机内核移植登记（2026-12-09，Submitted / 待验收）

M1-02A 在 `scripts/world/random/` 新增无 Godot/GFramework 依赖的纯 C# 兼容随机内核（算法 ID：`spd-java48-mx3-v1`），保留 Pixel Dungeon / Shattered Pixel Dungeon 版权与 GPL-3.0-or-later 许可头，以及原版引用的 MX3（Jon Maiga，CC0）署名：

- `scripts/world/random/Java48RandomCore.cs`、`scripts/world/random/JavaRandomStream.cs`：按固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 `SPD-classes/src/main/java/com/watabou/utils/Random.java`（blob `38c1fe541f00b77376cf5492a84972a80b11338a`）与公开 `java.util.Random` 48 位 LCG / 拒绝采样规范实现显式 seeded 兼容流、MX3 种子混合及 10 个采样重载；未复制 JDK 源码类、未调用私有反射、未使用 `System.Random` 替代兼容流。
- `scripts/world/random/FloorSeedRules.cs`：按固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java`（blob `1c025059ec848fbd0ea2e6da344c870b7045afca`，`seedForDepth`）与上述 `Random.java` 语义，使用内部 48 位仿射跳转（`O(log k)`）在独立临时流上推导楼层种子；项目明确限定有效域为 `depth` 1..30、`branch >= 0` 且 `depth + 30 * branch <= int.MaxValue`。
- `scripts/world/random/{IRandomStream,RandomStreamState,RandomStackState,RuleRandomContext,RandomStateCodec}.cs`：本项目自有契约接口、显式 LIFO 作用域、不可变快照与深度 1 安全点 JSON 编解码实现；不引入静态全局规则源，不含 M1-02B 的 Model/CQRS 接线或音画随机接入。当前仅代表 M1-02A 交付提交，尚未经 Codex 验收，不视为 M1-02 父包完成。

## M1 加速分支移植登记（2026-12-09，`gemini-neon/m1-core-accelerated`，用户直接授权加速 / 待总验收）

以下模块按用户授权在独立分支 `gemini-neon/m1-core-accelerated` 上继续移植自固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，保留 Pixel Dungeon / Shattered Pixel Dungeon 版权与 GPL-3.0-or-later 许可声明：

- **M1-03 网格/地形/寻路**：`scripts/world/grid/{TerrainType,TerrainFlags,TerrainRules}.cs` 移植自 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/levels/Terrain.java`；`scripts/world/pathfinding/GridPathfinder.cs` 移植自 `SPD-classes/src/main/java/com/watabou/utils/PathFinder.java`（去除全局静态工作区并修复全可通队列重复入队溢出）；已对照 R-001 PATH 组全部 22 例验证。
- **M1-05 阴影投射 FOV**：`scripts/world/visibility/ShadowCaster.cs` 移植自 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java`（保留 Java `Math.round` 半数向正无穷表、距离 2 补角与最大半径 20 裁剪，去除全局静态尺寸与吞异常清空）；已对照 R-001 FOV 组全部 14 张 41x41 完整位图与 `rounding[1..20]` 表逐格验证。
- **M1-04 Actor 时间线**：`scripts/simulation/{ActorPriorities,ActorTimeRules}.cs` 移植自 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/Actor.java`（优先级常量、`spendConstant`/`postpone` 的 `abs(time % 1f) < 0.001f` 整点修正、`fixTime` 整数平移）；`TimelineRules`、`ActorModel`、`SimulationScheduler` 为本项目无 Godot 依赖的确定性调度实现。
- **M1-02B 单局随机接入**：`scripts/model/random/{RandomModel,CosmeticRandomProvider}.cs` 与 `RunModule` / `RunSessionSystem` 集成，保留单局唯一归属、安全点恢复与统一写入故障检测。
- **桌面端 UI 对齐**：`scripts/ui/spd/*` 与 `scenes/ui/spd/*` 对照固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 `TitleScene.java`、`TitleBackground.java`、`HeroSelectScene.java`、`GameScene.java`、`StatusPane.java`、`MenuPane.java`、`Toolbar.java`、`Chrome.java`、`Icons.java`、`BannerSprites.java`、`ItemSpriteSheet.java` 与 `messages/actors/actors_zh.properties` 实现桌面端标题页、英雄选择页、设置模态窗与局内实时 HUD，直接引用 `assets/shattered/` 只读原版素材与 Ark Pixel 字体。
- **A-003 下水道双层地形映射**：`scripts/world/tiles/DungeonTileSheetRules.cs` 移植自 `0fbf411d` 的 `DungeonTileSheet.java`、`DungeonTerrainTilemap.java` 与 `DungeonWallsTilemap.java`（无 Godot 依赖），将 `TerrainType` 与确定性 `variance` 映射为 `tiles_sewers.png` 下层地形与上层墙顶/垂檐坐标。
- **M1-06 下水道确定性楼层生成**：`scripts/world/generation/{DungeonRoom,DungeonRoomKind,SewerFloorGenerator,SewerSpawnSpecs}.cs` 参考 `0fbf411d` 的 `SewerLevel.java`、`RegularLevel.java` 与 `SewerPainter.java` 语义，使用 `FloorSeedRules` + `RuleRandomContext` 作用域生成 1–5 层下水道房间环路、门/暗门、积水、高草、楼梯、怪物与地面道具，并用 `GridPathfinder` 保证连通（当前为本项目加速分支确定性最小子集，未声称与原版逐格同图）。
- **M2 首个可玩闭环**：`scripts/simulation/combat/CombatRules.cs` 移植自 `0fbf411d` 的 `Char.java` / `Hero.java` 命中/突袭/护甲减伤/升级经验曲线；`scripts/model/dungeon/*`、`scripts/cqrs/dungeon/*`、`scripts/system/dungeon/DungeonGameplaySystem.cs` 与 `scripts/ui/spd/{SpdDungeonCanvas,DungeonPage}.cs` 组合 `RunSessionSystem`、`SimulationScheduler`、`ShadowCaster`、`GridPathfinder` 与 `RandomModel`，提供鼠/蛇/豺狼 AI、近战/突袭、拾取/消耗品、上下楼往返与阵亡结算；保留原版版权及 GPL-3.0-or-later 许可声明。
- **M2-05 稳定边界存档持久化**：`scripts/persistence/*`、`scripts/cqrs/persistence/*` 与 `scripts/system/persistence/RunPersistenceSystem.cs` 为本项目无 Godot 依赖的原子写盘（`.tmp` + `.bak`）、跨局与支线 `(Depth, Branch)` 分离校验与版本边界实现；不修改原版源码。
- **M3-01 物品、20 格背包、装备力量曲线与核心消耗品**：`scripts/world/items/{ItemDefinitionId,ItemCatalog,EquipmentRules,ItemInstance,HeroBelongingsState}.cs` 移植自 `0fbf411d` 的 `ItemSpriteSheet.java`、`Weapon.java`、`MeleeWeapon.java`（13 把 T1–T3 武器）、`Armor.java`（T1–T5 护甲）、`Belongings.java`、`PotionOfStrength.java`、`ScrollOfUpgrade.java`、`ScrollOfIdentify.java` 及 `Hero.java` 的 `STRReq` 降阶公式（`+1/+3/+6/+10`）与超重惩罚规则，保留 Pixel Dungeon / Shattered Pixel Dungeon 版权与 GPL-3.0-or-later 许可声明；存档升级至 Schema v2（`spd-v4.0.3-m3-v1`）并新增桌面端 20 格背包、装备栏与卷轴目标选择窗口。
- **M3-02 饥饿度、时间线 Buff、Ballistica 弹道与投掷武器**：`scripts/world/mechanics/Ballistica.cs` 移植自 `0fbf411d` 的 `mechanics/Ballistica.java`；`scripts/simulation/buffs/{BuffTypes,BuffRules}.cs` 移植自 `Hunger.java`、`Regeneration.java`、`Bleeding.java`、`Burning.java`、`Poison.java`、`Healing.java`、`Ooze.java` 与 `PotionOfHealing.java`；投掷武器（投掷石/飞刀/投掷铁刺/鱼叉/投掷棒/飞镖）数值、耐久、`PinCushion` 黏附与 `items.png`/`large_buffs.png` 坐标移植自 `MissileWeapon.java`、`HeroClass.java`、`ItemSpriteSheet.java` 与 `BuffIndicator.java`；保留原版版权与 GPL-3.0-or-later 许可声明，存档升级至 Schema v3（`spd-v4.0.3-m3-v2`）。
- **M3-03 下水道陷阱、完整下水道生态与第 5 层 Boss 粘咕（Goo）闭环**：`scripts/world/traps/TrapTypes.cs` 与 `scripts/system/dungeon/DungeonGameplaySystem.TrapsAndBoss.cs` 移植自 `0fbf411d` 的 `levels/traps/{Trap,WornDartTrap,PoisonDartTrap,OozeTrap,BurningTrap,AlarmTrap}.java` 与 `tiles/TerrainFeaturesTilemap.java`；巨蟹/苍蝇群/粘咕数值、分裂、踩水回血、2 阶段蓄力双向弹道与封层解锁机制移植自 `actors/mobs/{Crab,Swarm,Goo}.java`、`sprites/{CrabSprite,SwarmSprite,GooSprite}.java` 与 `levels/SewerBossLevel.java`；保留原版版权与 GPL-3.0-or-later 许可声明，存档升级至 Schema v4（`spd-v4.0.3-m3-v3`），直接引用 `assets/shattered/` 的 `terrain_features.png`、`crab.png`、`swarm.png`、`goo.png`、`sewers_boss.ogg` 及对应音效。
- **M3-04 法杖、12 种戒指、药水/卷轴完整识别表与 7 格动态快捷槽绑定**：`scripts/world/items/{RunIdentificationTable,WandAndRingRules,HeroQuickSlotsState}.cs` 与 `scripts/system/dungeon/{DungeonGameplaySystem.Wands,DungeonGameplaySystem.PotionsScrollsQuickSlots}.cs` 移植自 `0fbf411d` 的 `items/ItemStatusHandler.java`、`items/wands/{Wand,DamageWand,WandOfMagicMissile,WandOfFireblast,WandOfFrost,WandOfLightning,WandOfDisintegration,WandOfBlastWave,WandOfPrismaticLight,CursedWand}.java`、`items/rings/{Ring,RingOfAccuracy,RingOfArcana,RingOfElements,RingOfEnergy,RingOfEvasion,RingOfForce,RingOfFuror,RingOfHaste,RingOfMight,RingOfSharpshooting,RingOfTenacity,RingOfWealth}.java`、`items/potions/*.java`、`items/scrolls/*.java`、`QuickSlot.java`、`HeroClass.java` 与 `BuffIndicator.java`；所有 12 药水/12 卷轴/12 戒指单局独立随机洗牌、7 法杖弹道与充能、双戒指槽与 7 格自定义快捷槽及占位回填均保持 Godot-free 规则实现，保留原版版权与 GPL-3.0-or-later 许可声明，存档升级至 Schema v5（`spd-v4.0.3-m3-v4`），桌面端 UI（`SpdUiAtlas`、`SpdDungeonCanvas`、`DungeonPage`、`DungeonPage.Modals`）直接引用原版 `items.png`、`large_buffs.png` 及法杖/药水/传送音效。

## 标题页背景欣赏交互（2026-12-11）

按用户提供的原版标题截图和交互描述，核对固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/scenes/TitleScene.java`（blob `7c4cb12535633fc383e0aef1b0a04e245c85d27e`）：`btnFade`、`fadeResetter`、`updateFade`。本项目 `TitlePage` 采用底部居中的无框向下三角、0.5 秒前景淡入淡出和松开指针恢复；过渡 / 隐藏时在 Godot GUI 分发前消费输入，恢复手势不会触发菜单。状态与 Tween 仅归页面本地，背景和音乐继续运行，不读写业务 Model。源码保留原版版权及 GPL-3.0-or-later 声明，未新增或修改原始素材。

## 标题页视觉对齐（2026-12-11）

用户进一步授权 Codex 按原版截图调整标题页。`TitlePage.Layout.cs`、`SpdTitleBackground.cs` 对照固定提交的 TitleScene / TitleBackground / Fireball / StyledButton / BannerSprites，保留原版版权与 GPL-3.0-or-later 声明。具体 blob、逻辑尺寸、用户截图与源码的差异见 [标题专题](research/title-page-visuals.md)。原图未修改，火焰直接引用 `effects/fireball-tall.png`。

原版桌面归档字体 `platform/desktop/src/main/assets/fonts/droid_sans.ttf` 以原始字节复制到 `assets/fonts/droid_sans_fallback.ttf` 供 Godot 运行时导入，SHA-256 `3e64935d660275de6e20d607d3b73f1b104c4f00145791d09791973bd0c444ab`。内嵌 Google / Ascender / Steve Matteson 署名与 Apache-2.0 许可保留，另附 [运行字体说明](../assets/fonts/DROID_SANS_NOTICE.md)；该文件未冒充自有字体。

## 英语与简繁中文文案派生（2026-12-11）

`lang` 分支从 `dev` / `ddca678` 建立。来源为固定原版提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` / 4.0.3；将 `assets/shattered/messages/` 中 9 个模块的英文原文、`_zh` 简体和 `_zh-hant` 繁体，共 27 个 properties 文件，派生到 `resource/localization/{eng,zhs,zht}/<module>.json`。

转换保留原版完整 key、解码后的字符串、Java 格式参数和文本标记。项目自有工具 `tools/localization/convert_messages.py` 核对输入文件的 SHA256 / Git blob，并生成[逐文件来源与派生清单](../resource/catalog/shattered_localization.json)。原始素材字节保持不变；版权、GPL-3.0-or-later 许可及译者来源见 [NOTICE](../resource/localization/NOTICE.md)。

存储结构参考 Bladesmith-2048 `b15b454054d3851e3cb525d77ed94af839dd2d99` 的 `resource/localization/{eng,zhs}/common.json`，沿用分语言目录、分模块扁平 JSON 结构，并补充 `zht` 目录。路径与语言码设计依据为该提交的 `scripts/framework/localization/{LocalizationPathResolver,BladesmithLocalizationMap}.cs` 和 `SystemModule.cs`。

## 原版素材预迁移（2026-12-08）

按用户本轮要求，将固定提交的素材完整预迁入 [assets/shattered](../assets/shattered/README.md)：

- `core/src/main/assets/` 的 469 个运行素材，保留子目录、名称和格式。
- 桌面、Android、iOS、商店的 120 个配套文件放入 `platform/<原路径>`，以 `.gdignore` 保留为参考。
- 589 个素材/配套文件共 80,135,724 字节；另复制上游 LICENSE.txt。
- 直接从 Git blob 读取原始字节，保留源路径、Git blob、大小和 SHA256；没有使用可能改变换行的工作区文件作为基准。
- 原版 pixel_font.ttf 与桌面 Droid Sans Fallback 的内嵌署名及 Apache-2.0 许可信息另列在 [NOTICE](../assets/shattered/NOTICE.md) 中。

[校验工具](../tools/assets/verify_shattered_assets.ps1) 支持离线文件校验和与固定来源提交比对。原版 properties / libGDX atlas 与平台描述保持原格式，后续任务负责转换、图集定义、资源 ID 和实际接线；本轮导入不等于相关玩法已经完成。

八月旧版资源仍保留于归档和外部备份；新素材库使用本轮固定提交，不与旧资源混合。

## 生物序列帧扩充（2026-12-11）

`sprite` 分支从 `dev` / `5e9e22a45183a3dac2e9015de6a65dc6b0706980` 建立。生物帧依据固定原版 4.0.3 / `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 的 `sprites/*Sprite.java`、`Assets.java`、`actors/hero/{HeroClass,Hero}.java` 和 `TextureFilm.java` 派生。灵鹰与忍者替身的定义分别来自 `SpiritHawk.java` 的 HawkSprite 和 `SmokeBomb.java` 的 NinjaLogSprite。

[生物帧清单](../resource/catalog/shattered_actors.json)记录 219 套资源、73 张原图及源码 blob/hash；[动画说明](../resource/animation/README.md)记录帧索引、尺寸、时序和特殊状态。AtlasTexture 直接引用已迁入的原图。派生定义遵循 GPL-3.0-or-later，保留 Oleg Dolya / Evan Debenham 版权；原图、LICENSE 和 NOTICE 字节保持不变。

## 其余美术素材整理（2026-12-11）

[美术清单](../resource/catalog/shattered_art.json)覆盖固定原版全部 152 张运行时原图（141 PNG、11 JPEG），记录 hash、尺寸、来源符号、消费者和处理状态，并保存 175 个 Java 文件及 textfield.atlas 的来源信息。

[物品参考清单](../resource/catalog/shattered_item_art.json)由原始 ItemSpriteSheet.java / Assets.java 在最小 JVM 宿主执行静态初始化得到，包含 360 个物品符号、60 个附属图标。捕获宿主按 TextureFilm 的网格与 add 行为记录最终矩形。

派生资源包含 1648 个 AtlasTexture、22 个 StyleBoxTexture、23 个 TileSet 和两套 Fireball SpriteFrames。来源包括物品/图标表、Chrome/HUD、SurfaceScene/TitleBackground、地形图集、Effects/Speck、BitmapText.Font 和 textfield.atlas；逐项路径、blob/hash 见清单，[使用规范](../resource/art/README.md)说明其坐标与语义。水纹、光标、整图背景和 JPG 保留源路径；locked_badge/pet 在固定 core/SPD Java 中未找到消费者，按整图保存。派生定义保留原版版权并遵循 GPL-3.0-or-later。

## 独立特效与动态材质（2026-12-11）

`scripts/presentation/effects/`、`resource/shaders/`、`resource/effects/` 和 `resource/materials/` 对照固定原版的粒子 reset/update、PixelParticle、Visual、NoosaScript、Blending、SkinnedBlock、GameScene、CharSprite、图像效果与 AlphaTweener 派生。[效果清单](../resource/catalog/shattered_effects.json)记录全部源路径、blob/hash，代码和资源保留 Oleg Dolya / Evan Debenham 版权及 GPL-3.0-or-later 声明。

38 套效果和 12 套材质复用原图、裁片和像素粒子几何。运动采用原版积分顺序与 60Hz 固定步，实例随机源保留原版取值范围。有限发射时长、种子、部分面积/数量和端点由预览编排设置，具体参数见[表现资源说明](../resource/effects/README.md)。

JVM 工具从固定 Git blob 编译 9 个原版粒子类、PixelParticle 和 ColorMath，保留版权头并写入忽略的 artifacts。最小宿主提供 Visual 运动、无纹理节点、Emitter.Factory 类型及固定中点 Random，执行 14 种 reset 组合，得到 [42 个数值样本](../tests/fixtures/presentation/effect_reference.json)。宿主验证粒子数值，Godot 图形测试验证实际材质像素。

独立预览、数值/生命周期冒烟和 GL Compatibility 材质像素检查通过，覆盖颜色乘加、半透明加色、闪白、隐身和水纹位移。当前交付范围为素材与独立表现资源；游戏接入随业务场景验证。

## 2026-12-14 局外菜单与职业预览

原版 Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Copyright (C) 2012–2015 Oleg Dolya，Copyright (C) 2014–2026 Evan Debenham，GPL-3.0-or-later。沿用已有资源、文案和许可。截图用于核对布局，未打包进游戏。

- `scripts/ui/spd/HeroPreview.cs` 对照 actors/hero/Talent.java、windows/WndHeroInfo.java 的职业与天赋顺序，HeroSelectPage 对照 scenes/HeroSelectScene.java。
- MenuLayer、MenuWidgets、SettingsMenu（含 scenes/ui/panel/settings 和 scenes/ui/component/settings） 对照 PixelScene、WndSettings、WndTabbed。简繁中文审校和翻译名单来自 messages/Languages.java 的 CHI_SMPL 和 CHI_TRAD。
- MenuLibrary 对照 scenes/JournalScene.java、windows/WndJournal.java、items/scrolls/Scroll.java 及 scenes/RankingsScene.java。收集进度与排行尚未接入，见[局外对照](research/desktop-menu-screens.md)。
- TitlePage.Saves.cs 和存档场景对照 scenes/StartScene.java、windows/WndGameInProgress.java 及用户提供的三张入口截图，六槽上限和排序对照 GamesInProgress.java、SPDSettings.java。存档列表使用 Icons.STAIRS，种子保留十进制值。
- HeroPreview 的护甲技能基础消耗和天赋顺序来自 actors/hero/abilities/ArmorAbility.java 与六职业的 18 个技能类。升级槽复用 resource/art/talent_button 的 2、3、4 点底图。
- 局内第一批界面对照固定版本 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 scenes/InterlevelScene.java、ui/InventoryPane.java、ui/Toolbar.java 和 windows/WndHero.java。复用仓库内 splashes/sewers.jpg、interfaces 图集、resource/art 和 journal.document.intros.sewers.body。原作版权归 Oleg Dolya 和 Evan Debenham，沿用 GPL-3.0-or-later。
- 背包物品交互对照上述 4.0.3 版本的 ui/InventoryPane.java、ui/RightClickMenu.java、windows/WndUseItem.java 和用户提供的七张物品截图。名称、说明与数值模板复用 resource/localization/zhs/items.json，图标和窗口使用项目已有资源。

## FAST-004 生成研究与房间规则（2026-12-15）

[基础绘制](../scripts/world/generation/SewerPainter.cs)和[连接房](../scripts/world/generation/SewerPainter.Connectors.cs) 对照 v4.0.3 固定提交的 RegularPainter、SewerLevel.painter、EmptyRoom、EntranceRoom、ExitRoom、TunnelRoom、RingTunnelRoom、BridgeRoom、RingBridgeRoom、WalkwayRoom 和 PerimeterRoom。base-paint.txt 由 SewerProbe 在 basePaint 模式下运行 JVM 生成。未启用环境层，保留门结算和环境子流的首次采样。

[一区楼层计划](../scripts/world/generation/SewerFloorPlan.cs) 对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 Dungeon.init、LimitedDrops、Level.create、RegularLevel.build 及 ItemStatusHandler。原作版权 Oleg Dolya（2012–2015）、Evan Debenham（2014–2026），GPL-3.0-or-later。[创建样本](../tests/managed/generation/creation.txt) 由 [CreationProbe](../tests/managed/generation/CreationProbe.java) 调用固定版本 JVM 导出，在普通层选房后、第五层建图前截断。

[下水道房间工厂](../scripts/world/generation/SewerRoomFactory.cs) 对照同一版本的 RegularLevel.initRooms、SewerLevel.standardRooms、StandardRoom、EntranceRoom、ExitRoom 与下水道各具体房型的 sizeCatProbs、minWidth、minHeight。圆池尺寸与管道门位分别依据 CircleBasinRoom.resize 和 SewerPipeRoom.canConnect。regional-layouts.txt 由 SewerProbe 调用原版房型工厂与 Builder 生成，不含特殊房间和秘密房间。

[布局生成](../scripts/world/generation/SewerLayoutBuilder.cs)与[房间放置](../scripts/world/generation/RoomPlacement.cs) 对照同一固定版本的 RegularLevel.builder/build、levels/builders 下的 Builder、RegularBuilder、LoopBuilder 和 FigureEightBuilder。单环和双环共用路径规划、碰撞裁剪、分支与连边实现。布局样本由 SewerProbe 的 layoutOnly 模式在进入 Painter 时导出，使用原版随机流记录下一次 Long。

[房间规则](../scripts/world/generation/SewerRoomSpec.cs)、[几何](../scripts/world/generation/DungeonRoom.cs)和[布局图](../scripts/world/generation/RoomLayout.cs) 对照下述版本的 levels/rooms/Room.java、standard/StandardRoom.java、connection/ConnectionRoom.java、SewerLevel.standardRooms 和 painters/RegularPainter.paint。项目以不可变矩形和房间 ID 表示位置与连接，单次尝试拥有图状态。

[研究探针与样本](../tools/reference/generation/) 使用上表 v4.0.3 固定提交的 core、SPD-classes、services Java 源码，临时编译执行 RegularLevel.build、SewerLevel、原版 Builder 和 Painter。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。依赖版本及 SHA-256 见 replay.py，仓库不分发依赖 JAR。[样本范围与重放方式](work-packages/FAST-004-sewer-generation.md)。

## FAST-004C 区域房间与环境绘制（2026-12-15）

依据 Shattered Pixel Dungeon v4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 `levels/SewerLevel.java`、`levels/painters/{RegularPainter,SewerPainter}.java`、`levels/rooms/standard/` 和 Patch 斑块算法，在 [world/generation](../scripts/world/generation/) 中改写为 C# 的 SewerPainter 分部类和 TerrainPatch。物品与生物的生成位置以 RoomContent 传递。原项目版权归 Oleg Dolya（Pixel Dungeon，2012–2015）和 Evan Debenham（Shattered Pixel Dungeon，2014–2026），沿用 GPL-3.0-or-later。

P1-05 沿用上述版本、版权和许可。新增依据为 `Level.cleanWalls`、`SewerLevel.buildFlagMaps`、`CrystalVaultRoom.paint`、`Generator`、`Gold.random`、`Wand/Ring/Artifact.random` 与 `Piranha.random`。[绘制探针](../tests/managed/generation/verify_paint.py)在临时归档中插入观测点，使用原有 RegionalPaintChecks 的输入生成[阶段与内容检查点](../tests/managed/generation/paint-checks.txt)。

P1-06 沿用上述版本、版权和许可。[受控放置](../scripts/world/generation/SewerFloorGenerator.Placement.cs)与[幽灵状态](../scripts/world/generation/GhostPlacement.cs)依据 RegularLevel.createMobs、randomRespawnCell、StandardRoom.mobSpawnWeight、MobSpawner.getMobRotation、ChampionEnemy.rollForChampion 及 Ghost.spawn、interact、process、complete。受控奖励由调用方提供，见[放置样本](research/warrior-sewers.md)。

## 下水道特殊房、秘密房与迷宫（2026-12-15）

[房池](../scripts/world/generation/RunSpecialRoomDeckState.cs)、[迷宫](../scripts/world/generation/MazeGenerator.cs)、[房型规格](../scripts/world/generation/SewerRoomSpec.cs)和[绘制规则](../scripts/world/generation/SewerPainter.SideRooms.cs)参考 Shattered Pixel Dungeon v4.0.3 的 `Dungeon.java`、`levels/RegularLevel.java`、`levels/features/Maze.java`、`levels/rooms/special/` 与 `levels/rooms/secret/`。固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。运行时房池重放与简化交互差异见 [FAST-004](work-packages/FAST-004-sewer-generation.md)。

[SideRoomChecks](../tools/reference/generation/SideRoomChecks.java) 与 [side-rooms.txt](../tools/reference/generation/side-rooms.txt) 使用上述固定版本，原版 Java 从 Git 对象导出至临时目录后编译。[门向几何](../scripts/world/generation/SewerPainter.SideGeometry.cs) 依据 `levels/painters/Painter.java` 与房间类的方向、椭圆、台座及迷宫规则改写。对照字段与例外见 [FAST-004 第二轮记录](work-packages/FAST-004-sewer-generation.md)。

## P1-07 第五层运行时对照

沿用 GPL-3.0-or-later 固定来源 Shattered Pixel Dungeon 4.0.3（0fbf411d7e785c4cd99e2459d5361e2c534d65f6）。SewerFloorGenerator 的遗物种子抽取与独立瓦片变体流分别依据 levels/SewerBossLevel.java 的 createItems、scenes/GameScene.java 与 tiles/DungeonTileSheet.java 的 setupVariance。根种子 0 的金币和地图摘要取自原版 JVM，[复现及范围](execution/submissions/P1-07.md)。未新增素材。

## P2-02 行动与结算（2026-12-16）

对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 `actors/Char.java`、`hero/Hero.java`、`mobs/Mob.java`、`mobs/Rat.java`、`buffs/Buff.java` 和 `buffs/Bless.java`。命中与防御掷骰、等级上限、持续状态与攻击完成规则见 [CombatRules](../scripts/simulation/combat/CombatRules.cs)、[BuffRules](../scripts/simulation/buffs/BuffRules.cs) 和 [地牢系统](../scripts/system/dungeon/DungeonGameplaySystem.cs)。沿用原版版权声明与 GPL-3.0-or-later。按 RunId 和 ActionId 关联表现属于项目实现。无新增素材。

## P2-03 战士基础职业（2026-12-16）

依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 HeroClass、Hero、Talent、Char、ShieldBuff、Barrier、HoldFast、BrokenSeal、Armor、Weapon、Item 和 Mob，见[战士样本](research/warrior-sewers.md)、[天赋与护盾](../scripts/model/dungeon/WarriorRules.cs)、[纹章](../scripts/world/items/SealLink.cs)。ItemSpriteSheet 的 SEAL、POUCH 使用现有图集。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未新增素材。

## P2-04 环境与跨层交互（2026-12-17）

[环境结算](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)与[换层](../scripts/system/dungeon/DungeonGameplaySystem.cs)对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 `levels/features/Chasm.java`、`levels/RegularLevel.java`、`actors/buffs/Cripple.java`、`scenes/InterlevelScene.java` 和 `scenes/GameScene.java`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未新增素材。

## P3-01 物品与容器

[背包与专用袋](../scripts/world/items/HeroBelongingsState.cs)、[堆叠](../scripts/world/items/ItemInstance.cs)及枪套加成对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 Belongings.Backpack、Item、items/bags、MissileWeapon、Wand 和 QuickSlot。ItemSpriteSheet 的 HOLDER、BANDOLIER、HOLSTER 复用现有图集。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

## P3-02 常规装备与投掷物基础规则

[定义](../scripts/world/items/ItemCatalog.cs)、[数值规则](../scripts/world/items/EquipmentRules.cs)和[战斗结算](../scripts/system/dungeon/DungeonGameplaySystem.cs)对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/KindOfWeapon、items/weapon/melee、items/quest/Pickaxe、items/weapon/missiles、items/bags/MagicalHolster、actors/hero/Hero 和 actors/buffs/Cripple。新增条目的名称、说明和图集区域取自已有 [简中文案](../resource/localization/zhs/items.json)和[物品图集索引](../resource/catalog/shattered_item_art.json)。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[投掷与震爆方石](../scripts/system/dungeon/DungeonGameplaySystem.Throw.cs)对照同一固定版本的 items/weapon/missiles/ForceCube.java、MissileWeapon.java 和 SPD-classes 的 PathFinder.NEIGHBOURS8。BlastWave.blast 的视觉表现未移植。

P3-02 投掷分组与升级依据同版本 MissileWeapon.isSimilar、split、upgrade、UpgradedSetTracker、doPickUp 和 ScrollOfTransmutation.changeWeapon。组号使用本局唯一 ID 分配器，嬗变保留实例 ID 并另取组号，不影响游戏随机序列。

P3-02 重型回旋镖对照同版本 HeavyBoomerang.rangedHit、rangedMiss、CircleBack 和 MissileWeapon.onThrow。返程由出手楼层持有，按该层活跃时的英雄状态时钟计数。

P3-02 快捷槽按同版本 QuickSlot.convertToPlaceholder、replacePlaceholder 和 MissileWeapon.virtual、isSimilar 保留组别。旧档无组号占位符沿用定义匹配。

P3-02 [涂药映射](../scripts/world/items/DartRules.cs)和[命中效果](../scripts/system/dungeon/DungeonGameplaySystem.Darts.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）items/weapon/missiles/darts、items/weapon/melee/Crossbow、items/Generator、items/scrolls/ScrollOfTransmutation、actors/buffs/Corrosion。名称、说明和裁片来自已有简中文案与物品图集索引。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [装备强化](../scripts/world/items/EquipmentRules.cs)及强化符石命令依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/stones/{InventoryStone,StoneOfAugmentation}、items/scrolls/exotic/ScrollOfEnchantment、items/weapon/{Weapon,melee/MeleeWeapon,missiles/MissileWeapon,missiles/Tomahawk}、items/armor/Armor 和 actors/hero/Hero。符石名称及裁片取自已有简中文案及 STONE_AUGMENTATION 索引。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [护甲刻印规则](../scripts/world/items/ArmorGlyphRules.cs)、移动结算及存读依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/armor/Armor、glyphs/Swiftness、glyphs/Flow、curses/Bulk、items/Stylus、items/BrokenSeal、items/scrolls/ScrollOfRemoveCurse、actors/Char、actors/hero/Hero、actors/Actor。中文名和刻笔裁片取自既有 items.json 与 STYLUS 索引。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [护甲受击、踩草及点燃结算](../scripts/simulation/combat/ArmorGlyphEffects.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）items/armor/glyphs/{Potential,Affection,Thorns,Stone,Camouflage,Brimstone}、actors/buffs/{Burning,Charm,Barrier}、actors/Char、actors/hero/{Hero,Belongings}、items/wands/Wand、levels/features/HighGrass。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [护甲刻印与延迟伤害](../scripts/simulation/combat/ArmorGlyphEffects.cs)、察觉、反斥位移以及根甲存读依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）items/armor/glyphs/{Obfuscation,Viscosity,Entanglement,Repulsion,AntiMagic}、items/wands/WandOfBlastWave、actors/{Char,hero/Hero,mobs/Mob}、plants/Earthroot、levels/features/Chasm。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [护甲诅咒](../scripts/system/dungeon/DungeonGameplaySystem.ArmorCurses.cs)与[分身调度](../scripts/system/dungeon/DungeonGameplaySystem.Multiplicity.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）items/armor/curses/{AntiEntropy,Corrosion,Displacement,Metabolism,Multiplicity,Overgrowth,Stench}、actors/blobs/{Freezing,Blob,ToxicGas}、actors/buffs/{Ooze,Frost,Hunger}、actors/mobs/{MobSpawner,npcs/MirrorImage}、items/Generator、items/scrolls/ScrollOfTeleportation。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [武器修饰器表](../scripts/world/items/WeaponModifierRules.cs)、[命中规则](../scripts/simulation/combat/WeaponEffects.cs)及[楼层结算](../scripts/system/dungeon/DungeonGameplaySystem.WeaponModifiers.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/weapon/{Weapon,enchantments/*,curses/*,missiles/{MissileWeapon,ForceCube,darts/Dart}}、items/{stones/StoneOfEnchantment,scrolls/exotic/ScrollOfEnchantment,rings/RingOfWealth,armor/curses/Multiplicity,bombs/Bomb,Gold}、actors/{Char,buffs/{Bleeding,Corruption,ShieldBuff,Regeneration},mobs/{Mob,Statue,Mimic,Wraith}}、levels/traps/GeyserTrap。附魔符石使用既有 ItemSpriteSheet.STONE_ENCHANT 裁片，中文前缀取自已有简中资源。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [装备抽样](../scripts/world/items/EquipmentGenerator.cs)、下水道装备位（P3-10 起由[跨层物品牌组](../scripts/world/generation/SewerLoot.cs)接管）、投掷物鉴定与纹章直转依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 Dungeon.init、items/{Generator,BrokenSeal,armor/Armor,weapon/{Weapon,missiles/MissileWeapon}}、actors/{hero/Talent,mobs/Statue}、levels/rooms/{special/{ArmoryRoom,CryptRoom,PoolRoom,SentryRoom},secret/SecretArtilleryRoom} 与 SPD-classes 的 com/watabou/utils/Random。[装备样本](../tests/managed/items/EquipmentGenerationTests.cs)记录固定输入的 SHA-256。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [职业护甲与皇冠转化](../scripts/world/items/ClassArmorRules.cs)及[原版对照探针](../tests/fixtures/reference/equipment/ClassArmorProbe.java)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/{KingsCrown,BrokenSeal,armor/{Armor,ClassArmor,WarriorArmor,MageArmor,RogueArmor,HuntressArmor,DuelistArmor,ClericArmor},rings/RingOfEnergy}、actors/{hero/{Hero,HeroClass,abilities/*},buffs/Regeneration}、windows/WndChooseAbility、sprites/ItemSpriteSheet。名称取自固定版本简中消息，复用现有 items.png 裁片。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [灵能弓](../scripts/world/items/SpiritBowRules.cs)、[金库武器奖励](../scripts/world/items/VaultMirrorRules.cs)和[对照探针](../tests/fixtures/reference/equipment/SpiritBowProbe.java)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 actors/{hero/{Hero,HeroClass},mobs/npcs/VaultMirror}、items/weapon/{SpiritBow,Weapon,melee/Greatsword,missiles/MissileWeapon,enchantments/Elastic}、items/scrolls/ScrollOfTransmutation、sprites/ItemSpriteSheet。弓和箭使用仓库既有 items.png 裁片。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

P3-02 [硬化、注能、精通](../scripts/world/items/EquipmentBonuses.cs)、[升级与跨包探针](../tests/fixtures/reference/equipment/verify.py)和[属性样本](../tests/fixtures/reference/equipment/stats.tsv)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 windows/WndBlacksmith、items/{Generator,spells/CurseInfusion,potions/exotic/PotionOfMastery,armor/{Armor,ClassArmor},weapon/{Weapon,SpiritBow,melee/MagesStaff,missiles/MissileWeapon},quest/Pickaxe,wands/WandOfMagicMissile} 及 [P1-02 清单](../tools/reference/items/item-catalog.json)中 71 个装备类型。EquipmentStatsProbe 输出原版属性，EquipmentBonusProbe 与 SecondaryWeaponProbe 输出固定顺序样本摘要的输入。目录、原版 Java 源树和双 JVM 输出校验见 verify.py。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

## P3-03 消耗品与环境

R1 [同格物品与火冻结算](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)及[爆炸](../scripts/system/dungeon/DungeonGameplaySystem.Explosions.cs)对照下列固定版本 `items/Heap.java` 的 drop、burn、freeze 和 explode。采用列表尾端为堆顶，存档保留列表顺序。

[炸弹与杂项](../scripts/world/items/ConsumableRules.cs)、[爆炸](../scripts/system/dungeon/DungeonGameplaySystem.Explosions.cs)、[再生](../scripts/system/dungeon/DungeonGameplaySystem.Regrowth.cs)、[蜜蜂与工具](../scripts/system/dungeon/DungeonGameplaySystem.Utilities.cs)、[复活](../scripts/system/dungeon/DungeonGameplaySystem.Resurrection.cs)对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 `items/bombs/*.java`、`items/{Heap,Ankh,Dewdrop,Waterskin,Torch,Stylus,Honeypot,wands/WandOfRegrowth}`、`actors/{hero/Hero,mobs/Bee,blobs/{Regrowth,WaterOfHealth},buffs/{Invulnerability,Light,Paralysis}}`、`levels/Level`、`scenes/InterlevelScene`、`windows/WndResurrect`、`sprites/{ItemSpriteSheet,BeeSprite}`。沿用已有 `items.png`、`bee.png`、植物图集及简中文案。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未引入新素材。

[食物定义](../scripts/world/items/FoodRules.cs)、[种子映射与权重](../scripts/world/items/SeedRules.cs)、[进食](../scripts/system/dungeon/DungeonGameplaySystem.Food.cs)与投掷依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/{food/*,Generator,potions/{Potion,PotionOfHealing}}、actors/{Char,hero/Talent,buffs/{Hunger,WellFed,Barkskin,Roots,Slow}}、sprites/ItemSpriteSheet。沿用现有简中消息与图集。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[气体结算](../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)、投掷识别与净化依据同版本 actors/{blobs/{Blob,ToxicGas,ConfusionGas,ParalyticGas},buffs/{BlobImmunity,Vertigo,Paralysis},Char,mobs/{Piranha,Statue,Wraith}}、items/potions/{Potion,PotionOfToxicGas,PotionOfParalyticGas,PotionOfLevitation,PotionOfPurity} 和 SPD-classes 的 PathFinder.NEIGHBOURS8。楼层气体沿用恶臭诅咒的稀疏存储与整数时钟。

[地面物品火冻与连锁](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)、[药瓶碎裂与药剂天赋](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)依据同版本 items/{Heap.burn、freeze、replace,potions/{Potion.drink、onThrow、shatter,PotionOfStrength,PotionOfExperience},scrolls/ScrollOfUpgrade,wands/WandOfFrost} 和 actors/{blobs/{Fire,Freezing},hero/Talent}。当前以地面堆为单位处理碎裂，沿用项目已有的火冻作用范围。

[种植、枯萎与踩踏](../scripts/system/dungeon/DungeonGameplaySystem.PlantsAndEntities.cs)、[时间气泡与阳草](../scripts/simulation/buffs/BuffRules.cs)、[根甲](../scripts/simulation/combat/ArmorGlyphEffects.cs)和[存档校验](../scripts/persistence/RunSaveCodec.cs)依据同版本 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 plants/{Plant,Blindweed,Earthroot,Fadeleaf,Firebloom,Icecap,Mageroyal,Rotberry,Sorrowmoss,Starflower,Stormvine,Sungrass,Swiftthistle}、levels/Level、scenes/GameScene、actors/{Char,hero/Hero,blobs/{Fire,Freezing},buffs/{Bless,Blindness,Chill,Cripple,Frost,Invisibility,Vertigo}}、items/{Generator,potions/PotionOfHealing,scrolls/ScrollOfTeleportation}。复用项目现有图集。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[普通与异域药剂配对](../scripts/world/items/PotionRules.cs)、[选取与吐息](../scripts/system/dungeon/DungeonGameplaySystem.ExoticPotions.cs)、[饮用与碎裂](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)、[酸雾、雨云和迷雾](../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)及持续火冻依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/potions/{Potion,PotionOf*,exotic/{ExoticPotion,PotionOf*}}、actors/{hero/Hero,buffs/{Barkskin,BlobImmunity,Chill,Corrosion,Frost,MagicalSight,Roots,Stamina},blobs/{CorrosiveGas,Fire,Freezing,SmokeScreen,StormCloud}}、levels/Level、mechanics/ConeAOE、sprites/ItemSpriteSheet 及 messages/items/items_zh.properties。复用项目简中名称和图集。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[卷轴配对与注魔](../scripts/world/items/ScrollRules.cs)、[阅读与选取](../scripts/system/dungeon/DungeonGameplaySystem.ScrollChoices.cs)、[普通卷轴](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)、[异域卷轴](../scripts/system/dungeon/DungeonGameplaySystem.ExoticScrolls.cs)与[蜕变槽位](../scripts/model/dungeon/ScrollSelection.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/scrolls/{Scroll,InventoryScroll,ScrollOf*,exotic/{ExoticScroll,ScrollOf*}}、items/{Generator,weapon/Weapon,armor/Armor}、actors/{hero/Talent,mobs/npcs/{MirrorImage,PrismaticImage},buffs/{Amok,ArtifactRecharge,Charm,Dread,Drowsy,Foresight,MagicalSleep,MagicImmune,Terror,Weakness}}、sprites/ItemSpriteSheet 及 messages/{items/items_zh,actors/actors_zh}.properties。复用项目图集和名称，效果差异见[开发记录](execution/P3-03-progress.md)。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[符石目录与目标规则](../scripts/world/items/RunestoneRules.cs)、[投掷与使用](../scripts/system/dungeon/DungeonGameplaySystem.Runestones.cs)、[爆炸结算](../scripts/system/dungeon/DungeonGameplaySystem.Explosions.cs)和[桌面选取](../scripts/ui/spd/DungeonPage.Runestones.cs)依据 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/{stones/{Runestone,InventoryStone,StoneOf*},Generator,Heap,bombs/Bomb,scrolls/{ScrollOfTeleportation,ScrollOfTransmutation}}、actors/{Char,mobs/{Mob,npcs/Sheep},buffs/{MagicalSleep,Terror}}、sprites/{SheepSprite,ItemSpriteSheet} 和 messages/items/items_zh.properties。复用仓库已有的 assets/shattered/sprites/sheep.png 和 resource/animation/actors/sheep.tres 的待机帧序列。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

## P3-04 法杖与戒指

[戒指曲线与充能](../scripts/world/items/WandAndRingRules.cs)、[武力附伤](../scripts/simulation/combat/CombatRules.cs)和[施放](../scripts/system/dungeon/DungeonGameplaySystem.Wands.cs)对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）的 items/rings/{Ring,RingOf*}、items/wands/{Wand,DamageWand,WandOf*}、items/bags/MagicalHolster、actors/hero/{Hero,Talent}、actors/buffs/{Recharging,Regeneration}、mechanics/{Ballistica,ConeAOE}。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

[法术落点与守卫占格](../scripts/system/dungeon/DungeonGameplaySystem.Wands.cs)的 R1 修复对照同版本 items/wands/{WandOfMagicMissile,WandOfFrost,WandOfLivingEarth}、levels/Level 的 pressCell 与 occupyCell 以及 levels/features/HighGrass 的 trample。

[酸蚀法杖与气体强度](../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)依据同版本 items/wands/WandOfCorrosion、actors/blobs/CorrosiveGas、items/potions/exotic/PotionOfCorrosiveGas、sprites/ItemSpriteSheet。沿用已有 items.png 和简中文案。

[法师魔杖](../scripts/world/items/HeroBelongingsState.cs)、[注魔交互](../scripts/ui/spd/DungeonPage.Items.cs)与[镜像奖励](../scripts/world/items/VaultMirrorRules.cs)依据同版本 items/weapon/melee/MagesStaff、actors/hero/HeroClass、actors/mobs/npcs/VaultMirror 和 items/scrolls/ScrollOfTransmutation。镜像奖励调用空构造，初始魔杖调用带魔弹法杖的构造。

[注魂与腐化](../scripts/system/dungeon/DungeonGameplaySystem.SoulWands.cs)依据同版本 items/wands/{WandOfTransfusion,WandOfCorruption}、actors/buffs/{Barrier,Charm,Corruption,AllyBuff,AscensionChallenge} 和 actors/Char。

[哨卫与大地守卫](../scripts/system/dungeon/DungeonGameplaySystem.WandSummons.cs)、[再生与黄金莲](../scripts/system/dungeon/DungeonGameplaySystem.WandRegrowth.cs)和[实体显示](../scripts/ui/spd/SpdDungeonCanvas.cs)依据同版本 items/wands/{WandOfLivingEarth,WandOfWarding,WandOfRegrowth}、levels/Level、plants/Plant、items/weapon/missiles/darts/TippedDart 和 sprites/{WardSprite,EarthGuardianSprite,LotusSprite}。复用项目已有的 assets/shattered/sprites/{guardian,wards,lotus}.png。

[财富奖励](../scripts/world/items/WealthProgress.cs)依据同版本 items/rings/{Ring,RingOfWealth}、items/{Gold,Generator}、actors/mobs/Mob。复用已有装备与消耗品定义，神器池未接入，炼金物品见 P3-04 开发记录。

[诅咒施放分组](../scripts/world/items/CursedWandRules.cs)与[失控效果](../scripts/system/dungeon/DungeonGameplaySystem.CursedWands.cs)依据同版本 items/wands/CursedWand、levels/traps/{CursingTrap,SummoningTrap,PitfallTrap}、actors/Char、actors/mobs/{MobSpawner,GoldenMimic,Mimic}、actors/buffs/{TimeStasis,HeroDisguise,SuperNovaTracker,GravityChaosTracker} 和 sprites/MimicSprite。金色拟态怪使用现有 mimic.png 第二行，伪装使用现有职业图集。效果范围和差异见 [P3-04 开发记录](execution/P3-04-progress.md)。

## P3-05 神器

Shattered Pixel Dungeon v4.0.3，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，GPL-3.0-or-later。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。以下路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`。

- [定义与成长](../scripts/world/items/ArtifactRules.cs)、[充能](../scripts/world/items/ArtifactRules.Charge.cs)和[动作](../scripts/system/dungeon/DungeonGameplaySystem.Artifacts.cs)依据 items/artifacts 下的 Artifact、AlchemistsToolkit、ChaliceOfBlood、CloakOfShadows、DriedRose（含 Petal）、EtherealChains、HolyTome、HornOfPlenty、MasterThievesArmband、SandalsOfNature、SkeletonKey、TalismanOfForesight、TimekeepersHourglass（含 sandBag）和 UnstableSpellbook。
- 佩戴、经验、诅咒、延迟触发、施法、召唤及嬗变另对照 items/{Generator,KindofMisc}、items/scrolls/ScrollOfTransmutation、actors/{Char,hero/Hero,hero/HeroClass}、actors/buffs/{ArtifactRecharge,Regeneration,Invisibility,Hunger}、actors/hero/spells/{GuidingLight,HolyWeapon,HolyWard}、actors/mobs/{Mob,npcs/DirectableAlly}、levels/Level。逐件机制和适用范围见[开发记录](execution/P3-05-progress.md)。
- [界面](../scripts/ui/spd/DungeonPage.Artifacts.cs)和[实体显示](../scripts/ui/spd/SpdDungeonCanvas.cs)对照 sprites/{ItemSpriteSheet,GhostSprite}，复用仓库已有的 assets/shattered/sprites/{items,ghost}.png。没有新增或替换素材。

## P3-06 饰品

Shattered Pixel Dungeon v4.0.3，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，GPL-3.0-or-later。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。以下路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`。

- [定义与等级](../scripts/world/items/TrinketRules.cs)、[计时](../scripts/world/items/TrinketTimers.cs)及[结算](../scripts/system/dungeon/DungeonGameplaySystem.Trinkets.cs)对照 items/trinkets 下的 Trinket、TrinketCatalyst 和 [17 个具体类](research/item-catalog.md#饰品-trinket-17)。持有查询、战斗、消耗与鉴定另对照 actors/{Char,hero/Hero,hero/Belongings,hero/Talent}、actors/buffs/{Hunger,Regeneration,Healing}、actors/blobs/StenchGas、items/{Dewdrop,Waterskin,armor/Armor,weapon/Weapon,rings/Ring,wands/Wand,wands/CursedWand}。
- [生成输入](../scripts/world/generation/FloorTrinkets.cs)和[附加奖励](../scripts/world/generation/SewerFloorGenerator.Trinkets.cs)对照 levels/{Level,RegularLevel,features/HighGrass,painters/RegularPainter,rooms/special/CrystalVaultRoom}、actors/mobs/{Mob,MobSpawner,Mimic,EbonyMimic,Albino,GnollExile,HermitCrab,Piranha}。
- 裁片对照 sprites/{ItemSpriteSheet,AlbinoSprite,GnollExileSprite,HermitCrabSprite,PhantomPiranhaSprite,MimicSprite}，复用已有图集和 resource/localization/zhs/items.json 中的中文名称。未替换资源。抽样与行为差异见[逐项记录](execution/P3-06-progress.md)。

## P3-08 任务与专属物品

Shattered Pixel Dungeon v4.0.3，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，GPL-3.0-or-later。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。下列路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`。

- [定义](../scripts/world/items/QuestItemRules.cs)、[日志和职业选项](../scripts/world/items/QuestProgress.cs)、[遗物](../scripts/system/dungeon/DungeonGameplaySystem.Remains.cs)与[护符](../scripts/system/dungeon/DungeonGameplaySystem.Milestones.cs)对照 items/{keys,remains,journal,quest,Gold,LostBackpack,TengusMask,KingsCrown,Amulet}、journal/Document、actors/hero/{Hero,HeroClass,HeroSubClass,Talent,Belongings} 和 Dungeon。
- [交付与仪式](../scripts/system/dungeon/DungeonGameplaySystem.QuestItems.cs)和[金库](../scripts/system/dungeon/DungeonGameplaySystem.Vault.cs)另对照 actors/mobs/{Wraith,Elemental,npcs/Wandmaker,npcs/Blacksmith,npcs/VaultMirror,npcs/VaultTokenDoor}、levels/VaultLevel、windows/{WndWandmaker,WndBlacksmith}。任务地点和计分输入见[开发记录](execution/P3-08-progress.md)。
- 对照 sprites/{ItemSpriteSheet,NewbornElementalSprite,ElementalSprite}，复用现有 items.png、elemental.png 和 resource/localization/zhs/{journal,actors}.json。未新增或替换素材。

## P3-07 炼金与转化

Shattered Pixel Dungeon v4.0.3，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，GPL-3.0-or-later。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。下列路径相对 `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/`。

- [配方](../scripts/world/items/AlchemyRecipes.cs)、[能量和选择](../scripts/world/items/AlchemyState.cs)、[估价](../scripts/world/items/AlchemySale.cs)与[制作命令](../scripts/system/dungeon/DungeonGameplaySystem.Alchemy.cs)对照 scenes/AlchemyScene、items/{Recipe,Generator,EnergyCrystal,ArcaneResin,LiquidMetal,food,bombs/Bomb,artifacts/AlchemistsToolkit,trinkets,scrolls,potions}、actors/mobs/npcs/Shopkeeper。配方标识与映射来自 [P1-02 冻结清单](../tools/reference/items/item-catalog.json)。
- [产物使用](../scripts/system/dungeon/DungeonGameplaySystem.AlchemyProducts.cs)、[魔药与秘药](../scripts/system/dungeon/DungeonGameplaySystem.Brews.cs)、[电流与冰火](../scripts/system/dungeon/DungeonGameplaySystem.BrewFields.cs)及相关模型与存读对照 items/{spells,potions/brews,potions/elixirs,wands/Wand,weapon/missiles/MissileWeapon}、actors/{buffs,blobs,mobs/Elemental}。实际覆盖与差异见[开发记录](execution/P3-07-progress.md)。
- [物品定义](../scripts/world/items/AlchemyItems.cs)使用现有 resource/art/items 的裁片坐标与 resource/localization/zhs/items.json 的物品名，说明按已实现行为编写。未修改资源和生成池。

## P3-09 物品来源与状态补全

对照 Shattered Pixel Dungeon 4.0.3，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，Java 路径相对 core/src/main/java/com/shatteredpixel/shatteredpixeldungeon。沿用 GPL-3.0-or-later 和原作者版权声明。只移植规则，未新增素材。

- [物品池和肉类](../scripts/world/items/ItemLoot.cs)、[装备](../scripts/world/items/EquipmentGenerator.cs)、[财富](../scripts/world/items/WealthProgress.cs)与[商店](../scripts/world/items/ShopRules.cs)对照 items/{Generator,food/Pasty,bombs/Bomb,rings/RingOfWealth,weapon/missiles/darts/TippedDart}、actors/mobs/{Albino,Crab,Spinner,Piranha,PhantomPiranha,GreatCrab}、levels/rooms/special/ShopRoom、windows/WndTradeItem。
- [区域奖励](../scripts/world/items/RegionalLoot.cs)、[任务与 Boss](../scripts/world/items/QuestLoot.cs)及[楼层接入](../scripts/system/dungeon/DungeonGameplaySystem.cs)对照 Dungeon、Bones、levels/{RegularLevel,HallsLevel,LastLevel,CityLevel,VaultLevel,features/HighGrass}、levels/rooms/{standard/entrance/EntranceRoom,special/LaboratoryRoom,secret/SecretRunestoneRoom,secret/SecretHoneypotRoom,quest/RitualSiteRoom,quest/vault/VaultEntranceRoom,quest/vault/VaultFinalRoom}、actors/mobs/{Goo,Tengu,DM300,DwarfKing,npcs/Blacksmith,npcs/VaultMirror}、plants/{BlandfruitBush,Rotberry}。
- [开局背包](../scripts/world/items/HeroBelongingsState.cs)和[嬗变](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)对照 actors/hero/HeroClass 与 items/scrolls/ScrollOfTransmutation。五种开发状态使用本项目既有物品和地面堆模型。原版清单的来源订正另见[审计器](../tools/verify/items/audit.py)。

## P3-10 正式生成与整局随机续流

原版为 Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。

- [物品牌组](../scripts/world/generation/SewerLoot.cs)、[房间奖励](../scripts/world/generation/SewerPainter.Rewards.cs)与[楼层填充](../scripts/world/generation/SewerFloorGenerator.Population.cs)依据 Dungeon.init、Level.create、RegularLevel.build/createMobs/createItems/randomDropCell、RegularPainter、levels/rooms、Generator.randomArtifact/removeArtifact/randomUsingDefaults、UnstableSpellbook.setupScrolls、Mimic、Ghost.Quest、MobSpawner 和 SPD-classes 的 Random。秘密图书馆和实验室的概率表遍历顺序取自 [RunProbe.order](../tests/sewer_run/RunProbe.java) 在 Temurin 21.0.13.1 的观测。
- [掉落规则](../scripts/world/generation/SewerDropRules.cs)、[击杀结算](../scripts/system/dungeon/DungeonGameplaySystem.SewerDrops.cs)及祭坛依据 actors/mobs 下的 Rat、Albino、Snake、Gnoll、Swarm、Crab、Slime、Thief 与变体、SacrificeRoom.prize 和 actors/blobs/SacrificialFire.sacrifice。植物与陷阱沿用项目现有运行模型。未引入新素材。
- [复跑方法](../tests/sewer_run/README.md)从只读 Git 对象生成临时 JVM 源树。探针只在临时树插入观察点，托管侧使用正式入口。范围与差异见[交付记录](execution/submissions/P3-10.md)。

## P4-01 一区生物与探索

Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未引入新素材。

- [追击、搜索与防御](../scripts/system/dungeon/DungeonGameplaySystem.cs)和[巡游逃跑](../scripts/system/dungeon/DungeonGameplaySystem.SewerAi.cs)对照 actors/mobs/Mob 的 Sleeping、Wandering、Hunting、Fleeing、rollToDropLoot，GnollExile、Swarm、Albino、CausticSlime、Thief、Bandit 及 actors/hero/Hero.search。再生沿用 [MobSpawner 轮换](../scripts/world/generation/SewerFloorGenerator.Placement.cs)与[初生映射](../scripts/world/generation/SewerFloorGenerator.Population.cs)。
- [偷取资格和拆堆](../scripts/model/dungeon/SewerTheft.cs)依据 actors/hero/Belongings.randomUnequipped、Thief.steal 和 items 下各类型 unique 声明。使用项目物品实例、背包与调度模型。[交付记录](execution/submissions/P4-01.md)列出巡游选格、再生抽样和战斗覆盖边界。
- R1 隔草受击依据 Mob.defenseProc、aggro、act 与 GnollExile.Passive.act；被盗蜂蜜罐依据 Thief.steal、rollToDropLoot、items/Honeypot.shatter、ShatteredPot.pickupPot/dropPot 和 actors/mobs/Bee.chooseEnemy、setPotInfo。见[破罐和持有者移交](../scripts/system/dungeon/DungeonGameplaySystem.Utilities.cs)与[存档校验](../scripts/persistence/RunSaveCodec.cs)。

## P4-02 任务与特殊房交互

Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未引入新素材。

- [幽灵接取与奖励](../scripts/system/dungeon/DungeonGameplaySystem.SadGhost.cs)、[取格](../scripts/world/generation/GhostPlacement.cs)和[任务状态](../scripts/world/items/QuestProgress.cs)对照 actors/mobs/npcs/Ghost、windows/WndSadGhost、levels/RegularLevel.randomRespawnCell。行为、计分和掉落对照 actors/mobs/{FetidRat,GnollTrickster,GreatCrab} 与 actors/Char.Property.MINIBOSS。
- [房间状态](../scripts/model/dungeon/FloorRuntimeState.Rooms.cs)、[哨卫](../scripts/system/dungeon/DungeonGameplaySystem.Sentry.cs)及[火线与喷口](../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)对照 levels/rooms/special/{SentryRoom.Sentry,MagicalFireRoom.EternalFire,ToxicGasRoom.ToxicGasSeed}。复用项目既有场效果、伤害结算和楼层重放。
- R1 的[分身替代](../scripts/system/dungeon/DungeonGameplaySystem.Multiplicity.cs)、[海妖之歌](../scripts/system/dungeon/DungeonGameplaySystem.ScrollChoices.cs)和[财富计数](../scripts/system/dungeon/DungeonGameplaySystem.cs)对照 items/armor/curses/Multiplicity.proc、items/scrolls/exotic/ScrollOfSirensSong.Enthralled、actors/Char.Property.MINIBOSS 及 actors/mobs/Mob.rollToDropLoot。

## P4-03 第五层战斗与出口

Shattered Pixel Dungeon 4.0.3，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。未引入新素材。

- [封层、受伤与蓄力](../scripts/system/dungeon/DungeonGameplaySystem.TrapsAndBoss.cs)对照 actors/mobs/Goo、Mob.Sleeping、actors/Char.Property.ACIDIC、mechanics/Ballistica 和 levels/SewerBossLevel。英雄与镜像共用蓄力判定，猛击英雄时结算挑战扣分。
- [战斗记录](../scripts/model/dungeon/DungeonActorStates.cs)及[逐拍结算与掉落](../scripts/system/dungeon/DungeonGameplaySystem.cs)对照 actors/buffs/{LockedFloor,Regeneration,Hunger,Ooze}、Goo.act/damage/die、Mob.rollToDropLoot 及 SPD-classes 的 PathFinder.NEIGHBOURS8。出口终点按[项目路线](roadmap.md)定义。

## P5-04 地牢演出

固定来源为 Shattered Pixel Dungeon 4.0.3 / 0fbf411d7e785c4cd99e2459d5361e2c534d65f6，GPL-3.0-or-later。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham。

- [动作时序](../scripts/ui/spd/DungeonPage.Feedback.cs)与[地牢画布](../scripts/ui/spd/SpdDungeonCanvas.cs)依据 Item.cast、MissileSprite.setup、CharSprite.move、Surprise.update，复用在库物品、感叹号与角色资源。受击碎点由画布按局部时间绘制。
- [角色动作](../scripts/ui/spd/SpdDungeonCanvas.Actors.cs)与[资源选择](../scripts/ui/spd/ActorArt.cs)依据 CharSprite.worldToCamera、turnTo、HeroSprite、RatSprite、GooSprite 和 WardSprite。沿用 resource/animation/actors 的 SpriteFrames。
- [音效](../scripts/ui/spd/DungeonFeedbackAudio.cs)依据 Hero.move、Item.throwSound、KindOfWeapon.hitSound、ThrowingStone、Mob.defenseProc、GooSprite.pumpUp、GameScene.bossSlain，沿用 assets/shattered/sounds。音高采用基准值，未移植随机音高扰动。

## P5-07 地牢显示

R11 使用同一份 [4.0.3 源码](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6) 与 GPL-3.0-or-later 许可。P4-02 回查 `MagicalFireRoom.EternalFire`、`Level` 与 `Ballistica`，核对火线通行、投射、相邻引燃和清除顺序。地图查看按 `CellSelector`、`GameScene.getObjectsAtCell`、`MimicSprite`、四种 Mimic、`WndInfoMob`、`WndOptions`、`Trap.desc`、`WndInfoTrap`、`TerrainFeaturesTilemap` 及 `MissileWeapon` 核对。复用仓内图集、物品与窗口语言表、投掷物数值投影。

`BossHealthBar`、`GooSprite` 与 Noosa 着色逻辑用于核对半血头像和地图本体。`Char.attack`、`Goo.damageRoll/attackProc`、`RockfallTrap.activate`、`PixelScene.shake`、`Camera.update` 用于核对震屏触发顺序和位移。

用户授权本包另用[原版仓库桌面发行版 4.0.4](https://github.com/00-Evan/shattered-pixel-dungeon/releases/tag/v4.0.4) build 937 作运行对照。私有测试使用 `tools/cloud/reference.py` 校验的无音频副本。警告音专项只挂载项目已有 `assets/shattered/sounds`，音乐关闭。未将发行包、测试档、录音或新素材提交到仓库。

R9 依据下述固定版与许可。MenuPane、GameScene、DesktopWindowListener 与 Hero.damage/interrupt/resume/ready 对应菜单和行走中断。CharSprite.move、CharHealthIndicator、TargetHealthIndicator、HealthBar、Char.incomingDOT 及 Poison、Bleeding、Ooze、Corruption 对应移动和血条分层。Char.damage、AntiMagic.RESISTS、SentryRoom.Sentry、WandOfWarding.Ward、CursedWand、ArcaneBomb、ChaliceOfBlood 和 Shocking 用于核对伤害图标。复用仓内资源，未新增外部素材。

R8 沿用下述固定版与许可。Char.attack/damage、Hero.damage、Mob.die、Healing、Goo.attackProc、CharSprite、FloatingText、RenderedText 与 Splash 对应命中、护盾、经验、状态提示和喷溅。PixelScene.Fader、GameScene.flash、PixelScene.shake、Camera.update、SPDSettings、RockfallTrap 与 WandOfLightning 对应闪红、震屏与设置。复用仓内 text_icons、语言表、字体和音效。Steam 4.0.4 既有样本 23、345、541 仅用于本地对照，未引入新素材。

R7 使用下述同一版源码与许可。Char.move、Door.enter/leave、Level.occupyCell、HighGrass.trample 对应占格与地形变化。Level.updateFieldOfView、Dungeon.observe、MindVision、MagicalSight、Light、EyeOfNewt、CorpseDust 对应感知区域、距离取整、记忆及召唤间距。复用仓内 ShadowCaster 的圆形裁剪表。返程和粘咕 R7 路线从本项目正式命令生成，无新增外部素材。

R6 依据下述固定版 Level.occupyCell、ExplosiveTrap、Bomb、FlockTrap、Sheep、PiranhaSprite、Level.updateFieldOfView、DangerIndicator、GooSprite、BossHealthBar、Toolbar.PickedUpItem、Hero.damage 和 GameScene。复用仓内首领条、角色图集、状态图标、位图数字、血滴、火焰及音效资源。新增界面和粒子逻辑沿用同一版权与许可，Steam 样本仅在本地对照。

字体复查沿用下列版本与许可。以 PlatformSupport.getFont、RenderedText、RenderedTextBlock、Toast、ItemSlot 为依据，复用仓内 Droid、位图字表及本地化消息。Godot 的字重、基线、描边与中文排版系实测校准。Steam 安装版 4.0.4 窗口采样仅作本地比对，未引入另一套字体或打包参照截图。

依据 Shattered Pixel Dungeon 4.0.3，提交 0fbf411d7e785c4cd99e2459d5361e2c534d65f6。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。本次复用仓内素材，无新增外部文件。

- DesktopPlatformSupport.setupFontGenerators、PixelScene.pixelFont、StatusPane、MenuPane、TitleScene 和 ItemSlot 对应 SpdTypography 的正文字体与位图字形。使用 assets/shattered/fonts 下 pixel_font.png、pixel_font.ttf 和 resource/art/pixel_font 字形切片。桌面字体见 [Droid Sans 声明](../assets/fonts/DROID_SANS_NOTICE.md)。
- tiles/FogOfWar、WallBlockingTilemap、WallOcclusionTilemap 的半格遮挡、亮度和墙脚阴影对应 DungeonFog。tiles/GridTileMap、SPDSettings.visualGrid、scenes/GameScene 与 SkinnedBlock 的网格和水面对应 DungeonTileSheetRules、MenuDisplay 和 SpdDungeonCanvas。沿用 assets/shattered/environment 下的 visual_grid.png、occlusion_shadows.png、water0.png 和 wall_blocking.png，未从 Steam 提取资源。EmoIcon.Sleep、CharHealthIndicator 和 TargetHealthIndicator 对应画布状态层。
- windows/WndInfoCell、MagicalFireRoom.EternalFire 和 actors/blobs 各类 tileDesc 对应 DungeonField 与 DungeonPage.Inspect。沿用 resource/localization 下三语 levels 和 actors 表。
- levels/rooms/special/MagicalFireRoom.EternalFire.use、effects/BlobEmitter、ElmoParticle、SnowParticle、Speck 及各环境场的 use 对应环境快照、持续发射与可见性过滤。表现随机数独立于地牢回合。

## P5-08 背包、选物与瞄准

背包格左、中、右键分流、来源格二次确认和标记依据 [4.0.3](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6) 的 ui/InventoryPane.java、windows/WndUseItem.java 和 ui/QuickSlotButton.java。Pixel Dungeon © 2012–2015 Oleg Dolya，Shattered Pixel Dungeon © 2014–2026 Evan Debenham，GPL-3.0-or-later。上游仓库桌面发行版 4.0.4 build 937 仅用于本地操作对照，复用本仓库已有资源。

两格内替代瞄点、上次目标失效后的选择与无解时的原格回退依据同版 ui/QuickSlotButton.java、ui/InventoryPane.java、actors/hero/Hero.java 和 mechanics/Ballistica.java。自动瞄准与手动预览共用投影视野中的碰撞信息。

选物、长按自动绑定、快速背包与可见末槽对照同版 scenes/GameScene.java、ui/InventoryPane.java、ui/Toolbar.java、ui/QuickSlotButton.java、QuickSlot.java、SPDAction.java、windows/WndBag.java 与 windows/WndQuickBag.java。第七槽沿用本项目存档兼容约定。

投掷提示布局与命中按同版 ui/Toast.java、scenes/GameScene.java、scenes/CellSelector.java、tiles/DungeonTilemap.java。物品排序和药剂的自由选格按 items/Generator.java、items/Item.java、items/potions/Potion.java、items/potions/PotionOfFrost.java 和 items/weapon/missiles/MissileWeapon.java。

卷轴付款、放弃确认、返回选物与连续升级预览依据同版 items/scrolls/{InventoryScroll,ScrollOfUpgrade}.java、windows/WndUpgrade.java 及 items/armor/Armor.java。纹章的拆贴仍由已有装备命令处理。

本局物品笔记按同版 ui/ItemJournalButton.java、ui/CustomNoteButton.java、journal/Notes.java、items/Item.java 与 windows/WndUseItem.java。沿用实例与类型两种归属、每局五条及标题正文长度上限。实例键使用本项目单局物品编号，存档不依赖 Java 类名。

幽灵交差的候选、基础数值与二次确认对照同版 actors/mobs/npcs/Ghost.java 和 windows/WndSadGhost.java。预览保留编号并隐藏领取后才取得的等级、附魔和刻印，沿用 P4-02 的交付与满包掉落规则。

[炼金工作台](../scripts/ui/spd/DungeonPage.Workbench.cs)、[手册](../scripts/ui/spd/DungeonPage.AlchemyGuide.cs)与[提炼及饰物选择](../scripts/ui/spd/DungeonPage.AlchemyChoices.cs)参照同版 scenes/AlchemyScene.java、windows/{WndJournal,WndEnergizeItem}.java、ui/QuickRecipe.java、items/Recipe.java、items/trinkets/TrinketCatalyst.java 与 SPDAction.java。工作台复用仓库已有的 water0、bubble、物品与界面图集，使用现有配方查询、付款序号和候选持久化。提炼后识别同类余量按 WndEnergizeItem.energize。

袋页和指定容器快捷槽另对照同版 items/bags/Bag.java、ui/QuickSlotButton.java 与 windows/WndQuickBag.java。空槽与耗尽占位共用改绑入口。手册页状态对照 journal/Document.java，按类占位的配方选择对照 items/potions/Potion.java、items/weapon/missiles/MissileWeapon.java 和 actors/hero/Belongings.java。轮换顺序对照 levels/Level.java、actors/hero/Hero.java 与 ui/DangerIndicator.java。发行版实测、两次不同的首选目标及存档对照见 [P5-08 发行版对照](research/p5-desktop-source-audit.md#p5-08-发行版对照)。回放工具使用 tools/cloud/reference.py 校验本机已有的 4.0.4 build 937 无音频缓存。仓库未加入原版可执行文件、存档、截图或新素材。

投掷时物品、金额、能量、袋页与工具图标的淡化范围参照同版 ui/InventoryPane.java、ui/ItemSlot.java、ui/IconButton.java 和 ui/Toolbar.java，见[飞行实测](research/p5-desktop-source-audit.md#投掷期间的背包)。沿用现有图标和格底，输入仍按已有演出状态控制。

[炼金背景](../scripts/ui/spd/AlchemyBackdrop.cs)的两类气泡参照同版 scenes/AlchemyScene.java 的 craftItem 与能量更新，以及 effects/Speck.java 的 BUBBLE 处理。复查步骤见[炼金气泡](research/p5-desktop-source-audit.md#炼金气泡)。

## P5-09 窗口和导航

固定依据沿用 Shattered Pixel Dungeon 4.0.3 code 932，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。原版文件均相对 [core 源码目录](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon)。版权归 Oleg Dolya（2012–2015）和 Evan Debenham（2014–2026），沿用 GPL-3.0-or-later。布局、回调、状态投影与保存逻辑接在本项目 Godot / C# 实现上，使用仓库已有图集、词表与动效。未新增原版二进制或音视频资源。

| 规则与项目入口 | 固定版参照 |
| --- | --- |
| [欢迎](../scripts/ui/spd/TitlePage.Welcome.cs)、[槽位](../scripts/ui/spd/TitlePage.Saves.cs)、[选人](../scripts/ui/spd/HeroSelectPage.cs)及[种子](../scripts/cqrs/run/DungeonSeed.cs) | scenes 下的 WelcomeScene、TitleScene、StartScene、HeroSelectScene、InterlevelScene，windows 下的 WndGameInProgress、WndHeroInfo，utils/DungeonSeed.java |
| [改键](../scripts/ui/menu/settings_menu/SettingsMenu.Bindings.cs)、[窗层](../scripts/ui/spd/MenuLayer.cs)、[人物](../scripts/ui/spd/DungeonPage.Hero.cs)、[冒险消息](../scripts/ui/spd/AdventureText.cs) | windows 下的 WndKeyBindings、WndSettings、WndHero、WndInfoTalent、WndGame，ui 下的 TalentButton、GameLog、QuickSlotButton、ItemSlot，actors/hero/Hero.java |
| [指南与日志](../scripts/ui/spd/DungeonPage.Journal.cs)、[入口](../scripts/system/dungeon/DungeonGameplaySystem.Progress.cs)、[徽章](../scripts/ui/spd/MenuLibrary.Badges.cs)、[图鉴](../scripts/ui/spd/MenuLibrary.Catalog.cs) | levels/rooms/standard/entrance/EntranceRoom.java、levels/painters/RegularPainter.java、GameScene.endIntro、WndJournal、JournalScene、MenuPane、Badges、BadgesList、BadgesGrid、WndBadge、journal 下的 Document、Catalog、Bestiary，Item.collect 和 identify、Mob 的击杀统计，以及 items/Generator.java |
| [复活](../scripts/ui/spd/DungeonPage.Resurrection.cs)、[死亡](../scripts/ui/spd/DungeonPage.Ending.cs)、[排行](../scripts/ui/spd/RankingsView.cs)与[进度](../scripts/system/persistence/RunPersistenceSystem.Progress.cs) | Hero.die、WndResurrect、GameScene、WndGame、Rankings、RankingsScene、WndRanking、Statistics |
| [首领常驻信息](../scripts/ui/spd/DungeonPage.Boss.cs)、封层、奖励和交谈 | ui/BossHealthBar.java、actors/mobs/Goo.java、actors/mobs/npcs/RatKing.java、levels/SewerBossLevel.java、scenes/GameScene.java |
| [手册备注](../scripts/ui/spd/DungeonPage.JournalNotes.cs)、切语言与续局提示、金币扣减对照 | ui/CustomNoteButton、journal/Notes.CustomRecord、WndSettings、GameLog.wipe、GameScene、items/artifacts/MasterThievesArmband |
| [选项面板](../scripts/ui/spd/HeroSelectPage.cs)与[同一点位复验](../tests/godot/p509_profile_smoke.gd) | scenes/HeroSelectScene.java 297–323、958–986，横屏下以选项按钮的右沿为起点 |
| [选人天赋](../scripts/ui/spd/HeroPreview.cs)、[等级徽章](../scripts/model/dungeon/RunMilestones.cs)与[排行页](../scripts/ui/spd/RankingsView.cs) | ui/TalentsPane.java 62–112、Badges.java 421–451、actors/hero/Hero.java 升级分支 |
| [首局镜头](../scripts/ui/spd/DungeonPage.Hud.cs)、[欢迎入口](../scripts/ui/spd/TitlePage.Welcome.cs)与[教程暂停](../scripts/ui/spd/DungeonPage.cs) | scenes/GameScene.java 971–976 和 endIntro、scenes/WelcomeScene.java 112–218、windows/WndGame.java 113、ui/StyledButton.java 113–117 |
| [拾取事件](../scripts/cqrs/dungeon/DungeonSnapshotTypes.cs)、[落点](../scripts/ui/spd/DungeonPage.CombatEffects.cs)和[提示](../scripts/ui/spd/AdventureText.cs) | items/journal 下的 Guidebook、DocumentPage、items/keys/Key、items/Gold、items/EnergyCrystal、ui/MenuPane、ui/Toolbar.PickedUpItem、scenes/GameScene |
| [指南图标与条目](../scripts/ui/spd/MenuLibrary.cs)、[滚动](../scripts/ui/spd/MenuWidgets.cs)与[局内符文](../scripts/ui/spd/DungeonPage.Journal.cs) | journal/Document.java 175–213、items/scrolls/Scroll.java 154–162、windows/WndJournal.java 253–285、326–333、378–393、ui/ScrollingListPane.java 35–36、79–81、117–119、147–162、ui/ScrollPane.java 176–181、218–225 |

本次另用原版仓库的 4.0.4 build 937 桌面发行版做运行时对照，关闭音频和在线服务。实际样本与补丁边界见[研究记录](research/p5-09-windows.md)。[三份起始存档](../tests/fixtures/presentation/p509/README.md)由本项目在测试目录生成，配对用的 Java Bundle 留在本地证据包。

## P5-10 桌面组合回归

依据仍为 4.0.3 code 932 的固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。实窗对照为上表的 4.0.4 build 937 视觉包。场次、控制条件和差异见[复查记录](research/p5-10-desktop.md)。

- [普通火场](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)与[液火投掷](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)核对 items/potions/PotionOfLiquidFlame.shatter、actors/blobs/Fire.evolve 与 burn、actors/buffs/Burning.act、items/Heap.burn、levels/Level.destroy 和 levels/SewerLevel.destroy。沿用现有地形、状态与存档字段。
- [蜂蜜罐生成](../scripts/system/dungeon/DungeonGameplaySystem.Utilities.cs)、[交战与反击](../scripts/system/dungeon/DungeonGameplaySystem.Multiplicity.cs)核对 items/Honeypot.shatter、actors/mobs/Bee.chooseEnemy 与 attackProc、actors/mobs/Mob.aggro 和 scenes/GameScene.add。
- [寒霜陷阱](../scripts/system/dungeon/DungeonGameplaySystem.TrapsAndBoss.cs)、[寒气减速](../scripts/simulation/buffs/BuffRules.cs)参考 levels/traps/ChillingTrap.activate、actors/blobs/Freezing.evolve、actors/buffs/Chill.speedFactor 和 actors/Char.spend。复用场地寒雾、既有存档字段与 shatter 音效。
- [目标选择](../scripts/ui/spd/DungeonPage.Input.cs)、[相邻开启](../scripts/system/dungeon/DungeonGameplaySystem.cs)与[容器音效](../scripts/ui/spd/DungeonFeedbackAudio.cs)核对 actors/hero/Hero.handle、actOpenChest、onOperateComplete 和 items/Heap.open。复用现有 bones、tomb、unlock 音效，投影携带容器种类。
- [正式建层](../scripts/world/generation/SewerFloorGenerator.cs)和[入口页投放](../scripts/system/dungeon/DungeonGameplaySystem.cs)参照 levels/painters/RegularPainter 和 levels/rooms/standard/entrance/EntranceRoom.placeEarlyGuidePages。二层按搜索页持有情况隐藏入口的普通门，水面可以放置散页。原版临时随机流选址，本项目沿用楼层独立的文档选址流。
- [桌面行走](../scripts/ui/spd/DungeonPage.Movement.cs)、[跳下确认与落点](../scripts/system/dungeon/DungeonGameplaySystem.cs)、[坠落结算](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)参照 actors/hero/Hero.getCloser、levels/features/Chasm.heroJump、heroFall、heroLand，actors/buffs/Levitation.detachesWithinDelay、Bleeding.set，levels/Level.occupyCell 及 scenes/GameScene.create。动作使用现有 tiles_sewers、falling、descend 和 levels 词表。
- [投掷、背包与已知物品说明](../scripts/ui/spd/DungeonPage.Items.cs)、[日志](../scripts/ui/spd/AdventureText.cs)参照 actors/hero/Hero.actPickUp、items/Item、items/food/Food、items/Stylus、items/Honeypot、items/weapon/missiles/MissileWeapon 与 windows/WndUseItem。已知物品复用本地 items、actors、scenes 译表。
- [幽灵对话](../scripts/ui/spd/DungeonPage.Rewards.cs)、[输入、等待和恢复](../scripts/ui/spd/DungeonPage.Input.cs)参照 actors/mobs/npcs/Ghost、windows/WndSadGhost、actors/hero/Hero、scenes/CellSelector 与 ui/Toolbar。使用现有 ghost、burning 音效。实窗对照使用本地发行版，音乐关闭，未新增美术和音频文件。

## 地牢转场、特殊房与特效

对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，GPL-3.0-or-later）及 4.0.4 发行版实玩。沿用仓库内已登记的区域插画、地形图集和特效资源。

- [楼层切换](../scripts/ui/spd/DungeonPage.Interlevel.cs)参照 scenes/InterlevelScene 的区域选图、加载提示、首次进入与回访时长。
- [宝箱检视与怪物详情血条](../scripts/ui/spd/DungeonPage.Inspect.cs)、[缺钥匙提示](../scripts/ui/spd/AdventureText.cs)、[石像装备](../scripts/world/items/EquipmentGenerator.cs)和[外观](../scripts/ui/spd/ActorArt.cs)参照 items/Heap.desc、ui/HealthBar、actors/hero/Hero.actOpenChest 与 actUnlock、actors/mobs/Statue 和 ArmoredStatue 及 sprites/StatueSprite。4.0.4 发行版用隔离存档核对了三类水晶箱、两种锁门与带甲和无甲石像，复用现有三语词条与分阶动画。
- [特殊房布局](../scripts/world/generation/SewerPainter.SideGeometry.cs)和[房间装饰](../scripts/ui/spd/SpdDungeonCanvas.cs)参照 levels/rooms 下 special/SentryRoom、special/WeakFloorRoom、secret/SecretSummoningRoom、secret/RatKingRoom、sewerboss/GooBossRoom、sewerboss/SewerBossExitRoom 及 tiles/custom/Carpet。
- [献祭之火](../scripts/ui/spd/SpdDungeonCanvas.Environment.cs)、[补怪](../scripts/system/dungeon/DungeonGameplaySystem.Trinkets.cs)和[十字架复活](../scripts/system/dungeon/DungeonGameplaySystem.Resurrection.cs)参照 actors/blobs/SacrificialFire、actors/hero/Hero.die、Badges.validateDeathFromSacrifice、levels/Level.mobCount 与 spawnMob、levels/RegularLevel.randomRespawnCell、actors/mobs 下 Mimic、Piranha、Wraith 与 Statue 的 spawningWeight，以及 effects 下 BlobEmitter、CellEmitter、particles/SacrificialParticle、SpellSprite 和 scenes/PixelScene。复用祭品徽章和十字架图标。旧存档缺失补怪余额时采用初始值 3。
- [房间粒子](../scripts/ui/spd/DungeonField.cs)、[气孔检视](../scripts/ui/spd/DungeonPage.Inspect.cs)及[地标记录](../scripts/ui/spd/DungeonPage.JournalNotes.cs)参照 actors/blobs 下 Alchemy、WaterOfHealth、WaterOfAwareness，effects/Speck.BUBBLE、levels/rooms/special 下 ToxicGasRoom.ToxicVent 与 WeakFloorRoom.WellID，journal/Notes.LandmarkRecord、ui/Icons、windows 下 WndInfoCell、WndInfoMob、WndTitledMessage 和 WndInfoTrap，以及 actors/mobs/Statue 与 levels/features/Chasm。沿用已登记的气泡、陷阱和日志图标。
- [魔法与溅射](../scripts/ui/spd/SpdDungeonCanvas.Magic.cs)和[状态与火光](../scripts/ui/spd/SpdDungeonCanvas.Environment.cs)参照 effects/MagicMissile、Beam、Lightning、items/potions/Potion、items/scrolls/ScrollOfTeleportation、levels/SewerBossLevel 与 PrisonLevel.Torch。
- [花园范围](../scripts/model/dungeon/FloorRuntimeState.Rooms.cs)、[暗影融合](../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)和[地格光柱](../scripts/ui/spd/DungeonField.cs)参照 levels/rooms 下 special/GardenRoom 和 secret/SecretGardenRoom，actors 下 blobs/Foliage、buffs/Shadows、buffs/Hunger、hero/Hero，以及 levels/Level、effects/BlobEmitter、effects/particles/ShaftParticle、journal/Notes、windows/WndInfoBuff 和 plants/BlandfruitBush。复用已有光柱、图标、音效和三语词条。
- [魔法井粒子](../scripts/ui/spd/SpdDungeonCanvas.Environment.cs)、[饮用和投物](../scripts/system/dungeon/DungeonGameplaySystem.PlantsAndEntities.cs)及[觉察视野](../scripts/model/dungeon/HeroPerception.cs)参照 actors/blobs 下 WellWater、WaterOfHealth、WaterOfAwareness，actors/buffs/Awareness、levels/Level、effects 下 BlobEmitter、Speck、Identification 和 particles 下 ShadowParticle、ShaftParticle。问号、十字与星光复用现有粒子图集。
- [浮空气流](../scripts/presentation/effects/effect_motion.gd)与[拖尾消散](../scripts/presentation/effects/effect_player.gd)参照 items/potions/PotionOfLevitation、actors/buffs/Levitation、sprites/CharSprite、effects/Speck.JET 和 noosa/particles/Emitter，复用已有 STEAM 图块。
- [药剂饮用表现](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)和[状态表现](../scripts/ui/spd/SpdDungeonCanvas.Actors.cs)参照 items/potions 下 Potion、各普通及异种药剂、elixirs 与 brews/UnstableBrew，actors/buffs/Healing、sprites/CharSprite、effects/SpellSprite、Flare、Speck、IceBlock、ShieldHalo、actors/blobs/Freezing 和 ui/StatusPane。星形粒子复用现有 specks/star 图块。护盾采用径向渐变，放射光束使用顶点渐变。
- [龙息范围](../scripts/world/items/WandCone.cs)与[喷火时序](../scripts/ui/spd/SpdDungeonCanvas.Magic.cs)参照 items/potions/exotic/PotionOfDragonsBreath、mechanics/ConeAOE、Ballistica 和 effects/MagicMissile。沿用现有火焰粒子与音效。
- [状态计数与详情](../scripts/ui/spd/HeroEffectText.cs)、[状态栏](../scripts/ui/spd/DungeonPage.Hero.cs)及[回合结算](../scripts/simulation/buffs/BuffRules.cs)参照 ui/BuffIndicator、actors/buffs 下 FlavourBuff、Barkskin、ArcaneArmor、Healing、Bleeding 及 items/BrokenSeal.WarriorShield。沿用现有图标、位图字体与三语词条。
- [卷轴选择](../scripts/ui/spd/DungeonPage.Scrolls.cs)、[升级预览](../scripts/ui/spd/DungeonPage.Upgrades.cs)和[装备颜色](../scripts/ui/spd/EquipmentGlow.cs)参照 windows/WndUpgrade、items/scrolls、items/Stylus、sprites/ItemSprite.Glowing、装备附魔与刻印定义以及 ui/InventoryPane、QuickSlotButton。
- [战斗反馈](../scripts/ui/spd/DungeonPage.Feedback.cs)与[角色动画](../scripts/ui/spd/SpdDungeonCanvas.Actors.cs)参照 sprites/CharSprite、MobSprite、MissileSprite，effects/EmoIcon、MagicMissile.SlowParticle、Pushing、Splash 及 items/wands/WandOfBlastWave。警觉与丢失目标的表现依据可见怪物的状态变化。
- [卷轴与附魔动画](../scripts/ui/spd/SpdDungeonCanvas.Scrolls.cs)、[种植与开箱](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)及[粒子运动](../scripts/presentation/effects/effect_motion.gd)参照 effects/Enchanting、Speck、PurpleParticle，plants/Plant、Sungrass，tiles/TerrainFeaturesTilemap 及 sprites/ItemSprite。复用现有图块、粒子和音效。
- [怪物表情](../scripts/model/dungeon/DungeonActorStates.cs)、[出手与倒地](../scripts/ui/spd/SpdDungeonCanvas.Actors.cs)和[命中粒子](../scripts/ui/spd/SpdDungeonCanvas.cs)参照 actors/mobs/Mob、effects/EmoIcon、sprites/CharSprite、GnollTricksterSprite、SentrySprite、WardSprite 及各精灵的 blood 方法。警觉和丢失目标随怪物行动切换，投镖在落点结算，守卫死亡立即淡出。
- [动作音效](../scripts/ui/spd/DungeonFeedbackAudio.cs)、[音量和延时](../scripts/ui/spd/SpdUiAudio.cs)及[使用物品](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)参照 actors/Char、actors/hero/Hero、actors/mobs/Mob、GreatCrab、Mimic、levels/traps、items 下的 wands、stones、scrolls、food 和 SPDSettings.SFXVol。使用项目现有音效在 4.0.4 桌面发行版和 Godot 录制独立音轨，以普通命中、突袭和挥空的实录振幅校准混音，保留用户的音量档位。
- [行走与追击](../scripts/ui/spd/DungeonPage.Input.cs)、[攻击按钮](../scripts/ui/spd/DungeonPage.ContextActions.cs)和[命中表现](../scripts/ui/spd/SpdDungeonCanvas.Actors.cs)参照 Hero.actAttack、Hero.checkVisibleMobs、HeroSprite、CharSprite、Camera.panFollow、CellSelector、AttackIndicator、Mob.act、SentryRoom、SentrySprite 和 Splash。用 4.0.4 发行版实录对照近战中头像变暗、击杀后切换目标、英雄受击及魔弹命中。
- [状态栏](../scripts/ui/spd/DungeonPage.Hero.cs)、[伤害预估](../scripts/simulation/combat/MobDamageForecast.cs)、[窗口](../scripts/ui/spd/MenuLayer.cs)和[拾取](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)参照 StatusPane、Buff.DOTbuff、Button、Window、ShadowBox、Toolbar.PickedUpItem、ItemSprite 和 Speck.COIN。燃烧伤害显示均值，不额外消耗战斗随机数。
- [环境表现](../scripts/ui/spd/SpdDungeonCanvas.Environment.cs)、[法杖光效](../scripts/ui/spd/SpdDungeonCanvas.Magic.cs)及[锥形范围](../scripts/world/items/WandCone.cs)参照 SewerLevel.Sink、PrisonLevel.Torch、Halo、HighGrass、MagicMissile 及 WandOfMagicMissile、WandOfFrost、WandOfLivingEarth、WandOfFireblast、WandOfRegrowth。魔弹的白色粒子数量按施法等级计算。
- [法杖详情](../scripts/ui/spd/DungeonPage.Items.cs)、[地面物品及哨卫](../scripts/ui/spd/DungeonPage.Inspect.cs)和[鉴定状态](../scripts/model/dungeon/DungeonModel.cs)参照 items/wands/Wand、DamageWand、WandOfWarding、WandOfFireblast、WandOfRegrowth、WandOfCorrosion、WandOfTransfusion 及 items/weapon/melee/MagesStaff。复用项目已有的三语词条。未鉴定的哨卫法杖只显示基础维持能量。
- [日志](../scripts/ui/spd/AdventureText.cs)和[施法提示](../scripts/system/dungeon/DungeonGameplaySystem.Wands.cs)参照 Wand.tryToZap、WandOfWarding.tryToZap、Char.attack、Mob.die、GameLog 和 GLog。区分维持上限、充能、无效落点和远处死亡。
- [陷阱演出](../scripts/ui/spd/SpdDungeonCanvas.CellEffects.cs)、[发射与命中](../scripts/ui/spd/DungeonPage.Feedback.cs)和[警报及落石粒子](../scripts/presentation/effects/effect_motion.gd)参照 levels/traps 下的 OozeTrap、BurningTrap、ChillingTrap、AlarmTrap、RockfallTrap、GrippingTrap、WornDartTrap、PoisonDartTrap、SummoningTrap 和 TeleportationTrap，以及 effects/Speck、Splash、Wound。使用项目内图集和实际触发事件，陷阱自身不输出物品炸弹的爆炸日志。
- [弹窗文字](../scripts/ui/spd/SpdTypography.cs)、[物品详情](../scripts/ui/spd/DungeonPage.Items.cs)和[选择窗口](../scripts/ui/spd/DungeonPage.ItemOptions.cs)参照 RenderedTextBlock、IconTitle、WndInfoItem、WndInfoBuff、WndUseItem 及 WndOptions，复用现有字体、配色和界面倍率。
- [选人](../scripts/ui/spd/HeroSelectPage.cs)、[换层](../scenes/ui/panel/dungeon/interlevel.tscn)、[英雄页签](../scripts/ui/spd/DungeonPage.Hero.cs)和暂停按钮以 4.0.4 build 937 桌面版简中、960×600、2 倍界面实测为视觉参照。[存档](../scripts/ui/spd/TitlePage.Saves.cs)跟随项目字体偏好，[弹出背包](../scripts/ui/spd/DungeonPage.Inventory.cs)沿用 HUD 的 ItemSlot 位图角标。复用现有字体、图标和阴影资源。
- [存档行](../scenes/ui/menu/start_menu/save_slot.tscn)的楼层和等级对照 4.0.4 的 StartScene.SaveSlotButton，使用项目已有的 PixelScene.pixelFont 位图数字，居中后下移一个逻辑像素。职业名和保存时间仍跟随字体偏好。
- [排行榜](../scripts/ui/spd/RankingsView.cs)对照 4.0.4 的 RankingsScene.Record 与 WndRanking 中的 ItemSlot，名次、楼层、等级及装备角标复用同一套位图数字。记录说明使用 7 号正文，按胜负和行号配色，第十一条不标名次。统计页数值仍使用正文样式。
- [背包](../scripts/ui/spd/DungeonPage.Inventory.cs)、[炼金指南](../scripts/ui/spd/DungeonPage.AlchemyGuide.cs)和[日志备注](../scripts/ui/spd/DungeonPage.JournalNotes.cs)参照 WndBag、InventoryPane、AlchemyScene、QuickRecipe、Notes.CustomRecord、Notes.KeyRecord 与 ScrollingGridPane。货币、数量和楼层角标复用已有位图字体，带文字的标题和按钮使用项目的对话框字体。
- [英雄预览](../scripts/ui/spd/HeroPreview.cs)、[设置](../scripts/ui/menu/settings_menu/SettingsMenu.Localization.cs)和[键位](../scripts/ui/menu/settings_menu/SettingsMenu.Bindings.cs)参照 WndHeroInfo、TalentsPane、WndSettings、OptionSlider 和 WndKeyBindings。列表按项目要求隐藏滚动条，保留 ScrollPane 每格 10 个逻辑像素的滚轮步长和触摸滑动。
- [局内图鉴](../scripts/ui/spd/DungeonPage.Journal.cs)和[图鉴网格](../scripts/ui/spd/MenuLibrary.Catalog.cs)对照同一发行版的四个分组和两处滚动末尾。戒指、卷轴和药剂各占一行，收集数按跨局发现统计，本局已鉴定图标使用当前存档的外观。
- [鉴定演出](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)及[被动鉴定日志](../scripts/ui/spd/AdventureText.cs)参照 Ring、Wand、ScrollOfIdentify、ScrollOfDivination、StoneOfIntuition 和 ShardOfOblivion。普通鉴定不额外飘字，主动鉴定按来源触发问号粒子。
- [物品名](../scripts/world/items/ItemInstance.cs)、[法杖角标](../scripts/ui/spd/DungeonPage.Hud.cs)、[图鉴](../scripts/ui/spd/MenuLibrary.Catalog.cs)、[升级预览](../scripts/ui/spd/DungeonPage.Upgrades.cs)和[卷轴升级](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)参照 Item、Wand、13 种具体法杖、MagesStaff、WndJournal、WndUpgrade、MagicalInfusion 和 ScrollOfUpgrade。对照 4.0.4 发行版的名称、状态、说明和升级数值，沿用已有本地化资源。
- [背包底色](../scripts/ui/spd/DungeonPage.Hud.cs)、[详情标题](../scripts/ui/spd/DungeonPage.Items.cs)、[快捷栏](../scripts/ui/spd/DungeonPage.cs)和[卷轴日志](../scripts/ui/spd/AdventureText.cs)参照 InventorySlot.item、WndInfoItem、Wand.actions、QuickSlotButton、ScrollOfIdentify 与 ScrollOfUpgrade。实玩 4.0.4 桌面发行版，分别打开 13 种法杖的已鉴定和未鉴定详情，核对哨卫法杖升级、施放、鉴定和空杖选取目标时的反馈。
- [装备说明](../scripts/ui/spd/DungeonPage.EquipmentInfo.cs)、[戒指、饰物和神器](../scripts/ui/spd/DungeonPage.AccessoryInfo.cs)及[物品详情](../scripts/ui/spd/DungeonPage.Items.cs)参照 Weapon、MissileWeapon、Armor、Ring、Trinket、Artifact、Bomb、Pasty、Blandfruit、Waterskin、WndInfoItem 和 WndUseItem。复用项目已有三语词条和图标，按鉴定状态和英雄属性显示数值。
- [物品升级](../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)、[职业选择](../scripts/ui/spd/DungeonPage.Quests.cs)、[神器使用](../scripts/ui/spd/DungeonPage.Artifacts.cs)和[物品转化](../scripts/ui/spd/DungeonPage.Conversions.cs)参照 ScrollOfUpgrade、WndUpgrade、WndChooseSubclass、WndChooseAbility、ChaliceOfBlood、TimekeepersHourglass、HolyTome、Alchemize 和 BeaconOfReturning。实玩 4.0.4 桌面发行版，核对未鉴定戒指及皮甲升级前后、圣杯自伤提示、面具与皇冠二次确认、连续转化和投掷空水袋的反馈。
- [锁链选格与落点](../scripts/system/dungeon/DungeonGameplaySystem.ArtifactTargeting.cs)、[链节和牵引](../scripts/ui/spd/SpdDungeonCanvas.Magic.cs)及[演出顺序](../scripts/ui/spd/DungeonPage.Feedback.cs)参照 items/artifacts/EtherealChains、mechanics/Ballistica、ui/QuickSlotButton、effects/Chains、effects/Pushing、tiles/DungeonTilemap 和 items/Item.throwSound。复用 ethereal_chain、miss 和 chains 资源。4.0.4 实机核对快捷栏瞄准、取消、充能提示、拉取敌人和牵引自身。
- [神器选项与幽灵换装](../scripts/ui/spd/DungeonPage.Artifacts.cs)、[探查范围](../scripts/system/dungeon/DungeonGameplaySystem.Foresight.cs)和[使用动作](../scripts/ui/spd/SpdDungeonCanvas.Interactions.cs)参照 items/artifacts 下 Artifact、DriedRose.WndGhostHero、TalismanOfForesight、MasterThievesArmband、CloakOfShadows、TimekeepersHourglass、SkeletonKey、HornOfPlenty、SandalsOfNature、UnstableSpellbook、HolyTome、ChaliceOfBlood 和 AlchemistsToolkit，以及 effects 下 CheckedCell、SpellSprite、Splash 和 particles/ShadowParticle。复用已登记的图集、音效及三语词条。
- [专用袋](../scripts/world/items/HeroBelongingsState.cs)、[地面容器存档](../scripts/persistence/RunSaveCodec.cs)及[背包页签](../scripts/ui/spd/DungeonPage.Inventory.cs)参照 items/bags/Bag、Item.onThrow、InventoryPane 和 WndBag。实玩 4.0.4 桌面发行版，点开四种袋内首格，核对放下、扔出，以及装有两粒阳春草种子的绒布袋落地后取回的结果。
- [手动瞄准](../scripts/ui/spd/SpdDungeonCanvas.Input.cs)和[弹道选格](../scripts/cqrs/dungeon/ProjectileAim.cs)参照 DungeonTilemap.screenToTile、CellSelector.onClick、QuickSlotButton.autoAim 与 Ballistica。实玩 4.0.4 桌面发行版，核对三格墙旁直点老鼠、点老鼠后方第三格黑区以及点到地图边界外的弹道和碰撞位置。
- [回合时间盘](../scenes/ui/panel/dungeon/status_pane.tscn)和[状态栏刷新](../scripts/ui/spd/DungeonPage.Hud.cs)参照 StatusPane、BusyIndicator、Icons.BUSY、CircleArc 和 Actor.now。复用已有图标，按模拟时间显示剩余扇形。实玩 4.0.4 桌面发行版，逐帧核对等待、走一步、拳套连续两击以及半回合时的叠色与清空时机。
- [超力惩罚](../scripts/world/items/EquipmentRules.cs)、[攻击和移动耗时](../scripts/system/dungeon/DungeonGameplaySystem.cs)及[投掷耗时](../scripts/system/dungeon/DungeonGameplaySystem.Throw.cs)参照 Weapon.baseDelay、Armor.speedFactor、Hero.getCloser、Char.spend、Item.cast、MissileWeapon.castDelay、ForceCube.castDelay 与 Shuriken.castDelay。实玩 4.0.4 桌面发行版，核对未鉴定长剑和鳞甲在不同力量下的耗时、伤害强化后恰好两回合的空盘，以及苦无投向空地和角色的差异。
- [穿脱装备、镐击与闪避](../scripts/system/dungeon/DungeonGameplaySystem.cs)参照 EquipableItem.doUnequip、KindOfWeapon.doEquip、MeleeWeapon.execute、Armor.doEquip、Armor.hasGlyph 和 Hero.defenseSkill。诅咒与力量不足提示沿用已有简中文案。实玩 4.0.4 桌面发行版，核对巨剑、板甲各级降需前后和连续动作的时间轮，以及寒冷换武器、驱魔压制迅捷刻印时的耗时。
- [升级预览](../scripts/ui/spd/DungeonPage.Upgrades.cs)和[物品快照](../scripts/cqrs/dungeon/DungeonSnapshotTypes.cs)参照 WndUpgrade、ClassArmor、Weapon.level 与 Armor.level，按职业甲继承的阶数和已知的注能等级计算升级前后力量需求。
- [楼层提示与手册](../scripts/ui/spd/DungeonPage.Journal.cs)、[钥匙排列](../scripts/presentation/HudKeyDisplay.cs)和[进层日志](../scripts/ui/spd/AdventureText.cs)对照 Shattered Pixel Dungeon 4.0.3（`0fbf411d`）的 MenuPane、KeyDisplay、Icons、GameScene、Notes、WndJournal、ScrollingGridPane 及 Key。沿用已收录的楼层图标、菜单图集和本地化文本。另用 4.0.4 桌面发行版核对进层、楼层说明、拾取和开锁。
- [盲区伏击与飘字](../scripts/ui/spd/SpdDungeonCanvas.cs)参照 Shattered Pixel Dungeon 4.0.3（`0fbf411d`）的 Mob.defenseProc、Surprise、CharSprite、GameScene 与 FogOfWar。使用 4.0.4 桌面发行版逐帧核对高草后方的已探索暗区、未探索区域和可见目标。
- [法杖命中音效](../scripts/ui/spd/DungeonFeedbackAudio.cs)参照同版 WandOfMagicMissile、WandOfFrost、WandOfLivingEarth 和 WandOfCorruption 的 onZap。以施法结算中的命中、冻结和守卫状态选择已有音效。
- [投武飞行](../scripts/ui/spd/CombatVisualRules.cs)和[画布绘制](../scripts/ui/spd/SpdDungeonCanvas.cs)参照 Shattered Pixel Dungeon 4.0.3（`0fbf411d`）的 MissileSprite.setup、Item.cast 和 HeavyBoomerang.CircleBack。对照 4.0.4 发行版盗贼向右及左下投掷飞刀的画面，核对刀尖朝向和镜像。
- [职业初始物品](../scripts/world/items/HeroBelongingsState.cs)、[六格快捷栏](../scripts/world/items/HeroQuickSlotsState.cs)和[快捷栏显示](../scripts/ui/spd/DungeonPage.cs)参照同版 HeroClass.initHero、QuickSlot.SIZE、MeleeWeapon、Toolbar 和 QuickSlotButton.enableSlot。4.0.4 发行版盗贼新局依次放暗影斗篷、三把飞刀和水袋。旧七格存档的兼容转换由本项目实现。
- [液金](../scripts/world/items/AlchemyItems.cs)的快捷栏操作参照 4.0.4 的 LiquidMetal.defaultAction 和 QuickSlotButton。点按时打开与背包「修复」相同的投掷武器选择界面。
- [职业背包与快捷栏](../scripts/ui/spd/DungeonPage.Hud.cs)和[物品图标粒子](../scripts/ui/spd/ItemIconEmitter.cs)参照 Shattered Pixel Dungeon 4.0.3（`0fbf411d`）的 HeroClass.initHero、Generator.Category.order、Waterskin、Armor.emitter、Speck.RED_LIGHT、MagesStaff.StaffParticle 和各法杖的 staffFx。对照 4.0.4 发行版战士、法师、女猎手、决斗家和牧师新局的装备、物品顺序及点按反馈。
- [刺剑弓步刺](../scripts/system/dungeon/DungeonGameplaySystem.Rapier.cs)和[武技入口](../scripts/ui/spd/DungeonPage.Items.cs)参照同版 Rapier.lungeAbility、MeleeWeapon.execute、status、Charger 和 HeroSprite.jump。4.0.4 发行版对照两格外选敌、前进一格攻击与充能变化。
- [牧师法术选格](../scripts/ui/spd/DungeonPage.Artifacts.cs)、[光弹](../scripts/ui/spd/SpdDungeonCanvas.Magic.cs)和[照明光晕](../scripts/ui/spd/SpdDungeonCanvas.Environment.cs)参照同版 HolyTome、GuidingLight、MagicMissile.LIGHT_MISSILE、CharSprite、TorchHalo、HolyWeapon 和 HolyWard。对照 4.0.4 发行版神圣法典三个初始法术的选格、命中、装备发光与充能。
- [入层与行动顺序](../scripts/system/dungeon/DungeonGameplaySystem.cs)和[离层冷却](../scripts/persistence/RunSaveCodec.cs)参照 Shattered Pixel Dungeon 4.0.3（`0fbf411d`）的 Actor.init、process、fixTime、Level.beforeTransition、Char.spend、Hero.rest 和 Hero.die。用 4.0.4 发行版对照等待、投石惊醒、急速、残废、寒气、螃蟹追击和往返楼层。离层时保存相对冷却，当前层仍用现有队列。
- [怪物近战](../scripts/system/dungeon/DungeonGameplaySystem.Multiplicity.cs)、[武器耗时](../scripts/world/items/EquipmentRules.cs)和[镜像优先级](../scripts/system/dungeon/DungeonGameplaySystem.WandSummons.cs)参照同版 Statue.canAttack、Statue.attackDelay、Thief.attackDelay、Weapon.baseDelay、Weapon.reachFactor、Char.speed 与 MirrorImage。覆盖雕像持械、盗贼反击和恐惧逃跑。
