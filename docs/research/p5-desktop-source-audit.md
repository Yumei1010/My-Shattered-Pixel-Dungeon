# P5 桌面 UI 与输入源码复查

2026-12-21 · Codex 只读研究 · 战士、下水道、键鼠、全尺寸界面。原版 [4.0.3](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6) 对照项目 dev `90e9e54`。Java 行号相对[源码地图](source-map.md)的 C 根，只有 PointerArea 在 S 根。C# 默认相对 [scripts/ui/spd](../../scripts/ui/spd)。沿用[首轮清单](desktop-ui-gaps.md)的 T、S、H、D 编号。

[P5-05 R1](../acceptance/reports/P5-05.md) 的九组交叉覆盖开局、移动、投石、保存与续玩。以下记录源码分支和旧图能证明的差异。复测步骤尚未在两端执行，原验收记录不变。

## P5-08 投石预查

2026-12-26 · Codex 交接预查 · `c88a9e2`，产品 `809f9ad`。[P5-07 已通过](../acceptance/reports/P5-07.md)。[P5-08](../work-packages/phases/p5.md#p5-08) 为 Ready。本节更新下表基于旧提交的 D4a、D5b 判断，仅覆盖 A-01 的两条入口和对应对照。未改 P5-08 产品，未作整包验收。

原版仓库桌面版 4.0.4 build 937 和 Godot 4.8 .NET，Linux X11，简中、960×600、2×。两端从标题进入独立战士测试槽。取 `p503_items.py` 的 test 与 multiple，配平原版的楼层地形、位置、目标和投石。第 1 层宽 33，英雄 1037，生命 20，时间 0，投石 3 枚。近鼠 1041，生命 1，双敌组另有远鼠 1075，生命 8。两只均可直接投中且不在近战范围。两端水袋分别为 0/20、5/20，全程未操作水袋。

### D4a 远敌与快捷栏

原有 `p503_items_smoke.gd --multiple` 先手点远敌，再查下次瞄准。这里从无攻击记录的存档起步。双敌直接按 1、1，两端均杀死近鼠、远鼠未损血。另起同一前态，Tab 后按 1 均框选 1075，再按 1 均投出一枚、耗时 1、近鼠未损血。按演员编号追踪远鼠，原版 32 号到 1074 剩 7，Godot 3 号仍在 1075 剩 4。选中身份一致，随机伤害与后续移动有差异。单敌直接 1、1 也通过。

`af78b40` 后 [CycleVisibleEnemy](../../scripts/ui/spd/DungeonPage.ContextActions.cs) 已写入上次瞄准目标，[FindProjectileTarget](../../scripts/ui/spd/DungeonPage.cs) 优先使用该身份。保留 Tab 正例，遮挡和目标死亡需要另测。

### D5b 背包来源格

从新局面左击投石 (609,517)，选择扔出 (838,563)，看到来源和敌人的黄框后执行下表操作。每行还原起点。原有 P5-03 样本在此处按 Esc，未核对再次点击。双端实际窗口输入另由 Godot 场景按生产回调复跑，核对请求、数量、来源、回合和提示。

| 样本 | 再次输入 | 原版 | Godot |
| --- | --- | --- | --- |
| same | 左键同格 | 投向 1041，剩 2 枚、时间 1 | 取消，仍为 3 枚、时间 0 |
| middle | 中键同格 | 同上 | 保留瞄准，未投出 |
| right | 右键同格 | 保留瞄准 | 取消瞄准 |
| alt | 左键口粮 (648,517) | 结束瞄准并打开口粮详情 | 仅结束瞄准 |
| tab-bag | 双敌先 Tab，再走同格左键流程 | 镜头保持居中远敌，投向 1075 | 详情打开时镜头已回到英雄。仍框选 1075，再点取消，未发请求 |
| escape | Esc | 取消，无消耗 | 一致 |
| empty | 左键空位 (720,517) | 保持瞄准，无消耗 | 一致 |

检查 [BindSlot 与 OpenItem](../../scripts/ui/spd/DungeonPage.Items.cs)。当前左键和右键进入物品入口时先调用 `CancelSelection()` 并提前返回。中键未接该入口。原版 `InventoryPane` 依据来源格和按键区分确认、忽略及换物品，见下方[背包与目标](#背包物品与目标)。复验须区分同一来源、其他物品、空位、无有效目标及换袋后的旧引用。此次未触及 B-01 的替代瞄点和失效分支。

私有包 `artifacts/p5/P5-08-preflight.zip`，SHA-256 为 `779e869a28f37a201acb9fcfe48b00d8a6fec2ff1b502824c80cc37668ec8fac`。在解压目录打开 index.html 查看黄框与末态。按 README 从仓库根目录运行 run.sh，10 个场景均能完成采集。包内 `python3 -B verify/check.py` 对本轮记录复算退出 0。`python3 -B verify/check.py observations --target` 对照原版行为退出 1，报 same、middle、right、alt、tab-bag 五组。解压后另跑 `tab same`，前者通过，后者仍失败。关闭 empty 的 Java 窗口后，外部 X11 查询遇到一次已关闭的窗口，两个客户端均正常退出，操作后画面和存档完整。

## 最先复测的六条路径

默认战士存活、可行动、无弹窗、没有进行中的演出。每条从独立状态开始。先记录第一次分歧，再查位置、目标、消耗和下一次输入。项目业务时间与提交次数分开记录。

| 编号与最小操作 | 4.0.3 预期 | 项目当前路径 | 取证重点 |
| --- | --- | --- | --- |
| D7a · 有档、无挑战、非教程，Esc 打开菜单 | 设置、主菜单。回主菜单先保存 | 六项，含单击放弃。有效会话通过结束请求检查后直接发删槽与结束命令 | 先截全窗和控件范围。放弃路径仅用隔离副本，查主档、备份和续玩入口 |
| D5a · 站在空地，分别短按 F 和 I | 均切换右下背包，地图仍可操作，时间不变 | F 发 SearchAround，成功分支耗时 2.0。I 打开独立装备列表 | 分别截按下、松开，查背包与地图焦点、搜索事件和业务时间 |
| D2a · 普通地板，无草、植物、物品或楼梯，左点英雄 | 同格移动无法靠近，也无物可踩，直接 ready，不花时间 | 点自己走到 TriggerStairsOrWait，发 WaitTurn，正常耗时 1.0 | 与点时钟对照，记录敌人是否获得行动机会 |
| D2b · 一层，可达的下楼梯已知，无敌、无锁、无植物和物堆，站在两格外点一次出口 | 选中换层动作，走进过渡区后继续尝试下楼 | 选中行走目标，到达后清空目标，另示楼梯按钮。此时按 E 会尝试下楼，原版 E 进入查看 | 等到输入恢复再读楼层。另测已有可见敌人、途中见敌、脚下点楼梯 |
| D4a · 两个远敌均可直投且不可近战，先用 Tab 将镜头转到较远敌人，再按 1、1 | Tab 同步快捷栏和背包目标。有效时第二次按键向选中敌人确认 | Tab 只移镜头，只有敌人在近战范围内才变更攻击目标。瞄准优先上次命中或未命中的对象、近战目标、距离 | 确保轮换后所指与旧目标不同。逐步记敌人身份、黄框、落点和投石数量 |
| D5b · 右下背包左点投石，选扔出，有有效目标框时再左点同一背包格 | 由来源格确认自动瞄准 | OpenItem 先取消选择并返回。重复确认只接在快捷槽入口 | 与按 1、1 对照。右键同一格、换格和 Esc 分开测，查零次或一次提交 |

**D7a 依据。** `windows/WndGame.java:43–121` 按挑战和生死拼装按钮，内容宽 120，按钮高 20，间距 2。设置会先关闭本窗，教程禁回主菜单。项目 [DungeonPage.cs](../../scripts/ui/spd/DungeonPage.cs) 1162–1237、1304–1321。删档确认只在标题存档详情的另一条路径上。若保留扩展操作，建议把放弃移出常规暂停窗，并在执行前明确槽位和后果。

## 输入先到哪里

| 层级 | 原版入口与判断 | 项目核对点 |
| --- | --- | --- |
| 指针与按钮 | `noosa/PointerArea.java:57–124` 区分同一指针松开、移出松开、取消。`ui/Button.java:39–175` 只保留一个按下按钮，区分左、右、中键。绑定键也经过按下、计时、松开。长按阈值 0.5 秒，已处理长按会抑制短按 | [DungeonPage.Input.cs](../../scripts/ui/spd/DungeonPage.Input.cs) 209–257 的 BindHold 只覆盖部分鼠标按钮。DungeonPage.cs 351–475 在按下时派发并忽略 Echo。右键物品及快捷槽在按下时打开。试按下后移出再松开、失焦、长按后松开 |
| 窗口 | `ui/Window.java:68–81,212–225` 窗外点击走返回，按下 BACK 或 WAIT 调返回，窗口消费键事件。默认 Space 绑定 WAIT_OR_PICKUP，不能把它当 WAIT。`windows/WndTabbed.java:49–67` 松开 CYCLE 换页 | [MenuLayer.cs](../../scripts/ui/spd/MenuLayer.cs) 52–76 左键松开判窗外、Tab 按下切页。[SpdChromeWindow.cs](../../scripts/ui/spd/SpdChromeWindow.cs) 39–44、135–147 左键按下即关。两者只显式处理 Esc 返回。重测从窗内拖到窗外、Backspace、嵌套窗关闭后的同一次松键 |
| 窗口与选择 | `scenes/GameScene.java:1416–1479,1616–1653,1692–1711` 新窗口会取消行动或选格。展开背包时继承窗口偏移并约束边距。已有窗口和背包选物都阻塞地图。替换选格监听器会先回调旧选择为空 | DungeonPage.cs 916 判断介绍层及两类弹窗。地牢输入另查查看、瞄准、行走、休息、请求和演出。不能只按有没有弹窗判断地图能否接收输入 |
| 返回与打断 | `scenes/GameScene.java:1033–1037,1692–1704` 优先清行动或休息，其次取消选格，都没有才开菜单。`actors/hero/Hero.java:996–1011,1769–1774` 新敌人打断时可保留没走完的移动或楼梯动作 | DungeonPage.Input.cs 147–170、DungeonPage.cs 369–385、711–718 会清除行走目标。区分被发现的敌人打断与玩家主动取消，前者才选作测试恢复的样本 |

### 默认键位与上下文

原版键表见 `SPDAction.java:93–149`。项目入口见 DungeonPage.cs 351–475、[设置绑定](../../scripts/ui/menu/settings_menu/SettingsMenu.Options.cs) 44–59。下表补充首轮清单，已有快捷键按当前提交重新判断。

| 输入 | 原版 | 项目差异与复测 |
| --- | --- | --- |
| WASD、方向键、小键盘 | `scenes/CellSelector.java:250–348,356–424,464–484` 首键延迟、松开补步、合并方向并限制每轴一步，持续按住会在可行动时继续。灵敏度默认 3，对应 0.06 秒计时，见 `SPDSettings.java:306–311` | DungeonPage.Input.cs 93–119 一次按下解析一个方向。测 W 后紧接 D 再松开、长按走廊、选格中按方向键。记录第一格和松开后多走的格数 |
| E、Space、小键盘 5、Z | `ui/Toolbar.java:198–315` E 查看，再按或长按搜索。Space 或小键盘 5 优先脚下物堆或可踩踏对象，否则等待，长按休息。Z 直接休息 | E 在楼梯按钮可见时优先换层。Space 和小键盘 5 先查拾取按钮，否则 WaitOnce。脚下有植物时另测 Space 与鼠标点自己。Z 和长按时钟已有休息路径 |
| Q、C、Enter、Tab | `ui/AttackIndicator.java:190–212`、`ui/LootIndicator.java:61–76,99–129`、`ui/DangerIndicator.java:121–133` 分别为攻击、脚下物堆、轮换敌人 | 项目已接攻击和拾取。无可用拾取时 C 居中，Enter 可换层。无可轮换目标时 Tab 切背包。复测前先移开镜头、清空脚下物品 |
| R、X | `ui/ResumeIndicator.java:46–47,79–99` 按 lastAction 显示恢复。`ui/ActionIndicator.java:50–51,147–151` 有已注册动作且英雄就绪才执行 | 地牢按键分支无 R / X。先测有恢复目标的 R。X 需先找到范围内有效动作，空闲时按 X 不能证明缺陷 |
| F1–F5、1–6 | `ui/InventoryPane.java:672–697` 切可用袋页，必要时展开。`ui/QuickSlotButton.java:185–201` 绑定六槽 | 项目袋页靠鼠标，数字键处理到 7。第七格为空时隐藏，按 7 仍可打开绑定 |

**D2a、D2b 的业务证据。** `scenes/GameScene.java:1818–1824` 左点交给 Hero.handle。`actors/hero/Hero.java:1932–2019` 依格中对象决定操作，楼梯判断在锁和物堆之后。见 1440–1465 的 actTransition、1819–1822 的 getCloser、1025–1040 的 actMove。项目 DungeonPage.cs 613–690、997–1015 和 DungeonPage.Input.cs 126–170 分派和停止行走。[HeroIntent.cs](../../scripts/cqrs/dungeon/HeroIntent.cs) 112–113 与 [DungeonGameplaySystem.cs](../../scripts/system/dungeon/DungeonGameplaySystem.cs) 468–472、496–506 区分休息、等待和主动搜索的时间。

### 镜头与格子命中

- `scenes/CellSelector.java:54–169,223–245` 松开时依次检查英雄、怪物、物堆精灵，再回退瓦片。精灵必须实际重叠且横纵离格心各不超过 12 世界像素。右键另派，其余键走普通选择。拖动首次越过默认缩放乘半格时只记当前位置，后续才移动镜头。
- [SpdDungeonCanvas.Input.cs](../../scripts/ui/spd/SpdDungeonCanvas.Input.cs) 56–89、165–235 已有英雄、怪物和墙底纠正，未单独命中物堆精灵。中键短点被丢弃，拖动首次越界便计入从起点到当前位置的全量位移。2× 下试 15、16、17 客户区像素，分别看镜头首帧和松手是否选格。物堆需找实际跨格精灵再判断影响。
- `scenes/GameScene.java:1756–1779,1827–1915` 与 DungeonPage.Inspect.cs 146–195 主体顺序均为生物、物堆、植物、英雄、陷阱。原版右击要求 visited 或 mapped，项目画布判断可见或已访问。先核清已映射未到访的投影，再判定差异。保留同格多对象和伪装怪回归。

## 背包、物品与目标

同一个投石格在四种状态下有不同操作。看见目标框时，还要分清来源是背包格还是快捷槽。

| 起始状态 | 原版动作和去向 | 项目入口与差异 |
| --- | --- | --- |
| 普通背包 | `ui/InventoryPane.java:491–606` 左键开详情，右键开随鼠菜单，中键执行可用默认动作，长按有默认动作的物品自动绑槽 | [DungeonPage.Items.cs](../../scripts/ui/spd/DungeonPage.Items.cs) 22–37、287–345 接左键和右键。中键、长按缺对应行为。长按工具栏背包另应打开快速背包，项目 Hud 190 只绑定切换 |
| 正在选物 | `scenes/GameScene.java:1637–1653` 背包展开且无窗口时用原面板，否则开 WndBag。`ui/InventoryPane.java:120–153,331–393,534–545` 隐藏金币和能量，换成提示，过滤可选物品，可切袋。点外部或按非袋页键取消，长按看详情，右键忽略 | 右键快捷槽进入 DungeonPage.Modals.cs 212 起的绑定列表。测背包展开及收起各一次，记录提示位置、可选格、F2、Esc 与回到哪个袋页 |
| 背包格已标记目标 | `windows/WndUseItem.java:54–84` 从面板执行需瞄准的默认动作会进入背包瞄准。投掷武器默认扔出且启用瞄准，见 `items/weapon/missiles/MissileWeapon.java:73–74`。`ui/InventoryPane.java:408–435,504–530,558–605` 同格左键或中键确认，右键忽略，左点异格结束标记后继续处理新格 | 项目 Items 290 先执行 CancelSelection，来源标记只用于显示。见 D5b，另测右击是否误取消 |
| 快捷槽已标记目标 | `ui/QuickSlotButton.java:85–130,318–372,394–402` 再按同槽先验直射，再按格号遍历目标两格内能命中的替代瞄点，找不到则尝试目标原格 | DungeonPage.cs 761–787、859–912 过滤直线不通的敌人，确认传入敌人所在格。遮挡时记录被选敌人、请求瞄点与实际碰撞格，不能只核对数量 |

- **D4a 的目标来源。** `actors/hero/Hero.java:1745–1767` 在原目标失效等条件下更新目标。`ui/DangerIndicator.java:121–133` 轮换先更新快捷目标，再看能否近战。`ui/QuickSlotButton.java:394–402` 将目标交给血条和背包。项目 [DungeonPage.ContextActions.cs](../../scripts/ui/spd/DungeonPage.ContextActions.cs) 103–123、142–153 将攻击反馈和手动轮换分开处理。测试要让上次攻击、最近敌人和手选对象能区分开。
- **自动绑定。** `ui/QuickSlotButton.java:261–284` 从左到右选首个空槽或同一物品所在槽，全满时回到首槽。`QuickSlot.java:40–47` 先清除重复绑定。长按快捷槽本身则打开选物。快速背包另见 `ui/Toolbar.java:319–355`、`windows/WndQuickBag.java:67–83,99–121`，普通可用物品短点执行，长按看操作窗。
- **付费取消。** `items/scrolls/InventoryScroll.java:39–77,115–145` 首读未知、非匿名卷轴会先识别并取下一份，取消后确认窗屏蔽返回。放弃才耗阅读时间，继续则重选。项目 DungeonPage.Scrolls.cs 46–80、DungeonPage.cs 333–337 使用 PendingScroll 重开。重点复测第二次 Esc，区分停留确认、回到重选和实际放弃，查数量、耗时及读档后是否仍待选。
- **物品笔记。** `ui/ItemJournalButton.java:47–108` 装备、法杖、饰品按实例找笔记，其他物品按类型查找。新笔记接受最多 50 字符，确认后重开来源详情。`ui/RightClickMenu.java:88–111` 也有该入口。项目 Items 309 关闭当前层并打开单局日志。复测两件同类装备、同种消耗品、取消、重开及续玩。需要检查笔记状态和存档能力。

## 人物、日志、炼金和死亡

| 页面 | 原版约束 | 当前实现与应补样本 |
| --- | --- | --- |
| D6 人物 | `windows/WndHero.java:66–130` 记住属性、天赋、状态上次页签，再按 H 返回。天赋可升级时先显示详情，点升级才调用回调，见 `ui/TalentButton.java:111–132`、`windows/WndInfoTalent.java:66–88` | [DungeonPage.Hero.cs](../../scripts/ui/spd/DungeonPage.Hero.cs) 63–125、151–195 已有三页和二次确认，每次 Select(0)。测 H → 天赋 → 详情 → Esc → H → H，核对返回和点数 |
| D6 日志 | `windows/WndJournal.java:144–225` 页签顺序为笔记、指南、炼金、图鉴、徽章，记上次页，再按 J 返回。`ui/MenuPane.java:327–358` 闪烁提示可直接定位页面 | DungeonPage.Modals.cs 14–44 为统计、页面和识别表的单窗。标题的 MenuLibrary.cs 10–36 另有四页。复查 J 与右上书本，分别带未读提示、无未读提示，检查落点 |
| D1 冒险消息 | `ui/GameLog.java:59–125,144–164` 按颜色和行数合并相邻消息，全尺寸模式对最新条之前的内容按五行预算裁剪，newLine 断开合并 | DungeonPage.cs 1074–1098 将 RecentLogs 与本地提示逐条换行拼接。测一次拾取、连续同色、异色、切语言与续玩。已保存的简中句子需要考虑历史显示策略 |
| D5 炼金 | `scenes/AlchemyScene.java:171–193,318–361,470–491,979–1017,1078–1096` 可切并排指南。点已有材料先退回再开选物，长按看详情。F / I 对首个空位，R 重填上次配方，仅首项可合成时 C / Enter 可制作，清空按钮启用时绑定 BACK | DungeonPage.Alchemy.cs 119–203、212–251 用弹窗、材料数组和配方预览。点已有材料只移除。测替换后取消、长按、单配方与多配方、重复、能量不足，分清预览和真正扣料 |
| D8 死亡 | `scenes/GameScene.java:763–776,1547–1599` 先分复活和死亡。死亡横幅随透明度显出新局、菜单。菜单经 WndGame 增加重开与排行，重开预选原职业 | DungeonPage.cs 1025–1027、1162–1169、1257–1302 为结算窗，重选或回标题，Esc 可重开。测复活待选、最终死亡、关闭后地图查看、重开职业及槽位 |

## 标题到进局

| 编号 | 4.0.3 源码路径 | 当前项目 |
| --- | --- | --- |
| T1 欢迎与标题 | `ShatteredPixelDungeon.java:49`、`scenes/WelcomeScene.java:86–87,148–170` 按版本、教程、空槽与既往局数分流。`scenes/TitleScene.java:149–168,224–232` 无档进选人，有档进列表，长按直达仅调试版 | project.godot 14 直接进标题。保留首次启动、版本变化、常规无档三个前置状态。Steam 旧图首行全宽，别把源码支持按钮直接列为漏项 |
| T2 二级页 | `scenes/RankingsScene.java:86–124,356–359` 有记录时生成可点行。`scenes/JournalScene.java:149–218` 提供四类浏览。TitleScene 177–210、388–391 分流排行、日志、关于、新闻 | TitlePage.cs 235–314 和 MenuLibrary.cs 10–36 已接四页日志，排行固定空态，新闻为本地内容。优先对照有记录的排行与返回，平台新闻单列 |
| T3 续局 | `scenes/StartScene.java:89–165` 列出已有局及首个空槽，排序写入偏好。`windows/WndGameInProgress.java:54–155` 显示力量修正、护盾、累计金币和种子，确认删除后重进列表 | TitlePage.Saves.cs 15–16、57–60、136–166、191–205 按进程记排序，详情显示有效力量单值、HP、金币余额和十进制种子，删完最后一槽关闭列表。见 [RunPersistenceSystem.cs](../../scripts/system/persistence/RunPersistenceSystem.cs) 611–629。测有盾、已花金币、排序后重启、仅剩一槽删除 |
| S1 设置 | `windows/WndSettings.java:390–426,685–739` 含界面模式、缩放、改键及移动长按灵敏度。`windows/WndKeyBindings.java:357–369,444–490,502–539` 处理多键与冲突 | SettingsMenu.Options.cs 30–59 展示固定键位说明。若调整键位，同步检查实际输入、设置说明、按钮悬停和快捷提示 |
| H1–H3 职业 | `scenes/HeroSelectScene.java:415–457,596–609,639–683` 未解锁给提示，重复选择开详情。自定义种子有胜利或调试条件，并查重。`windows/WndHeroInfo.java:83–141` 后两页受徽章或调试条件控制 | HeroSelectPage.cs 170–186、219–250、305–321 和 HeroPreview.cs 62 保留六职业预览与四页详情。每日、挑战、改名未绑定动作。职业和平台进度依赖与页面排版分开列 |
| H3 种子 | `utils/DungeonSeed.java:51–146` 优先解析九字母种子码，再处理数字和普通文本 | HeroSelectPage.cs 371–390 使用整数或文本散列。可用 AAA-AAA-AAB 与 1 复核输入是否等价。普通种子显示、输入解析、地图生成是三项独立检查 |
| H4 进局 | `scenes/InterlevelScene.java:81–96,279–358` 按模式和区域决定介绍。横屏正文上限 180，继续高 22。折叠后松键先恢复 | DungeonPage.Hud.cs 246–325 已处理折叠和本页按键配对。保留 R1 的孤立松键回归。续局、普通下楼和死亡重开需分别计时 |

## 布局复核与旧图实测

证据来自本机 `artifacts/p5/P5-05-R1/`。Steam 4.0.4 用 `steam/<尺寸>-<语言>/`，Godot 用 `godot/<尺寸>-<语言>/`。按 R1 记录将 Steam 整窗坐标减去 (1,31) 后对齐客户区，只比较固定 UI。两端种子和场景背景不同。

### D4 快捷栏左沿稳定偏右 2 个客户区像素

逐组读取 `aim.jpg` 和 `05-aim.png`。在客户区高 H 减 210、205、193、180 的四行，从客户区宽 W 减 392 扫到 W 减 312，取 RGB 三通道和首次大于 160 的 x。九组都是 2×，同组四行结果相同。这个阈值只用于本批暗背景样本。

| 客户区 | 语言 | Steam 左沿 x | Godot 左沿 x |
| --- | --- | --- | --- |
| 720×400 | 简、繁、英 | 370 | 372 |
| 1152×720 | 简、繁、英 | 802 | 804 |
| 1280×720 | 简、繁、英 | 930 | 932 |

原版 `ui/Toolbar.java:524–579,753–758` 按最后一个**可见槽**绘制末框。六槽宽 20 + 4×18 + 19 = 111，加搜索、等待、背包共 175。项目 [DungeonPage.Hud.cs](../../scripts/ui/spd/DungeonPage.Hud.cs) 197–227 只给索引 6 末框，DungeonPage.cs 1100–1105 空槽七隐藏，默认宽 20 + 5×18 + 64 = 174。右边对齐后左沿正好差 2 px。复测要补第一槽最左两列的按下与松开，已有截图只能证明画面偏移。

第七槽由 [HeroQuickSlotsState.cs](../../scripts/world/items/HeroQuickSlotsState.cs) 42 定义，[法杖回归](../../tests/godot/staff_actions_smoke.gd) 72、104 使用它。布局按可见序列计算首尾，旧绑定、耗尽占位及数字键 7 的处理单独验证。不要靠删存档字段修边框。

### 其他可定位的视觉差异

| 样本 | 观察和依据 |
| --- | --- |
| 英文小窗 `warrior.jpg` / `02-warrior.png` | 原版 Warrior 与项目 warrior，正文分别为七行和四行。HeroSelectScene 429–447 先以宽 80 排版，压到开始按钮才逐次加 10。HeroSelectPage.cs 155–157 固定宽 110，234 直接使用资源名。复测时一起放入最长种子提示 |
| 英文小窗 `menu.jpg` / `09-pause.png` | 原版居中两行红按钮，项目有标题、关闭、六行和全屏遮罩，背景冒险消息仍为简中。对照 D7a。已验证末项可点不能说明入口和层级一致 |
| 英文小窗 `details.jpg` / `11-details.png` | 原版全大写等级职业标题、Gold Collected、字母种子，项目大小写混排、Gold、数字种子。两图金币都为零，字段语义据 T3 源码确定 |
| 简中默认窗瞄准图 | 投石数量、水袋余量和力量需求的徽标字形、占宽不同。`ui/ItemSlot.java:113–170,234–301` 分开布局状态、额外信息和等级，含最后一次耐久警示。项目 [item_slot.tscn](../../scenes/ui/component/dungeon/item_slot.tscn) 40–50 与 Hud 445–463 共用一个 Badge。补测已升级且有力量要求的装备、仅余一次耐久的投掷物 |

**下一组尺寸选 960×600，明确设为 3×。** `scenes/PixelScene.java:75–80,112–151` 全尺寸按 360×200 限制最大默认缩放，这个窗口最高 2×。项目 MenuWidgets.cs 20–22、MenuLayer.cs 30–31 按 320×190 可取 3×，Hud 62–73 又限制到 2×。由此推算背包和物品详情可能跨比例，需在普通入口量取实际缩放。另保留 720×400 的背包展开与收起，`scenes/GameScene.java:970–976` 和 Hud 79–88 均预期相差 100 客户区像素。

## 后续对齐顺序

1. 先用隔离档复跑六条最小路径。优先处理删档、误耗时间和换层。将[现有路线](../../tests/godot/sewer_goo.tsv)第 32、100、145、183 行的 E 解释为测试中的换层步骤，修改生产默认键之前先准备等价操作。
2. 按窗口、选物、选格和空闲状态统一分配按键，分别记录按下、松开、长按、失焦。保留[投影契约](../contracts/dungeon-view-session-v1.md)中的会话、请求和旧快照检查。手势层只决定输入交给谁，耗时、目标有效性、消耗和可恢复动作由业务层判断。
3. 将布局检查从中心点扩展到首尾边框、字体、页签恢复、缩放切换和内容状态。新增样本记下来源格、对象身份、第一处差异、业务时间与取消后第一条有效输入，按 [P5 实机流程](../work-packages/phases/p5.md#skydive-实机流程)补录。

本轮未新开 Steam 或 Godot，未执行删除或改变个人存档。未逐项核对全部物品、平台服务、手柄、移动端、动画帧或音频。以上研究不改变 P5 包状态，也未领取 P6。
