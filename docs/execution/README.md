# 协作与交付

## 当前交接

2027-01-01 · `refactor` · [P6 已收尾](../work-packages/phases/p6.md)。按用户决定停止历史补证，保留旧报告的适用范围。开发自测和复用依据见[核心操作](../work-packages/phases/p6.md#p6-02)。本次只调整文档和验收规则。

- **下一项 [P7-01](../work-packages/phases/p7.md#p7-01) Ready，尚未开始。** 先盘点启动、会话与背包选物链路，确定节点归属、主线程、信号释放和回退方式。P7-02 再做实际迁移。按[当前任务表](../work-packages/README.md#当前任务与专项材料)取范围。
- 代码起点 `3cc2d122`，产品 `46569b32`。核对时远端 `d62d4c3d`，前次推送遇 GitHub 邮箱验证。先确认本地历史与工作区，不要用远端覆盖未推提交。`901ada78`、`3cc2d122` 含后续测试修订，最后一批独立复核未完成，不能引用为整包通过。

### 前次交接 · P6 历史审计

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接 `7b5dd0c4`，产品 `46569b32`。先核北京时间、活动进程、分支与远端祖先。本机有已验证待推提交，GitHub 要求验证邮箱，最近回读 `d62d4c3d`。先读待推历史，只允许普通快进。

- [现版交互和图形](../acceptance/reports/P6-01-desktop47.md)补 40 组物品、11 组反馈及音频事件、双轮九组合、22 组输入和首层入口。现版 7 个输入场景回标题后少一次摘要完成，保留业务通过及收尾缺口。
- [日志第一批](../acceptance/reports/P6-01-logchecks.md)拦下原先漏报的 107 个异常。下一批核标题摘要完成、P5-10 标记时序、P5-06 取消与回标题，再补历史图形退回和现版 08/09 集成。
- 继续保留 Windows 正式窗口、P3-10 原环境、P5 双端与旧材料[边界](submissions/P6-01.md#p6-01-b-退回清单)。未进入 P6-02、03。

### 前次交接 · FAST-003 现版与历史 P5-03

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接 `cd1cf73d`，产品 `46569b32`。先核北京时间、并发、分支、待推提交、实际远端与祖先，仅在同一历史上快进。

- [FAST-003 现版源工程](../acceptance/reports/P6-01-currentfast.md)实跑七路、8 局、1,640 次英雄请求，49 个反例均拒绝。独立审计全部路线，另实跑冷启和首领。仅五份桌面快照变化，均是黏咕球进入绒布袋。Windows 旧驱动与正式窗口仍缺。
- [P5-03 历史](../acceptance/reports/P6-01-bag.md)四项退回均复现，终版业务通过。旧版 40 个交互样本首轮仅 34 个收齐请求且结束干净。保留补测、外置等待及天赋旧脚本异常。
- 后续核 P5-04 至 10 现有原件、实机条件和日志错误漏判。P5-07 [旧集成 R12](../acceptance/reports/P6-01.md#p5-07-旧集成-r12)的指定输入与日志已复验，主线 R3 独立列项。P3-10 原环境及[其余缺口](submissions/P6-01.md#p6-01-b-退回清单)仍阻止冻结。

### 前次交接 · P4-01 至 P5-02 历史复验

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接 `f78288ed`，产品仍为 `46569b32`。本批只补历史独立复验。先检查时间、工作树、远端与祖先关系，若本地领先，先核对待推历史，避免覆盖已验证的本地交接。

- P4 历史分项已补 [遭遇和返层](../acceptance/reports/P6-01-encounter.md)、[特殊房和任务](../acceptance/reports/P6-01-interaction.md)、[Goo](../acceptance/reports/P6-01-goo.md)、[存读与复活](../acceptance/reports/P6-01-restore.md)。旧引擎会话报错与 Windows 正式驱动仍单列。
- P5 历史补 [导航与退出](../acceptance/reports/P6-01-navigation.md)、[HUD 与拾取](../acceptance/reports/P6-01-hud.md)。保留多槽退出 139、幽灵重入句柄异常和缺少的实机对照。现版三次幽灵对照未见同错。
- 接续核现版 FAST-003、P5-03、P5-06 及其余平台材料。Windows 正式驱动与原环境 P3-10 仍缺。按[退回清单](submissions/P6-01.md#p6-01-b-退回清单)分项判定，P6-02 至 04 和 P7 未开放。

### 前次交接 · P3-02 涂药镖合堆

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。基于 `d62d4c3d`，`98cef674` 修订[三语穿戴日志](../acceptance/reports/P6-01-wear.md)，`46569b32` 修复[涂药镖合堆和回收](../acceptance/reports/P6-01-dart.md)，`e586d542` 修复测试拒绝输入时的提前退出。`b667c483` 的[触控测试](../acceptance/reports/P6-01-touch.md)按实际时间等待回合和表现。旧档未存的二次命中负耐久无法精确恢复。

- 先核北京时间、并发、工作区、远端与祖先。已补 P1-02 至 07、FAST-002、P2-01 至 05、P3-01 至 09 的分项复核，范围按各报告。新补 [P3-07 炼金](../acceptance/reports/P6-01-alchemy.md)和 [P3-09 审计](../acceptance/reports/P6-01-nine.md)。P3-10 的[逐抽诊断](../acceptance/reports/P6-01-draws.md)仅解释 Linux 七处分歧。
- 接续 P4 历史重放与 P5 桌面交互。现版 FAST-003 源工程需核对当前战斗、生成、存读及物品变化的影响。Windows 正式驱动、同环境 P3-10、P5 同版双端证据仍按[退回清单](submissions/P6-01.md#p6-01-b-退回清单)补齐。P6-02 至 04 和 P7 未开放。

### 前次交接 · P3-03 地图取点回放

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。基于 `1aee5d55` 的[物品脚本](submissions/P6-01-aim.md) `51d4c6ff` 改用真实格心，核龙息方向，修复法师选杖与异步等档。见[指定提交复验](../acceptance/reports/P6-01-aim.md)和 [P3-08 历史任务与金库](../acceptance/reports/P6-01-quest.md)。旧桌面退出异常保留。

- 接力先核北京时间、并发、工作区、远端和祖先。P3-02 尚有涂药镖合并、回收、转移和耐久续用的失败输入，P3-05 英繁穿戴提示已复现。两组修订分别按指定提交复核。
- P3-07 炼金继续复核金库退出和 R1。P3-09 重放历史双构建与 JVM 审计。已补 P1-02 至 07、FAST-002、P2-01 至 05、P3-01、03 至 06、08 的分项证据，具体结论与未覆盖项按各报告。
- Windows FAST-003 / P4-04、P3-10 同环境差分及 P5-04 至 10 同版双端材料仍见[退回清单](submissions/P6-01.md#p6-01-b-退回清单)。P6-02 至 04 和 P7 仍未开放。

### 前次交接 · P3-03 露珠和花瓣堆序

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。在 `188412bb` 上修复[露珠和花瓣堆序](submissions/P6-01-order.md)，产品 `cd2b9a00` 已按提交[独立复核](../acceptance/reports/P6-01-order.md)。另补 [P3-04 法杖和戒指](../acceptance/reports/P6-01-magic.md)历史 A/B 规定玩法和存读复核，首次冰霜魔杖切场景异常仍保留。

- 接手先查北京时间、并发、工作区、远端和祖先。接续 P3-03 与 P3-04 脚本。英雄偏离画布中心，点击需按真实格投影。星花、塞壬之歌、羊群符石、蜂蜜罐与两种炸弹已复现误投或拒绝。龙息旧断言虽通过，但实际下方起火，需验证方向。法师背包的实验室法杖在第三格，旧脚本点了第四格。
- P3-02 继续返工残损涂药镖合堆与回收。P3-05 继续查英繁穿戴日志。P3-07、08 仍按各自实际回执续做。历史单人项已补 P1-02 至 07、FAST-002、P2-01 至 05、P3-01、04、05、06 的分项复核，边界见各报告。P3-03 保留同格以外的待核项。
- Windows FAST-003 / P4-04、P3-10 同环境差分及 P5-04 至 10 同版双端材料仍见[退回清单](submissions/P6-01.md#p6-01-b-退回清单)。P6-02 至 04 与 P7 仍未开放。

### 前次交接 · P3-05 神器显示

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。在 `e0ea306c` 上交接三项。产品截至 `96675936`，复核归属、旧版失败、输入与回退见各报告。

- [黄金莲与涂药飞镖](../acceptance/reports/P6-01-lotus.md) 按 `67a0b052` 复核投击、下一击、详情和存读。P3-02 的另一个反例是两堆残损涂药镖合堆少返普通镖，含黄金莲保护后拾回。复查双方耐久、满包溢出、迟到请求、快捷栏与读档，不能据首击正确签收合堆。
- [饰品](../acceptance/reports/P6-01-trinket.md) 历史 A/B 限 `ddbb62cb` 上的受控范围，脚本退出另验 `a8031a8b`。[神器](../acceptance/reports/P6-01-names.md) 历史 A/B 与 `96675936` 显示返工分列。历史单人项已有 P1-02 至 07、FAST-002、P2-01 至 05、P3-01、05、06 的分项复核，仍按各报告范围。
- 接手先核北京时间、并发、工作区、远端及祖先。P3-03 的露珠及 P3-05 的花瓣在新落地和合堆时都应沉到同格下方。星花回放也要按实际格心核对取消、踩踏与投掷。已发现旧引擎若干脚本输出 PASS 仍有退出泄漏或续局异常，需按版本和错误分别复核。
- 继续 P3-02、03、04、07、08 的历史和增量核验。另查英语界面仍用中文的通用穿戴成功日志。Windows FAST-003 / P4-04、P3-10 同环境差分及 P5-04 至 10 同版双端材料见[退回清单](submissions/P6-01.md#p6-01-b-退回清单)。P6-02 至 04 及 P7 仍未开放。

### 前次交接 · P2-03 战士规则

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。在 `aa078575` 上完成 [P2-03 战士返工](submissions/P6-01-warrior.md)。产品 `19dda743` 已按指定提交[独立复核](../acceptance/reports/P6-01-warrior.md)。

- 接手先查北京时间、并发、工作区、远端及祖先。先核对 P3-04 黄金莲与 P3-02 涂药飞镖。resume_bomb 在 `47bd5171` 的 Zap、Throw 和存读实测 7 项中 3 错。+5 黄金莲下致盲镖首击剩余耐久应约 66.666，实测 49.999。两次取整改为在保护效果之后一次取整，复验枪套、戒指、无莲花对照和腐莓镖。两批共用投掷文件，后者必须基于战士修订。
- [历史表](submissions/P6-01.md#p6-01-a-逐包追溯)的单人项已补 P1-02 至 07、FAST-002、P2-01 至 05、P3-01 的分项材料，范围按各报告。P3-02、05、06 已有部分重放，逐一检查回执再续做。Windows FAST-003 / P4-04、P3-10 同环境差分及 P5-04 至 10 同版双端材料见[退回清单](submissions/P6-01.md#p6-01-b-退回清单)。P6-02、03、04 和 P7 仍未开放。
- P3-05 展示另有独立退回，核对圣杯与钥匙的日志名、时光沙漏材料键和升级提示。P3-06 冒烟曾打印 PASS 后报资源未释放，应核对正常关闭流程与引擎错误。只有取得对应提交的独立结论才能签收。

### 前次交接 · P3-01 物品与四袋收纳

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `14f04e10` 集成 [P3-01 四袋收纳](submissions/P6-01-bags.md)。`47bd5171` 已完成[独立复验](../acceptance/reports/P6-01-bags.md)。液金快捷绑定跨药剂带、重启和移回主包保持不变。

- 接手先查北京时间、并发、工作区、远端及祖先。P2-03 复核为 Rework。resume_bomb 已复现屏障衰减、双盾及招架盾耗尽激怒、临时投掷的失明叠加与阵营判定、纹章冷却取整差异。以独立反例复验修订，补存读和受影响的战斗、投掷链。另已复现 P3-04 黄金莲与 P3-02 涂药镖的交互差异。+5 黄金莲下投致盲镖，首击后剩余耐久应约 66.666，实测 49.999。按原版核对取整位置、起终点与魔法筒袋。并行核对 P3 其他历史单人项，按新产品增量补测。
- [退回清单](submissions/P6-01.md#p6-01-b-退回清单)的 Windows FAST-003 / P4-04、P3-10 同环境差分、P5-04 至 10 同版双端原始材料仍未齐。P6-02、03、04 和 P7 未开放。

### 前次交接 · P1-02 R9 至 R15 和 P2-05

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接手 `87c8f08a`。产品变更 `ddbb62cb` 将液金成功修复对齐为零回合。到 `311a7c28` 的 [P1-02 R9 至 R15](submissions/P1-02-R9-R15.md) 经[独立复核](../acceptance/reports/P1-02-R9-R15.md)，334 条与 68 排除的参考资料通过。[P2-05](submissions/P6-01-lab.md) 的开发入口及正式隔离已[独立复验](../acceptance/reports/P6-01-lab.md)。本批仅推 refactor，未冻结。

- 接手先查北京时间、并发、工作区、远端及祖先。P3-01-A 扩展物品收纳需返工。resume_consumables 在 `ddbb62cb` 复现四种袋子未接入黏咕球、金属碎片、液金、树脂、刻笔与炸弹。按四个 canHold 同步收纳、商店、界面与存读，验证满包、跨袋与落地。resume_bomb 另报 P2-03 液态意志、盾耗尽激怒叠加、临时投掷致盲及纹章冷却边界差异，待命令链及存读复核。候选变更需核受影响路径。
- [退回清单](submissions/P6-01.md#p6-01-b-退回清单)中其余历史包、Windows FAST-003 / P4-04 正式包、P3-10 同环境差分及 P5-04 至 10 同版双端原始材料仍待复核。P6-02、03、04 和 P7 未开放。

### 前次交接 · P1-02 R7、R8

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接手 `09028f91`。本批 [P1-02 R7、R8](submissions/P1-02-R7-R8.md) 在 `195d7202`、`44ba3640` 完成 66 个余项与治疗飞镖关联字段的[独立复核](../acceptance/reports/P1-02-R7-R8.md)。本批产品保持 `5008d7dd`。

- 接手先核北京时间、并发、实际工作区、远端与祖先关系。P1-02-A 余 177 条，按 P3-07 炼金 29、P3-08 杂项 33、P3-03 消耗品 115 继续。前两组已查到返工项。液金修复成功在移植版多耗一回合，原版 LiquidMetal.onSelect 只播操作动画。须验证 P3-07 结算、P5-08 的取消与存读。清单和产品分开验。
- [P1-02-B](../acceptance/reports/P1-02-R3-R4.md) 沿用已验结论。Windows FAST-003 正式包、P3-10 同环境差分、其余历史复验和 P5-04 至 10 同版双端材料仍按[退回清单](submissions/P6-01.md#p6-01-b-退回清单)补齐。P6-02 至 04 及 P7 未开放。

### 前次交接 · P1-02 R6

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接手 `9a0b89f5`，参考修订 `944a26e7`，产品仍为 `5008d7dd`。无待接手的未提交文件。

- 第 4 项 [P1-02 R6](submissions/P1-02-R6.md) 处理完 R5 退回的 31 条非近战资料。r6_artdev 修订神器，Dot 主任务修订其余装备并集成，r6_semantics 和 r6_refs 分别完成[原版及下游复验](../acceptance/reports/P1-02-R6.md)。P1-02-B 沿用 [R3、R4](../acceptance/reports/P1-02-R3-R4.md)。
- 接手先核北京时间、并发、工作区、实时远端与祖先关系。按[剩余范围](submissions/P1-02-R6.md#历史范围与下一批)继续 P1-02-A。R2 变更 91 条记录，含 90 个动作集合和治疗飞镖说明。另 243 条按主责拆分，先核 P3-01 的 5 个背包条目。仅修复明确退回项，按提交复验。完成语义和双向引用后再进 [P2-05](../work-packages/phases/p2.md#p2-05)。
- Windows FAST-003 正式包、P3-10 同环境差分、其他历史复验与 P5-04 至 10 同版双端材料仍待补。详见[退回清单](submissions/P6-01.md#p6-01-b-退回清单)。P6-02 至 04 及 P7 未开放。

### 前次交接 · P1-02 R5

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。接手 `a8c254a4`，参考资料和核验工具更新到 `4f70d66f`。产品仍为 `5008d7dd`。无待接手的未提交文件。

- 第 4 项 [P1-02 R5](submissions/P1-02-R5.md) 完成历史 91 条动作增量复核。r2_weapons 退回并复验近战 35 条及嬗变校验器，r2_actions 复核非近战 56 条及 P3-09 本次引用。r2_impl 修订近战资料、校验器与回归。Dot 主任务同步 33 条卸装限制，集成和自测。
- 开始先核北京时间、工作区、并发、实时远端和共同历史。按[明确退回清单](../acceptance/reports/P1-02-R5.md#非近战资料返工)处理 P1-02-A，优先把 13 个神器的菜单、执行条件、耗时、充能和来源分开核实，再查 12 个戒指、5 件普通甲与灵能短弓。只修被退回的参考资料及受影响的测试和下游表。每批按提交重放，区分旧观测差异与本批差异。
- 复验剩余 31 条后，继续核对 [P1-02](../work-packages/phases/p1.md#p1-02) 的其余 243 条记录，复用已核实的 [R3、R4 分项](../acceptance/reports/P1-02-R3-R4.md)。核对语义和双向引用后再进入 [P2-05](../work-packages/phases/p2.md#p2-05)，详见上次交接。Windows 正式包 FAST-003、P3-10 同环境差分、其他历史复验及 P5 双端证据仍待补。P6-02 至 04 和 P7 保持未开放。

### 前次交接 · P2-04 环境与跨层交互

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `5f067453` 接手，产品更新至 `5008d7dd`。无待接手的未提交文件。

- 第 4 项 [P2-04 环境与跨层交互](submissions/P6-01-environment.md) 的 A、B 已在修订版[独立复核通过](../acceptance/reports/P6-01-environment.md)。p204_a 退回并复验单瓶羽落扣时和蜂蜜罐跨层释放守蜂，p204_b 复核失败重试、守蜂占格与返层。p204_v 实施修订和 `28f1b701` 的存读重试测试，Dot 主任务补物品回归及集成。多瓶羽落的实例语义留给 P3-07 复核。
- p204_b 退回并[复验长按等待样本](../acceptance/reports/P6-01-environment.md#p5-06-a-01-与-b-01) `4108e83a`，p204_v 修正样本，Dot 主任务同步开发说明。无头输入 22/22，托管 Release 3,304/3,304、Debug 3,846/3,846。
- 接手先核对北京时间、工作区、并发、真实远端和共同历史。进入 [P2-05 开发入口](../work-packages/phases/p2.md#p2-05) 前，优先补[前置 P1-02](../work-packages/phases/p1.md#p1-02) 的历史独立性。[R3、R4](../acceptance/reports/P1-02-R3-R4.md) 只签收所列分项。依照 [R2 报告](../acceptance/reports/P1-02-R2.md) 复查 `4048f4f`、`7575844` 与当前清单，核对 23 个条目的 24 个缺失动作、91 条行为差异、其余条目语义与双向引用，复用已核实的 B 组证据。分批记录实际覆盖。
- P2-05 另需核对 [FAST-002](../acceptance/reports/P6-01-fast002.md)、[P1-06](../acceptance/reports/P6-01-placement.md) 和 [P1-07](../acceptance/reports/P6-01-boss.md)。按[历史记录](../acceptance/reports/P2-05.md)回放 `3b6f80c`、`ec3f2da` 和当前产品的配置拒绝、投放、随机及存档隔离。
- Windows 正式包 FAST-003、P3-10 同环境差分、其余历史独立复核及 P5 双端原始材料仍待补。保留[早期开发档边界](../acceptance/reports/P6-01-boss.md#旧档兼容边界)。P6-02 至 04 和 P7 尚未开放。

### 前次交接 · P2-02 战斗与状态结算

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `6103c8c7` 接手，产品更新至 `8a71c9d3`。无待接手的未提交文件。

- 第 4 项 [P2-02 行动、战斗与状态](submissions/P6-01-combat.md) 的 A、B 在修订版[独立复核通过](../acceptance/reports/P6-01-combat.md)。p202_a 退回并复验隐身攻击，p202_b 退回并复验等待期间退场的攻击者。p202_v 实施产品修订和 `8d5ac497` 的双攻击回调测试，Dot 主任务补回归并集成。第五层 Boss 路线存读前后 364 行与上一批记录一致。
- 接手先核对北京时间、工作区、并发、真实远端和共同历史。Linux 下一项可按[历史报告](../acceptance/reports/P2-04.md)复核 [P2-04 环境与跨层交互](../work-packages/phases/p2.md#p2-04)。前置 P2-02 与 [P1-06](../acceptance/reports/P6-01-placement.md) 均已独立复核。比较 `a883b20`、`2c49ddb` 与当前产品，按种子 40406 检查关闭的门作为唯一落点、淤泥落水和浮空到期打断。再核对拒绝、返层和存读。
- Windows 正式包 FAST-003、P3-10 同环境差分、其余历史独立复核及 P5 双端原始材料仍待补。保留[早期开发档边界](../acceptance/reports/P6-01-boss.md#旧档兼容边界)。P6-02 至 04 和 P7 尚未开放。

### 前次交接 · FAST-002 串行通知与存读

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `ef07516b` 接手，产品更新至 `3ca4097a`。无待接手的未提交文件。

- 第 4 项 [FAST-002](submissions/P6-01-fast002.md) 的 A、B 在修订版[独立复核通过](../acceptance/reports/P6-01-fast002.md)。fast2_a 退回并复验取消通知越序。fast2_v 实施修复和 `decc93ae` 的双档保存回归，Dot 主任务补查询顺序回归并集成。fast2_save 独立复核首写故障及保存，fast2_b 的前期记录只作引用。
- 接手先核对北京时间、工作区、并发、远端和共同历史。Linux 下一项可按[历史记录](../acceptance/reports/P2-02.md)复核 [P2-02 行动、战斗与状态](../work-packages/phases/p2.md#p2-02)。前置 FAST-002 和 [P2-01](../acceptance/reports/P6-01-creation-warrior.md) 已有独立结论。比对 `b69cfb6`、`b78b847` 和当前候选的冰冻与麻痹、失明视野、治疗叠加和重复完成，按 ACT、COMBAT、BUFF、TURN 核对耗时与事件。
- 仍需 Windows 正式包 FAST-003、P3-10 同环境复跑、其余历史独立复核和 P5 双端材料。保留[早期开发档边界](../acceptance/reports/P6-01-boss.md#旧档兼容边界)。P6-02 至 04 和 P7 尚未开放。

### 前次交接 · 第五层生成与存读

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `63a48f47` 接手，产品更新至 `1d4a28e0`，无待接手的未提交文件。

- 第 4 项 [P1-07 第五层生成与存读](submissions/P6-01-boss.md) 的 A、B 和返层测试 `13fb8012` 已[独立复核](../acceptance/reports/P6-01-boss.md)。boss_a 复核原版生成与返层测试，boss_b 退回并复验第五层错行、额外楼梯和楼梯错位。boss_v 实施测试和产品修订，Dot 主任务补损坏档用例并集成。
- `334b0cb8` 四份合成槽可续玩。更早的 `7f0eb5c` 没有悲伤幽灵，四份样本在指定起点就无法跨期加载。详见[兼容边界](../acceptance/reports/P6-01-boss.md#旧档兼容边界)。保留此差异，未放宽任务校验，未签收早期开发版迁移。
- 接手先核北京时间、工作区、并发、远端及共同历史。Linux 可继续 [FAST-002 业务一致性与存读](../work-packages/phases/p2.md#fast-002)，前置 [FAST-001](../acceptance/reports/FAST-001.md) 已独立通过。按[历史报告](../acceptance/reports/FAST-002.md)复核 `fc2a9ea`、`36c5ada` 和当前产品，核对串行查询、TURN-01 至 09、首写故障、SAVE-01 至 04 及种子 112233 的六个调度反例。
- 有 Windows 环境时优先补 FAST-003 正式包和 P3-10 同环境差分。其余历史独立复验与 P5 双端原始材料待补。P6-02、P6-03、P6-04 和 P7 尚未开放。

### 前次交接 · 一区实体与任务放置

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `a137928d` 接手，产品更新至 `3dc49768`。无待接手的未提交文件。

- 第 4 项 [P1-06 一区实体与任务放置](submissions/P6-01-placement.md) 的 A、B 和隔离测试 `98a9e3e9` 已[独立复核](../acceptance/reports/P6-01-placement.md)。placement_a 和 placement_b 发现幽灵可能把任务怪放到植物房的植株或原始桥区上。placement_v 实施修订，Dot 主任务补选格、存读回归并集成，两名复核者在指定提交重放通过。320 层受控初始放置结果逐字节相同。接任务时跳过违规格可能改变后续抽取，已生成的任务怪保留原位。
- 继续前核对北京时间、并发、工作区、远端及共同历史。Linux 可接 [P1-07 第五层生成与存读](../work-packages/phases/p1.md#p1-07)，前置 [P1-05](../acceptance/reports/P6-01-paint.md) 已补核。按[历史报告](../acceptance/reports/P1-07.md)核对 `7f0eb5c` 及当前候选，重放 JVM 种子 1000–1127 的四种竞技场，核对新局到第五层、封层和战后存读，以及把 32×34 改成 34×32、保留 1,088 格的损坏副本应被拒绝。FAST-002 可另行独立复核。
- 有 Windows 环境时优先补 FAST-003 正式包和 P3-10 历史 Temurin 21.0.13.1 的 45 层差分、34 组反例。其余历史复验和 P5 双端实证仍待补。P6-02、P6-03、P6-04 和 P7 尚未开放。

### 前次交接 · 受控绘制与地形派生

2026-12-30 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `14535e1f` 接手，产品保持 `23cc4da3`，无待接手的未提交文件。

- 第 4 项 [P1-05 受控绘制与静态地形](submissions/P6-01-paint.md) 的 A、B 和新增测试 `a084455f` 已[独立复核](../acceptance/reports/P6-01-paint.md)。p105_grid_v 实施测试，Dot 主任务集成，p105_paint_check、p105_grid_check 分别核对绘制和地形。四图 4,000 次变更可在仓库重放。另按 p105_paint_check 退回修正[标题动画终态检查](submissions/P6-01-paint.md#附带返工--标题页冒烟) `98e73f78`。未改游戏或存档。
- 接手先核北京时间、并发、工作区、远端及共同历史。Linux 可接 [P1-06 实体与任务放置](../work-packages/phases/p1.md#p1-06)，前置 P1-05 和 [P2-01 R2](../acceptance/reports/P6-01-creation-warrior.md#p2-01-r2--accepted) 均已补核。按[历史报告](../acceptance/reports/P1-06.md)复查 0–63 的 320 层和 `ba59692` 对种子 0 首层奖励回调重入的修复。P1-07、FAST-002 可独立补核。具备历史 Windows 环境时优先补 FAST-003 正式包和 P3-10 同环境差分。其余历史复验和 P5 双端实证仍待补。P6-02、P6-03、P6-04 和 P7 尚未开放。

### 前次交接 · 楼层布局与重试

2026-12-29 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。本轮从 `07fd5b18` 接手，产品保持 `23cc4da3`。无待接手的未提交文件。

- 第 4 项 [P1-04 房型选择与布局重试](submissions/P6-01-layout.md) 的 A、B 已[独立复核](../acceptance/reports/P6-01-layout.md)。layout_replay 和 Dot 主任务实施[扩展重放](../development.md#楼层创建与布局复验) `47a88552`，layout_review 复核两版与工具，layout_coverage 复核房型和拓扑。普通层记录到受控门位。产品和存档未改。
- 接手先核时间、并发、工作区和远端共同历史。Linux 可接 [P1-05](../work-packages/phases/p1.md#p1-05) 的受控绘制与 GRID-03 局部更新，核对[区域、四向水晶房、迷宫和 4,000 次地形变更](../acceptance/reports/P1-05.md)。独立支线可补 FAST-002。具备原 Windows 环境时优先复跑 FAST-003 正式包和 P3-10 差分。其他历史证据和 P5 双端材料仍待补齐。P6-02、P6-03、P6-04 与 P7 尚未开放。

### 前次交接 · 楼层创建与战士规格

2026-12-29 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。从 `11afea3c` 接手，产品仍为 `23cc4da3`。本轮只改 V 工具、R 规格、参考数据和交接文档，无待接手的未提交文件。

- 第 4 项新增 [P1-03 和 P2-01 的 A、B 独立结论](../acceptance/reports/P6-01-creation-warrior.md)。creation_replay 与 Dot 主任务[实施和集成](submissions/P6-01-creation-warrior.md)，floor_independent、warrior_independent 分别复核。楼层扩展工具 `86155ef4` 重建 128 个根种子 × 5 层。战士规格 `f8aa1745` 修订普通攻击、初甲和窃贼逃脱。历史单人记录保留。回放采用隔离数据，无真机结论。
- 接手先核对时间、并发、工作区、远端和共同历史。具备对应 Windows 环境时优先补 FAST-003 正式包和 P3-10 的 45 层差分及 34 组反例。Linux 可接 [P1-04](../work-packages/phases/p1.md#p1-04) 的布局 A/B，核对[旧留出集](../acceptance/reports/P1-04.md) 64–191 的 512 层、互斥和重试。本轮 640 条创建记录停在布局前。也可补 [FAST-002](../work-packages/phases/p2.md#fast-002) 后再按依赖核对 P2-02。P1-02 其余说明、P3 其余物品、P5 双端实证等仍待补核。P6-02、P6-03、P6-04 与 P7 尚未开放。

### 前次交接 · 物品证据与备用口粮

2026-12-29 · `refactor` · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。本轮从 `6e65b322` 接手。产品候选已更新至 `23cc4da3`，后续本轮登记仅含文档。原审计索引仍锁定 `334b0cb8`。本轮无待接手的未提交文件。

- 第 3 项已解决。[目录修订](submissions/P1-02-R3-R4.md) `2ca79c58`、`82cc63f3` 由 item_rework、item_sources_r4 与 Dot 主任务实施，review_catalog_r3 和 review_p309_refs [独立复核](../acceptance/reports/P1-02-R3-R4.md)。另订正五个可用物品的参考数据。第 4 项的历史单人记录保留原归属。
- [备用口粮联动](submissions/P3-ration.md)由 ration_fix 与 Dot 主任务实施、集成，ration_boundary 和 ration_compat [独立复核](../acceptance/reports/P3-ration.md)。相对 `334b0cb8`，产品代码只增加备用口粮给暗影斗篷充能的逻辑，存档格式不变。Debug 3,812、Release 3,270、7 项场景冒烟、P5-08 的 5 次进程检查和受控旧档续玩均通过。重建本批须用含 `23cc4da3` 的版本，旧现场仅供对照。
- 接手时先查时间、写入者、本地状态和远端 `refactor` 的共同历史。如有交互式 Windows 和匹配的工具链，优先补 FAST-003 正式包与 P3-10 原环境验证。Linux 可按[逐包清单](submissions/P6-01.md#p6-01-b-退回清单)继续第 4 项，先以 [P1-03](../work-packages/phases/p1.md#p1-03) 的根种子、生成计划与失败恢复，或 [P2-01](../work-packages/phases/p2.md#p2-01) 的固定职业样本独立复跑 A/B。两者的前置均为已验收的 P1-01。P1-02 其余说明、P3 其余物品、P5 双端原始材料仍需分项补核。P6-02、P6-03、P6-04 和 P7 尚未开放。

### 前次交接 · FAST-003 桌面源工程

2026-12-29 · refactor · [P6-01-B](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序) **Blocked**。本批处理第 1 项的桌面源工程工具，产品仍为 `334b0cb8`。从 `3f3555e2` 到 `503233d9` 仅改 V 工具和测试，随后登记文档。用户指定只推送 refactor，其他分支不动。

- Dot 主任务与 desktop_ref、route_diagnosis 负责[实施与自测](submissions/FAST-003-desktop.md)。review_desktop、review_paths、review_straight 的[复核边界](../acceptance/reports/FAST-003-desktop.md)按提交登记。现行源工程 7 条路线、9 项 Release 定向和 7 项冒烟通过，49 个证据反例拒绝。无待接手的未提交源码。本实例的原始证据在 `artifacts/p6/FAST-003-503233d9/`，新环境按[复现命令](../../tools/verify/fast_003/README.md#现行源工程)重建。
- 如有 Windows 交互桌面，优先适配旧 Win32 输入、菜单与正式包回放，再用同一桌面参考复核。P3-10 另需原 Windows Temurin 21.0.13.1 的双次生成与差分。Linux 源工程结果不可代签正式包。
- 当前 Linux 可继续第 3 项 [P1-02 排除说明](../acceptance/reports/P6-01.md#p1-02-物品证据)。先核对固定源码 0fbf411d，修正 ItemSlot$1 的宝箱图标说明及 RandomTrinket 的用途，检查元数据、派生目录和 [P3-09 排除表](p3_09/excluded.tsv)。保持 304 类、68 项排除及 334 个 ID 与实际行为不变。历史独立复核和双端原始材料继续按[清单](submissions/P6-01.md#p6-01-b-退回清单)补齐。P6-02、P6-03 尚未解锁。

### 前次交接 · P6-01 逐包审计

2026-12-29 · [P6-01](submissions/P6-01.md) [Blocked](../acceptance/reports/P6-01.md)。本次按用户指定仅在 `refactor` 接力。起点与当前产品均为 `334b0cb8`，前置历史产品 `aff97ff`，本轮审计和测试交付 `05d5df52`。后续登记提交仅改文档。接手时先回读远端分支并核对工作区、提交和祖先关系。

- Dot 主任务负责执行与交接。独立复核人及各自的提交、命令和判定见[复核报告](../acceptance/reports/P6-01.md)。A 追溯完成，B 退回补证。P1-02 路径、P5-04 首拍、P5-07 伏击与移动、P5-09 窗口测试已修订。历史单人验收与当前复验分列。
- 候选 7 个场景、Debug 3,802、Release 3,260、窗口 63 例通过。P3-10 的 Linux 参考摘要被原门槛拒绝，差异集中在 7 个秘密房物品。保留首错。无待接手的未提交源码，临时日志仅在当前实例的 `artifacts/p6/P6-01-334b0cb8/`。
- 下一轮先按 [B 退回项](../acceptance/reports/P6-01.md#p6-01-b-未决项和复验顺序)核对 FAST-003、P4-04 和 P5-06 操作定义，先测动作、路线和检查点的一致性。留出原 Windows 环境的正式复跑。其余可并行补齐独立证据。P6-02、P6-03、P6-04 与 P7 尚未开放。未合并或发布。

### 历史交接 · 两条开发线合并

后续开发和交接统一使用 `codex`，见[同步步骤](../development.md#开发分支)。本次合并保留 `codex/p510-desktop@406c49d` 的 P5 进度及后续修复，并纳入 `codex/integration@645fb95` 的输入、场景资源和导出工具改动。两个分支在 `9007908` 后并行，旧记录中的轮次和试装包版本须结合对应提交核对。

P5 已验收 10/10，[P6-01](../work-packages/phases/p6.md#p6-01) Ready。旧集成分支的 [R12 输入专项](submissions/P5-07.md#r12-慢帧与触摸打断) 单独保留原复验状态。Android test.15 基于合并前的 `406c49d`。

### 前次交接 · P5-10 R1

2026-12-27 · [P5-10 R1](../acceptance/reports/P5-10.md) Accepted。按用户授权，Codex 以原版 4.0.4 build 937 对照、直接修复并单人复验。分支 `codex/p510-desktop`，产品 `aff97ff`，[交付](submissions/P5-10.md) `b367413`。未合并、未推送。

- P5 通过 10/10。12 组双端、12 组控件、一区实玩和 648 组证据均已核对。Debug 3,584、Release 3,079、7 项冒烟、61 项关联测试、P5-07 至 P5-09 的复跑和离线核验通过。见[桌面实测](../research/p5-10-desktop.md)和[复跑说明](../development.md#p5-10-桌面组合复跑)。私有材料为 `artifacts/p5/P5-10-R1-linux.zip` 与 `P5-10-R1-review.html`。
- [P6-01 范围与差异审计](../work-packages/phases/p6.md#p6-01) Ready，尚未领取。已核对唯一前置、V 范围与 A、B 两组。下一步从路线图逐项核对 P1 至 P5 的实现、报告、证据及延期项。历史 Steam 原图缺失、单人复验归属、平台和同类复现边界须继续列明。移动端 test.4 早于 P5-09 R2 和本轮修复。

### 前次交接 · P5-09 R2 与 P5-10 开工前

2026-12-27 · [P5-09 R2](../acceptance/reports/P5-09.md) Accepted。按用户授权，Codex 使用原版 4.0.4 build 937 直接对照、修复并单人复验，覆盖五条 A、两条 B。分支 `codex/p509-windows`，最终产品与测试 `9dcc0ac`、[返工记录](submissions/P5-09.md#r2-返工记录) `efcca65`。未合并或推送。

- 33 组双端、59 个窗口用例、74 次启动、73 个损坏反例、8,194 个入口、46 次 P5-08 回放和 8 组关联双端通过。Release 3,054 项、Debug 3,558 项及 7 项冒烟通过。证据见 `artifacts/p5/P5-09-R2-linux.zip` 及 `P5-09-R2-review.html`。此前的移动端 test.4 早于此次最终修复。
- P5 通过 9/10。[P5-10 补充组合回归](../work-packages/phases/p5.md#p5-10) Ready，已核对唯一前置 P5-09、U V 范围和 [A-01、B-01](../acceptance/matrix.md#补充交互样本)及 [A-02、B-02](../acceptance/matrix.md#一区实录补充样本)。尚未领取。下一包需要复跑原九组、三尺寸三语、临界缩放、一区连续路线与死亡续玩，逐组回查证据。P6-01 等待 P5-10 通过。

### 前次交接 · P5-09 复验中途

2026-12-26 · [P5-09](submissions/P5-09.md) 保持 Submitted。用户授权 Codex 单人复验和直接修复，本轮按用户要求提前收尾。分支 `codex/p509-windows`，产品与回归代码截至 `9bb158f`，未合并或推送。P5-08 已签收，P5 已通过 8/10，P5-10 仍为 Planned。

- 对照原版发行版后修复了选人天赋解锁与灰显、教程镜头、欢迎页按钮和天赋预览。中间版 `29cdce1` 的 `artifacts/p5/P5-09/accept3` 通过 59 例、74 进程、335 张图。关窗复跑有一次引言折叠未及时隐藏继续按钮，`dbda627` 改为等待实际状态，尚待重复压测。
- 英文开局种子 `00000457F49BC226` 拾书时曾显示中文并飞向背包。按原版 Guidebook、Key、MenuPane 与 GameScene 的分流修复拾取和升级提示。修复后同档拾取与读页通过，指南和钥匙飞向日志，金币飞向背包。见同目录 `flight-red`、`flight-green`、`key-turn-red`、`key-turn-green` 及 `logs/test-pickup.log`。新版本 PlayerProgressTests 44 项及定向窗口 3 例、5 进程、37 张图通过。
- 从 `9bb158f` 干净副本按[复跑说明](../development.md#p5-09-窗口复跑)重跑双配置全量、冒烟、窗口与负例、关窗和上游受影响链路，补原版双端拾取对照，汇总七项报告。此前的 `accept4` 与跨包回放未确认完成，旧版结果不计入最终签收。R1 包保留原样。

### 前次交接 · P5-09 首次交付

2026-12-26 · [P5-09 窗口、导航与视觉布局](submissions/P5-09.md) Submitted。Codex 在 `codex/p509-windows` 从 `a8f26c6` 接续，产品 `5502b31`，复核脚本 `beb5439`，交付 `32c2f23`。七项自测含 28 组双端键鼠、59 个窗口用例、74 个实际进程、4,097 个首局种子、46 次 P5-08 回归及 Release 3,047 / Debug 3,551 项。工作区 `artifacts/p5/P5-09-R1-review.html` 与 `P5-09-R1-linux.zip` 保存对照和复跑材料。无待交付代码，未合并或推送。

用户已授权 Codex 对本包直接修复和单人复验。按[复跑说明](../development.md#p5-09-窗口复跑)使用全新副本，重新操作仓库发行版和本项目，逐项记录 A-01 至 A-05、B-01 与 B-02。P5 已通过 8/10，P5-10 仍为 Planned。

### 前次交接 · P5-08 R2 与 P5-09 领取

2026-12-26 · [P5-08 R2](../acceptance/reports/P5-08.md) Accepted，报告 `022c17e`，最终产品 `a03e42c`。Codex 按用户授权以原版仓库发行版对照，直接修复并单人复验。31 组双端操作、46 次场景、5 种尺寸、31 个反例、14 次炼金关窗、4 条长路线及 Release / Debug 测试通过。工作区 `artifacts/p5/P5-08-R2-review.html` 和 `P5-08-R2-linux.zip` 保留私有复验材料。无合并或推送。

[P5-09 窗口、导航与视觉布局](../work-packages/phases/p5.md#p5-09) Ready。已核对唯一直接前置 P5-08、U D S V 范围和[七条 A/B 用例](../acceptance/matrix.md#补充交互样本)。由 Codex 接续，先列进度、平台、旧档与战士一区边界，再按原版实测处理。P5 通过 8/10，P5-10 保持 Planned。

### 前次交接 · P5-08 首次交付

2026-12-26 · [P5-08 背包、选物与瞄准](submissions/P5-08.md) Submitted。Codex 负责实现与开发自测，分支 `codex/p508-inventory` 从 `fb73c17` 接续，产品至 `40cd467`，测试至 `b0a4643`，交付报告 `e86e056`。六条 A/B 用例均完成自测。原版仓库 4.0.4 build 937 与 Godot 的 31 组对照、46 次 Godot 场景、5 组手册布局、Release 2,976 项及 Debug 3,480 项通过。没有待提交的产品改动，未合并或推送。

下一步由未参与实现者按[复跑说明](../development.md#p5-08-背包与炼金复跑)复核六条用例。重点检查同档首次 Tab 选敌顺序、飞行中的背包及恢复、已付款后重启和满包领奖。工作区 `artifacts/p5/P5-08-review.html` 可快速对照，`artifacts/p5/P5-08-linux.zip` 保留原图、存档、输入和日志。P5-07 的单人复验授权限该包。P5 已通过 7/10，P5-09 和 P5-10 保持 Planned。

### 前次交接 · P5-07 R3 与 P5-08 预查

2026-12-26 · [P5-07 R3](../acceptance/reports/P5-07.md) Accepted。用户授权 Codex 接续修复并单人复验，使用原版仓库 4.0.4 build 937 桌面版。`codex/cloud-readonly-p507-audit` 从 `9007908` 接续，产品截至 `809f9ad`，验证截至 `51c4bad`，[R11 交付](submissions/P5-07.md) `b794774`。2,964 项托管、7 个场景、4 条长路线、72 组专项、桌面 HUD 和 P5-03 的 9 组回归通过。双端差异及本机私有证据包见报告。未运行 Windows、Steam 客户端或物理扬声器。无待交付产品改动，未合并或推送。

[P5-08 背包、选物与瞄准](../work-packages/phases/p5.md#p5-08) Ready，已核对唯一前置、上述基线与 U、D、I、S、V。[D4a、D5b 交接预查](../research/p5-desktop-source-audit.md#p5-08-投石预查)已复跑 10 组。Tab→1→1 两端都选中远敌。背包同格左键、中键、右键、换物品和先 Tab 再从背包确认共 5 组不同。优先从 BindSlot 与 OpenItem 的取消顺序查起。预查包已验证可复跑，未改 P5-08 产品。继续按 [A-01 至 A-04、B-01 和 B-02](../acceptance/matrix.md#补充交互样本) 覆盖快捷键、笔记、炼金、升级、纹章、幽灵奖励及付费取消。P5-09 和 P5-10 仍为 Planned。

2026-12-26 · [P5-07 R2](../acceptance/reports/P5-07.md#r2-原版发行版对照与返工) Rework。原版发行版与 Godot 同局面对照发现火线可穿越、正邻格不受伤。用户授权 Codex 接续修复并单人复验。从 `3711a40` 复现，先核对 P4-02 通行与结算，再复跑 B-02、B-03 和受影响链路。

2026-12-26 · [P5-07 R1](../acceptance/reports/P5-07.md) Blocked。Codex 按用户授权单人复验，`codex/cloud-readonly-p507-audit` 从 `9007908` 接续，验收工具 `a19de97`，无产品修改。Linux 回归与跨进程切窗已复跑，私有证据放在 artifacts/p5。下一轮优先在 Windows 隔离局补双端轨迹、实体键切窗和画面对照，按报告更新结论。P5-08 保持 Planned。

### 旧集成分支记录

2026-12-26 · 当时使用 `codex/integration`。分支整理前的基线为 `74db5af`，已包含原 PR #1–#9 的全部 40 个提交。9 个 PR 已关闭，对应的远端临时分支已删除。`sprite` 最后指向 `38f3c97`，该提交已在 `dev` 和 `codex/integration` 的历史中，远端分支已删除。`dev`、`main`、`develop` 均保持原样。

#### P5-07 输入复查与下一步

- **本轮交付**　从 `1dca5a0` 接续。Codex 依据[输入专项退回项](../acceptance/reports/P5-07-1dca5a0.md)修复慢帧导致的首步偏北、短按误搜索，以及连击和失焦期间的背包误触。产品至 `110df97`，测试至 `aeba48c`。命令、反例及复验范围见 [P5-07 R12](submissions/P5-07.md#r12-慢帧与触摸打断)。
- **本轮验证**　移动 23 项、场景与失焦 41 项在同一版产品上分批通过。分段卡顿首轮 4/5，新增派发前计时后补测 5/5。最后的跨回合背包修复在无头、图形窗口均通过。最终提交冒烟 7/7、Release 2,948/2,948，日志工具单测 14/14。
- **真机反馈**　Pixel 7a 上，test.4 发现人物与怪物脚下有灰黑条。Codex 在 `8df4a74` 移除矩形投影，在 `5aeea50` 加入双指缩放。维护者试用 test.5 后反馈「没有问题」。上轮灰条和缩放体验复查完成，详见 [Pixel 7a 真机记录](submissions/android-arm64.md#pixel-7a-真机反馈)。
- **test.5 记录**　[代码提交的 CI](https://github.com/Yumei1010/My-Shattered-Pixel-Dungeon/actions/runs/51751761815) 通过 7 项 Godot 冒烟和 3,452 项 .NET Debug 测试。双指中点、倍率上下限和松手选格有模拟触控覆盖，另有实窗像素对照。test.5 早于 R12，手机反馈仅覆盖当时的版本。
- **后续复核**　P5-07 保持 Submitted。由未参与实现者复核 R6–R12 和手机改动。优先检查连续慢帧、按住背包切后台再松手、受击时触摸背包与暂停。保留 Windows、Steam 同条件输入及同进程多次回标题的内存复测项。P5-08 保持 Planned，待 P5-07 独立验收后核对前置条件。

## 历史交接

以下条目按当时的分支、测试范围和进度保留。最新状态见上方当前交接。

2026-12-25 · [P5-07 双指缩放与脚下灰条](submissions/android-arm64.md#p5-07-双指缩放与脚下灰条)。从 `780163f` 接续，独立分支 `codex/p507-pinch-zoom`，Codex 实现与自测。绘制 `8df4a74`，手势及触屏测试 `5aeea50`。7 项冒烟、3,452 项 Debug 测试和 overlap 实窗对照通过。Android test.5 已用原证书交付，未加载诊断条。无待交接的产品修改。待 Pixel 7a 复测覆盖安装、脚下地面、缩放与松手选格，待未参与者复核。P5-07 维持 Submitted，P5-08 维持 Planned。

2026-12-25 · [P5-07 Android 真机复查](submissions/android-arm64.md#p5-07-手机复查包-test4)。Codex 从 `de41492` 接续，独立分支 `codex/p507-phone-check`。验收工具至 `de260a3`，补进程超时证据及仅在试装副本启用的标题页启动时间、PSS 采样。工具自测 10 + 39 项通过，产品仍为 R11。待在 Pixel 7a 上核对旧档覆盖、前后台触摸、反复读档与冷启动。请保留首次异常与同一进程的初始、返回标题截图。Windows、Steam 同条件输入和 R6–R11 独立复核仍待进行。P5-07 保持 Submitted，P5-08 保持 Planned。

2026-12-25 · [P5-07 R11](submissions/P5-07.md#r11-读档与场景资源生命周期) 从 `24a44f2` 接续，独立分支 `codex/p507-scene-lifetime`，产品至 `7fcbe2f`，冒烟检查至 `539cdfc`。Codex 接续修复与自测。基线读档异常 2/13，最终实现标准读档 30/30、详细日志 3/3 通过。Release 2,948 项和七项冒烟通过。63 项专项首轮 61/63，斜向输入与跨应用失焦独立补测通过。无待交接的产品修改。P5-07 维持 Submitted，P5-08 维持 Planned。下一步由未参与实现者复核 R6–R11，重点为两项首错、Windows 与 Steam 同条件输入、Android 真机启动和常驻内存。

2026-12-25 · `codex/cloud-readonly-p507-audit` 从 `8670649` 接续。[只读缓存](submissions/cloud-environment.md#在只读缓存上复验)修复 `ff81356`，原缓存完整离线复验退出 0。[P5-07 R10 开发侧复验](submissions/P5-07.md#r10-只读环境专项复验)使用 `9007908` 的请求及证据检查，首轮 61/63。无头 save 与 native combo 在读档切场景时出现句柄异常，另有一次 Android 触控冒烟退出崩溃。优先复现读档时的对象生命周期，保留首次失败。Codex 只改验收工具、测试与说明，未改产品。P5-07 维持 Submitted，P5-08 维持 Planned。仍需未参与实现者复核 R6–R10，Windows 实体输入和 Steam 同条件检查待办。

2026-12-25 · [云端桌面对照](submissions/cloud-environment.md#原版桌面对照) 在独立分支 `codex/cloud-reference-404` 从 `df29b27` 接续，工具提交 `c2f2580`。Codex 实现与自测，按需启用 4.0.4 Java 窗口。空目录安装、隔离缓存复验、七组场景与欢迎页到选角页检查通过。个人环境启用时需准备图形依赖并追加 `--reference`。P5-07 保持 Submitted，4.0.3 研究基线沿用。

2026-12-25 · [P5-07 R10](submissions/P5-07.md#r10-桌面失焦持续伤害预估与追击复验) Submitted。独立分支 `codex/p507-closeout` 汇合 `2c4c9f1` 和 `af6403b`，实现与测试至 `2a5648c`。Codex 修复失焦后首次菜单点击丢失，补持续伤害预估、追兵路径和请求配对检查。Release 2,948 项、7 组场景、63 组专项和 364 步通关自测通过。私有证据包另交，工作树无待提交的产品修改。下一步由未参与实现者复核 R6–R10，补 Windows 实体键盘和 Steam 同条件对照。P5-08 保持 Planned。

2026-12-25 · [云端环境隔离复验](submissions/cloud-environment.md) 在 `codex/android-device-test` 从 `5ff1d30` 接续，工具与 CI 提交 `59eddc9`。Codex 实现与自测，新增发布前的干净检出检查、依赖筛选及隔离复验。下一步在个人环境配置中核对目标分支、SDK 和可见范围，发布后另起任务复验。P5-07 保持 Submitted。

2026-12-24 · 分支 `codex/p507-desktop-focus` 基于 `dev@ca2a665`，Codex 在 `c963af7` 补充 P5-07 失焦验证入口，仅改测试与文档。四组模拟回归及 R9 七组无窗口回归已通过。[运行说明](../development.md#p5-07-桌面失焦与恢复) · [本轮记录](submissions/P5-07.md#桌面失焦验证入口)。下一步在图形环境复跑 native 和 manual，保留两类证据。R6–R9 仍待独立复验，整包保持 Submitted。

2026-12-21 · 换机交接。已将 dev 从 fbd2e7f 快进推送至 e8f0a7f，包含 R9 实现、自测与交付记录。P5-07 仍为 Submitted，R6 至 R9 待独立复验。换机后先核对分支和 [R9 交付记录](submissions/P5-07.md)，再按下条待办接续。固定 Java 源码为 v4.0.3，Steam 实录为 4.0.4。

Git 不含本地采集和验收证据。迁移时将 `artifacts/` 放回项目根目录，检查 [Steam 一区实录](../research/steam-sewers-01.md) 对应的 `artifacts/p5/Steam-Sewers-01/index.html`、[对照图册](../research/p5-sewers-audit.md) 对应的 `artifacts/p5/Audit-01/viewer/index.html` 和 `artifacts/p5/P5-07-R9.zip`。按[开发说明](../development.md)重建 .NET 和 Godot 缓存。

2026-12-24 · [Godot 4.8 与 Android ARM64 试装](submissions/android-arm64.md) 独立分支 `codex/android-device-test`，从 `dev@ca2a665` 接续。Codex 实现与自测。`301b727` 修复 Linux 存档隔离，`fb7ef93` 加入手机试装，`33a5396` 统一桌面与 Android 的 .NET 10、升级 GFramework 3.8.0 并修复缩放层偏移。Linux 导出启动、模拟触摸和 APK 校验通过。下一步用同签名 test.2 覆盖安装 test.1，复验冷启动与存档。P5-07 保持 Submitted。

2026-12-24 · [云端环境与签名恢复](submissions/cloud-environment.md) 已在 `codex/android-device-test` 的 `88d2287` 实现并由 Codex 自测。新任务从该分支或包含它的提交启动，按开发说明重建工具。实际迁移资料待提供，签名材料独立保管，P5-07 保持 Submitted。

2026-12-21 · dev@623d5b9 · [P5-07 R9](submissions/P5-07.md) Submitted。从 46942b7 接续，Codex 实现与自测，两工作树分工血条与图标，另有只读打断核查，主线集成菜单、受击停步和巨蟹追击。Release 2,927 项、24 组实窗、23 组移动与请求审计、364 步通关均通过。证据 artifacts/p5/P5-07-R9.zip。无遗留产品修改，未推送。下一步补怪物持续伤害、格挡及抗性投影，并复核多怪追击、实际失焦和 Steam 同条件表现。R6 至 R9 仍待独立复验，P5-08 至 10 未领取。

2026-12-21 · dev@df4b507 · [P5-07 R8](submissions/P5-07.md) Submitted。从 e23993a 接续，Codex 实现及自测，三个工作树分别处理样本、飘字和震屏。逐击血盾、闪红、淤泥、经验和镜头已集成。Release 2,902 项、11 组实窗和通关、死亡重开两条路线通过。证据 artifacts/p5/P5-07-R8.zip。无遗留产品修改，未推送。下一步查多击中暂停、失焦和跳过，核对怪物血条与飘字遮挡、特殊攻击图标。独立复核仍需覆盖 R6 陷阱、R7 视野及 R8 伤害反馈和设置持久化。P5-08 至 10 未领取。

2026-12-21 · dev@e924ee6 · [P5-07 R7](submissions/P5-07.md) Submitted。基线 5cbef7f，Codex 接续实现与自测，三个工作树负责门、草和视距，主线集成感知、旧档、路线及实窗复验。Release 2,875 项通过。种子 11 和 295 改用 R7 表，原表只用于历史回放。证据 artifacts/p5/P5-07-R7.zip。无遗留产品改动，未推送。独立复核需重建托管夹具，检查离门和草地对怪物视野、踩草掉落边界、灵视结束重载和尸尘间距，连同 R6 陷阱变更复验。下一项演出为多击、闪避与震屏。P5-08 至 10 未领取。

2026-12-21 · dev@0bf365a · [P5-07 R6](submissions/P5-07.md) Submitted。从 080ff12 接续，Codex 实现与自测，三工作树分工，主线串行集成。2b02974 修复失焦后查看误走，dc7190e 起修陷阱结算，800ee15 起修鱼池，d432750 至 0bf365a 补战斗、灵视与首领条。Release 2,849 项、10 组窗口、413 步双路线和特效资源自测通过。证据 artifacts/p5/P5-07-R6.zip。无遗留产品改动，未推送。先独立复验空格地雷和怪物占格、查看边界及粘咕分支，再核对多击、闪避和震屏。灵视永久探索记忆、门草和黑暗视距仍见[视野输入复查](../research/p5-sewers-audit.md#视野输入复查)。P5-08 至 10 保持 Planned。

2026-12-21 · dev@26bf6f0 · [P5-07 雾边与环境说明](submissions/P5-07.md) Submitted。Codex 从 e02473c 接续实现，9ee1594 / b3dba98 修复并复验 B-04 画布，6b93279 / 26bf6f0 修复并复验 B-03 地格说明。开发自测 Release 2,842 项通过。证据 artifacts/p5/P5-07-R4-R5.zip，保留首次查看误走、走廊未出标记及复跑日志。无遗留产品改动。先复查查看模式首击与 B-03 雷区、鱼池，再查 A-03 战斗演出。[视野输入差异](../research/p5-sewers-audit.md#视野输入复查)涉及已验回合，独立追踪。整包待复核，P5-08 未领取。

2026-12-21 · dev@220ddb6 · [P5-07 字体与数字复查](submissions/P5-07.md) Submitted。ff68adf 修正字体、描边、提示及位图布局，220ddb6 增加截图检查。简中 2× 对照通过，Esc 首次失败未复现，详见交付。证据 artifacts/p5/P5-07-R3.zip。按用户顺序下一项是 B-04 的迷雾与视野，随后 B-03 环境与 A-03 战斗演出。整包待独立复核。

2026-12-21 · dev@3e23839 · Codex 完成[一区差异审计](../research/p5-sewers-audit.md)，本次只增补研究、任务包与[验收矩阵](../acceptance/matrix.md#一区实录补充样本)，产品未改。603 组实录与 45 组隔离补采中有 39 组指定 Godot 参考图。离线对照在 artifacts/p5/Audit-01/viewer/index.html。P5-07 仍为 Submitted，待独立复核优先复现 B-03 火线格说明、B-04 字体与视野、A-03 蓄力预警。P5-08 至 10 保持 Planned。

2026-12-21 · dev@c9a972b · [P5-07 追加交付](submissions/P5-07.md) Submitted。Codex 实现与自测。补充双键持续斜移、桌面正文与位图、半墙迷雾和 13 种持续环境效果。托管 3,342 项、23 组输入、4 组图形检查通过。本轮沿用首轮 Steam 对照，证据 artifacts/p5/P5-07-R2.zip。待独立复核，P5 已通过 6/10，P5-08 至 10 保持 Planned。

2026-12-21 · dev@d9e5b88 · 用户要求继续修正 P5-07。Codex 接续实现与自测，补入持续双键、地牢字体、战争迷雾与环境特效，详见 P5-07-A-02、B-02。无独立复核结论。

2026-12-21 · dev@0380557 · [P5-07 连续移动、手势与打断](submissions/P5-07.md) Submitted。Codex 实现与自测。法典 e65c866，画布 7fa8cf0，输入、设置与 HUD c12b44f。双端中键与 R 均为 7 回合、20 HP，20 组输入、17 组上游回归、四条旧路线和托管 3,340 项通过。待独立复核，P5 已通过 6/10，P5-08 至 10 保持 Planned。 本地证据 artifacts/p5/P5-07.zip。复核从 0380557 开始，先生成独立测试槽，再串行跑命令序列。范围及未覆盖项见交付。

2026-12-21 · dev@02031ee · [P5-07 连续移动、手势与打断](../work-packages/phases/p5.md#p5-07) Ready。P5-06 单人复验通过，用户指定 Codex 实现与自测，接手工作区干净。U 限 scripts/ui、scenes/ui、scripts/presentation，D 限确需的地牢快照与命令，V 限 tests/godot、tests/managed 和记录。按 P5-07-A-01、B-01 串行集成，P5-08 至 10 保持 Planned。

2026-12-21 · dev@572b5ac · [P5-06 默认键位与回合语义](../acceptance/reports/P5-06.md) Accepted（R1，用户授权单人验收）。复验修复退格返回，双端存档、17 组输入、四条旧路线、全量托管 3,337 项通过。P5 已通过 6/10。

### 前次交接 · P5-05 R1

2026-12-21 · dev · [P5-05 R1](../acceptance/reports/P5-05.md) Accepted。用户授权 Codex 单人验收、直接修复与复验，未安排第二位复核者。交付 8a971f8，接手 7b01a97，产品修复 b039306，回归 411db0e，证据核验 b48d147。U、V 与记录已提交，无遗留未提交路径，未推送。

三种尺寸与三种语言的双端样本全部重采。英文继续按钮上沿、介绍折叠恢复和证据语言错配已修复。托管 3,335 项、图形矩阵九组、无头 23 次及图形近战通过。证据在 artifacts/p5/P5-05-R1.zip。部分日志和弹窗仍缺译文，未重录音频或重新导出。P5 已通过 5/5。[P6-01 范围与差异审计](../work-packages/phases/p6.md#p6-01) 保持 Planned，领取前核对路线图、实际基线与审计范围。

### 前次交接 · P5-05 交付

2026-12-21 · dev@8a971f8 · [P5-05 桌面组合回归](submissions/P5-05.md) Submitted。基线 789a92b，产品至 22a427d，图形矩阵 8700d6a，最后仅改测试槽等待。Codex 负责 U、V 实现与自测，三组辅助工作树已集成。无遗留未提交路径，未推送。

Steam 4.0.4 和 Godot 4.7.2 九组窗口语言组合跑通开局到续玩。修复小窗缩放、选格、文本遮挡和继续按钮命中。初版托管 3,335 项、最终专项 81 项通过。近战首跑遇存档查询延迟，改进等待后 15 次补测通过。本机 artifacts/p5/P5-05-evidence.zip 含双端原图、输入、存档和离线对照页。冒险日志仍有简中，未重录音频或导出。下一步由未参与实现者在 8a971f8 独立复核 A/B，P5 仍为 4/5。

### 前次交接 · P5-05 领取

2026-12-21 · dev@789a92b · [P5-05 桌面组合回归](../work-packages/phases/p5.md#p5-05) Ready。Codex 领取实现与自测。P5-03、04 均已通过 R1，f931bfe 之后只有文档，接手干净。U 限 scripts/ui、scenes/ui、scripts/presentation 与对应资源，V 限 tests/godot、tools/verify 与本包记录。主树负责共享入口和双端取证，辅助工作树分管局外、局内和回归脚本。A 按默认 1152×720、DesktopLauncher 下限 720×400、宽屏 1280×720 与简中、繁中、英文交叉，核对开局至续玩、整局与异常路径。B 回查四包动态差异和资源缺口。独立复核待安排。

### 前次交接 · P5-04 R1

2026-12-21 · dev · [P5-04 R1](../acceptance/reports/P5-04.md) Accepted。用户授权 Codex 单人验收、修复与复验，未安排第二位复核者。基线 2943e28，产品修复 5da8893，回归 f931bfe。U 与记录已提交，无遗留未提交路径，未推送。

修复过早按 Esc、跳过重置镜头及受击移动漏闪。复验通过双端实机、3,335 项托管、图形及无头回归，证据在 artifacts/p5/P5-04-R1.zip。未覆盖云同步、全部角色帧或全窗口语言组合。P5 已通过 4/5，P5-05 的直接前置已通过，状态仍为 Planned。下一步核对 U、V、组合矩阵及实际基线后领取。

### 前次交接 · P5-04 交付

2026-12-21 · dev · [P5-04 反馈与演出时序](submissions/P5-04.md) Submitted，基线 6d2f289，产品 6781697，交付 c3df660。Codex 负责页面时序与取证，两个辅助工作树完成角色与声音，已集成并移除工作树。U 与记录已提交，无遗留未提交路径，未推送。

双端 960×600、2× 实测。四格投石 Godot 出手后约 277 ms 命中，389 ms 恢复。两格样本在鼠接近后显示近战按钮。初版全量托管 3,335 项，最终 90 项、8 次图形和 5 次无头通过。证据 artifacts/p5/P5-04-evidence.zip。下一步由未参与实现者在 c3df660 独立复跑 A/B，检查打断菜单出现时点与冷启动差异。P5 已通过 3/5，P5-05 仍为 Planned。

### 前次交接 · P5-04 领取

2026-12-21 · dev@6d2f289 · [P5-04](../work-packages/phases/p5.md#p5-04) Ready。用户指定 Codex 实现与自测，最多两名子代理分工作树辅助。P5-02 R1 已通过，3a7e012 以来仅文档，接手干净。U 限 scripts/ui、scenes/ui、scripts/presentation、对应资源、tests/godot 和本包记录。主树集成页面与测试宿主。A 核对各动作反馈编号、投石连续帧和实际录音，B 核对打断、跳过、静音、切页与去重。Windows Audio 已启动，需核验回采。独立复核待安排。

### 前次交接 · P5-03 R1

2026-12-21 · dev · [P5-03 R1](../acceptance/reports/P5-03.md) Accepted，复验 3a7e012。接手 17bb72e，用户授权 Codex 单人验收、直接修复与复验，无第二位复核者。62505a4 修复满血饮水的零治疗反馈，3a7e012 修复换槽误耗和双敌瞄准。U 与最小 D 已集成，未推送，无遗留未提交路径。

Steam 4.0.4 和 Godot 4.7.2 .NET Debug 已重新实测。修复后托管 3,335 项、P3 分组 40 项和 Godot 15 项通过。证据 artifacts/p5/P5-03-R1.zip。P5 已通过 3/5。下一包 P5-04 仍为 Planned，领取前核对基线、允许路径与演出时序及真实音频取证条件。P5-05 还需 P5-04 通过。

### 前次交接 · P5-03 交付

2026-12-21 · dev · [P5-03 物品、天赋与目标选择](submissions/P5-03.md) Submitted。接手 78d1edc，产品 dfff471，交付 ac15a70。Codex 与两个辅助工作树分工实现，主树已集成 U，未推送，无遗留未提交路径。业务层与存档格式未改。

Steam 4.0.4 与 Godot 4.7.2 .NET Debug 在 960×600、2× 下复跑取消、键鼠投掷、拾回与满血饮水。托管 3,333 项通过，最终 Godot 专项与 P3 分组 40/40 通过。证据 artifacts/p5/P5-03-evidence.zip。下一步由未参与实现者在 ac15a70 按 A/B 独立复核，留意多敌瞄准、转化和付费续选。P5-04 仍为 Planned。

### 前次交接 · P5-03 领取

2026-12-21 · dev@78d1edc · [P5-03 物品、天赋与目标选择](../work-packages/phases/p5.md#p5-03) Ready，Codex 领取实现与自测，最多两个子代理分工作树辅助。P5-02 R1 已通过，63f82c2 以来仅文档，接手干净。U 限 scripts/ui、scenes/ui、scripts/presentation 与对应资源、tests/godot 和本包记录。主树串行集成共享页面。A 按 P3 清单、投石确认与回收、满血饮水核对业务结果，B 覆盖取消、失效、受限物品和读档。独立复核待安排。

### 前次交接 · P5-02 R1

2026-12-21 · dev · [P5-02 R1](../acceptance/reports/P5-02.md) Accepted，复验 63f82c2，产品 99869d9。接手 2dd3f50，用户授权 Codex 单人验收和直接修复，无第二位复核者。修复选格期间方向键穿透、遇敌单步误收物品和蓝色按钮整堆收取。U 与最小 D 均已集成，未推送，无遗留未提交路径。

Steam 与 Godot 复跑受控局，托管 3,333 项通过。最终重建及 114 项专项、6 项新旧命令、15 项无头回归通过。证据 artifacts/p5/P5-02-R1.zip。未复测正式包和真实音频。P5-03、04 的直接前置已满足，仍为 Planned。领取前核对最新基线、允许路径、A/B 和共享页面分工。

### 前次交接 · P5-02 交付

2026-12-21 · dev · [P5-02 地牢输入与 HUD](submissions/P5-02.md) Submitted，交付 81c3ff2，基线 fbd2e7f。Codex 与两个子代理参与实现，自测完成，未推送，无遗留未提交路径。U 及用户授权的最小 D 变更已集成。P5-03、04 保持 Planned。

Steam 4.0.4 和 Godot 4.7.2 .NET Debug 在 960×600、2× 下按相同坐标复跑。无敌自动入包、见敌中断、重选后脚下拾取均通过。修复等待推进至满血、结算窗不能重开及查看提示偏差。托管 3,330 项通过，最终复跑 111 项、8 次无头和图形窗口。证据 artifacts/p5/P5-02-evidence.zip。下一步由未参与实现者在 81c3ff2 按 A/B 独立复核，留意键盘旧命令、整堆拾取及显示差异。

### 前次交接 · P5-02 领取

2026-12-21 · dev@fbd2e7f · 用户指定 Codex 领取 [P5-02](../work-packages/phases/p5.md#p5-02) Ready，负责实现与自测，最多两个子代理辅助。P5-01 R1 已通过，912c2e4 以来仅文档，接手工作区干净。U 限 scripts/ui、scenes/ui、scripts/presentation 及对应资源、tests/godot 与记录。A 复跑 UI-01 至 04、ACT-01 至 02 和三类点地拾取，B 复跑窗口、边缘、模态、旧回调、长按中断和双击。共享入口由主工作树集成，独立复核待安排。

用户另授权最小扩展 D 至 HeroIntent、DungeonGameplaySystem、对应托管测试，保留旧命令行为并单独回归。

### 前次交接 · P5-01 R1

2026-12-19 · dev · [P5-01 R1](../acceptance/reports/P5-01.md) Accepted。用户授权 Codex 单人验收、修复与复验，无第二位复核者。交付 3883b38，接手 75a442a。c9f30ff 修复选人淡入连击误开局，95eeb6e 补测死亡回标题，912c2e4 统一窗口和菜单退出停播。U、测试与记录均已提交，未推送。

Steam 4.0.4 和 Windows Release 实测。3,327 项托管通过，最终修复后复跑 75 项相关测试、11 次无头和 3 次图形测试。正式包同档 Alt+F4 退出无资源泄漏。证据 artifacts/p5/P5-01-R1.zip，正式包 artifacts/p5win/r1ok。P5-02 前置满足，保持 Planned，领取前核对现行基线、U 范围和 A/B。

### 前次交接 · P5-01 交付

2026-12-19 · dev · [P5-01 界面清单与局外导航](submissions/P5-01.md) Submitted。Codex 基于 d882d88 领取 U，bda6b23 登记，6c720a4、c28402f、f5cd49d、fff6fa3 实现，388a2a2 测试，26dd7f4、3883b38 修正实机布局和六槽回归。无遗留未提交路径，未推送。待未参与实现者复核 3883b38 的 A/B。P5-02 保持 Planned。

Steam 4.0.4 隔离实例和 Godot 4.7.2 正式包按 960×600、2× 复跑。正式包跨进程续玩保持局号和存档哈希。75 项托管、十次无头及图形自测通过。证据 artifacts/p5/P5-01-evidence.zip，Windows 包 artifacts/p5win/delivery。首次教程、平台服务、新闻内容、解锁、设置与退出提示见交付差异。

### 前次交接 · P5-01 领取

2026-12-19 · dev@d882d88 · Codex 领取 [P5-01](../work-packages/phases/p5.md#p5-01) Ready，实现与自测。FAST-003 R1 已通过，19f1abd 之后仅实机验收约定，工作区干净。U 限 scripts/ui、scenes/ui、scripts/presentation 相关局外导航与设置、tests/godot 和文档，共享页面串行集成。P5-01-A-01 双端开局、返回和续玩，A 另测新闻发布隔离、设置重启、快捷键与死亡返回。B 覆盖初启、空档、坏档、取消和快速切页。独立复核待安排。

### 前次交接 · FAST-003 R1

2026-12-19 · dev · [FAST-003 战士一区流程](../acceptance/reports/FAST-003.md) R1 Accepted，P4 已通过 5/5。用户授权 Codex 单人验收，无独立第二验收人。基线 8f0c6e6，领取 7c7f1ed，托管对照 eed99df，正式包回放与复验 cdab1da，[交付记录](submissions/FAST-003.md) cb523e7，标题问题登记 346e99a。仅 V 和文档，无产品改动，未推送。

Windows x64 Release 六条路线，七进程退出 0。连续和跨进程续玩均抵达第五层出口。共 1,374 次输入，[40 份存档](../acceptance/reports/FAST-003-states.tsv)与正式命令对照一致。Debug 3,327 项、Release 2,823 项通过。[复跑说明](../../tools/verify/fast_003/README.md)，本机正式包和证据在 artifacts/fast003-r1。

[P5-01](../work-packages/phases/p5.md#p5-01) 直接前置已满足，保持 Planned。领取前核对基线、U 和 A/B。用户指定标题新闻的两个开发按钮交该包处理，幽灵回谈的实际选奖 UI 仍待后续接入。

### 前次交接 · FAST-003 交付

2026-12-19 · dev · [FAST-003 战士一区正式构建回放](submissions/FAST-003.md) Submitted。Codex 基于 8f0c6e6 领取 V，7c7f1ed 登记，eed99df 业务对照，cdab1da Windows 复跑。无产品改动，未推送。

六条路线初跑 1,374 次输入，40 份存档与业务摘要一致。两局到同一出口，另含自然浮空坠落、任务、往返和死亡重开。下一步按用户授权单人验收 cdab1da，复查最终导出预设和全套输入。

### 前次交接 · FAST-003 领取

2026-12-19 · dev@8f0c6e6 · [FAST-003](../work-packages/phases/p4.md#fast-003) Ready，Codex 领取 V 与自测。前置 P4-04 已通过，eb864c5 以来仅文档，接手工作区干净。工具限 tools/verify/fast_003、tests/godot 与相关文档，产品冻结。A 核对种子 295 连续与重启、51 任务、11 返层、坠落与死亡重开。B 从已提交源码隔离导出 Godot 4.7.2 .NET Windows Release，核对开发入口缺席、存档与逐步结果。Codex 参与过上游产品，独立复核待安排。

用户授权本次由 Codex 单人验收并记录同一人复验。V 另含 tests/managed/persistence/SewerCheckpointTests.cs，沿用真实保存命令输出对照摘要，增加自然拾取药剂后坠落的业务回放。未授权产品改动。

### 前次交接 · P4-04 R1

2026-12-19 · dev · [P4-04 存档、换层与死亡](../work-packages/phases/p4.md#p4-04) [R1 Accepted](../acceptance/reports/P4-04.md)。用户授权 Codex 单人验收、直接修复和复验，无独立第二验收人。[交付 6ac48e4](submissions/P4-04.md)，初验 f43736c，反例 01077be、17eef03，产品 151593c、2552101，样本修正 397f94a，追加慢速断言并复验 eb864c5。无遗留未提交路径，未推送。

11 个失败样本修复后通过。怪物效果按当前层实际拍数结算，普通复活清除饥饿与回血余量，26 种损坏副本均在激活前拒绝。Debug 3326 项、Release 2822 项、45 层生成对照、34 组反例、Godot 九次无头与一次窗口通过。三条战士路线 621 步逐步一致。窗口保留 NVAPI 权限提示和既有容器退出警告。

[FAST-003 战士一区流程](../work-packages/phases/p4.md#fast-003) 的直接前置 P4-04 已满足，状态仍为 Planned。领取前核对正式构建、V 范围、A/B 及复核者归属。P4-04 的桌面回放未替代正式构建通关验收。

### 前次交接 · P4-04 交付

2026-12-19 · dev · [P4-04 存档、换层与死亡](submissions/P4-04.md) Submitted。Codex 从 7bf9f38 接续 S/D 实现与自测。70b53f3 领取，6bc246b 反例，91a7a1c 修复，6ac48e4 交付。无遗留未提交路径，未推送。待未参与实现者在 6ac48e4 复跑 P4-04-A/B，FAST-003 保持 Planned。

三条战士路线 621 步和 33 次中途存读通过，18 个坏档均在激活前拒绝。种子 2 受控验证坠落与两类复活，种子 295 从标题经蓄力保存、第 305 回合死亡和重新选人，新局无旧层或旧存档。Debug 3314 项、Release 2810 项、45 层对照、34 组反例、Godot 八次无头和一次窗口通过。窗口有 NVAPI 权限提示和既有容器退出警告。原版差分覆盖生成。

### 前次交接 · P4-03 R1

2026-12-19 · dev · [P4-03 第五层战斗与出口](../work-packages/phases/p4.md#p4-03) [R1 Accepted](../acceptance/reports/P4-03.md)。用户授权 Codex 单人验收、直接修复和复验，无第二位独立验收人。[交付 fa628b4](submissions/P4-03.md)，初审 f7e040e，反例 9dd38d8，D/S 修复 8c489a3、f611894。无遗留未提交路径，未推送。

七个反例修复后通过。恢复关闭时保留小数进度，封层停用盐晶减速，死亡结算和存读共用钥匙计数，拒绝普通层的首领封锁或击杀标记。Debug 3290 项、Release 2786 项、45 层对照、34 组差分反例、六次 Godot 无头和一次窗口通过。种子 295 两次场景路线均匹配 413/413。窗口有 NVAPI 驱动配置权限提示，退出有既有容器警告。

[P4-04 存档、换层与死亡](../work-packages/phases/p4.md#p4-04) 直接前置已满足，保持 Planned。开工前核对实际基线、S/D 和 A/B，FAST-003 仍待 P4-04。

### 前次交接 · P4-03 交付

2026-12-19 · dev · [P4-03 第五层战斗与出口](submissions/P4-03.md) Submitted。Codex 从 9d989e5 接续 D/S 实现与自测，e9ee3da 领取，7761eff 产品，87cc6c0 路线与测试，fa628b4 修复战前钥匙存档回归并补验战后数量。无遗留未提交路径，未推送。

战士种子 295 共 413 条输入，第 296 回合蓄力中存读，第 387 回合击杀，第 409 回合站上出口。Debug 3283 项、Release 2779 项、45 层生成对照与 34 组反例通过。Godot 无头与窗口复跑通过，退出仍有 MicrosoftDiContainer 冻结清理警告。待未参与实现者在 fa628b4 独立复核 A/B。P4-04 与 FAST-003 保持 Planned。

### 前次交接 · P4-02 R1

2026-12-19 · dev · [P4-02 任务与特殊房交互](../work-packages/phases/p4.md#p4-02) [R1 Accepted](../acceptance/reports/P4-02.md)。用户授权 Codex 单人验收、直接修复与复验，无第二位独立验收人。[交付 cb58a37](submissions/P4-02.md)，初审 d1350fc，反例 4dafe3c、fa41d15，房间路线 3f846b7，D/I/S 修复 53e2af4、30cf934、a54dbc8。无遗留未提交路径，未推送。

分身不再复制任务怪，海妖之歌抵抗提示与实际效果一致，未领取的奖励按初生装备核验，任务怪按小型首领结算财富之戒。未迁移已损坏档。最终 Release 全量 2765 项、Debug 相关 1215 项、45 层生成对照、34 组差分反例、Godot 五项无头和一次窗口通过。种子 51 实战到回谈并续玩，业务命令另验两种奖励。按用户决定，后续 UI 包需接入 QuestOptions 的 ClaimGhostReward。

[P4-03 第五层战斗与出口](../work-packages/phases/p4.md#p4-03) 保持 Planned，领取前核对基线、D/S 及 A/B。P4-04 尚待 P4-03 通过。

### 前次交接 · P4-02 交付

2026-12-19 · dev · [P4-02 任务与特殊房交互](submissions/P4-02.md) Submitted。Codex 从 f6ee91d 接续 D/I/S 实现与自测，领取 494116f，产品 87a9ea4，交付 cb58a37。无遗留未提交路径，未推送。待未参与实现者复跑 A/B。

战士种子 51 从标题输入 98 步，回谈提示选奖，保存返回后续局。业务回放分别确认武器、护甲和重复拒绝。用户指定 U 留待后续，地牢页需按 QuestOptions 的 ClaimGhostReward 展示非背包选项。33 类房间和其余任务分支另有受控用例。Release 全量 2756 项、Debug 扩展 1458 项、两配置专项各 40 项、45 层生成、34 组反例、无头导入和五项场景通过。P4-03 仍为 Planned，P4-04 等待两包验收。

### 前次交接 · P4-01 R1

2026-12-19 · dev · [P4-01 一区生物与探索](../work-packages/phases/p4.md#p4-01) [R1 Accepted](../acceptance/reports/P4-01.md)。用户授权 Codex 单人验收、直接修复和复验，无第二位独立验收人。[交付 2bbd9cf](submissions/P4-01.md)，初审 3027ca1，反例与路线 d1ea591、aabb38c，D/S 修复 7aab866、4e4c75f，用户增补 U 限标题退出清理，单独提交 50641c6。无遗留未提交路径，未推送。

战士种子 20260401 续局第 19 回合首次击杀，种子 11 共用 104 条续局输入，从第一层进入第四层后返回第三层，立即放弃无存档残留。Debug 3220 项、Release 2716 项，45 层生成和 34 组差分反例通过。U 修复后 Debug 复跑 115 项、Release 全量 2716 项、Godot 四次无头与五次窗口通过。早期窗口物品菜单异常未再复现，退出仍有既有容器警告。巡游与再生差异见报告。

[P4-02 任务与特殊房交互](../work-packages/phases/p4.md#p4-02) 和 [P4-03 第五层战斗与出口](../work-packages/phases/p4.md#p4-03) 的直接前置已满足，均保持 Planned。开工前核对实际基线、允许路径和 A/B 用例。

### 前次交接 · P4-01 交付

2026-12-19 · dev · [P4-01 一区生物与探索](submissions/P4-01.md) Submitted。Codex 从 36a57ff 领取实现和自测。dc586c2 登记，810923a 产品，2bbd9cf 测试。D/G 及用户授权的必要 S 已提交，无遗留未提交路径，未推送。

Debug 3210 项，补充实战回放后两配置各复跑 35 项，Release 全量 2707 项。JVM 生成 45/45 层，Godot 三项冒烟通过。退出有既有容器警告。种子 20260401 的战士经保存、续玩后在第 19 回合首次击杀。巡游选点、再生牌序和多目标行为边界见交付记录。下一步由未参与实现者在 2bbd9cf 独立复核 A/B。P4-02、P4-03 保持 Planned。

### 前次交接 · P3-10 R1

[P3-10 正式生成与整局随机续流](../work-packages/phases/p3.md#p3-10) [R1 Accepted](../acceptance/reports/P3-10.md) · 2026-12-19 · dev · [交付 22f567d](submissions/P3-10.md)，初审 cb794f3，复验 0c20dec。用户授权 Codex 实现、修复并单人验收，无第二位独立验收人。修正白化老鼠经验、跨层神器重复和无序魔典页序。G/I/D/S 与测试已提交，无遗留未提交路径，未推送。

[复跑命令](../../tests/sewer_run/README.md)覆盖 9 局 45 层、109 次普通层布局尝试、520 个逐房续值和 34 组差分反例。存读、返回、失败重试通过，Debug 3178 项、Release 2674 项、Godot 三项冒烟通过。退出保留既有容器警告。物品来源与转化无未决，P3 共 10/10 包通过。

[P4-01 一区生物与探索](../work-packages/phases/p4.md#p4-01) 的直接前置已满足，尚未领取。开工前核对实际基线、D/G 范围和 A/B 用例。完整通关、历史客户端迁移、真实窗口和远程 CI 未在本轮验证。

### 前次交接 · P3-09 R1

2026-12-19 · dev · [P3-09 R1](../acceptance/reports/P3-09.md) Accepted。用户授权 Codex 接续产品修复、补证及单人验收，无第二位验收人。[交付 85f8078](submissions/P3-09.md)，复验 5d87951。Debug 全量 3163、Release 全量 2660，复跑 138、133，Godot 三项冒烟通过。首轮视图脚本误选猎手绒布袋，已修复。退出时有既有容器警告。无遗留未提交路径，未推送。

[逐项表](p3_09/items.tsv) 334 ID 和 26 族，[来源表](p3_09/sources.tsv) 599 行含 8 行订正，[增补表](p3_09/additional.tsv) 3 行，[转化表](p3_09/transforms.tsv) 296 行，未决均为 0。后区验证使用受控输入。下一步核对 [P3-10](../work-packages/phases/p3.md#p3-10) 的实际基线、范围与 1–5 层对照种子，状态仍为 Planned。

### 前次交接 · P3-09 交付

2026-12-19 · dev · [P3-09 交付](submissions/P3-09.md) Submitted。Codex 从 2453fba 接续修复，产品及用例 96e3607，工具 918b80b。Debug 3163、Release 2660 通过，六表已生成。下一步按用户授权单人复验。

### 前次交接 · P3-09 首轮审计

2026-12-19 · dev · [P3-09 逐项覆盖审计](P3-09-progress.md) Ready 已领取。Codex 执行 V 及自测，未独立验收。接手 bd1a07d，7d04769 领取，72ca875 用例，bb4ab42、5886056 审计器。产品仍为 fb9b2d1。Debug 2258+7、Release 2590+7、Python 5 项通过，双次 JVM 与冻结快照一致。无遗留未提交路径，未推送。

A 未通过。334 ID 有归属和用例，329 条直接投放，5 条宿主状态拒绝直接投放。[来源表](p3_09/sources.tsv) 128/599 条 OPEN，含饰品嬗变、Goo 掉落和法杖池差异。B 已复跑 26 族与受控深度，正式区域流程未验。下一步按[反例与责任入口](P3-09-progress.md#可复现的产品差异)分派上游规则与开发入口修订，复跑[审计命令](../../tools/verify/items/README.md)。P3-10 保持 Planned。

### 前次交接 · P3-07 R1

2026-12-19 · dev · [P3-07 炼金与转化 R1](../acceptance/reports/P3-07.md) Accepted。用户授权 Codex 单人验收、修复与复验，无第二位验收人。接手 9f54b8b，产品与测试基线 4adb94b。10edc1d 和 53027c8 追加验收反例，fcc1f0c 修复等级、交易和产物使用，fb9b2d1 修复金库退出后的锚点与存读。Debug 全量 2378、炼金与金库专项 184、Release 物品与魔法及实验室 1405、13 次 Godot 冒烟通过。退出仍有既有容器清理警告。无遗留未提交路径，未推送。

双次 JVM 与冻结快照一致。旧清单验证器默认读取 99 项，预期 90 项，开工前已有同样差异。桌面炼金留到 P5，正式投放另验。下一步可按[任务规格](../work-packages/phases/p3.md#p3-09)核对 P3-09 的基线、路径和逐项证据，尚未领取。

### 前次交接 · P3-07 交付

2026-12-19 · dev · [P3-07 炼金与转化](submissions/P3-07.md) Submitted。Codex 从干净基线 3424262 领取，e3c00da 核对前置，25cfa7a 接入配方、能量、产物动作和存读，4adb94b 补齐[逐方测试](P3-07-progress.md)。Debug 全量 2324、专项 130、Release 物品与实验室 1170 和三次 Godot 冒烟通过。退出仍有既有容器清理警告。无遗留未提交路径，未推送。

下一步由未参与实现者在 4adb94b 独立复核 A/B，重点核对未知类型投影、同堆扣料、工具箱分摊、触媒四选一存读、跨层返回与产物效果。元素远程 AI 与环境效果差异见交付报告。用户指定保持 I/D/S，桌面操作留到 P5。正式投放归 P3-10，P3-09 仍待前置验收。

### 前次交接 · P3-08 R1

2026-12-18 · dev · [P3-08 任务、专属与其他物品 R1](../acceptance/reports/P3-08.md) Accepted。交付 4186b34，验收用例 f8d2b8f、7565b12，返工和复验 ef4e3dd。用户授权 Codex 单人验收、直接修复与复验，无第二位验收人。金库临时包与主线寄存包按各自楼层校验，保留全局实例唯一性。补齐带出条件、任务进度、钥匙和拾取上限校验。Debug 全量 2194、专项 77、Release 专项 381 和 13 次 Godot 冒烟通过。退出仍有既有容器清理警告。

双次 JVM 探针与快照一致。旧验证器按冻结的 90 项映射复跑通过，默认读取当前单文件 99 项仍失败，开工基线已有同样差异。后期区域和正式生成另验。[P3-07](../work-packages/phases/p3.md#p3-07) 的直接前置已通过，领取前另核基线、路径与用例。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-08 交付

2026-12-18 · dev · [P3-08 任务、专属与其他物品](submissions/P3-08.md) Submitted，待独立验收。Codex 从 43172dc 实现和自测。14b81ef 任务规则及存读，044585b 桌面交互，ec8206a 修复遗包内任务物品读档。用户增补 S/U 与必要的 G 实体声明，生成目录只追加新生火元素枚举。[逐项记录](P3-08-progress.md)覆盖 34 条主归属和 17 条关联。Debug 全量 2169、专项 52、Release 专项 134 及 13 次 Godot 冒烟通过。退出仍有既有容器清理警告。

下一步由未参与实现者在 ec8206a 复核 A/B，重点检查金库寄存、复活遗包、任务重复提交和返程。后期区域用受控模型验证，完整区域和正式投放另验。P3-07 状态不变。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-06 R1

2026-12-18 · dev · [P3-06 饰品 R1](../acceptance/reports/P3-06.md) Accepted，交付 3b9e66a，产品复验 46fae63，原版数值探针 f6c9a0d。用户本次授权 Codex 单人验收、修复与复验，无第二位验收人。9782589 修复遗忘碎片投掷时点和巨鼠头骨变体抽样，6bf8f65、46fae63 修复香炉跨层、计时校验与日晷逐层再生。初验误将日晷折返预期写成清零，已对照 Level 的保存逻辑改正。最终新增 15 项，Debug 全量 2117、专项 73、Release 专项 298、9 次 Godot 冒烟及 JVM 生成和饰品探针通过。退出仍有既有容器清理警告。

制作及升级交互归 P3-07，整局随机与正式投放另验。后继包按[依赖表](../work-packages/phases/README.md)另行核对，状态不变。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-06 交付

2026-12-18 · dev · [P3-06 饰品](submissions/P3-06.md) Submitted，待独立验收。Codex 从 f4d3d19 实现并自测，正式运行时 2340a6a、树脂免费蜕变 e2649ae、交付 3b9e66a。用户增补 D/S/U 仅限饰品运行时、存读、交互和验证。[18 项记录](P3-06-progress.md)覆盖 17 件饰品与魔能触媒。Debug 全量 2102、Release 专项 198 和 9 次 Godot 冒烟通过。窗口测试先退回标题页再退出，仍有既有容器清理警告。

下一步由未参与实现者在 3b9e66a 复核 A/B，重点检查生成输入重放、日晷、香炉、树脂和稀有敌人。制作及升级交互归 P3-07。后继包状态不变，未推送。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。

### 前次交接 · P3-05 R1

2026-12-18 · dev · [P3-05 神器 R1](../acceptance/reports/P3-05.md) Accepted，交付 7edfa5c，复验 cc45d64。用户本次授权 Codex 单人验收、修复和复验，无第二位验收人。验收新增 16 项，分批复现 8 项失败。2302168、431c400 修复照明命中和消耗，069fb14、cc45d64 修复幽灵配装、临时墙、激活资源和无序魔典待选校验。最终 Debug 全量 2044、Debug 专项 113、Release 专项 223、15 个隔离样本和 15 次 Godot 冒烟通过。退出仍有既有容器清理警告。

生成规则未改。工具箱制作链、玫瑰完整任务和正式投放另行验证。后继包状态不变，按[依赖表](../work-packages/phases/README.md)另行核对。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-05 交付

2026-12-18 · dev · [P3-05 神器](submissions/P3-05.md) Submitted，待独立验收。Codex 从 45ccb27 实现并自测，正式运行时 d658da2，交付 7edfa5c。用户增补 U、G，仅限神器交互、显示、验证和必要实体声明，生成规则未改。[15 项记录](P3-05-progress.md)包含 13 件神器和 2 种拾取材料。Debug 全量 2028、Release 专项 207、最终专项 97 和 15 次 Godot 冒烟通过。退出有既有容器清理警告。

下一步由未参与实现者在 7edfa5c 复核 A/B，重点检查跨层唯一性、延迟踩踏、幽灵配装、付费选择和嬗变。工具箱制作链、玫瑰正式任务和正式生成尚未串通。后继包状态不变，未推送。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。

### 前次交接 · P3-04 R1

2026-12-18 · dev · [P3-04 法杖与戒指 R1](../acceptance/reports/P3-04.md) Accepted，复验提交 b042e04。用户本次授权 Codex 单人验收和直接修复，无第二位验收人。交付 ed7bf95，fc2084d、52170a9 新增 13 项，首轮 9 项失败。ff10cdc 修复满能存读与升级，b042e04 修复法术落点、守卫占格和陷阱触发。复验新增 13 项、Debug 全量 1932、Debug 专项 255、Release 专项 253 和 17 次 Godot 冒烟通过。退出仍有容器清理警告。

后续包状态不变，按[依赖表](../work-packages/phases/README.md)另行核对。正式生成候选池未变。未推送。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。

### 前次交接 · P3-04 交付

2026-12-18 · dev · Codex 从 c14856e 实现并自测 [P3-04 法杖与戒指](submissions/P3-04.md)。产品交付 ed7bf95，Submitted，待独立验收。I/D 及用户授权的 S、G、U 范围见[任务索引](../work-packages/README.md)。[逐项证据](P3-04-progress.md)覆盖 13 种法杖、12 种戒指和魔杖两种形态，81 组独立动作存读，32 个失控分支。最终 Debug 1919、Release 240、3 项基础冒烟、7 组无头和 7 组窗口交互通过。退出仍有容器清理警告。

下一步由未参与实现者在 ed7bf95 复跑 P3-04-A/B。重点检查充能与鉴定、注魔来源回收、双戒卸下、召唤物和跨层重放。正式生成保持原候选池，完整 JVM 随机对照与后续物品池联动未验。后继包状态不变。未推送。保留接手前台账 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。

### 前次交接 · P3-03 R1

2026-12-18 · dev · [P3-03 消耗品与环境 R1](../acceptance/reports/P3-03.md) Accepted。用户授权 Codex 单人验收，实施与复验同人。交付 d843f08，首轮 fc2cb86 复现存读后拾取变序、爆炸与冰冻按堆底碎瓶，122668f 返工并通过 A/B。清单 127/127，Debug 全量 1756、Release 专项 660、本包专项 385、实验室 146 组、基础冒烟 3 项和无头、窗口各 19 组通过。保留原有退出警告，旧档无法反推先前被排序覆盖的堆叠顺序。

未推送，后继包状态不变。完整制作链和正式生成留待各自任务。保留接手前台账中 P1-02 两行、P1-03 交付补充、P1-02 报告及 FloorCreation、SewerFloorPlan 两份 uid。

### 前次交接 · P3-03 交付

2026-12-18 · dev · Codex 已完成 [P3-03 消耗品与环境交付](submissions/P3-03.md)，Submitted，待独立验收。起点 72b0911，接续 d65800d，c33745a 记录收尾授权，dc9e6ab 接入炸弹、露水、蜜蜂、重生和续局，3c58918 接入桌面与验证。未改楼层生成规则。清单 127/127 主条目有[开发用例](P3-03-progress.md)。最终 Debug 全量 1742、Release 专项 646、收尾 45 项、20 组实验室样本、3 项基础冒烟和 6 组无头及 6 组窗口交互通过。退出有既有容器清理警告。

下一步由未参与实现的验收者按 3c58918 复跑 P3-03-A/B，重点核对选择取消、连锁、跨层存读和两类重生。JVM 时序与随机流、全部生态联动、完整制作链和正式生成未验。交付不解锁后继包。未推送。保留接手前 docs/execution/implementation-status.md 中 P1-02 两行、docs/execution/submissions/P1-03.md、docs/acceptance/reports/P1-02.md、scripts/world/generation/FloorCreation.cs.uid 与 SewerFloorPlan.cs.uid。

### 前次交接 · P3-03 符石

2026-12-18 · dev · Codex 从 28fc943 继续实现与自测 [P3-03 消耗品与环境](../work-packages/phases/p3.md#p3-03)。d5b95b6 限定本批 U 及 Sheep 枚举范围，48226bb 接入十二种符石、爆炸、羊群、存读与托管验证，b60fe68 接入桌面入口、选择、取消和绵羊显示。S 限本包，U 按批次授权。[开发证据](P3-03-progress.md)记录 Debug 全量 1697、Release 专项 602、24 组实验室样本、三项基础冒烟及五类符石无头和窗口验证。均符合预期，退出仍有容器清理警告。

P3-03 Ready（执行中），累计 107/127，尚未交付或独立验收。下一批核对 12 种炸弹，复用现有爆炸范围、地面保护和药瓶连锁，补引信及炸弹连锁。其后尚有 8 条其他消耗品。未改楼层生成规则，保留接手前 P1-02 报告和台账、P1-03 补充及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-03 卷轴

2026-12-18 · dev · Codex 从 c4adbd2 继续实现和自测 [P3-03 消耗品与环境](../work-packages/phases/p3.md#p3-03)。3b97a62 限定卷轴 U，1bf0aa2 接入 12 对卷轴、选择、结算、存读及验证，0f0284d 接入桌面选取和放弃确认。S 限本包，U 按批次授权。[开发证据](P3-03-progress.md)记录 Debug 全量 1651、Release 专项 547、48 组实验室样本、三项基础冒烟和四类卷轴无头及窗口验证。均符合预期，退出仍有容器清理警告。

P3-03 Ready（执行中），累计 95/127，尚未交付或独立验收。蜕变限战士前两阶和十种替换天赋，魔能状态待 P3-05 神器接收。下一批核对 12 种符石，随后为 12 种炸弹和其余 8 条。保留接手前 P1-02 报告和台账、P1-03 补充及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-03 药剂

2026-12-18 · dev · Codex 从 7b1f230 继续实现和自测 [P3-03 消耗品与环境](../work-packages/phases/p3.md#p3-03)。7b1b093 限定药剂 U，49755bd 接入 12 对药剂、持续效果、存读和校验，9e2b8bf 接入三类选取、取消和桌面验证。S 限本包，U 按批次授权。[开发证据](P3-03-progress.md)记录 Debug 全量 1580、Release 专项 410、48 组实验室用例、三项既有无头冒烟及三种药剂的无头和窗口验证，均通过。退出有既有容器清理警告。

P3-03 Ready（执行中），已覆盖 71/127，尚未交付或独立验收。下一批核对 12 种普通卷轴和 12 种异域卷轴。未改正式生成、炼金和后两阶天赋训练。保留接手前 P1-02 报告和台账、P1-03 补充及 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-03 种子

2026-12-18 · dev · Codex 从 e7f1aec 继续实现与自测 [P3-03 消耗品与环境](../work-packages/phases/p3.md#p3-03)。12 种种子的种植、替换、踩踏、持续效果和读档 364ed5f。用户本批仅开放种植、投掷、踩踏的桌面入口及对应验证，范围 388a714，入口与鼠标操作冒烟 5048253。S 仍限本包存读、兼容和校验。[逐项证据和复现](P3-03-progress.md)含 24 组实验室重放、Debug 全量 1511、专项 297、Release 专项 294、三条既有无头冒烟、星花专项无头和显卡窗口。均通过，冒烟退出有容器清理警告。

P3-03 Ready（执行中），35 条食物和 12 条种子已有开发自测，尚未交付或独立验收。下一批核对 12 种普通药剂与 12 种异域药剂，U 权限不外推。保留接手前 P1-02 报告及台账、P1-03 交付补充和 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-03 食物与环境

2026-12-18 · dev · Codex 按用户指定从 72b0911 接手 [P3-03 消耗品与环境](../work-packages/phases/p3.md#p3-03)，负责实现与自测。领取 2c46623，b718a94 记录用户开放 S，仅限本包存读、兼容和校验。I/D 范围见[任务索引](../work-packages/README.md)。未改 U/G。食物与熟果 6bfd173，三类气体 c6c989e，地面火冻、药瓶连锁和药剂天赋 11eacbd。[首批逐项记录](P3-03-progress.md)覆盖 35 条食物及环境联动。Debug 全量 1462、专项 192，Release 专项 190，Godot 三项无头冒烟和两项实验室重放通过。冒烟退出仍有容器清理警告。

整包 Ready（执行中），尚未交付或独立验收。下一批从 12 种种子的种植、踩踏、替换和续局开始，再补药剂、卷轴、符石、炸弹及其余条目。节日和神器联动、持续火场等差异见记录。保留接手前 P1-02 报告及台账、P1-03 交付补充和 FloorCreation、SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-02 整包复验

2026-12-18 · dev · [P3-02 装备及投掷物](../acceptance/reports/P3-02.md) Accepted。用户授权 Codex 实现和单人复验，无第二位验收者。接手 556c555，本轮 cf69370 起，装备 be17ba6、bbc51c5，对照及逐项测试截至 cbe6daa。窗口音频生命周期另获授权，单独提交 e6df99e、5e322c0。[交付](submissions/P3-02.md) a539e72。[逐项表](submissions/P3-02-items.md)覆盖 74 条主归属、48 个修饰器及 3 个跨包条目的装备侧。全量 1,367 项、Release 407 项、交付后 534 项、双 JVM 11,573 行、5 种子生成重放、三项无头与显卡窗口复验通过。

P3 已通过 P3-01 和 P3-02。下一步可按依赖表核对 P3-03 消耗品与环境的清单、允许路径和 A/B 用例，未领取新包。P3-07 仍需其他前置。跨包获取、施法、任务、完整整局随机与后续表现见报告。保留既有 P1-02 报告、台账补充、P1-03 补充和 FloorCreation、SewerFloorPlan 两份 uid，未推送。

### 前次交接 · P3-02 灵能弓与镜像巨剑

2026-12-18 · dev · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。基线 5087d8b，灵能弓与镜像巨剑 387f030，桌面射击 aed8049，清单映射与双 JVM 探针 20cfa16。I/D，S 限弓等级校验，U 限灵能弓射击交互。未改 G。提交后关联 111 项、全量 1,142 项、Release 106 项、三项 Godot 冒烟、两种奖励重放及双 JVM 对照通过。[复验记录](../acceptance/reports/P3-02-progress.md#2026-12-18-灵能弓与镜像巨剑单人复验)。

整包执行中。74 条主归属物品和 48 个修饰器已核对映射。女猎手有正式开局与射击入口，金库奖励经实验室投放，真实金库及进出时物品筛选尚未接入。下一步核对跨包变体、硬化、诅咒注能、精通药剂及其升级、转化与存读继承，补齐整包 A/B 逐项证据。工作区保留既有 P1-02 报告和台账、P1-03 补充、FloorCreation 与 SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-02 职业护甲与皇冠转化

2026-12-18 · dev · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。基线 feacb36，六种职业护甲、皇冠转化、属性转移和充能存读 6420ab9，双 JVM 探针 740c807。I/D 及本包必要存读 S。24 项专项、73 项提交后关联复验、1128 项托管全量、73 项 Release、三项 Godot 冒烟通过。双 JVM 核对 60 组职业护甲转化和 6,000 条普通装备。[证据与差异](../acceptance/reports/P3-02-progress.md#2026-12-18-职业护甲与皇冠转化单人复验)。

整包执行中。18 项能力已接入选择、快照与存读，高阶施放按路线留到重构后。下一步核对灵能弓和 MirrorSword，再处理跨包变体、硬化、注能和精通药剂的继承及整包逐项证据。既有 P1-02 报告与台账、P1-03 补充及 FloorCreation、SewerFloorPlan 两份 uid 保留在工作区。未推送。

### 前次交接 · P3-02 装备抽样与纹章

2026-12-18 · dev · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。基线 a9ad5bf，纹章直转 ccce3d2，装备抽样、实例装配与投掷物鉴定 9951f8a，双 JVM 探针 8eada53。G 限装备抽样与传递，S 复用已有字段并校验鉴定进度。34 项专项、1104 项托管全量、35 项 Release、三项 Godot 冒烟和 5 种子生成重放通过。[6,000 条普通装备对照、反例与边界](../acceptance/reports/P3-02-progress.md#2026-12-18-装备抽样与纹章单人复验)。

整包执行中。正式楼层保留既有装备位和条件奖励分支，整局随机续流见 P3-10。下一步按清单核对六种职业护甲和王冠转化、灵能弓、MirrorSword 与跨包变体，再补齐整包 A/B 证据。工作区保留既有 P1-02 报告和台账、P1-03 补充、FloorCreation 与 SewerFloorPlan 两份 uid。未推送。

### 前次交接 · P3-02 武器修饰器

2026-12-18 · dev@61d8b25 · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。接入 17 种武器附魔和 10 种武器诅咒。S 限实例、持续效果、旧档兼容和校验。67 项专项、1079 项托管全量、68 项 Release 和三项 Godot 冒烟通过。[逐项证据与差异](../acceptance/reports/P3-02-progress.md#2026-12-18-武器修饰器单人复验)。既有 P1-02 报告与台账、P1-03 补充、FloorCreation 和 SewerFloorPlan 两份 uid 仍保留在工作区。

整包执行中。基础战士与一区已接入 48/48 种装备修饰器。幸运与奇迹沿用当前消耗品和诅咒法杖能力，腐化随从与部分地形交互有差异。下一步核对随机生成和纹章组合，后续还有职业装备、专属变体与整包证据。未推送。

### 前次交接 · P3-02 七种护甲诅咒

2026-12-18 · dev@b794e61 · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。本轮仅接入反熵、腐蚀、定相、代谢、分身、丛生、恶臭七种护甲诅咒，S 限镜像与毒气存读。26 项专项、1012 项托管全量、Release 隔离及三项 Godot 冒烟通过。[逐项证据与边界](../acceptance/reports/P3-02-progress.md)。保留既有 P1-02 报告和台账、P1-03 补充及两份生成脚本 uid。

整包执行中。当前战士与一区已接入 13 种正面护甲刻印、8 种护甲诅咒，共 21/48 种修饰器。镜像战斗、替代怪物池和毒气调度仍有差异，镜像裁片及毒气显示留待 P5。剩余 27 种武器修饰器、随机生成、纹章组合复查、职业装备、专属变体和整包证据。

### 前次交接 · P3-02 其余五种正面刻印

2026-12-18 · dev@2bed452 · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。本批接入晦暗、粘稠、缠绕、反斥、敌法，S 限根甲与延迟伤害存读。18 项专项、986 项托管全量、Release 隔离及三项 Godot 冒烟通过。[用例与边界](../acceptance/reports/P3-02-progress.md)。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

整包执行中。刻笔池 13 种正面刻印均已接入现有战士及一区入口，连同臃肿共 14/48 种修饰器。下一批处理其余 7 种护甲诅咒。另余 27 种武器修饰器、随机生成、纹章组合复查、职业装备、专属变体和整包证据。

### 前次交接 · P3-02 六种正面刻印

2026-12-18 · dev@885fb4c · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周授权单人复验。接入电势、魅惑、荆棘、磐岩、迷彩、狱火，S 仅补狱火屏障存读。15 项专项、968 项托管全量、Release 隔离和三项 Godot 冒烟通过。[初测失败与复验记录](../acceptance/reports/P3-02-progress.md)。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

整包执行中。48 种修饰器已接入 9 种。优先补齐刻笔可抽到的晦暗、粘稠、缠绕、反斥、敌法。另余 7 种护甲诅咒和 27 种武器修饰器，以及随机生成、纹章组合、职业装备、专属变体与整包证据。

### 前次交接 · P3-02 护甲刻印与移动

2026-12-18 · dev@c55a3dc · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，本周用户授权单人复验，S 仅限本包。护甲刻印抽取、升级、祛邪、纹章存读和三种移动效果已接入。20 项专项、953 项托管全量、Release 隔离及三项 Godot 冒烟通过。[范围与用例](../acceptance/reports/P3-02-progress.md)。保留既有 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

整包执行中。刻笔按原版完整池抽取，优先补齐尚无效果的正面刻印。48 种修饰器本批完成迅捷、涌流、臃肿，剩余 18 种护甲及 27 种武器修饰器。还需核对随机生成、纹章组合、职业装备、专属变体与整包证据。

### 前次交接 · P3-02 装备强化

2026-12-17 · dev@64fa17f · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，执行中。用户授权本周单人复验，S 仅限本包。本轮完成装备强化方向、切换与解除、战斗及存读。10 项专项、933 项托管全量、Release 隔离和三项 Godot 冒烟通过。[复验记录](../acceptance/reports/P3-02-progress.md)。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

后续处理 48 种修饰器、纹章组合、职业装备、专属变体与整包证据。强化符石已有专用命令，来源、炼金与桌面操作仍待对应包。

### 前次交接 · P3-02 涂药飞镖

2026-12-17 · dev@50c9f7f · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，执行中。用户授权本周单人复验，S 仅限本包。847cfd7 接入 12 种涂药飞镖，c643d84 复现嬗变整堆，50c9f7f 修复。22 项专项、923 项托管全量、Release 隔离和三项 Godot 冒烟通过。[逐项证据和未覆盖范围](../acceptance/reports/P3-02-progress.md)。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

下一批先做武器伤害与速度、护甲防御与闪避的强化及存读。其后处理 48 种修饰器、纹章组合、职业装备、专属变体与整包证据。涂药与清洗操作的桌面菜单待 P5，飞镖的盟友、特殊职业与持续火焰场联动仍有缺口。

### 前次交接 · P3-02 投掷分组和回旋镖

2026-12-17 · dev@eda47c9 · Codex 继续 [P3-02](../work-packages/phases/p3.md#p3-02)，执行中。本周用户授权单人复验，S 限本包存读、旧档兼容及校验。3b5b167 接入投掷分组和过期回收，bece868 接入重型回旋镖返程，bd20481 复现异组抢槽，eda47c9 修复。116 项专项、901 项托管全量、Release 隔离、三项 Godot 冒烟通过。[局部复验与旧档边界](../acceptance/reports/P3-02-progress.md)。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

下一批为涂药飞镖、涂药和清洗转换、耗尽还原与十字弩联动。普通飞镖无投掷组号。其后完成强化、48 种修饰器、纹章组合、职业装备与逐项证据。整包尚未 Submitted。

### 前次交接 · P3-02 方石

2026-12-17 · dev@e0a7f08 · Codex 从 556c555 领取 [P3-02](../work-packages/phases/p3.md#p3-02)，Ready，执行中。已完成基础规则与震爆方石首批行为。本周用户授权 Codex 实现并单人复验，无第二位验收人。保留原 P1-02 报告与台账、P1-03 补充和 FloorCreation、SewerFloorPlan 的 uid。分组升级和返程涉及额外持久化状态，见下文。

- dev@3f10780 · [方石单人复验](../acceptance/reports/P3-02-progress.md)补测近远警报、致死自伤和拾回合堆。P302 名称筛选 11 项通过。整包未提交验收。
- dev@e0a7f08 · P3-02-A/B 开发自测。方石落地扣一次耐久，中心和八邻格触发机关，按距离由远及近结算，英雄自伤减半。P302_CubeSettlesOnce 用战士种子 301004 检查空地、两目标、自伤、耗尽和拆投。装备、地牢、战士、陷阱与法杖戒指相关 145 项及 dungeon_view_session_smoke 通过，仍有 MicrosoftDiContainer 退出警告。日志 artifacts/p302-cube-focus.log、p302-cube-smoke.log。未重跑全量，未验证连锁机关、致死自伤、桌面自选格和特效。
- 原版 MissileWeapon.upgrade 与 UpgradedSetTracker.pickupValid 按 setID 和等级阈值过滤散落旧件。当前 I/D 未包含 S，需核定存读范围后实现组别及回旋镖跨回合返程。暂不补满散落数量，避免重复回收。
- dev@022a56e · 首批局部复验见 [P3-02 投掷耐久](../acceptance/reports/P3-02-progress.md)。修复升级不恢复耐久，104 项相关测试通过。还需验证同组投掷物分散后升级与回收。
- A 增加 20 件近战武器和 10 件投掷物定义。[数值测试](../../tests/managed/items/EquipmentProgressionTests.cs)覆盖力量降阶、升级、穿脱、诅咒替换、伤害和耐久。[业务测试](../../tests/managed/items/EquipmentAndInventoryTests.cs)覆盖绕障攻击、流血、残废、手里剑冷却和黏附。十字弩与普通飞镖在详情和结算共用 MissileDamage。
- B 首轮全量 880 过 1 败。同局读档不能证明状态恢复。改为销毁旧架构后重新加载，检查成功事件、冷却、母堆耐久、怪物携带物及再次出手耗时。dotnet test tests/managed --no-restore 筛选上述两个类 52 过，全量 --no-build 881 过。Godot headless 的 dungeon_view_session_smoke、desktop_ui_smoke、application_cqrs_smoke 均 PASS，退出仍有 MicrosoftDiContainer 清理警告。日志 artifacts/p302-focus.log、p302-final.log、p302-脚本名.log。
- 后续补涂药飞镖与转化、强化与 48 种修饰器、纹章组合、职业护甲与专属变体。须补逐项动作、被动、失败与恢复证据，包括满包、目标消失和重复被动。五层地面存读只覆盖现有 123 个定义。未做本包 JVM 重放和 Release 隔离。

### 前次交接 · P3-01 复验

2026-12-17 · dev@9969b05 · [P3-01 R1](../acceptance/reports/P3-01.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复投掷落地未合堆、转出和消耗后旧对象可重新入包。21 项专项、846 项托管回归、Release 隔离和三项 Godot 冒烟通过。P3-02 至 P3-06 和 P3-08 前置齐备，仍为 Planned。保留原 P1-02 报告与台账、P1-03 补充及两份生成脚本 uid。

### 前次交接 · P3-01 交付

2026-12-17 · dev@2a2503c · Codex 实现 [P3-01](submissions/P3-01.md)，Submitted。主包与四种专用袋、转移、堆叠、快捷槽及存读。17 项专项、842 项托管回归、Release 隔离和三项 Godot 冒烟通过。待 Gemini neon 独立复核 A/B，重点检查满袋回退、跨袋合并、失效引用与旧档。P5 接入桌面分袋显示和操作。保留原 P1-02 报告与台账、P1-03 补充及两份生成脚本 uid。

### 前次交接 · P2-04 复验

2026-12-17 · dev@2c49ddb · [P2-04 R1](../acceptance/reports/P2-04.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复门格误选、落水未清洗和长动作坠落时钟。17 项专项、835 项托管回归及三项 Godot 冒烟通过。P3-01 前置已齐，仍为 Planned。保留原 P1-02 报告与台账、P1-03 补充及两份生成脚本 uid。

### 前次交接 · P2-04 交付

2026-12-17 · dev@a883b20 · Codex 实现 [P2-04](submissions/P2-04.md)，Submitted。浮空落地、坑房坠落、跨层落物及存读已接入。12 项专项、830 项托管回归和三项 Godot 冒烟通过。待 Gemini neon 独立复核 A/B，重点检查跨时刻坠落、落物唯一性、失败重试和旧档。保留原 P1-02 报告与台账、P1-03 补充和两份生成脚本 uid。

### 前次交接 · P2-03 复验

2026-12-16 · dev@1e9ec9b · [P2-03 R1](../acceptance/reports/P2-03.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复纹章单次升级、同刻印附着和天赋存档键校验。41 项专项、827 项托管回归、发布隔离与三项 Godot 冒烟通过。P2-04 前置已齐，仍为 Planned。保留 P1-02 报告及台账、P1-03 补充、export_presets.cfg 和两份生成脚本 uid。

### 前次交接 · P2-03 交付

2026-12-16 · dev@c06babd · Codex 完成 [P2-03](submissions/P2-03.md)，Submitted。35 项战士专项、821 项托管回归、发布隔离、双 JVM 清单和三项 Godot 冒烟通过。待 Gemini neon 独立复核 A/B，重点检查纹章跨容器身份、护盾返还时序、击杀免耗时及加点拒绝。桌面加点与纹章交互留给 P5。保留原 P1-02 报告与台账、P1-03 补充、export_presets.cfg 和两份生成脚本 uid。未领取后继包。

### 前次交接 · P2-05 复验

2026-12-16 · dev@ec3f2da · [P2-05 R1](../acceptance/reports/P2-05.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复复合地形名称和合堆丢失诅咒状态。786 项托管测试、发布隔离对照和三项 Godot 冒烟通过。P2-03 前置齐备，仍为 Planned。保留 P1-02 报告与台账、P1-03 补充、export_presets.cfg 和两份生成脚本 uid。

### 前次交接 · P2-05 交付

2026-12-16 · dev@3b6f80c · Codex 完成 [P2-05](submissions/P2-05.md)，Submitted。五层 440 组投放读档、781 项托管回归、ExportRelease 对照和三项 Godot 冒烟通过。请 Gemini neon 独立复核生成前投放、堆叠、无写入及发布隔离。P2-03 仍待 P2-05 验收。保留 P1-02 报告与台账、P1-03 补充、export_presets.cfg 及两份生成脚本 uid。

### 前次交接 · P2-02 复验

2026-12-16 · dev@b78b847 · [P2-02 R1](../acceptance/reports/P2-02.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复冰冻控制、怪物视野和同刻治疗。6 条反例、52 项专项、765 项托管回归及三项 Godot 冒烟通过。P2-04、P2-05 前置齐备，仍为 Planned，P2-03 尚待 P2-05。保留原 P1-02 报告和台账、P1-03 补充、export_presets.cfg 及两份生成脚本 uid。

### 前次交接 · P2-02 交付

2026-12-16 · dev@b69cfb6 · Codex 接手实现 [P2-02](submissions/P2-02.md)，Submitted。46 项专项、759 项托管回归、三项 Godot 冒烟通过。请 Gemini neon 独立复核 A/B，重点核对普通偷袭与隐身的随机消费、回调迟到、预算切换及状态到期。桌面仍用自动完成。未领取后继包。保留原有 P1-02 报告及台账、P1-03 补充、export_presets.cfg 和两份生成脚本 uid。

### 前次交接 · FAST-002 复验

2026-12-16 · dev@36c5ada · [FAST-002 R1](../acceptance/reports/FAST-002.md) Accepted。用户指定 Codex 单人复验，无第二位验收人。修复六类调度坏档漏检，54 项专项、738 项回归及三项 Godot 冒烟通过。P2-02、P2-05 保持 Planned，领取前核对范围。保留原有 P1-02 报告和台账、P1-03 补充、export_presets.cfg 及两份 uid。

### 前次交接 · FAST-002 交付

2026-12-16 · dev@fc2a9ea · Codex 接手实现 [FAST-002](submissions/FAST-002.md)，Submitted。732 项托管回归和三项 Godot 冒烟通过。请 Gemini neon 独立复核 A/B，重点复跑回调重入、跨预算续流、首写故障和临时档损坏。未启动后继包。保留 P1-02 报告与台账、P1-03 补充、export_presets.cfg 和两份生成脚本 uid。

### 前次交接 · FAST-001 验收

2026-12-16 · dev@a8b8e78 · Codex 独立验收 Gemini neon 的 [FAST-001](../acceptance/reports/FAST-001.md)，FV-01 至 FV-06 全部通过，Accepted。722 项托管测试、12 项专项复跑和三项 Godot 冒烟通过。FAST-002 保持 Planned。保留 P1-02 首验报告与台账改动、P1-03 补充记录、export_presets.cfg 和两份 uid。

### 前次交接 · P1 收尾

2026-12-16 · dev@7575844 · [P1-02 R2](../acceptance/reports/P1-02-R2.md) Accepted，[P1 七包收尾](../acceptance/reports/P1.md)。用户授权 Codex 返工及单人复验，无第二位验收人。334 条动作核对、28 项清单测试、双 JVM、生成重放与 722 项托管回归通过。FAST-001 保持 Ready，尚未接手。保留 P1-02 首验报告与台账、P1-03 补充记录、export_presets.cfg 和两份 uid。

### 前次交接 · P1-02 R1

2026-12-16 · dev@ea38769 · [P1-02 R1](../acceptance/reports/P1-02-R1.md) Rework。Codex 独立复检 Gemini neon 的 4ace9d6。原退回项及 B 组通过，A 组新增 23 条记录缺 24 个动作。R2 限物品清单行为元数据、生成表、研究表与测试。P1 尚未收尾，P2-05 仍依赖此包。保留原 P1-02 首验报告及台账、P1-03 补充、export_presets.cfg 和两份 uid。

### 前次交接 · P1-06 R1

2026-12-16 · dev@ba59692 · [P1-06 R1](../acceptance/reports/P1-06.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修复奖励回调重入，722 项回归、14 项专项通过。结论限受控放置。后续包按依赖另核。保留原有 P1-02、P1-03 改动、export_presets.cfg 和两份 uid。

### 前次交接 · P1-06

2026-12-16 · dev@59884d9 · Codex 完成 [P1-06](submissions/P1-06.md) 受控放置与自测，Submitted。720 项托管测试和既有 JVM 生成重放通过。请 Gemini neon 独立复核 A/B，重点检查房间占格、钥匙可达、奖励重试和回访。桌面实体装配未切换。保留 P1-02 报告与台账、P1-03 补充记录、export_presets.cfg 及原两份 uid。

### 前次交接 · P2-01 R1

2026-12-16 · dev@2f9c9ce · [P2-01 R1](../acceptance/reports/P2-01.md) Accepted。用户授权 Codex 单人复验，无第二位验收人。修正同房取点与蓄力落空输入，75 条校验、6 项反向测试通过。P1-06 前置齐备，仍为 Planned，领取前核对范围。保留原 P1-02 报告和台账、P1-03 补充记录、export_presets.cfg 与两份 .cs.uid。

### 前次交接 · P2-01

2026-12-16 · dev@f0b0ef0 · Codex 完成 [P2-01](submissions/P2-01.md) 研究与自测，Submitted。75 条源码推导样本两次校验一致，6 项反向测试通过。请 Gemini neon 独立核对 A/B，尤其是幽灵与普通怪放置顺序、纹章冷却和粘咕状态。P1-06 暂不激活。保留工作区原有 P1-02 报告与台账、P1-03 补充记录、export_presets.cfg 及两份 .cs.uid。

### 前次交接 · P1-07 复验

2026-12-16 · dev@7f0eb5c · [P1-07 R1](../acceptance/reports/P1-07.md) Accepted。用户指定 Codex 单人复验，无第二位验收人。错行坏档已修复，708 项回归与 132 项专项复验通过。P1-06 仍依赖 P2-01。保留原有 P1-02 报告与台账改动、P1-03 补充记录、export_presets.cfg 和两份 .cs.uid。

### 前次交接 · P1-07

2026-12-16 · dev@e72b39c · Codex 完成 [P1-07](submissions/P1-07.md)，Submitted。请 Gemini neon 独立复核 9f7cf2c、e72b39c 的 A/B。708 项托管回归和双 JVM 重放通过。跨局遗物未接入，战斗另见 P4-03。P1-06 仍依赖 P2-01。保留原有 P1-02 报告与台账改动、P1-03 补充记录、export_presets.cfg 和两份 .cs.uid。

### 前次交接 · P1-05 复验

2026-12-16 · dev@508f2b1 · [P1-05](../acceptance/reports/P1-05.md) Accepted。用户指定 Codex 单人复验，无第二位验收人。706 项回归、43 项样本复验和 4000 次地形编辑通过。P1-06 仍依赖 P2-01。P1-07 前置已通过，领取前核对基线和用例。工作区原有未提交项保留。

### 前次交接 · P1-05

2026-12-16 · dev@5225399 · Codex 完成 [P1-05](submissions/P1-05.md) 实现与自测，Submitted。706 项托管回归、双 JVM 绘制检查点与原有生成重放通过。待独立复核 A/B。请 Gemini neon 复核 5225399，正式陷阱转换及奖励差异见交付记录。保留原有 P1-02 报告和台账、P1-03 补充自测、export_presets.cfg 与两份 .cs.uid。

### 前次交接 · P1-03 与 P1-04 复验

2026-12-16 · dev@f7f8b39 · 用户指定 Codex 单人验收，[P1-03 R1](../acceptance/reports/P1-03.md)、[P1-04](../acceptance/reports/P1-04.md) Accepted。新增种子 64–191 复验通过，704 项托管回归通过。无第二位验收人。下一步核对 P1-05 范围和用例。原工作区未提交项保持不变。

### 前次交接 · P1-04

2026-12-16 · dev@9fd6035，用户授权 Codex 提前实现 [P1-04](submissions/P1-04.md)，已 Submitted。704 项托管测试、双 JVM 创建与布局、原有重放通过。请 Gemini neon 先独立复验 P1-03 R1，再复核 P1-04 A/B。P1-05 保持 Planned。保留工作区 P1-02 报告和台账、P1-03 补充自测、export_presets.cfg 与 FloorCreation、SewerFloorPlan 的 .cs.uid。

### 前次交接 · P1-03 R1

2026-12-16 · dev@c9357bd，Codex 已提交 [P1-03 R1 自审返工](submissions/P1-03.md#r1-自审返工--2026-12-16)。复核范围为 33ed21f、38600f7 及返工 5591e7d、c9357bd。存档计划复核、真实开局父流、下楼装配失败回归通过，702 项托管测试、双 JVM 和 Godot 桌面冒烟通过。未调用 Gemini，待独立复验，P1-04 保持 Planned。保留 P1-02 复核报告与台账原改动、export_presets.cfg。

### 初次提交 · P1-03

2026-12-16 · Codex → Gemini neon。dev@38600f7，[P1-03](submissions/P1-03.md) 已 Submitted。Codex 完成 [P1-01 独立复验](../acceptance/reports/P1-01.md) 后接续实现 P1-03。请独立复核 33ed21f、38600f7 的 A/B、生产换层、v6 存档与损坏输入。701 项托管测试、双 JVM 创建样本和桌面冒烟通过。P1-04 仍为 Planned。P1-02 R1 独立复验另行处理，保留其报告、台账旧记录和 export_presets.cfg 的工作区改动。

### 前次交接 · P1-02 R1

2026-12-16 · Gemini neon → Codex。本地分支 `dev`（起手基线 `e3bc398`），完成 [P1-02 物品与配方清单](submissions/P1-02.md#r1-返工修订对应-deve3bc398-独立复核) 针对 [P1-02 复核](../acceptance/reports/P1-02.md) 的 R1 返工修复（提交 `be17621`、`6290f69` 及本交接提交），状态置回 `Submitted`（未自填 `Accepted`）。

- **当前返工交付（P1-02 R1 返工）**　在严格 `R` 范围内修复两项 `P1-02-A` 语义缺陷并补齐自动化拦截与回归：
  1. 按 `probe-snapshot.json` 中 `Generator.Category` 的 `default_probs > 0` 实际权重与静态映射分离输入/输出及反向来源：`tx__recycle_consumable`（84→76）、`tx__transmute_seed`（12→11）、`tx__transmute_tipped_dart`（12→11）、`tx__transmute_runestone`（12→10）、`tx__transmute_melee_weapon`（32→31），将 `seed_rotberry`、`rot_dart` 及全部 11 项零权重条目从随机产出/随机生成/商店随机飞镖来源中剔除，并新增显式 `tx__tip_dart`（13→12，非炼金转化总数 `22 → 23`）保留 `Dart + Seed` 指定涂药制作路径；`seed_sungrass` 与 `healing_dart` 正常来源完整保留。
  2. 按原版 `HolyDart.java:41-74` 及全部 12 个 `*Dart.java` 源码校准 `HolyDart`（友军 0 伤 + `Bless` 30t 跳附魔、`UNDEAD`/`DEMONIC` 额外 `10+scalingDepth/3..20+scalingDepth/3` 伤害、普通敌人普通射击施加 `Bless` 而 `ChargedShot` 抑制并跳过自身）以及 `HealingDart`/`RotDart`/`ChillingDart` 等飞镖行为描述，同步重生成 `item-catalog.json`（1,064,360 B，SHA-256 `2b9579c9...`）与 [item-catalog.md](../research/item-catalog.md)。冻结基线 `ItemCatalogProbe.java`（`236288e7...`）与 `probe-snapshot.json`（`ac63ed19...`）零修改。
  3. 在 `verify_catalog.py` 新增基于默认权重的随机输出与商店来源语义拦截，并在 `test_catalog.py` 扩充至 **24** 项单测（覆盖零权重负例、`Sungrass` 正例、5 类核验拦截及 `HolyDart`/`HealingDart` 分支）。
- **最近验证（P1-02 R1）**　`python -m unittest discover -s tools/reference/items -v`（24/24 OK）；`python tools/reference/items/catalog_builder.py --check`（exit 0，SHA-256 `2b9579c9...`）；两轮独立全量双 JVM 核验 `verify_catalog.py --print-hashes --report-json artifacts/p1-02/r1-verify-run{1,2}.json` 均退出码 `0` 且报告逐字节一致（1,960 B LF，SHA-256 `6854a30b...`），`run1 == run2 == probe-snapshot.json`（`ac63ed19...`）；2 组真实 CLI 语义篡改副本（回注 `Rotberry$Seed` 到 `tx__transmute_seed`、回注 `shop:2_random_tipped_darts` 到 `rot_dart`）均退出码 `1` 并精确定位。未运行 `dotnet test`/Godot 冒烟（仅改 `R` 范围脚本与文档）及远端 CI（未推送）。
- **待 Codex 独立复验重点**　复验 R1 返工提交（`be17621`、`6290f69` 及本交接提交）的权重语义、飞镖行为、24 项单测与双 JVM 重放，并续核此前待续的 `P1-02-B` 68 项排除依据。
- **保留的未提交路径**　严格保留工作区既有 5 份未提交文件未修改也未纳入本次提交：Codex 复核文件（`docs/acceptance/reports/P1-01.md`、`docs/acceptance/reports/P1-02.md`、`docs/execution/implementation-status.md`、`docs/work-packages/README.md`）以及原有 `export_presets.cfg`。
- **前序待验交接（P1-01 R1 返工）**　本地 `dev` 上由 Gemini neon 在 `e2ecd5c`、`ffaf867` 提交的 [P1-01 生成证据与差异清单](submissions/P1-01.md#r1-返工修订对应-dev443cb8e-独立复核) R1 返工修复仍保持 `Submitted`，尚未完成 Codex 独立复验。
- **前序待验交接（FAST-001）**　本地 `dev` 上由 Gemini neon 在 `d10ee4b`、`53c4183`、`2d448d5`、`17da376` 提交的 [FAST-001 地牢视图一致性](../work-packages/FAST-001-view-consistency.md) 仍保持 `Submitted`（[FAST-001.md](submissions/FAST-001.md)），尚未完成 Codex 独立验收。
- **状态边界**　未修改 `scripts/`、`scenes/`、`tests/managed/`、`tools/reference/generation/`、`docs/work-packages/item-coverage.md` 或任何冻结基线文件；未改动台账/任务索引或自填 `Accepted`；未合并 `main`，未推送或改写历史。

下次交接覆盖本节，历史实现、提交和验收依据分别保留在台账、交付材料与独立报告。交替分工见[项目工作约定](../../AGENTS.md)。

## 开工

1. 阅读根目录 AGENTS、[开发说明](../development.md)和对应研究、契约、任务包。
2. 核对工作分支（本轮重构为 `refactor`，日常为 `codex`）和最新提交，记录基线、允许路径及已有工作区修改。
3. 用户指定的手动重构按当次范围执行；任务包只领取 Ready 或验收报告指定的 Rework。
4. 并行任务可用隔离工作树，共享注册、场景、CI 和测试宿主串行集成至指定工作分支。原版与 Bladesmith 保持只读。

## 交付与验收

P7 按[模块验证与分级](../acceptance/README.md#p6-收尾与-p7-验收)推进，迁移批次可直接在交接或提交中简记。以下是正式验收流程。

```text
研究与契约 → Ready → 实现 → Submitted → 独立验收 → Accepted / Rework / Blocked
```

- 用[交付模板](submission-template.md)记录提交、生产入口、原版依据、测试命令、退出码和报告。
- 独立验收检查真实生产链路、边界与失败语义，再运行受影响的集成回归，见[验收规则](../acceptance/README.md)。
- 返工在指定工作分支修订。独立验收通过后更新[实现台账](implementation-status.md)及依赖任务状态。
- 规格错误或必须越界时，先记录源码证据和最小修订范围，再更新规格。

## 交付记录

下表收录执行者提交的材料。独立结论按提交查阅[验收报告](../acceptance/README.md)，后续开发进度见[实现台账](implementation-status.md)。

| 主题 | 交付材料 |
| --- | --- |
| P6-01-B · P5-03至07 现版交互与入口 | [交付](submissions/P6-01-desktop47.md) · [独立复核](../acceptance/reports/P6-01-desktop47.md) |
| P6-01-B · 桌面日志审计第一批 | [交付](submissions/P6-01-logchecks.md) · [独立复核](../acceptance/reports/P6-01-logchecks.md) |
| P6-01-B · FAST-003 现版七路 | [交付](submissions/P6-01-currentfast.md) · [独立复核](../acceptance/reports/P6-01-currentfast.md) |
| P6-01-B · P5-03 天赋与选目标 | [交付](submissions/P6-01-bag.md) · [独立复核](../acceptance/reports/P6-01-bag.md) |
| P6-01-B · P4-01 遭遇与返层 | [交付](submissions/P6-01-encounter.md) · [独立复核](../acceptance/reports/P6-01-encounter.md) |
| P6-01-B · P4-02 交互与特殊房 | [交付](submissions/P6-01-interaction.md) · [独立复核](../acceptance/reports/P6-01-interaction.md) |
| P6-01-B · P4-03 Goo | [交付](submissions/P6-01-goo.md) · [独立复核](../acceptance/reports/P6-01-goo.md) |
| P6-01-B · P4-04 存读与返层 | [交付](submissions/P6-01-restore.md) · [独立复核](../acceptance/reports/P6-01-restore.md) |
| P6-01-B · P5-01 导航与退出 | [交付](submissions/P6-01-navigation.md) · [独立复核](../acceptance/reports/P6-01-navigation.md) |
| P6-01-B · P5-02 HUD 与拾取 | [交付](submissions/P6-01-hud.md) · [独立复核](../acceptance/reports/P6-01-hud.md) |
| P6-01-B · P3-02 涂药镖合堆 | [交付](submissions/P6-01-dart.md) · [独立复核](../acceptance/reports/P6-01-dart.md) |
| P6-01-B · P3-05 穿戴提示 | [交付](submissions/P6-01-wear.md) · [独立复核](../acceptance/reports/P6-01-wear.md) |
| P6-01-B · P3-07 炼金历史 | [交付](submissions/P6-01-alchemy.md) · [独立复核](../acceptance/reports/P6-01-alchemy.md) |
| P6-01-B · P3-09 逐项审计 | [交付](submissions/P6-01-nine.md) · [独立复核](../acceptance/reports/P6-01-nine.md) |
| P6-01-B · P3-10 逐抽诊断 | [交付](submissions/P6-01-draws.md) · [独立复核](../acceptance/reports/P6-01-draws.md) |
| P6-01-B · P5-06 触控回合等待 | [交付](submissions/P6-01-touch.md) · [独立复核](../acceptance/reports/P6-01-touch.md) |
| P6-01-B · P3-03 地图取点回放 | [交付](submissions/P6-01-aim.md) · [独立复核](../acceptance/reports/P6-01-aim.md) |
| P6-01-B · P3-08 任务与金库历史 | [交付](submissions/P6-01-quest.md) · [独立复核](../acceptance/reports/P6-01-quest.md) |
| P6-01-B · P3-03 露珠和花瓣堆序 | [交付](submissions/P6-01-order.md) · [独立复核](../acceptance/reports/P6-01-order.md) |
| P6-01-B · P3-04 法杖和戒指历史 | [交付](submissions/P6-01-magic.md) · [独立复核](../acceptance/reports/P6-01-magic.md) |
| P6-01-B · P3-05 神器显示 | [交付](submissions/P6-01-names.md) · [独立复核](../acceptance/reports/P6-01-names.md) |
| P6-01-B · P3-04 黄金莲与涂药飞镖 | [交付](submissions/P6-01-lotus.md) · [独立复核](../acceptance/reports/P6-01-lotus.md) |
| P6-01-B · P3-06 饰品历史与回放退出 | [交付](submissions/P6-01-trinket.md) · [独立复核](../acceptance/reports/P6-01-trinket.md) |
| P6-01-B · P2-03 战士规则 | [交付](submissions/P6-01-warrior.md) · [独立复核](../acceptance/reports/P6-01-warrior.md) |
| P6-01-B · P3-01 物品与四袋收纳 | [交付](submissions/P6-01-bags.md) · [独立复核](../acceptance/reports/P6-01-bags.md) |
| P6-01-B · P2-05 投放和正式隔离 | [交付](submissions/P6-01-lab.md) · [独立复核](../acceptance/reports/P6-01-lab.md) |
| P6-01-B · P1-02 R9 至 R15 与液金 | [交付](submissions/P1-02-R9-R15.md) · [独立复核](../acceptance/reports/P1-02-R9-R15.md) |
| P6-01-B · P1-02 R7、R8 五组资料 | [交付](submissions/P1-02-R7-R8.md) · [独立复核](../acceptance/reports/P1-02-R7-R8.md) |
| P6-01-B · P1-02 R6 非近战资料 | [交付](submissions/P1-02-R6.md) · [独立复核](../acceptance/reports/P1-02-R6.md) |
| P6-01-B · P1-02 R5 近战资料 | [交付](submissions/P1-02-R5.md) · [独立复核](../acceptance/reports/P1-02-R5.md) |
| P6-01-B · P2-04 环境与跨层交互 | [交付](submissions/P6-01-environment.md) · [独立复核](../acceptance/reports/P6-01-environment.md) |
| P6-01-B · P2-02 行动、战斗与状态 | [交付](submissions/P6-01-combat.md) · [独立复核](../acceptance/reports/P6-01-combat.md) |
| P6-01-B · FAST-002 串行通知、调度与存读 | [交付](submissions/P6-01-fast002.md) · [独立复核](../acceptance/reports/P6-01-fast002.md) |
| P6-01-B · P1-07 第五层生成与存读 | [交付](submissions/P6-01-boss.md) · [独立复核](../acceptance/reports/P6-01-boss.md) |
| P6-01-B · P1-06 一区放置、重入与幽灵任务选格 | [交付](submissions/P6-01-placement.md) · [独立复核](../acceptance/reports/P6-01-placement.md) |
| P6-01-B 历史补核 | [P1-05 受控绘制、地形缓存与标题冒烟修订](submissions/P6-01-paint.md) |
| P6-01-B 历史补核 | [P1-04 房间布局、重试和重放工具](submissions/P6-01-layout.md) |
| P6-01-B 历史补核 | [P1-03 楼层重放工具与 P2-01 战士规格 R2](submissions/P6-01-creation-warrior.md) |
| P3-03、P3-05 联动 | [备用口粮与斗篷](submissions/P3-ration.md) |
| P6-01-B 物品目录 | [P1-02 R3、R4 与 P3-09 引用](submissions/P1-02-R3-R4.md) |
| P6-01-B 桌面回放工具 | [FAST-003 现行源工程](submissions/FAST-003-desktop.md) |
| 重构准备 | [P6 交接](../work-packages/phases/p6.md) · [原范围与差异审计](submissions/P6-01.md) |
| 窗口、导航与视觉布局 | [P5-09](submissions/P5-09.md) |
| 界面清单与局外导航 | [P5-01](submissions/P5-01.md) |
| 地牢输入与 HUD | [P5-02](submissions/P5-02.md) |
| 物品、天赋与目标选择 | [P5-03](submissions/P5-03.md) |
| 反馈与演出时序 | [P5-04](submissions/P5-04.md) |
| 桌面组合回归 | [P5-05](submissions/P5-05.md) |
| 战士一区正式构建回放 | [FAST-003](submissions/FAST-003.md) |
| 存档、换层与死亡 | [P4-04](submissions/P4-04.md) |
| 第五层战斗与出口 | [P4-03](submissions/P4-03.md) |
| 任务与特殊房交互 | [P4-02](submissions/P4-02.md) |
| 一区生物与探索 | [P4-01](submissions/P4-01.md) |
| 素材 | [A-001 定义](submissions/A-001.md) · [A-002 预览](submissions/A-002.md) |
| 单局基础与随机 | [M1-01 共享契约](submissions/M1-01.md) · [M1-02A 随机内核](submissions/M1-02A.md) |
| 原版对照 | [R-001 参考数据](submissions/R-001.md) |
| 标题页 | [UI-001 隐藏与恢复](submissions/UI-001-title-preview.md) · [UI-002 视觉对齐](submissions/UI-002-title-parity.md) |
| 炼金与转化 | [P3-07](submissions/P3-07.md) · [逐项记录](P3-07-progress.md) |
| 饰品 | [P3-06](submissions/P3-06.md) · [逐项记录](P3-06-progress.md) |
| 神器 | [P3-05](submissions/P3-05.md) · [逐项记录](P3-05-progress.md) |
| 装备及投掷物 | [P3-02](submissions/P3-02.md) · [逐项表](submissions/P3-02-items.md) |
| 物品实例与容器 | [P3-01](submissions/P3-01.md) |
| 环境与跨层交互 | [P2-04](submissions/P2-04.md) |
| 战士基础职业 | [P2-03](submissions/P2-03.md) |
| 一区开发入口与隔离 | [P2-05](submissions/P2-05.md) |
| 行动、战斗与状态结算 | [P2-02](submissions/P2-02.md) |
| 业务一致性与存读 | [FAST-002](submissions/FAST-002.md) |
| 地牢视图一致性 | [FAST-001 视图会话与投影一致性](submissions/FAST-001.md) |
| 楼层创建与随机上下文 | [P1-03](submissions/P1-03.md) |
| 下水道生成证据 | [P1-01 生成证据与差异清单](submissions/P1-01.md) |
| 物品与配方清单 | [P1-02 物品与配方清单](submissions/P1-02.md) |

产品顺序见[开发路线](../roadmap.md)，任务范围见[任务索引](../work-packages/README.md)。
