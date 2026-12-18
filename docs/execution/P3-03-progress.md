# P3-03 消耗品与环境 · 开发记录

## 2026-12-18 · 炸弹及其他消耗品

基线 dev@d65800d。用户授权见 c33745a，dc9e6ab 接入规则、环境和存读，3c58918 接入桌面。最后 20 条与 P1-02 的 `bomb`、`misc_consumable`、`misc_equipment` 中主归属 P3-03 的 ID 集合相等。累计 127/127 有开发用例。整包状态、验证及限制见[交付](submissions/P3-03.md)。以下各批日期内的进度和待做均为当时记录。

### P3-03-A · 最后 20 条

[物品定义](../../scripts/world/items/ConsumableRules.cs)沿用固定外观，均无随机标签。原版文件与提交见[来源记录](../provenance.md#p3-03-消耗品与环境)。[爆炸结算](../../scripts/system/dungeon/DungeonGameplaySystem.Explosions.cs)共用投掷碰撞和区域寻路，破坏性爆炸先记录受击者，再处理地形、物品和连锁，最后对仍存活的角色掷伤害。基础范围为 4＋层数至 12＋3×层数，扣除护甲。下列持续时间和场强均指初始值。

| 清单 ID | 作用与消耗 |
| --- | --- |
| bomb | 普通投掷与点燃投掷均取一枚、耗时 1。点燃后两次整数时钟结算爆炸，半径 1 |
| double_bomb | 地面拾取转成两枚普通炸弹。满包且不可合堆时留在原地 |
| firebomb | 半径 2 爆炸，火场 10，深渊 2 |
| frost_bomb | 半径 2 爆炸，冰冻场 10，首次冻结 2 |
| flash_bang_bomb | 半径 2 爆炸，追加四分之一伤害和 10 回合麻痹 |
| holy_bomb | 半径 2 爆炸，对当前区域的怨灵追加一半伤害 |
| smoke_bomb | 半径 2 爆炸，烟幕总量 1000，受阻未分配部分留在中心 |
| noisemaker | 引信结束后启动，首次空格检查发声，以后每 6 回合引敌。角色压在该格时触发半径 2 爆炸 |
| woolly_bomb | 半径 2 爆炸后在半径 4 的空格召唤绵羊，普通层 200±2，首领层 20±2 |
| arcane_bomb | 半径 2，忽略护甲，不破坏地形物品 |
| shrapnel_bomb | 半径 8，按爆心视野和护甲结算，不破坏地形物品 |
| regrowth_bomb | 半径 3，治疗友方，产生再生场 10，生长草地并扎根。在候选充足时种 2 或 3 株普通植物，另种集露草、种子荚或星花。无爆炸伤害 |
| ankh | 满水袋祝福耗时 1 并清空，投进治疗之井也能祝福。未祝福时致死后保留至多两件，满血、隐形 3 回合，同层找回背包 |
| ankh__blessed | 优先消耗一枚，原地恢复最大生命四分之一，治疗药剂式清除异常，无敌 3 回合，保留背包 |
| waterskin | 新局空袋，容量 20。每次按缺失生命向上取整，至少喝一滴，耗时 1。旧档沿用已有水量 |
| dewdrop | 优先装袋，满袋时直接恢复最大生命的 5%，按原版四舍五入。满血满袋在普通格保留露珠 |
| honeypot | 手动打碎不耗时，投掷耗时 1。落点有人时选相邻四向空格，无空间保留原罐。深渊中不碎 |
| shattered_pot | 拾取、放下、投掷和被炸毁改变蜜蜂守卫的目标。蜜蜂飞行、无经验，优先攻击罐边三格内的生物 |
| stylus | 选已知无诅咒且无诅咒刻印的护甲，沿用既有刻印规则，消耗一支和 2 时间单位 |
| torch | 消耗一支，耗时 1，照明增加 250 时间单位。黑暗层视距从 5 提至 6，普通层保留 8，失明仍为 1 |

### P3-03-B · 引信、选物及续局

- [专项测试](../../tests/managed/items/BombAndUtilityTests.cs)覆盖 11 种可投炸弹的无效目标、普通投掷与点燃后存读，另测双份拾取。引信与地面实例绑定，禁止点燃物合堆。冻结或拾取能熄灭未启动的引信，已启动的噪音地雷除外。离层暂停，深渊落物不点火。火焰和震爆能引爆地面炸弹并连锁打碎药瓶。
- [重生](../../scripts/system/dungeon/DungeonGameplaySystem.Resurrection.cs)在致死入口统一处理。待选时用 1 HP 锁定，除复活确认外拒绝其他业务动作。重复选择、容器、十字架均不可提交。选物前、丢包后和回收后分别读档。第五层封层时用既有生成器重置场地，保留地面财物、黏附武器、飞返物和遗失背包，取消引信并避免重复生成鼠王金币。
- [存读校验](../../scripts/persistence/RunSaveCodec.cs)拒绝非法引信、混用计时器、错误复活条件及非法蜜蜂目标位置。新增可选字段，未修改版本号。
- [鼠标操作](../../tests/godot/utility_actions_smoke.gd)验证炸弹、奥术炸弹、蜂蜜罐、刻笔、火把和普通十字架。隔离档中奥术炸弹样本将英雄设为 1 HP 并把口粮替换为普通十字架，祝福样本预装 20 滴露水。奥术炸弹点燃后保存、继续、等待引爆、改选保留物品并再次保存续局。
- 开发中修正了待选复活读档的 HP 赋值顺序和复活按钮重复文本。刻笔一次动作推进 2 时间单位，界面回合计数只加 1。初轮实验室旧目录断言为 214，现按 231 个定义逐层验证。

## 2026-12-18 · 十二种符石

Codex 从 dev@28fc943 接续实现与开发自测。d5b95b6 记录用户授权，48226bb 接入符石规则、生产命令、存读与托管验证，b60fe68 接入桌面选择、取消和绵羊显示。P1-02 清单中 12 条 `stone` 均有开发用例，累计 107/127。整包 Ready（执行中），未独立验收。

### P3-03-A · 目标、消耗与效果

[符石目录](../../scripts/world/items/RunestoneRules.cs)统一图集、目标条件、猜测范围和嬗变池。[生产命令](../../scripts/system/dungeon/DungeonGameplaySystem.Runestones.cs)复用已有强化、附魔与投掷流程。四种背包符石只在提交有效选择时结算，八种投掷符石按碰撞格生效。一般动作耗时 1，成功激活解除隐形。时长按施加值记录，整数时钟结算后可能已递减。依据见[来源记录](../provenance.md#p3-03-消耗品与环境)。

| 符石 | 目标与结算 |
| --- | --- |
| 强化 | 武器的速度或伤害、护甲的闪避或防御，也可解除已有强化。排除当前方向 |
| 附魔 | 为一件适用武器或护甲重抽附魔或刻印，沿用投掷武器同组处理 |
| 探魔 | 选择未鉴定或诅咒未知的装备、法杖，揭示诅咒状态，区分无魔力、正面、负面和并存 |
| 感知 | 猜未识别的药剂、卷轴或戒指，候选排除已知类型并区分普通和异域。猜中戒指只揭示种类。每次猜测耗时 1，每两次消耗一枚，次数跟随英雄 |
| 敌意 | 非 Boss 生物被标记 20 回合。清醒敌人按自身视野改换攻击目标，过期时解除追踪 |
| 恐惧 | 命中敌人后施加 20 回合恐惧，沿用逃跑规则 |
| 沉睡 | 目标进入魔法睡眠，生命下降时醒来 |
| 闪现 | 碰到生物回退一格，校验地形连通后解除缠绕、传送并压格 |
| 明示 | 按落点周围 20 格映射地形，揭示暗门和陷阱 |
| 电击 | 沿非实心格扩展 2 步，麻痹 1 回合。有命中时每根法杖充能 1 加命中数，受容量限制 |
| 羊群 | 2 步内避开占用格和深渊，召唤免伤绵羊，触发植物与陷阱。寿命按 8 加正负 2 的浮点扰动抽取，随状态时钟到期移除 |
| 震爆 | [爆炸](../../scripts/system/dungeon/DungeonGameplaySystem.Explosions.cs)固定半径 1 的受击者，处理可燃地形、普通箱子、遗骸和地面物品，再计算伤害。药瓶进入已有碎裂队列，伤害范围为 4 加深度至 12 加三倍深度，扣除防御 |

### P3-03-B · 取消、抵抗、连锁与续局

- [专项用例](../../tests/managed/items/RunestoneTests.cs)逐种执行有效动作、存档、销毁架构、读档和状态核对。验证无目标、非法目标、驱魔期间的拒用与完整落地。背包符石直接投掷不会生效。额外核对跨堆感知、已知配对排除、戒指知识、探魔四种结果、Boss 抵抗敌意、怪物改换目标、闪现受阻、深渊、明示边界、电击充能、陷阱、爆炸碎瓶、羊群免伤与到期、缺失寿命的坏档和单枚嬗变。
- [桌面选取](../../scripts/ui/spd/DungeonPage.Runestones.cs)只提交最终选择，取消不扣费。感知次数随存档保存。探魔快照只传达物品是否可选，保留普通开局的既有哈希。点击种子袋中的符石可使用或投掷，快捷栏沿用相同分流。仅新增 Sheep 枚举，地图使用已有绵羊图集，寿命不显示为治疗图标。未更改楼层生成规则。
- SewerLab 以 301004、深度 1、Empty、数量 2 对每种符石分别执行 throw 和无目标 use。12 组投掷退出 0，核对回合、背包数量、落地或激活。12 组无目标 use 均按预期拒绝，CLI 退出 1，原因 invalid_target。四种背包符石的有效选择另由托管与桌面操作覆盖。

### 符石验证复现

Debug 全量 1697、Release 专项 602 通过，无跳过。Godot 4.7.2 导入、application_cqrs_smoke、dungeon_view_session_smoke、desktop_ui_smoke 和[符石鼠标操作](../../tests/godot/runestone_actions_smoke.gd)五组无头及五组窗口验证均退出 0。探魔样本在隔离槽将武器诅咒状态设为未知，感知样本将口粮替换为未知力量药剂。各组验证取消、实际操作、保存和继续游戏。窗口已复查羊群显示，退出有既有 `Cannot clear frozen container` 警告。日志位于本机 `artifacts/p303-stone*.log` 和 `artifacts/p303-stonelab/`，窗口截图为 `artifacts/save-stone_of_*.png`。按[开发说明](../development.md)设置 Godot 控制台路径。

```powershell
dotnet test tests/managed --no-restore
$filter = 'FullyQualifiedName~SeedTests|FullyQualifiedName~PotionTests|FullyQualifiedName~ScrollTests|FullyQualifiedName~RunestoneTests|FullyQualifiedName~AugmentationTests|FullyQualifiedName~WeaponModifierTests|FullyQualifiedName~EquipmentBonusTests|FullyQualifiedName~DartTests|FullyQualifiedName~FoodTests|FullyQualifiedName~ArmorReactionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore -c Release --filter $filter
New-Item -ItemType Directory -Force artifacts | Out-Null
foreach ($id in 'stone_of_augmentation','stone_of_enchantment','stone_of_intuition','stone_of_detect_magic','stone_of_flock') {
    @{seed=301004; depth=1; id=$id; quantity=3; terrain='Empty'; action='none'} |
        ConvertTo-Json | Set-Content -Encoding ascii artifacts/p303-stone-case.json
    dotnet run --project tests/sewer_lab --no-restore -- artifacts/p303-stone-case.json *> artifacts/p303-stone-case.log
    $fixture = Join-Path (Get-Content artifacts/p303-stone-case.log -Tail 1) 'sewer.json'
    & $godot --headless --path . --script res://tests/godot/runestone_actions_smoke.gd -- $fixture
    & $godot --resolution 1920x1017 --rendering-method gl_compatibility --path . --script res://tests/godot/runestone_actions_smoke.gd -- $fixture --capture
}
```

### 符石验证边界

桌面操作覆盖四种背包符石和羊群，另外七种由托管与实验室覆盖。绵羊寿命在项目整数时钟结算，未对照 JVM 逐帧调度、全部怪物抗性或完整随机流。震爆已处理药瓶连锁，炸弹引信、炸弹间连锁和蜜罐留待对应条目。未运行远程 CI 或独立验收。下一批核对 12 种炸弹，之后还有 8 条其他消耗品。

## 2026-12-18 · 十二种普通卷轴与十二种异域卷轴

Codex 从 dev@c4adbd2 接续实现与开发自测。3b97a62 登记本批 U 授权，1bf0aa2 接入阅读、选择、效果、存读与托管验证，0f0284d 接入桌面选取、取消和冒烟。P1-02 的 `scroll`、`exotic_scroll` 各 12 条都有开发用例。累计 95/127，整包 Ready（执行中），未独立验收。

### P3-03-A · 卷轴配对与效果

[配对表](../../scripts/world/items/ScrollRules.cs)和[鉴定表](../../scripts/world/items/RunIdentificationTable.cs)沿用 12 个普通符文键，异域外观取图集下一行，知识共享，实例、堆叠和快捷栏独立。依据见[来源记录](../provenance.md#p3-03-消耗品与环境)。[卷轴测试](../../tests/managed/items/ScrollTests.cs)逐条比对清单，通过生产命令阅读、保存、销毁架构、读档和检查效果。下表为施加时长，结算阅读回合后可能已递减。

| 普通卷轴及作用 | 异域卷轴及作用 |
| --- | --- |
| 升级，强化所选可升级物品 | 注魔，武器或护甲从三个不同的附魔或刻印中选一，排除当前效果和诅咒 |
| 鉴定，揭示选定物品 | 预知，从未知药剂、卷轴和戒指中揭示最多四种 |
| 祛邪，清除目标装备诅咒 | 驱魔，20 回合内禁止阅读和施放法杖，抑制戒指、附魔与刻印效果 |
| 镜像，邻近可用格召唤至多两个盟友 | 虹卫，附近出现敌人时现身，跨层保留剩余生命，再读可治疗守卫 |
| 充能，法杖加速充能 30 回合 | 魔能，独立的神器充能状态 30 回合，实际神器消耗与充能待 P3-05 |
| 传送，本层随机落点 | 归返，下水道内回第一层入口，跨层复用换层流程，封锁时不传送 |
| 催眠，自己和可见目标先困倦 5 回合，睡眠中友方每回合恢复 1，生命下降时醒来 | 魅音，选中可见普通敌人令其成为盟友，经验只结一次，其他可见敌人受魅惑 10 回合 |
| 探地，映射整层并揭露暗门与陷阱 | 先见，400 回合内持续探查周围 8 格 |
| 盛怒，吸引全层敌人，令可见普通敌人狂乱 5 回合 | 决斗，依据可见区域限定 1 至 3 格，减伤 33% 和暂停饥饿，离场或 100 回合后结束 |
| 复仇，按损血比例伤害并致盲，英雄虚弱 20 回合 | 灵爆，按可见目标的当前和最大生命均值伤害，反噬随目标数量递减，幸存英雄失明并虚弱 100 回合 |
| 恐惧，可见普通敌人逃跑 20 回合 | 梦魇，逃出视野且相距至少 6 格的普通敌人离场，经验减半，Boss 走恐惧分支 |
| 嬗变，药剂和卷轴按配对互换一件，种子或涂药飞镖单件转换，装备按类别转换 | 蜕变，战士前两阶 9 个槽位可改换同阶天赋，保留点数，允许换回 |

### P3-03-B · 选取、拒绝与续局

- [选择命令](../../scripts/system/dungeon/DungeonGameplaySystem.ScrollChoices.cs)以来源实例绑定待选动作。未知类型首次无目标阅读时先鉴定、扣一张，耗时 0。已知类型在选目标前取消免费。注魔和蜕变确定目标后保存候选键，续局不重抽。提交仅接受原实例和候选下标，确认放弃已用卷轴耗时 1。错 ID、越界、重复提交、伪造重复候选和待选期间其他行动均有反例。
- 逐项覆盖失明拒读、非法投掷不扣物品或时间、普通投掷完整落地和续局。另测驱魔过期、催眠倒计时与受伤唤醒、决斗离场、受伤虹卫跨层和再读、归返换层、嬗变合堆和快捷栏、蜕变保留投入与进食触发。原先把镜像断言为祝福、把催眠断言为立即睡眠的两处回归已依据原版改为检查镜像盟友和困倦。
- 以 301004、深度 1、Empty、数量 2 对每个 ID 执行 use 和 throw 各一次。48 组符合预期。47 组退出 0，核对余量和时间，其中 6 组未知卷轴进入待选。战士已知鉴定卷轴，无目标 use 按预期返回 invalid_target，CLI 退出 1。有效目标与后续选择由托管用例覆盖。
- [桌面入口](../../scripts/ui/spd/DungeonPage.Scrolls.cs)仅使用快照和异步输入。升级、注魔、蜕变、魅音分别验证首次阅读、关闭后返回待选、选定目标、已知时取消、存档和继续游戏。魅音样本只在隔离槽中将首只老鼠从 736 移到 868，保留原始随机流文本。

### 卷轴验证复现

Debug 全量 1651、Release 专项 547 均通过，未跳过。Godot 导入、application_cqrs_smoke、dungeon_view_session_smoke、desktop_ui_smoke 与[卷轴专项](../../tests/godot/scroll_actions_smoke.gd)四个样本的无头和窗口运行均退出 0，退出时仍有既有 `Cannot clear frozen container` 警告。日志见本机 `artifacts/p303-scroll*.log` 和 `artifacts/p303-scrolllab/`，窗口截图为 `artifacts/save-scroll*.png`。按[开发说明](../development.md)设置 Godot 控制台路径。

```powershell
dotnet test tests/managed --no-restore
$filter = 'FullyQualifiedName~SeedTests|FullyQualifiedName~PotionTests|FullyQualifiedName~ScrollTests|FullyQualifiedName~WeaponModifierTests|FullyQualifiedName~EquipmentBonusTests|FullyQualifiedName~DartTests|FullyQualifiedName~FoodTests|FullyQualifiedName~ArmorReactionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore -c Release --filter $filter
New-Item -ItemType Directory -Force artifacts | Out-Null
foreach ($id in 'scroll_upgrade','scroll_of_enchantment','scroll_of_metamorphosis','scroll_of_sirens_song') {
    @{seed=301004; depth=1; id=$id; quantity=3; terrain='Empty'; action='none'} |
        ConvertTo-Json | Set-Content -Encoding ascii artifacts/p303-scroll-case.json
    dotnet run --project tests/sewer_lab --no-restore -- artifacts/p303-scroll-case.json *> artifacts/p303-scroll-case.log
    $fixture = Join-Path (Get-Content artifacts/p303-scroll-case.log -Tail 1) 'sewer.json'
    & $godot --headless --path . --script res://tests/godot/scroll_actions_smoke.gd -- $fixture
    & $godot --resolution 1920x1017 --rendering-method gl_compatibility --path . --script res://tests/godot/scroll_actions_smoke.gd -- $fixture --capture
}
```

### 卷轴验证边界

蜕变每阶开放五种已有触发入口的跨职业天赋，未覆盖完整天赋池、其他职业训练和后两阶。魔能与相关天赋有独立计时，尚无神器实例接收充能。嬗变未覆盖法师魔杖内嵌法杖、神器、饰品和完整符石池。决斗减伤沿用当前伤害吸收顺序，归返跨层沿用现有换层耗时。未验证全部敌人抗性、完整 JVM 时序与随机流、远程 CI 或独立验收。下一批按清单核对 12 种符石。

## 2026-12-18 · 十二种普通药剂与十二种异域药剂

Codex 从 dev@7b1f230 接续实现与开发自测。7b1b093 登记本批 U 授权，49755bd 接入物品、结算、存读和托管验证，9e2b8bf 接入药剂桌面选取与冒烟。本批覆盖 P1-02 的 12 条 `potion` 与 12 条 `exotic_potion`。累计 71/127，整包 Ready（执行中），待独立复核。

### P3-03-A · 药剂配对与效果

[配对表](../../scripts/world/items/PotionRules.cs)将异域药剂映射到普通药剂的鉴定键，标签和知识共享，图块换行，物品实例、堆叠、快捷槽和效果独立。保留 12 个普通药剂外观键、36 项图鉴和普通生成池。依据见[来源记录](../provenance.md#p3-03-消耗品与环境)。[药剂测试](../../tests/managed/items/PotionTests.cs)分别比对两组清单，逐个执行饮用与可见格投掷、保存、重建架构和读档。下表时长为施加时长，常规动作耗时 1，整数时钟结算后读档可能已递减。

| 普通药剂及作用 | 异域药剂及作用 |
| --- | --- |
| 力量，基础力量 +1 | 肌肉记忆，选一件武器、投掷武器或护甲，力量需求永久 -2，不可重复 |
| 治疗，按生命上限 80% 加 14 分期治疗并清除指定减益 | 奥术护盾，生命上限 60% 加 10 的屏障，保留更高值 |
| 灵视，感应敌人 20 回合 | 魔能透视，半径 12、50 回合，解除并免疫失明 |
| 冰霜，九宫格寒气 10，逐步累积寒意至冰冻 | 极速冰冻，九宫格瞬冻 10，水中 30，非飞行目标缠绕 10 |
| 液火，九宫格火焰 2，向四邻可燃物蔓延 | 火龙吐息，方向、6 格、60 度，致残 5 并引燃 |
| 毒气，落点 1000，扩散伤害 | 腐蚀酸雾，九宫格每格 25，腐蚀续期及递增伤害 |
| 极速，移动速度三倍 20 回合 | 精力回复，移动速度提高 50% 持续 100 回合 |
| 隐形，20 回合 | 暗夜迷雾，九宫格每格 180，遮挡敌方视线 |
| 浮空，饮用 20 回合，投掷产生 1000 眩晕气体 | 暴风骤雨，九宫格每格 120，跳过落点压格，淹没陷阱并灭火 |
| 麻痹，落点 1000，扩散麻痹 | 大地护甲，初始 2 加等级整除 3，每 50 回合衰减一层 |
| 净化，饮用获得 20 回合气体免疫，投掷驱散附近环境效果 | 全面净化，清除负面状态、恢复饱食度、保护 5 回合，投空不鉴定 |
| 经验，获得当前升级所需的整级经验 | 神意启发，四阶各限一次，各加 2 点，按天赋开放条件生效 |

### P3-03-B · 选择、连锁与续局

- [业务选择](../../scripts/system/dungeon/DungeonGameplaySystem.ExoticPotions.cs)与[桌面入口](../../scripts/ui/spd/DungeonPage.Potions.cs)共用目标规则。已知药剂确认前取消不消耗物品或时间。首次饮用未知合剂先鉴定、扣一瓶，记录来源和待选类型，不推进时间。只接受对应的 `ResolvePotion`，完成后拒绝重放。放弃已用的肌肉记忆和火龙吐息耗时 1，神意启发必须选阶层。覆盖最后一瓶、中途续局、错 ID、重复精通、无效方向和非法阶层。
- [火冻](../../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)与[气体](../../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)按楼层保存稀疏格。新增字段为空或为默认值时省略。核对越界、非法浓度、状态负载、待选物品身份、启发掩码、非战士屏障、长时腐蚀、净化抗性和透明视野。普通冰霜首次冻结若打碎净化药剂，会清除尚未遍历的寒气格。
- 开发回归曾有两例跨层液火未立即烧掉高草，以及一例寒气反复唤醒已催眠怪物。恢复落地地形反应并限制首次受寒时唤醒。保留原测试，最终全量通过。
- 实验室以 301004、第一层、Empty、数量 2 对每个 ID 各执行一次 use 和 throw，48 组退出 0。核对 sewer.json 中的动作耗时、实例数量和三种首次待选。固定落点 868 与英雄 908 相邻，极速冰冻两条路径均会冻碎另一瓶。CLI 的三种待选后续由托管和桌面测试覆盖。

### 药剂验证复现

按[开发说明](../development.md)设置 Godot 控制台路径。Debug 全量 1580、Release 专项 410 通过，无跳过。Godot 导入、已有三项无头回归和[药剂鼠标操作](../../tests/godot/potion_actions_smoke.gd)三种样本的无头与窗口版均退出 0。专项检查鉴定、选取、第二瓶取消、存档结果与继续游戏，退出有既有的 `Cannot clear frozen container` 警告。日志在本机 `artifacts/p303-pot*.log`、`artifacts/p303-potlab/`，窗口截图在 `artifacts/save-potion*.png`。

```powershell
dotnet test tests/managed --no-restore
$filter = 'FullyQualifiedName~SeedTests|FullyQualifiedName~PotionTests|FullyQualifiedName~EquipmentBonusTests|FullyQualifiedName~DartTests|FullyQualifiedName~FoodTests|FullyQualifiedName~ArmorReactionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore -c Release --filter $filter
New-Item -ItemType Directory -Force artifacts | Out-Null
foreach ($id in 'potion_of_mastery','potion_of_dragons_breath','potion_of_divine_inspiration') {
    @{seed=301004; depth=1; id=$id; quantity=3; terrain='Empty'; action='none'} |
        ConvertTo-Json | Set-Content -Encoding utf8 artifacts/p303-pot-case.json
    dotnet run --project tests/sewer_lab --no-restore -- artifacts/p303-pot-case.json *> artifacts/p303-pot-case.log
    $fixture = Join-Path (Get-Content artifacts/p303-pot-case.log -Tail 1) 'sewer.json'
    & $godot --headless --path . --script res://tests/godot/potion_actions_smoke.gd -- $fixture
    & $godot --resolution 1920x1017 --rendering-method gl_compatibility --path . --script res://tests/godot/potion_actions_smoke.gd -- $fixture --capture
}
```

### 药剂验证边界

正式生成池与炼金配方未改。神意启发保存四阶标记，当前仅有前两阶战士天赋训练。吐息沿用项目阴影投射计算扇形遮挡，未逐格比对 Java ConeAOE。火冻、气体和抗性按项目整数时钟与现有角色能力结算。未覆盖完整生态、额外场效动画、历史客户端迁移、整局 JVM 随机对照或远程 CI。桌面仅实操上述三类选取。

## 2026-12-18 · 十二种种子

基线 dev@e7f1aec。Codex 继续实现与自测。业务、存读和托管用例 364ed5f，授权范围 388a714，桌面与验证 5048253。I/D 及本包必要的 S，U 仅限本批种植、投掷、踩踏和对应验证。未改正式生成。合计 35 条食物和 12 条种子已有逐项开发证据，整包仍为 Ready（执行中）。

### P3-03-A · 种植与效果

[种植与踩踏](../../scripts/system/dungeon/DungeonGameplaySystem.PlantsAndEntities.cs)对照 [4.0.3 源码](../provenance.md#p3-03-消耗品与环境)。原地种植和投掷默认各耗时 1，取走一枚。跨层种子在目标层落地时复用放置逻辑。脚下已有角色也保留新株。枯萎先移株，替换不会激活旧效果。普通枯萎保留原版莲花概率为零时的随机消费。种子目录与食物、飞镖共享权重表，楼层已有的整数抽样入口保持不变。

[种子测试](../../tests/managed/items/SeedTests.cs)按 P1-02 逐项核对下表。每行都经过原地种植、等待、读档、换种、再读档，另走投掷、读档、踩踏、效果读档。共同检查无效目标不扣时、不扣物、默认投掷、快捷槽要求瞄准、背包数量、已知植株和地形。

| ID | 触发与验证 |
| --- | --- |
| `seed_blindweed` | 失明、残废各 10，排除寒意 |
| `seed_earthroot` | 获得上限等于最大生命的根甲，离格清除。另测怪物受击扣甲和读档 |
| `seed_fadeleaf` | 同层传送，封锁区域只选连通落点。验证落到星花继续触发 |
| `seed_firebloom` | 引燃所在格和可燃地形，检查余烬与燃烧 |
| `seed_icecap` | 非实心九宫格，普通地面冻结 10，水中 30。首冻抽取主背包普通药剂或生肉，力量药剂豁免 |
| `seed_mageroyal` | 共用治疗药剂净化清单，清除中毒和失明，保留燃烧 |
| `seed_rotberry` | 枯萎返还一枚种子，踩踏才释放 100 单位毒气。另测连续替换合堆和火烧返种 |
| `seed_sorrowmoss` | 中毒时长为 6 加四舍五入的楼层深度乘 2/3，首层起始 7 |
| `seed_starflower` | 祝福 30，无额外五分之一返种 |
| `seed_stormvine` | 眩晕追加 10，验证已有眩晕剩 7 时踩踏后余 16 可读档 |
| `seed_sungrass` | 原地按 (40 + 最大生命) / 150 累积治疗，保存余量和小数进度，重复生效可叠加，离格清除 |
| `seed_swiftthistle` | 时间气泡含触发动作共 7，余额到 0 仍可读档，下一次超额耗时释放。按格去重并保留先后，释放时读取最新植株，换层解除延迟陷阱 |

### P3-03-B · 交互与续局

- 空地、装饰空地、余烬、高草及犁过的草变为草地。水、井、特殊地板和楼梯保留原地形。陷阱位落下种子并压格。深渊落种中途读档后只交付一次。另测飞行落地、缠绕限制、掉落物压格及怪物脚下种植。
- [存档校验](../../scripts/persistence/RunSaveCodec.cs)拒绝边界格、重复格、未知植株、重复或越界延迟格及载荷错用。旧档缺新增字段时沿用默认值。时间气泡期间踩烈焰花、换星花、存读两次，释放后只出现一次祝福。
- [桌面入口](../../scripts/ui/spd/DungeonPage.Items.cs)在种子袋详情和右键菜单同时提供「扔出」「种植」。默认投掷。瞄准时点自己取消，平时点击脚下植物尝试踩踏。等待键保持独立。桌面操作通过异步 HeroIntent 进入同一规则。
- 首轮 247/248。原有测试要求魔皇草清除燃烧，另有将时间气泡当极速、根甲当祝福、眩晕当麻痹、毒气当中毒的旧断言。按对应 Java activate 和 PotionOfHealing.cure 修改了[原测试](../../tests/managed/entities/PlantsHeapsAndEntitiesTests.cs)，新增独立输入覆盖这些差异。

### 种子复现


在 [开发说明](../development.md) 的环境中运行。实验室 24 组用例使用 301004、第一层、空地、数量 2，分别对上表每个 ID 做一次 use 和 throw。逐个读取输出目录中的 sewer.json，验证背包剩 1 枚，use 在 908 格、throw 在 868 格写入对应植株，均耗 1 回合且未提前施加状态。以下脚本另备 3 枚星花种子供[桌面冒烟](../../tests/godot/seed_actions_smoke.gd)使用。

```powershell
$filter = 'FullyQualifiedName~SeedTests|FullyQualifiedName~FoodTests|FullyQualifiedName~ArmorReactionTests|FullyQualifiedName~EquipmentAndInventoryTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore --filter $filter
dotnet test tests/managed --no-restore
dotnet test tests/managed --no-restore -c Release --filter $filter
New-Item -ItemType Directory -Force artifacts | Out-Null
'{"seed":301004,"depth":1,"id":"seed_starflower","quantity":3,"terrain":"Empty","action":"none"}' | Set-Content -Encoding utf8 artifacts/p303-ui-case.json
dotnet run --project tests/sewer_lab --no-restore -- artifacts/p303-ui-case.json *> artifacts/p303-ui-case.log
$fixture = Join-Path (Get-Content artifacts/p303-ui-case.log -Tail 1) 'sewer.json'
& $godot --headless --editor --path . --import --quit
& $godot --headless --path . --script res://tests/godot/seed_actions_smoke.gd -- $fixture
& $godot --resolution 1920x1017 --rendering-method gl_compatibility --path . --script res://tests/godot/seed_actions_smoke.gd -- $fixture --capture
```

Debug 专项 297、全量 1511，Release 专项 294，全部通过，无跳过。Godot 导入、三条既有无头冒烟、星花专项无头与 GTX 1650 窗口均退出 0。专项通过鼠标事件操作种子袋与地图，点等待后取消一次投掷，挂起并核对种子数和植株，恢复后点脚下触发祝福，向左上格投出一枚，再次保存核对。日志见本机 `artifacts/p303-seed*.log`，截图见 `artifacts/save-seed-*.png`。冒烟退出仍有容器清理警告。

### 此批边界

桌面专项只操作星花，其余 11 种在托管命令和实验室覆盖。当前按项目整数时钟及楼层传送候选规则结算，持续火场、完整生态抗性、子职业、再生法杖莲花保种和禁止草药挑战未闭合。未运行整局 JVM 随机对照、远程 CI 或独立验收。下一批按清单核对 12 种普通药剂及 12 种异域药剂，随后为卷轴、符石、炸弹和其他条目补齐 A/B。

## 2026-12-18 · 食物、气体与地面物品

状态为 [Ready（执行中）](../work-packages/README.md)。Codex 负责实现与开发自测。基线 dev@72b0911，前置 [P3-01 R1](../acceptance/reports/P3-01.md) Accepted。领取 2c46623，用户授权 b718a94 将 S 限于本包存读、兼容和校验。未改变生成、桌面交互和其他任务的权限。整包尚未交付或独立验收。

| 实现提交 | 生产入口和设计约束 |
| --- | --- |
| 6bfd173 | [进食](../../scripts/system/dungeon/DungeonGameplaySystem.Food.cs)在消费前拒绝生果。食物先结算饥饿及自身效果，再触发进食天赋。熟果复用药效，保留自身名称，不登记药剂知识。[种子映射](../../scripts/world/items/SeedRules.cs)统一熟果、药剂及浆果和飞镖使用的默认抽样权重。 |
| c6c989e | [气体](../../scripts/system/dungeon/DungeonGameplaySystem.Gas.cs)由楼层持有，结算时先处理旧区域的角色，再扩散。快照仅提供可见格。离开某格不会把毒气变成随身中毒。 |
| 11eacbd | [地面堆](../../scripts/system/dungeon/DungeonGameplaySystem.Environment.cs)收到火冻效果时只处理散落物。冻结药瓶先移出地面，再按堆入队，每堆只碎一次。[碎裂](../../scripts/system/dungeon/DungeonGameplaySystem.PotionsScrollsQuickSlots.cs)与投掷压格分开，避免饮用及连锁再次触发脚下机关。 |

[原版依据](../provenance.md#p3-03-消耗品与环境)为 Shattered Pixel Dungeon 4.0.3 固定提交 0fbf411d7e785c4cd99e2459d5361e2c534d65f6。[P1-02 清单](../../tools/reference/items/item-catalog.json)的 127 条 P3-03 主归属中，首批核对 35 条食物，含已有口粮和神秘生肉。以下证据只覆盖本批。

### P3-03-A · 动作、效果、知识

[FoodTests](../../tests/managed/items/FoodTests.cs) 的 `P303_FoodMatchesFrozenCatalog` 核对清单集合、能量、默认鉴定、堆叠与快捷槽能力。`P303_ConsumeOrRejectAndResume` 对下列每个 ID 检查快照、无效投掷、食用、物品数量、动作时间、饥饿、知识和新架构读档。默认进食耗时 3，零食耗时 1。表中能量为饥饿上限截断前的数值。

| 食物 ID | 能量 | 动作与专项目标 |
| --- | ---: | --- |
| `ration` | 300 | 开局口粮合堆后消耗一份 |
| `small_ration`、`chargrilled_meat`、`stewed_meat`、`fish_leftover` | 150 | 烤肉可与地面火烤产物合堆，余鱼可由春节鱼产生 |
| `mystery_meat`、`frozen_carpaccio` | 150 | 各固定五种抽样结果，核对惩罚、收益和空结果。迟缓使进食耗时增至 6 |
| `phantom_meat` | 450 | 同时核对治疗、净化、隐形和树肤 |
| `berry`、`supply_ration` | 100、200 | 第二颗浆果掉落种子，备用口粮恢复生命。IronStomach 使零食耗时为 0 且不附加保护 |
| `meat_pie` | 900 | 饱腹起始 450，吃完余 447，搜索消耗额外 4。重吃刷新，饱腹期间每 18 回合额外回血 |
| `pasty`、`blandfruit_chunks` | 450 | 普通食用 |
| `pasty__lunar_new_year` | 300 | 其余 150 转为一份余鱼，满包落地 |
| `pasty__halloween`、`pasty__pd_birthday`、`pasty__shatteredpd_birthday` | 450 | 南瓜派恢复生命，两种生日蛋糕给予经验 |
| `pasty__winter_holidays`、`pasty__new_years`、`pasty__pride` | 450 | 法杖充能、临时屏障、相邻非首领魅惑 |
| `pasty__april_fools`、`pasty__easter` | 450 | 已接入进食，神器充能待 P3-05 联调 |
| `blandfruit` | 0 | 拒绝食用，无消耗，不可绑定快捷槽 |
| `blandfruit__firefruit`、`blandfruit__icefruit`、`blandfruit__sorrowfruit`、`blandfruit__earthfruit` | 450 | 默认投掷，分别对应火、冻、毒气、麻痹气体，普通落点留下果块 |
| `blandfruit__dreamfruit`、`blandfruit__stormfruit` | 450 | 食用获得气体免疫或浮空，投碎驱散气体或释放混乱气体 |
| `blandfruit__rotfruit`、`blandfruit__sunfruit`、`blandfruit__fadefruit`、`blandfruit__swiftfruit`、`blandfruit__blindfruit`、`blandfruit__starfruit` | 450 | 力量、治疗、灵视、极速、隐形、经验。投掷保持完整 |

`P303_ThrowFruitWithoutLearningPotion` 对照全部 12 组种子、熟果和药剂，检查落点、剩余数量、日志、类型知识和读档。[WarriorTests](../../tests/managed/dungeon/WarriorTests.cs) 覆盖治疗药剂投掷不加屏障、净化和浮空等投掷可加屏障、果实不触发药剂天赋。

### P3-03-B · 边界、连锁与存读

- [FoodTests](../../tests/managed/items/FoodTests.cs) 用目标 -1 验证投掷未扣时、未扣物。耗尽的旧实例不能再次触发零食。覆盖浆果跨读档计数、旧档缺字段、饱腹重复及剩余时间非法、非战士屏障续局。保留原序列化字段 `barrierFromGlyph`。未改存档版本。
- [GasTests](../../tests/managed/items/GasTests.cs) 分别验证可见与不可见碎裂、开阔地首轮五格和中心浓度 199、先离开再扩散、读档后继续结算、阻挡眩晕移动仍耗时、关门隔断净化和免疫。缺字段按空场恢复，拒绝边界格、越界格及非正浓度。
- [ConsumableHeapTests](../../tests/managed/items/ConsumableHeapTests.cs) 验证井和深渊的完整落物、未开箱内容隔离、火烤冰冻合堆、水中保护、升级卷轴和力量药剂豁免。冰霜果引发两堆冰霜药剂及一堆毒气药剂连锁，整次耗时 1，续局后果块仍只有一份。
- 首轮暴露开局口粮描述影响快照摘要，恢复既有描述并保留原摘要。修正对通用投掷与默认瞄准的混淆，区分地缚果进食耗时和后续麻痹等待。冰霜法杖用例加入阻挡弹道的角色，以实际碰撞格校验。投掷治疗药剂、毒气造成随身中毒的旧断言按原版调整。

### 本地复现

Windows，.NET 10，Godot 4.7.2 Mono。以下命令最终均退出 0，日志在本机 `artifacts/p303-*.log`，不入库。

```powershell
$filter = 'FullyQualifiedName~FoodTests|FullyQualifiedName~GasTests|FullyQualifiedName~IdentificationQuickSlotsAndPersistenceV5Tests|FullyQualifiedName~KeysWellsBarricadeAndStatueTests|FullyQualifiedName~ArmorCurseTests|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~WarriorTests|FullyQualifiedName~ConsumableHeapTests|FullyQualifiedName~PlantsHeapsAndEntitiesTests|FullyQualifiedName~WandAndRingRulesTests|FullyQualifiedName~TrapAndEcologyTests'
dotnet test tests/managed --no-restore --filter $filter
dotnet test tests/managed --no-restore --no-build
dotnet test tests/managed --no-restore -c Release --filter $filter
foreach ($name in 'application_cqrs_smoke','dungeon_view_session_smoke','desktop_ui_smoke') {
    & $godot --headless --path . --script "res://tests/godot/$name.gd"
}
```

Debug 专项 192，Debug 全量 1462，Release 专项 190，均无失败或跳过。三条 Godot 冒烟通过，退出均记录 MicrosoftDiContainer 的 `Cannot clear frozen container` 警告。冒烟验证现有启动、交互、挂起和恢复流程，未在桌面逐项操作新增食物。

将以下每行单独保存为一个 JSON 文件，按 [下水道实验室说明](../development.md) 运行 `dotnet run --project tests/sewer_lab --no-restore -- <文件>`。两例均接受一个动作，核对输出目录的 `sewer.json`。

```jsonl
{"seed":301004,"depth":1,"terrain":"Empty","id":"blandfruit__stormfruit","quantity":2,"action":"throw"}
{"seed":301004,"depth":1,"terrain":"Empty","id":"meat_pie","quantity":1,"action":"use"}
```

暴风果剩 1 枚，格 868 有 1 份果块，混乱气体在 829、868、869、907 四格的浓度依次为 332、249、249、332。全肉大饼消耗完，`well_fed` 剩余 447。

### 待做与差异

1. 下一批核对 12 种种子，检查落点、替换旧株、踩踏、抵抗及中途存读。再核 24 种药剂、24 种卷轴、12 种符石、12 种炸弹及 8 个其他条目。部分已有行为，需逐项补齐 A/B。选取取消尚未做桌面验证。
2. 节日形态由 ID 指定，未按日期切换。虹色药剂按相邻合格目标中最小 ActorId 选择，未接界面焦点。愚人节和复活节神器充能、备用口粮与披风、饮食挑战、丰饶之角待联调。完整配方归 P3-07，正式生成归 P3-10。
3. 气体沿用项目整数时钟，火冻沿用即时范围结算。持续火场、完整抗性和跨层演算、与 JVM 的调度及随机续流对照仍待完成。未增加桌面气体绘制，未运行历史客户端迁移、远程 CI 或图形窗口实机复核。
