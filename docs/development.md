# 开发说明

## 开发分支

先看[当前交接](execution/README.md#当前交接)，核对分支、工作区和远端。P7 重构沿用 `refactor`，检查[P6 回退点](work-packages/phases/p6.md#回退点)及未推提交，保留本地历史。仅在同一历史上快进同步。

以下命令只适用于日常 `codex` 分支的干净检出。

```bash
git fetch origin refs/heads/codex:refs/remotes/origin/codex
git switch codex
git merge --ff-only origin/codex
git status --short --branch
```

本地尚无该分支且自动跟踪未生效时，第二步改用 `git switch -c codex origin/codex`。若分支已分叉，先核对两侧提交并保留本地修改。旧记录中的分支名用于追溯历史，复跑时按提交号定位。

旧检出若有 `codex/*` 本地分支，先确认各分支的提交均已合入远端 `codex`，再改名或清理。Git 不允许 `codex` 与 `codex/*` 同时作为分支名存在。

当前 CI 自动检查推送到 `main`、`dev` 的提交及以这两个分支为目标的 PR。直接推送 `codex` 时，按改动运行相关测试，在交接中记录实际结果。

## 环境与运行

Godot **4.8 .NET**、.NET 10 SDK、GFramework 3.8.0；版本由工程文件和 `global.json` 固定。桌面端使用键鼠。手机试装见 [Android ARM64 导出、验证与实机检查](execution/submissions/android-arm64.md)。

Linux x86_64 普通开发任务在仓库根目录运行 `bash tools/cloud/dev.sh setup`，然后运行 `bash tools/cloud/dev.sh smoke`。发布可复用环境前，先从干净检出运行 `python3 -B tools/cloud/prepare.py`。需要查看 4.0.4 桌面版时，按[原版桌面对照](execution/submissions/cloud-environment.md#原版桌面对照)配置 `--reference`。Android 和桌面导出、隔离复验、资料恢复及签名见[云端开发环境](execution/submissions/cloud-environment.md)。

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal

$godot = 'C:/Program Files/Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --path .
```

也可用 Godot .NET 编辑器打开根目录 `project.godot`。产品入口为 `scenes/ui/spd/title_page.tscn`。

## 测试

| 目录 | 内容 |
| --- | --- |
| `tests/managed/` | xUnit 测试，复用生产 ApplicationModule 与 dispatcher |
| `tests/godot/` | 真实场景、按钮、事件、页面进退与主线程显示 |
| `tests/fixtures/` | 固定参考数据；原版样本在 `shattered/4.0.3/` |
| `tests/random_kernel_compile/` | 随机内核脱离 Godot / GFramework 的编译检查 |

两个纯 .NET 目录通过 `.gdignore` 排除 Godot 导入。

```powershell
dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj
& $godot --headless --path . --script res://tests/godot/desktop_ui_smoke.gd
```

其他场景测试使用同一命令替换脚本路径：

| 脚本 | 检查内容 | 成功标记 |
| --- | --- | --- |
| `tests/godot/android_touch_smoke.gd` | 2400×1080 模拟触摸，快捷栏与快捷背包长按和取消、单步、拖动、保存与续局 | `PASS android touch:` |
| `tests/godot/desktop_ui_smoke.gd` | 标题、选英雄、地牢行动、保存挂起、续局与结束 | `DESKTOP UI SMOKE PASS` |
| 同脚本加 `-- --sewer-death --death-title` | 死亡结算重开、返回标题、空档选人 | `P5-01 DEATH TITLE PASS` |
| 同脚本图形模式加 `--verbose`，分别传 `-- --quit-dungeon`、`-- --close-dungeon` | 地牢菜单打开和关闭两种状态下重复请求关闭窗口。需启用音乐，可用 Dummy 驱动。核对完整进程输出 | `P5-01 DUNGEON STOP PASS` 且无资源或实例泄漏 |
| `tests/godot/dungeon_view_session_smoke.gd` | 地牢视图会话令牌、状态头/内容分离计版、请求匹配、去重与退出重入 | `DUNGEON VIEW SESSION SMOKE PASS` |
| `tests/godot/application_cqrs_smoke.gd` | 基础 CQRS、请求关联、页面重入和退出 | `SMOKE PASS` |
| `tests/godot/asset_preview_smoke.gd` | 角色动画、图集、整数缩放、音频与页面重入 | `ASSET PREVIEW SMOKE PASS` |
| `tests/godot/title_background_preview_smoke.gd` | 标题淡隐、恢复点击隔离、缩放与退出重入 | `TITLE BACKGROUND PREVIEW SMOKE PASS` |
| `tests/godot/p5_navigation_smoke.gd` | 局外切页、开发预览、取消新建。紧接着另起进程加 `-- --cold` 验证设置恢复和坏档取消。只用 artifacts/p5/nav-test | `P5-01 RAPID NAVIGATION PASS`、`P5-01 COLD CORRUPT PASS` |
| `tests/godot/ui_scenes_smoke.gd` | 独立装载、双实例隔离、按钮与文字主题、隐藏滚动条保留滚动 | `UI SCENES PASS` |
| `tests/godot/menu_layers_smoke.gd` | 局外设置与语言、日志、职业页签、二级弹窗逐层返回 | `MENU LAYERS SMOKE PASS` |
| `tools/assets/verify_shattered_slice.gd` | 原图、音频和 SpriteFrames 帧序列 | `SLICE PASS` |
| `tools/assets/verify_actor_frames.gd` | 完整生物 SpriteFrames、每槽位裁片与基础时序 | `ACTOR FRAMES LOAD PASS` |
| `tools/assets/verify_art_resources.gd` | 全量美术原图、裁片、九宫格、TileSet 与火焰序列 | `ART RESOURCES LOAD PASS` |
| `tests/godot/effect_resources_smoke.gd` | 粒子 JVM 样本、独立效果生命周期、实例材质；图形模式另验实际 shader 像素 | `EFFECT RESOURCES SMOKE PASS` |

CI 在 main / dev 的推送与拉取请求中运行素材哈希、语言表、云端工具测试、托管测试、随机内核编译、Godot 导入和七套场景冒烟（含 `dungeon_view_session_smoke.gd` 地牢投影负向脚本）。场景验证检查退出码、成功标记及引擎错误。

## 正式构建通关回放

Windows 下执行 `python tools/verify/fast_003/verify.py artifacts/fast003-check`。使用新的输出目录，按[回放说明](../tools/verify/fast_003/README.md)安装官方模板。工具从提交导出独立 Release，向窗口发送键鼠输入，核对六条路线与业务存档摘要。未提交的修改不参与构建。

## 一区物品重放

在仓库根目录运行 Debug 命令行入口。输出末行是本次独立目录，包含 case.json 和 sewer.json。将命令末尾的示例路径换为输出的 case.json 即可重放。每次运行使用新的临时目录，忽略 SPD_SAVE_DIR。

```powershell
dotnet run --project tests/sewer_lab -- tests/sewer_lab/example.json
```

| JSON 字段 | 取值 |
| --- | --- |
| seed、depth | 必填，64 位有符号种子和 1–5 层 |
| holder、heroLevel | 默认 warrior、1 级。另支持 mage、rogue、huntress、duelist、cleric，等级 1–30 |
| id | [清单](../tools/reference/items/item-catalog.json) playable_entries 的 id，省略可作空白对照。未知 ID 与未实现 ID 分开报错 |
| placement | before 生成前入包，equipped 生成前装备，backpack 生成后入包（默认），ground 生成后落地，vault_reward 按职业生成镜子武器奖励并入包 |
| quantity、level、identified、cursed、charges | 堆叠数量 1–999，可升级物品 0–30，鉴定与诅咒布尔值，饰品为 0–3 级，魔能触媒仅为 0 级。神器使用内部等级（自然之履 0–3、沙漏和锁链 0–5，其余 0–10）。法杖和有硬上限的神器充能为 0 至当前上限，炼金工具箱可储能，锁链可超出自然上限。盗贼自带暗影斗篷，牧师自带神圣法典，不能重复放置。职业已知类型及堆叠遵循正式规则 |
| bonuses | 可选对象。hardened、mastered、curseInfused 是布尔值，默认均为 false。按硬化、精通、注能的顺序执行装备规则。vault_reward 禁止覆盖奖励属性 |
| target、terrain | 从 0 开始的行优先格号。省略时从入口邻近空格选取。可把空闲可通行目标格改为 Empty、Grass 或 Water |
| page | 散页在所属文献中的编号，从 0 起。非零值只允许 ground。guide_page 为 0–6，alchemy_page 为 0–8，五种 region_lore_page 为 0–5。guidebook 固定解锁指南开头七页 |
| action、targetItem | 一次正式动作，wait（默认）、move、use、equip、throw、shoot（仅灵能弓）、zap、drop 或 none。use 可传目标物品实例号。地面投放可用 move 拾取，或用 wait、none 检查地面状态 |

五个状态 ID 使用正式宿主。backpack 仅允许 backpack，复用角色的根背包。lost_backpack 仅允许 ground，把真实背包内容放进遗包。两者使用默认数量与等级，只允许 none、wait、move。broken_seal__glyph 在纹章上生成刻印。beacon_of_returning__set 和 reclaim_trap__stored 允许 ground 或 backpack，分别记住当前英雄位置和警报陷阱。复现命令和逐项断言见 [P3-09](../tools/verify/items/README.md)。

用以下配置拾取最后一张炼金散页，续玩后可从日志阅读。文献不占背包格。后期任务的专属地点由 [QuestItemTests](../tests/managed/items/QuestItemTests.cs) 构造，实验室仍限 1–5 层。

```json
{"seed":301004,"depth":1,"id":"alchemy_page","page":8,"placement":"ground","action":"move"}
```

检查饰品生成修正时使用 `before`，在同种子、同深度下去掉 id、level 和 placement 得到空白对照。以二层 +3 陷阱元件为例，只有原来抽到普通特性时才会覆盖。用 `backpack` 入包不会重绘已生成的楼层。

```json
{"seed":301004,"depth":2,"id":"trap_mechanism","level":3,"placement":"before","action":"none"}
```

用以下配置重放三种效果共存的巨斧。硬化要求已鉴定且未绑定，注能按种子独立抽诅咒并绑定。基础等级 +6，注能后显示 +8，精通后力量需求 15。存档保留基础等级和三项标记。这个入口只在 Debug 创建物品时生效。

```json
{"seed":20260505,"depth":2,"id":"greataxe","placement":"equipped","level":6,"identified":true,"bonuses":{"hardened":true,"mastered":true,"curseInfused":true},"action":"wait"}
```

用以下配置重放附魔灵能弓射击。改为 `"holder":"duelist"`、`"id":"mirror_sword"`、`"action":"equip"` 可验证 +3 附魔巨剑。两者均由金库奖励规则确定等级、附魔和鉴定状态，不能另配等级、鉴定、诅咒或充能。实验室保留持有者的开局装备，只模拟取得奖励后的操作。

```json
{"seed":456,"depth":1,"holder":"huntress","heroLevel":20,"id":"spirit_bow","placement":"vault_reward","action":"shoot"}
```

原有 example.json 在第 5 层投放两瓶力量药剂、设置水格并饮用一瓶。每份配置最多投放一堆。入口独立于桌面游戏，发布构建不编译。地形名称区分大小写。若入包或移动拾取会因合堆丢失诅咒状态，配置会被拒绝。见 [P2-05 复验](acceptance/reports/P2-05.md)。

## 素材预览与截图

```powershell
& $godot --path . res://scenes/ui/dev/asset_preview/asset_preview_page.tscn
& $godot --path . res://scenes/ui/dev/effect_preview/effect_preview_page.tscn
& $godot --path . --resolution 960x600 --script res://tools/capture/asset_preview_capture.gd -- --output-dir artifacts/a-002
& $godot --path . --resolution 960x600 --script res://tools/capture/desktop_ui_capture.gd
& $godot --path . --resolution 960x600 --script res://tests/godot/title_background_preview_smoke.gd -- --capture
& $godot --path . --resolution 1920x1017 --rendering-method gl_compatibility --script res://tests/godot/menu_layers_smoke.gd -- --capture
```

截图需要图形渲染器。局外截图写入 `artifacts/menu-*.png`，1920×1017 默认 3×，旧[标题视觉专题](research/title-page-visuals.md)采用 2×。标题图形交互测试会移动鼠标，结束时恢复位置。其他截图默认写入 `artifacts/a-002/`、`artifacts/desktop-ui/` 和 `artifacts/title-background-preview/`。

## UI 场景和样式

从 [选角页](../scenes/ui/spd/hero_select_page.tscn) 看场景组合。打开子场景 [HeroControls](../scenes/ui/menu/hero_select/controls.tscn)，可以在检查器里选中 `Selection/StartButton`，查看按钮、图标、标题三个节点。头像按职业列表逐一实例化 [portrait.tscn](../scenes/ui/component/hero/portrait.tscn)。本地化、按钮回调和随窗口尺寸变化的位置在 [HeroSelectPage.cs](../scripts/ui/spd/HeroSelectPage.cs) 绑定。

地牢中的物品选项窗口按以下层级组合。缩进表示父子关系，右侧是可单独打开的场景。

```text
DungeonPage                           spd/dungeon_page.tscn
  MenuLayer                           menu/menu_layer.tscn
    Surface
      WindowShadow                    component/common/window_shadow.tscn
      ItemOptions                     panel/dungeon/item_options.tscn
        ItemTitle
        Choices (ScrollContainer)
          Rows (VBoxContainer)
            Option                    component/dungeon/option_row.tscn
              Action (Button)
                Caption (Label)
```

- [MenuLayer](../scripts/ui/spd/MenuLayer.cs) 处理缩放、顶层返回与窗口外点击。[DungeonPage.Modals](../scripts/ui/spd/DungeonPage.Modals.cs) 决定窗口相对背包还是屏幕居中。
- [DungeonPage.ItemOptions](../scripts/ui/spd/DungeonPage.ItemOptions.cs) 按快照填充可选项，绑定 `Pressed`，并在执行前核对当前会话和选择状态。更改按钮外观不需要修改物品规则。
- [UiScenes](../scripts/ui/spd/UiScenes.cs) 缓存 PackedScene。每次实例化都创建新的节点，适用于重复条目和多层弹窗。固定子节点通过场景内路径绑定，改名或重新分组时同步更新这些路径。
- 在 [theme.tres](../scenes/ui/theme.tres) 调整通用样式。控件通过 `Theme Type Variation` 选择 `red_button`、`window_panel`、`SpdTitle`、`SpdBody` 等样式。按钮的各个状态复用已有九宫格。字体偏好、数字位图、按文本宽度缩小字号及屏幕像素窗口的放大贴图保留运行时处理。
- 检查静态结构可在编辑器里打开单个场景。空标题、图标、列表和依赖当前局的数据需要从对应页面进入查看。运行 `ui_scenes_smoke.gd` 检查场景能否装载，再用对应交互冒烟验证输入和布局。

### 物品格的显示与信号

在编辑器里打开 [item_slot.tscn](../scenes/ui/component/dungeon/item_slot.tscn)。根节点是挂有 [ItemSlotView](../scripts/ui/spd/ItemSlotView.cs) 的 Button。格子入树后调用 `Render(item)` 就能显示基础图标、数量、力量和等级。实际背包还传入英雄快照与装备光效，按当前装备和识别状态补齐显示。

### 背包如何接收物品格信号

- [常驻背包场景](../scenes/ui/panel/dungeon/inventory_pane.tscn) 挂载 [InventoryPaneView](../scripts/ui/spd/InventoryPaneView.cs)。`Render` 按英雄快照更新装备栏、物品网格、水袋、货币和选物提示。点子袋或按 F1 到 F5 发出 `BagRequested`，页面处理瞄准打断并记住页签，再刷新背包。
- [选物弹窗场景](../scenes/ui/panel/dungeon/inventory_window.tscn) 挂载 [InventoryWindowView](../scripts/ui/spd/InventoryWindowView.cs)。每次打开时调用一次 `Bind`。切页复用 `GridContainer` 中的 25 个格子，发出 `BagChanged` 让页面记住选择。装备顺序、容器排序和水袋归属见 [InventoryLayout](../scripts/ui/spd/InventoryLayout.cs)。
- [快捷背包场景](../scenes/ui/panel/dungeon/quick_bag.tscn) 挂载 [QuickBagView](../scripts/ui/spd/QuickBagView.cs)。长按背包按钮或 I 打开。`Collect` 按装备、随身物品顺序筛选，指定子袋时只列出袋内物品。`Bind` 创建格子，`Place` 在入树后调整大小与位置，每行最多 14 格。长按显示操作菜单，点按交给页面执行首选动作。

以弹窗选物为例，可以沿下面三步跟踪一次点击。

1. `ItemSlotView` 在点按时发出 `ItemSelected(itemId)`，可长按的格子按住 0.5 秒后发出 `ItemHeld(itemId)`。切页、移出、隐藏或退树会取消按压，长按松手不会再次选中。
2. [InventoryView](../scripts/ui/spd/InventoryView.cs) 核对格子归属、可用状态和实例号，把来源格子与实例号一起转发给页面。[BindInventoryView](../scripts/ui/spd/DungeonPage.Input.cs) 处理 `GestureStarted` 和 `GestureEnded`，协调自动行走、顶层窗口和输入打断。
3. [ShowBagWindow](../scripts/ui/spd/DungeonPage.Inventory.cs) 校验选物会话，从原快照找回物品并交给 `ChooseItem`。炼金可用数量只影响显示和长按预览。业务命令由本次选物的回调提交。复活保留位仍用原生按钮处理空格点击。

### 快捷栏如何使用槽号

[QuickSlotBarView](../scripts/ui/spd/QuickSlotBarView.cs) 对应 [quick_slot_bar.tscn](../scenes/ui/panel/dungeon/quick_slot_bar.tscn)。在编辑器中打开它可以看到六个格子和左、中、右三种边框。每格复用 `ItemSlotView` 的长按计时，但空格也可操作，所以快捷栏按从 0 开始的槽号发送请求。

- 点按或鼠标中键发出 `ActivationRequested(index)`。页面读取当前绑定，空槽进入选物，已绑定格交给对应物品的使用流程。
- 长按或鼠标右键发出 `BindingRequested(index, held)`。页面只在长按时提供触觉反馈。重绑、失焦或离开场景会取消正在进行的按压。
- 从 [DungeonPage.Hud.cs](../scripts/ui/spd/DungeonPage.Hud.cs) 跟踪两种请求。页面校验会话与输入权限，负责发出命令和标记瞄准来源。快捷栏与快捷背包之间无需相互查找节点。

[格子测试](../tests/godot/components/ItemSlotViewTest.cs)、[背包场景测试](../tests/godot/components/InventoryViewTest.cs) 和[快捷栏与快捷背包测试](../tests/godot/components/QuickViewsTest.cs) 随[组件测试宿主](components.md#验证)运行。[背包回放](#p5-08-背包与炼金复跑)用 `--case select --case window --case pages --case hold --case quick-bag --case liquid-metal --case cancel --case holster` 检查实际输入与命令次数。

### 物品详情和操作弹窗

- [item_detail.tscn](../scenes/ui/panel/dungeon/item_detail.tscn) 挂载 [ItemInfoView](../scripts/ui/spd/ItemInfoView.cs)。选物时长按预览只绑定图标、名称、已知等级、数量与说明。地格和怪物查看也复用这套布局。窗口根据可用空间调整宽度，长文只滚动正文。
- [item_actions.tscn](../scenes/ui/panel/dungeon/item_actions.tscn) 继承详情场景，根脚本为 [ItemActionView](../scripts/ui/spd/ItemActionView.cs)。点按物品时打开，底部每行最多三个操作，收纳按钮在笔记旁。炼化的金币和能量选项各占一行。
- [item_context.tscn](../scenes/ui/panel/dungeon/item_context.tscn) 用相同的操作脚本显示紧凑右键菜单。首选动作排到最前面，信号参数仍是原操作列表的下标。

从 [ShowItemActions](../scripts/ui/spd/DungeonPage.Items.cs) 可以跟踪信号如何变成一次操作。页面保留可执行的动作列表，视图只接收显示信息。收到 `ActionRequested(index)` 或 `JournalRequested` 后，页面核对会话、当前快照、顶层窗口与待处理命令。动作还要校验下标和可用状态，随后关闭窗口并执行对应回调。参见[物品弹窗组件测试](../tests/godot/components/ItemPopupTest.cs)。

### 物品选项和悬浮提示

- [ItemOptionsView](../scripts/ui/spd/ItemOptionsView.cs) 挂在 [item_options.tscn](../scenes/ui/panel/dungeon/item_options.tscn)。标题固定，说明和选项共用隐藏滚动条的滚动区。每个窗口绑定一次，横竖屏切换时重排现有行。
- [OptionRowView](../scripts/ui/spd/OptionRowView.cs) 挂在 [option_row.tscn](../scenes/ui/component/dungeon/option_row.tscn)。点选和查看说明分开发信号。窗口转发原始选项下标，正文不占下标。需要长按时复用页面的手势处理。
- [ItemHintView](../scripts/ui/spd/ItemHintView.cs) 挂在 [item_hint.tscn](../scenes/ui/component/dungeon/item_hint.tscn)。背包格和 HUD 按钮共用 0.3 秒悬浮延迟，按 HUD 局部坐标定位，楼层说明单独换行。页面控制弹窗期间的提示取消。

以附魔卷轴为例，点说明图标后，[ShowItemOptions](../scripts/ui/spd/DungeonPage.ItemOptions.cs) 收到 `InfoRequested(index)`，在选择窗口上方打开说明。返回后仍可选择。收到 `OptionRequested(index, held)` 时，页面检查会话、快照、顶层窗口和选项状态，关闭窗口后只执行一次回调。可用[组件测试](../tests/godot/components/ItemOptionsTest.cs)检查布局和信号，用[卷轴回放](../tests/godot/scroll_actions_smoke.gd)检查回合与存档。

### 升级预览、幽灵配装与奖励弹窗

这三个窗口和物品选项共用 [ItemDialogView](../scripts/ui/spd/ItemDialogView.cs)。进入场景树时监听父容器尺寸，退出时解除监听。[DungeonPage](../scripts/ui/spd/DungeonPage.Modals.cs) 负责将窗口放在背包附近或屏幕中央。

- [upgrade_preview.tscn](../scenes/ui/panel/dungeon/upgrade_preview.tscn) 的 [UpgradePreviewView](../scripts/ui/spd/UpgradePreviewView.cs) 展示前后属性、等级角标和警告。页面计算属性并处理确认、返回选物和连续升级。
- [outfit.tscn](../scenes/ui/panel/dungeon/outfit.tscn) 的 [GhostOutfitView](../scripts/ui/spd/GhostOutfitView.cs) 用两个固定按钮表示武器和护甲。空位点按选物，已有装备点按取回、长按查看。页面校验装备限制。
- [reward.tscn](../scenes/ui/panel/dungeon/reward.tscn) 的 [RewardView](../scripts/ui/spd/RewardView.cs) 共用标题和滚动正文，按用途填充底部操作区。幽灵奖励与炼金饰品都用两层窗口。取消预览只关闭上层，确认时页面检查会话、快照和下层窗口，再提交一次指令。能量转换与产物说明也复用这个场景。

[组件测试](../tests/godot/components/ItemDialogTest.cs)覆盖信号隔离、退树与窗口缩放。[桌面回放](../tests/godot/p508.py)可按 `upgrade`、`outfit`、`ghost`、`ghost-full`、`catalyst` 和 `workbench` 分别检查交互。

### 法术选择、符石猜测和任务选项

三个窗口都继承 `ItemDialogView`。页面在打开时保存选项顺序，把图标和文案交给视图。信号只传本次窗口中的下标，页面核对会话、快照、顶层窗口和下标后再执行操作。

- [法术选择](../scenes/ui/panel/dungeon/spells.tscn)由 [SpellChoiceView](../scripts/ui/spd/SpellChoiceView.cs) 区分点按施法、查看说明、长按绑定和右键菜单。充能不足时图标变暗，仍可查看和绑定。右键菜单复用 `ItemActionView`。消耗、瞄准和快捷绑定归[神器页面逻辑](../scripts/ui/spd/DungeonPage.Artifacts.cs)处理。
- [直觉符石](../scenes/ui/panel/dungeon/stone_guess.tscn)由 [StoneGuessView](../scripts/ui/spd/StoneGuessView.cs) 保存当前选择。标题和确认按钮显示未鉴定物品的外观，候选只显示类型图标。改选只更新预览，确认才发出 `GuessRequested`。[符石入口](../scripts/ui/spd/DungeonPage.Runestones.cs)负责排除已知类型并提交猜测。
- [职业和护甲能力](../scenes/ui/panel/dungeon/quest_choice.tscn)由 [QuestChoiceView](../scripts/ui/spd/QuestChoiceView.cs) 显示滚动列表和固定的取消按钮。查看天赋、随机选择和指定选项分别发信号。没有王冠时隐藏随机按钮。[任务入口](../scripts/ui/spd/DungeonPage.Quests.cs)继续用 `ItemOptionsView` 处理二次确认及普通任务选项。

[组件测试](../tests/godot/components/ChoiceDialogTest.cs)检查实例隔离、长按、改选和窄窗口布局。用隔离的 SewerLab 存档分别跑[神圣法典](../tests/godot/artifact_actions_smoke.gd)、[直觉符石](../tests/godot/runestone_actions_smoke.gd)、[天狗面具与王冠](../tests/godot/quest_actions_smoke.gd)回放。图形模式下增加 `--capture` 可留存窗口截图。

### 笔记编辑、跳跃确认与地格查看

- 背包和日志共用[笔记编辑窗口](../scenes/ui/panel/dungeon/note_edit.tscn)。`NoteEditorView` 处理焦点、按钮状态和草稿，标题去掉首尾空白，正文保留换行和空白。`NoteDetailView` 将玩家输入按纯文本显示，`NotePromptView` 负责删除确认和条数上限提示。[页面](../scripts/ui/spd/DungeonPage.Notes.cs)校验输入并处理保存、删除和返回原入口。
- [跳跃确认](../scenes/ui/panel/dungeon/jump.tscn)由 `JumpConfirmView` 根据警告文字高度排版，发出确认或取消信号。[页面](../scripts/ui/spd/DungeonPage.Movement.cs)保留 0.2 秒防误触保护，确认时核对会话和快照后才发出跳跃指令。
- [右键菜单](../scenes/ui/panel/dungeon/cell_menu.tscn)和[地格详情](../scenes/ui/panel/dungeon/cell_info.tscn)分别继承物品菜单和详情场景。[CellMenuView](../scripts/ui/spd/CellMenuView.cs) 分开发出主操作请求和查看请求。查看时只传当前列表下标，[页面](../scripts/ui/spd/DungeonPage.Inspect.cs)按打开时的顺序定位目标。同格多目标选择和单目标详情都不消耗回合。

[组件测试](../tests/godot/components/NoteAndCellTest.cs)覆盖草稿校验、按钮布局和窗口关闭后的信号。背包笔记用 P5-08 的 `notes` 回放保存和读档，日志笔记用 P5-09 的 `journal-zhs`、`journal-zht` 和 `journal-eng` 回放。图形模式下给 P5-06 的 `jump` 和 P5-07 的 `stack` 加 `--capture`，在 `artifacts/` 查看 `save-jump.png` 和 `save-cell-*.png`。

### 日志笔记列表与新建入口

[日志页面](../scripts/ui/spd/DungeonPage.JournalNotes.cs)合并物品笔记和普通笔记，按创建顺序生成自定义记录，再按楼层倒序提供特殊楼层、地标和钥匙。页面保存本次列表的操作顺序，收到信号后校验会话、快照、顶层窗口和下标。只有确认编辑时才提交笔记指令。

- [JournalNotesView](../scenes/ui/panel/journal/journal_notes.tscn) 挂在日志现有滚动区内，按组换行。点击加号发出 `AddRequested`。[JournalEntryView](../scenes/ui/component/journal/journal_entry.tscn) 显示单个条目，楼层和钥匙数量复用位图数字。列表将点击转发为 `EntryRequested`，下标跨行连续。
- [NoteSourceView](../scenes/ui/panel/dungeon/note_new.tscn) 用 `VBoxContainer` 排列文字、楼层、背包物品和物品类型四个入口。背包入口沿用原选物流程，楼层和类型入口共用 [NoteChoicesView](../scenes/ui/panel/dungeon/note_choices.tscn)。网格每行五个楼层或六种物品，已记录的类型保留原位置并禁用。所有入口复用 `NoteEditorView`，取消编辑可回到上一级。

[组件测试](../tests/godot/components/JournalNotesTest.cs)检查网格、跨行定位和失效信号。P5-09 的三种语言日志用例覆盖真实选择、保存、重启读档、五条上限及删除确认。

### 页面、日志与地牢 HUD

用 Godot 编辑器打开下列场景调整节点位置和样式。运行时由页面传入当前数据，视图负责绘制和发出局部信号。测试时从页面的实际入口打开窗口，才能检查返回路径、快捷键和跨窗口交互。

- [通用标签窗口](../scenes/ui/panel/common/tabs.tscn)发出 `TabSelected`，每次切换先卸下原内容。[指南](../scenes/ui/panel/journal/guide.tscn)继承通用滚动列表，正文仍直接放在 `Rows` 下。[图鉴](../scenes/ui/panel/journal/catalog.tscn)和徽章按当前分类创建条目。标题页和地牢共用 [MenuLibrary](../scripts/ui/spd/MenuLibrary.cs)，各自处理阅读进度。
- [HUD](../scenes/ui/panel/dungeon/dungeon_hud.tscn)装配状态栏、日志、工具栏、情境按钮和地图提示。状态栏将生命、护盾和预估伤害按同一比例显示。地牢页面保留手势识别、按下时的快照、目标校验和指令发送。暂停、复活、换层和结算由各自的场景显示。
- [炼金](../scripts/ui/spd/AlchemyView.cs)按可用空间重建工作台，配方行只上报选择。页面持有材料预留和操作序号。[英雄菜单](../scenes/ui/menu/hero_menu/hero_menu.tscn)切换属性、天赋和状态效果，页面保留升级与作用目标的判断。
- [标题菜单](../scenes/ui/menu/title_menu/title_menu.tscn)向页面上报入口。[存档列表](../scenes/ui/menu/start_menu/start_menu.tscn)传递存档 ID，排序、读档和删除请求仍由标题页处理。存档和[排行行项](../scenes/ui/component/rankings/record.tscn)的楼层和等级使用位图数字。选人、种子、设置与改键按窗口分开，改键只改草稿，确认后才保存。

[组件用例](../tests/godot/components/PageViewsTest.cs)覆盖两个窗口的标签隔离、退场后的按钮回调和状态栏刷新。另用 `p509.py` 的 `intro-zhs` 检查教程与指南滚动，用 `sorting`、`delete`、`points` 和 `bindings-zhs` 检查存档、排行和改键。炼金工作台与配方指南使用 P5-08 的 `workbench` 和 `guide`。

## 在 Godot 中调整标题页

沿用 Bladesmith-2048 的 Page、Menu、Panel 拆分。固定布局保存在场景中，打开场景即可检查。标题页保留已有入口路径。

| 调整目标 | 编辑入口 |
|---|---|
| 背景、音乐、前景组合 | [title_page.tscn](../scenes/ui/spd/title_page.tscn) |
| 菜单宽度、各行纵向锚点、单个按钮图标、边角控件 | [title_menu.tscn](../scenes/ui/menu/title_menu/title_menu.tscn) 的 Actions、各行 HBoxContainer 及按钮的可编辑子节点 |
| 七个按钮的图文间距、最小高度 | [title_button.tscn](../scenes/ui/menu/title_menu/title_button.tscn) |
| 按钮字体、阴影、常态及悬停边框 | [title_button.tres](../scenes/ui/menu/title_menu/title_button.tres) |
| 标题图、发光层、火焰位置与帧资源 | [title_banner.tscn](../scenes/ui/panel/title_banner/title_banner.tscn) |

菜单按逻辑像素编辑。页面运行时接管 UiLayer 的尺寸和整数缩放，行内按钮由容器分配宽度。调整行距时改对应行的上下锚点或偏移。场景里的中文是预览值，运行时由本地化表填充。火焰播放、发光和视差背景在运行时检查。

保留脚本引用的场景唯一名称，允许在同一场景内重新分组。信号随页面绑定和解绑，业务命令与事件订阅留在页面。排行、图鉴和按键列表由脚本按数据实例化并填充条目场景。新闻与日志使用 MenuLayer，改动和关于仍用 SpdChromeWindow。Debug 新闻页可进入素材验收台和工程状态页，Esc 返回标题。正式包不编译这两个入口。

`title_background_preview_smoke.gd` 在加入场景树前检查菜单和按钮实例，再验证运行时缩放、淡隐和输入隔离。

## 进入地牢与选人页

无存档时直接选人。有存档时，[列表](../scenes/ui/menu/start_menu/start_menu.tscn)、[详情](../scenes/ui/panel/saved_run/saved_run_panel.tscn)和[确认框](../scenes/ui/panel/saved_run/confirm_panel.tscn)各自使用独立场景。位置由中心锚点控制，详情和确认框由容器按内容撑开。页面在 [TitlePage.Saves.cs](../scripts/ui/spd/TitlePage.Saves.cs) 绑定存档摘要和命令。列表最多六个[存档条目](../scenes/ui/menu/start_menu/save_slot.tscn)，新游戏使用首个空槽。异常存档仍占用槽位。两个及以上存档可切换按等级或时间降序，同等级按最近保存时间排列。排序偏好在当前进程内保留。读档、保存、删除均按槽位 ID 路由，删除最后一个存档后返回标题页。种子显示可再次输入的十进制值，金币显示当前余额。

[选人页](../scenes/ui/spd/hero_select_page.tscn) 的 HeroShade 从最右列头像左侧开始渐隐，过渡宽度为一列头像。超宽窗口下，若立绘左缘更靠右，渐隐从立绘左缘开始。详情页签按各状态九宫格边距计算图标可用区域。调整皮肤后运行 `menu_layers_smoke.gd` 检查边界。给 `desktop_ui_smoke.gd` 加 `-- --delete-test` 可验证确认删除路径，默认路径验证取消删除和续玩。加 `-- --multi-test` 验证第二局分配、六槽排序、指定槽删除和重存。三种模式共用隔离目录，需依次运行。可附加 `--pixel-font` 检查像素字体模式。

在 `desktop_ui_smoke.gd` 命令后加 `-- --sewer-goo`，从标题输入种子 295，按[桌面路线表](../tests/godot/sewer_goo_p510.tsv)推进战士。第 274 条输入后在第一拍蓄力时保存返回，续玩至第 364 条输入，检查 `P4-03 GOO EXIT PASS` 和 `DESKTOP UI SMOKE PASS`。数字对应小键盘方向，5 表示点击时钟等待。后缀 `!` 表示开始走向物品后按 Esc 取消自动拾取。第 42、74、138 条分别经过种子、金币和口粮，第 339、340 条分别拾取钥匙和粘咕球，各多耗一回合。表内 E 表示点击脚下楼梯，F 表示按两次 E 搜索。托管端执行 `dotnet test tests/managed -c Release --filter FullyQualifiedName~P403`，另跑连续路线、返层、死亡重开和受控分支。

改用 `-- --sewer-death` 复跑同一存档路线。续玩到第 275 条输入后连续等待，第 275 回合阵亡。场景会检查死亡时主档与备份消失，点击“重新选择英雄”，用同一种子开局并走出第一步。检查 `P4-04 DEATH RESTART PASS` 和 `DESKTOP UI SMOKE PASS`。各桌面冒烟共用隔离目录，依次执行。

执行 `dotnet test tests/managed -c Release --filter FullyQualifiedName~P404 --logger trx`，按[保存点清单](execution/submissions/P4-04.md)复查逐步状态、随机续值、坏档拒绝和坠落复活。TRX 的 step 从 1 开始，种子 11 在路线表之前多 5 条输入。state 含本局 RunId，只在同一次分叉内比较。

局内固定布局从 [DungeonHud](../scenes/ui/panel/dungeon/dungeon_hud.tscn)、[开局介绍](../scenes/ui/panel/dungeon/interlevel.tscn) 和 [HeroMenu](../scenes/ui/menu/hero_menu/hero_menu.tscn) 调整。工具栏和背包共用右下角 VBoxContainer。重复物品格和状态行的模板在 `scenes/ui/component/dungeon/`。业务快照由 `DungeonPage.ApplyLiveSnapshot` 接收，`DungeonPage.Hud.cs` 和 `DungeonPage.Hero.cs` 负责绑定。背包切换与人物页签只改显示，物品操作沿用 HeroIntent。

图形模式运行 `desktop_ui_smoke.gd -- --multi-test --capture` 可在 `artifacts/save-*.png` 检查八个界面。测试把持续治疗写入隔离目录的第三槽，复用真实读档和鼠标点击路径。

职业预览使用[天赋按钮](../scenes/ui/component/talent/talent_button.tscn)。各层共用 20 × 26 的按钮外框和 16 × 16 的图标区，按最大点数选用对应底图。护甲技能详情展示基础充能消耗、三个专属天赋和职业对应的英勇能量，均为只读预览。

## P5-02 地牢输入回归

[交付证据及坐标](execution/submissions/P5-02.md) · [R1 反例与复验](acceptance/reports/P5-02.md)。在仓库根目录使用本文开头的 Godot 变量。先从标题创建种子 20260401 的战士局，画布测试留下第 0 回合的隔离档。紧接着运行造样脚本，其他桌面测试会复用并清理 smoke-saves。脚本只写 artifacts/p5/P5-02-A-01/test-saves。

```powershell
& $godot --headless --path . --resolution 960x600 --script res://tests/godot/p502_canvas_smoke.gd
python tests/godot/p502_room.py
& $godot --headless --path . --resolution 960x600 --script res://tests/godot/p502_hud_smoke.gd
foreach ($variant in '--wounded','--selection','--keypad','--stack','--auto-stack') {
    & $godot --headless --path . --resolution 960x600 --script res://tests/godot/p502_hud_smoke.gd -- $variant
}
foreach ($test in 'desktop_ui_smoke','dungeon_view_session_smoke','asset_preview_smoke') {
    & $godot --headless --path . --resolution 960x600 --script "res://tests/godot/$test.gd"
}
foreach ($route in '--sewer-goo','--sewer-death') {
    & $godot --headless --path . --resolution 960x600 --script res://tests/godot/desktop_ui_smoke.gd -- $route
}
```

--selection 验查看与投石瞄准时方向键只取消选格，第二次才入门。--keypad 验遇敌后走到口粮上。--stack 和 --auto-stack 分别把治疗药剂置于第二份和第一份口粮下方，检查手动与自动拾取都只取顶层。造样仅使用画布测试的原始档，重复加工会被拒绝。

实机复查时，复制 test-saves 下的 slot_1.json 和 desktop.json 到单独的空目录。R1 双件堆对照改用 stack.json，在副本目录命名为 slot_1.json。仅为测试进程设置 SPD_SAVE_DIR 到该目录，以 `--path . --resolution 960x600 --rendering-method gl_compatibility --audio-driver Dummy --verbose` 启动。进入地牢、首槽、继续。点第一份口粮，再点远处口粮，看到睡鼠停步后重新点口粮。站上去时数量为 2，蓝色按钮拾取后为 3。放大镜单击后选格查看，再按或长按搜索。时钟短按等待，长按休息，Esc 中断。快捷槽右键或长按改绑。

## P5-06 输入与回合

[P6 核心样本](work-packages/phases/p6.md#p6-02)只需下列子集。在已编译、导入且隔离了存档与用户目录的临时工程根目录执行。`GODOT` 指向 4.8 .NET 可执行文件。检查画布日志的 `P5-02 CANVAS PASS`。只跑子集时按场景校验日志，完整 CLI 需要全部 22 组。

```bash
(
  set -eu
  : "${SPD_SAVE_DIR:?请先指定隔离测试目录}"
  p6_godot_smoke() {
    "$GODOT" --headless --path . --resolution 960x600 --max-fps 120 --quit-after 22000 \
      --script "res://tests/godot/$1.gd" "${@:2}"
  }
  p6_godot_smoke p502_canvas_smoke
  python3 -B tests/godot/p502_room.py
  python3 -B tests/godot/p506_room.py
  for sample in menu resume stairs frontier; do
    log="artifacts/p5/P5-06/check-p506_input--$sample.log"
    p6_godot_smoke p506_input_smoke -- "--$sample" >"$log" 2>&1
    PYTHONPATH=tests/godot python3 -B -c 'import sys, pathlib, p506_evidence as e
e.check_log(sys.argv[1], pathlib.Path(sys.argv[2]).read_text(encoding="utf-8-sig"))' "$sample" "$log"
  done
)
```

### 完整输入回归

先执行 P5-02 的画布测试和造样脚本。测试逐个启动新进程，resume 必须紧接 menu，验证跨进程续玩。重复运行前重建各自的隔离档。

```powershell
python tests/godot/p506_room.py
foreach ($case in 'self','damage','menu','resume','stairs','keys','cancel','occupied','danger','hold','frontier','gold','jump','rest-full','rest-recover','modal','plant','space','pickup','enter','grass','replay') {
    $log = "artifacts/p5/P5-06/check-p506_input--$case.log"
    & $godot --headless --path . --resolution 960x600 --max-fps 120 --quit-after 22000 --script res://tests/godot/p506_input_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0) { throw "P5-06 failed for $case" }
}
python tests/godot/p506_evidence.py
```

每组应输出 `P506 PASS` 与样本名。按下、松开、自动重复和失焦分开送入。hold 在初始视野内没有敌人的房间检查长按。松开 Space 或小键盘 5 后长休继续，按 Esc 才中断。见敌中断另由 p502_hud_smoke.gd 验证。rest-full 和 rest-recover 分别核对满血起休和自然回复至满血的停止条件。frontier 检查已知路线尽头的雾格可作为移动终点，不能穿越未探索区、提前选中未知楼梯或在查看后继续移动。点空地上的英雄时立即检查有无请求和行走目标，再等回合稳定。鼠标点击时钟只等待。短按 Space 或小键盘 5 先拾取或踩踏，无可交互对象时等待。普通局从设置返回地牢，从主菜单保存返回标题。删除存档需从标题打开存档详情并确认。

实机运行 `python tests/godot/p506_room.py --interactive`，将测试进程的 SPD_SAVE_DIR 指向 `artifacts/p5/P5-06/godot/saves`。按 P5-02 的图形参数启动，继续第 1 槽。按 F、I 后向右点一格，点自己，再点右方两格外的楼梯。在二层按 E、Esc、Esc、设置、Esc、Esc、主菜单。存档应为二层、第 3 回合。P5-05 桌面脚本传入 `--p506` 把截图和测试槽另存到 P5-06 目录。

## P5-07 连续移动与手势

运行 `python3 -B -m unittest discover -s tests/godot -p 'test_p507_*.py'` 复跑日志、读档和配对存档反例。移动、失焦、打断和读档都检查完整日志，包括成功标记后的异常、句柄错误和退出泄漏。启动方另核对每次进程退出码。移动与失焦检查按同一局的 RunId、唯一 RequestId、意图、结果和成功标记核对。每条派发必须早于对应完成，允许下一条派发与上一条结果的通知交错。使用 `--logs DIR --paired` 时，将本轮 Godot 和 Steam 存档分别放在该目录下的 `godot/saves` 和 `steam/profile` 原有层级，缺失时检查失败。

使用 Debug 构建，先完成 P5-02 的画布测试及 p502_room.py。每轮只生成一次隔离槽，串行运行。tome 保存已绑定的法典，reload 重新启动游戏读取同一个槽。另开一轮前须等本轮结束，防止换层自动保存覆盖下一轮的入口。

```powershell
python tests/godot/p507_room.py
if ($LASTEXITCODE -ne 0) { throw "Failed to prepare P5-07 slots" }
foreach ($case in 'diagonal','arrows','roll','chord','repeat','off','focus','held','blocked','resume','stale','cancel','pointer','threshold','mapped','stack','heap','mimic','ebony','stairs','transition','tome','reload') {
    $log = "artifacts/p5/P5-07/p507_movement--$case.log"
    & $godot --headless --path . --resolution 960x600 --max-fps 120 --quit-after 1800 --script res://tests/godot/p507_movement_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0) { throw "P5-07 failed for $case" }
}
python tests/godot/p507_evidence.py
if ($LASTEXITCODE -ne 0) { throw "Unexpected P5-07 production commands" }
```

`diagonal` 在 W 按下前阻塞 100 ms，`arrows` 保留正常帧对照。核对 W 所在帧至少 60 ms、两键实际间隔小于 60 ms、首步 1005、末步 943。追加复验时重造槽，沿用上面的启动参数，把末尾改为 `-- --diagonal --split-stall`，另存日志。该组在按下后、首次更新前再阻塞 35 ms，验证两帧之间的时间只计一次。查看 `Split stall` 行的 W 处理耗时、第二帧 delta 和派发前实耗。若该帧已达到 60 ms，按测试条件失败记录，不得用移动命令执行后的两键间隔推断按下时刻。`focus` 用 8 倍时间模拟超过 500 ms 的上一帧，短按一帧 E 应进入查看，接着按 D 取消，第 0 回合仍在 1037，零意图。使用 `--max-fps 120`，固定步长会掩盖慢帧。记录首帧 delta 和按键间隔，注入条件未达到时保留日志重测。

实机用 python tests/godot/p507_room.py --interactive 单独生成 Godot 槽，将测试进程的 SPD_SAVE_DIR 指向 artifacts/p5/P5-07/godot/saves。Steam 使用 P5-02 配对房的独立副本，移除入口东侧第 2、8 格的物堆。两端中键点东一格，左键点东六格，首次见敌后按 R，回主菜单。保留两端存档后加 --paired 校验时间、生命、楼层与相对格位。详见[交付记录](execution/submissions/P5-07.md)。

### P5-07 火墙与显示复查

使用已构建的 Debug 测试程序集和上面的 P5-02 隔离槽。先通过战士下水道用例生成真实火墙房的灭火前后存档，再准备混合场和走廊样本。以下四次运行需要图形窗口。检查各目录的 room.png 和 burning/zoom.png，确认迷雾、墙缘及粒子随地图缩放。移动日志改存到其他目录时，给 p507_evidence.py 传入 --logs 目录。

```powershell
$dir = Join-Path $PWD 'artifacts/p5/P5-07-R2'
$previous = $env:SPD_P507_FIXTURES
try {
    $env:SPD_P507_FIXTURES = $dir
    dotnet test tests/managed --no-build --filter 'FullyQualifiedName~FireWallProjection'
    if ($LASTEXITCODE -ne 0) { throw "Fire room export failed" }
} finally {
    $env:SPD_P507_FIXTURES = $previous
}
python tests/godot/p507_visual.py
if ($LASTEXITCODE -ne 0) { throw "Visual fixture setup failed" }
foreach ($case in 'burning','extinguished','fields','corridor','fog-normal','fog-bright') {
    $log = "$dir/p507_visual--$case.log"
    & $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 4500 --script res://tests/godot/p507_visual_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0 -or (Select-String -Path $log -Pattern 'ERROR:|SCRIPT ERROR') -or !(Select-String -Path $log -SimpleMatch "P507 VISUAL PASS $case")) {
        throw "Visual smoke failed for $case"
    }
}
```

### P5-07 查看、雷区、鱼池与战斗复验

用空闲测试目录串行运行，先按上节生成 R2/burning 和 P5-06/pickup，并由 P5-03/test 执行 `python tests/godot/p504_room.py` 生成 P5-04/near。桌面长路线会清理 artifacts/smoke-saves 内的测试档。下列导出只写 artifacts，运行前关闭占用这些槽的进程。

```powershell
dotnet build My-Shattered-Pixel-Dungeon.csproj --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Game build failed' }
dotnet test tests/managed -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Managed tests failed' }
$r = Join-Path $PWD 'artifacts/p5/P5-07-R7'
New-Item -ItemType Directory -Path $r -Force | Out-Null
$oldTrap, $oldPool = $env:SPD_P507_TRAP_FIXTURES, $env:SPD_P507_POOL
try {
    $env:SPD_P507_TRAP_FIXTURES = Join-Path $PWD 'artifacts/p5/P5-07-R6/traps'
    $env:SPD_P507_POOL = Join-Path $PWD 'artifacts/p5/P5-07-Pool'
    dotnet test tests/managed -c Release --no-build --filter 'FullyQualifiedName~MinefieldTests|FullyQualifiedName~PiranhaPoolTests|FullyQualifiedName~MindVisionProjectionTests'
    if ($LASTEXITCODE -ne 0) { throw 'Room export failed' }
} finally {
    $env:SPD_P507_TRAP_FIXTURES = $oldTrap
    $env:SPD_P507_POOL = $oldPool
}
& $godot --headless --path . --quit-after 62000 --script res://tests/godot/desktop_ui_smoke.gd -- --sewer-goo --export-charge *> "$r/charge.log"
if ($LASTEXITCODE -ne 0 -or !(Select-String -Path "$r/charge.log" -Pattern '^P507 CHARGE EXPORT PASS') -or !(Select-String -Path "$r/charge.log" -Pattern '^DESKTOP UI SMOKE PASS')) { throw 'Goo route failed' }

$cases=@('visual examine','traps mine','traps flock','pool visible','pool memory','pool attack','mind','combat slam','combat pickup','combat surprise')
foreach ($case in $cases) {
    $kind,$variant = $case.Split(' ')
    $log = "$r/$($case.Replace(' ','-')).log"
    $options = if ($variant) { @('--',"--$variant") } else { @() }
    & $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 5000 --script "res://tests/godot/p507_${kind}_smoke.gd" @options *> $log
    $rc=$LASTEXITCODE
    $pass = "P507 $($kind.ToUpperInvariant()) PASS $variant".Trim()
    if ($rc -ne 0 -or !(Select-String -Path $log -SimpleMatch $pass) -or (Select-String -Path $log -Pattern '^(SCRIPT ERROR|ERROR)')) { throw "Failed $case, see $log" }
    Write-Output "$case PASS $rc"
}
```

查看检查按钮、已选中、地图按住与重排四个时点。检查 visual-examine.log 无 WalkToCell。雷区按检查、搜索、投矛顺序截图。鱼池目录有三份同种子状态，mind 另查灵视与镜头。战斗使用第 274 步导出的首拍槽，原路线撤离，slam 分支原地等猛击。图形窗口必须看到对应 PASS 和截图，达到帧上限自动退出不能作成功判据。

### P5-07 逐击复验

先按上节构建 Debug 并运行带 `--export-charge` 的种子 295 路线，保留 `artifacts/p5/P5-07-R7/slam/slot_1.json`。以下命令另建战士连击和落石存档。窗口只读样本，在 R8 的 check 目录中操作副本。

```powershell
$r = Join-Path $PWD 'artifacts/p5/P5-07-R8'
$oldBeats = $env:SPD_P507_BEATS
$oldTraps = $env:SPD_P507_TRAP_FIXTURES
try {
    $env:SPD_P507_BEATS = Join-Path $r 'samples'
    $env:SPD_P507_TRAP_FIXTURES = Join-Path $PWD 'artifacts/p5/P5-07-R6/traps'
    dotnet test tests/managed -c Release --no-restore --filter 'FullyQualifiedName~OneWaitKeeps|FullyQualifiedName~DungeonFloatingTextTests|FullyQualifiedName~DungeonCameraShakeTests|FullyQualifiedName~DistantVisibleRockfall|FullyQualifiedName~FlashResolves|FullyQualifiedName~SlowAttack_Poison'
    if ($LASTEXITCODE -ne 0) { throw 'Failed to export combat samples' }
} finally {
    $env:SPD_P507_BEATS = $oldBeats
    $env:SPD_P507_TRAP_FIXTURES = $oldTraps
}
foreach ($case in 'multi','shield','shake','still','rockfall','rockfall-still') {
    $log = Join-Path $r "beats-$case.log"
    & $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 5000 --script res://tests/godot/p507_beats_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0 -or !(Select-String -Path $log -SimpleMatch "P507 BEATS PASS $case") -or (Select-String -Path $log -Pattern '^(SCRIPT ERROR|ERROR)')) { throw "Combat feedback failed, see $log" }
}
```

前两组只改变纹章冷却，等待一次核对两次命中和中间闪避。`shake` 和 `still` 沿用旧名，从蓄力首拍续玩，核对生命、闪红、飘字和地图静止。原版 `Goo.damageRoll` 在 `attackProc` 前清空蓄力，命中也不震屏。`rockfall` 和 `rockfall-still` 用投石触发三格外的可见落石，检查默认档单轴峰值大于 0 且不超过 12 像素，随后归零。两组带 `still` 的用例写入 `ScreenShake=0`。所有组都检查状态栏固定。冒烟测试使用 Dummy，警告音另测。

### P5-07 打断与追击复验

先构建 Debug。R9 的样本由托管测试生成，启动窗口时复制到各自的 check 目录。请使用图形窗口，才能运行血条像素和魔法飞弹落点检查。

```powershell
$r = Join-Path $PWD 'artifacts/p5/P5-07-R9'
$oldBeats = $env:SPD_P507_BEATS
try {
    $env:SPD_P507_BEATS = Join-Path $r 'samples'
    dotnet test tests/managed -c Release --no-restore --filter 'FullyQualifiedName~OneWaitKeeps|FullyQualifiedName~ShieldAbsorbsFirstStep|FullyQualifiedName~SavedMagicMissile|FullyQualifiedName~TravelInterruptionTests'
    if ($LASTEXITCODE -ne 0) { throw 'Failed to export interrupt samples' }
} finally {
    $env:SPD_P507_BEATS = $oldBeats
}
foreach ($case in 'magic','overlap','walk','hold','focus','drag','menu','touch','skip','save') {
    $log = Join-Path $r "interrupt-$case.log"
    & $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 2600 --script res://tests/godot/p507_interrupt_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0) { throw "Interrupt failed, see $log" }
    python -B tests/godot/p507_evidence.py --logs "$r" --interrupt "$case"
    if ($LASTEXITCODE -ne 0) { throw "Interrupt evidence failed, see $log" }
}
```

`touch` 使用 960×600 窗口、原生触摸事件和首指模拟鼠标。第一指按地图，第二指按背包，模拟失焦后再松手，背包应保持原状。重新点两次，按收合后的工具栏位置核对开关。再用首指按住背包，第二指点等待，首击时松开旧指，背包应保持原状。随后单指和第二指分别触摸背包，按压和显隐均应保持原状。触摸暂停应打开菜单。核对结算后仍在 706、生命 2/20，全程只有一次 `RestStep`，无移动或重复结算。

鼠标连击用例在首击时按下与释放，focus 由引擎通知模拟失焦和恢复。菜单期间检查演出结束，save 再从标题续玩，核对第 1 回合、生命 2/20 和零历史反馈。walk 与 hold 的第一步都必须停在 707。magic 核对 709 命中、708 中间帧和 707 血条。overlap 等待三个飘字后核对 44 个血条像素。二者以无头模式启动时应退出 1。另跑上方 23 组移动及请求审计，按发起和完成顺序核对 RunId、RequestId、动作、状态与唯一通过标记。

### P5-07 桌面失焦与恢复

使用 Debug 游戏和上节导出的 R9 `walk`、`multi` 两份存档。只需运行上节的样本导出命令。Windows 下 `$godot` 指向 .NET 控制台版。每轮在 `artifacts/p5/P5-07-focus/` 建独立目录，启动前给子进程设置 `SPD_SAVE_DIR`。运行日志、存档副本和图形模式截图按场景分开保存。

```powershell
python tests/godot/p507_focus.py --godot "$godot" --mode simulated
python tests/godot/p507_focus.py --godot "$godot" --mode native
python tests/godot/p507_focus.py --godot "$godot" --mode manual --case hold
```

- `simulated` 在无窗口环境向页面及子节点发送应用焦点通知，仅验证业务和界面反应。
- `native` 在独立图形窗口自动最小化、还原并请求焦点，按键和鼠标由脚本送入。运行时让窗口保持前台，避免其他输入。窗口管理器拒绝切换或未观察到失焦时记录失败。
- `manual` 看到标题提示后切换到其他应用再返回。跑 `hold` 时先按住 D，看到切出提示后切走，在另一应用释放 D，再返回游戏。每一步限时 20 秒。`keys` 按标题计数切换五次。其他手势由脚本送入。Alt 本身可能先打断手势，手动 Alt+Tab 结果与自动最小化分列记录。
- 两种实窗模式均核对主窗口实际失焦后回焦。X11 可能连续通知同一状态，原始信号全部写入日志，按变化后的顺序核对。native 还校验窗口最小化及恢复常规窗口。每次切换独立计数。可选 `--case keys|hold|drag|combo`，省略时依次跑四组。以进程退出 0、各组 `P507 FOCUS VERIFIED <模式> <场景>` 和对应日志为准。

| 场景 | 验收观察 | 完成的玩家意图 |
| --- | --- | --- |
| keys | 关闭移动重复，连续五轮失焦、回焦、旧松键后始终第 0 回合 706，版本不变。新按键走到 707 | StepOrAttack × 1 |
| hold | 开启移动重复，在第一步前切出。回焦后脚本不补旧松键，等待超过首步延时仍在 706。新按键走到 707 | StepOrAttack × 1 |
| drag | 确认拖动已移动镜头，回焦后旧移动和松开无效，新拖动可回原位 | 0 |
| combo | 首击 7/20 时按住暂停按钮，回焦时按钮已经解除按压，旧松键后菜单保持关闭。第 1 回合 706，生命 2/20，反馈和版本稳定。新点击可保存并返回，读档无历史反馈 | RestStep × 1 |

脚本同时核对事件订阅数量、请求与完成日志中的 RequestId、业务接受状态和引擎错误。记录复验结果时写明平台、窗口管理器、模式和实际操作。

### P5-07 在 Linux 复跑打断与失焦

在仓库根目录完成 `bash tools/cloud/dev.sh setup`、`bash tools/cloud/dev.sh smoke` 和 `bash tools/cloud/dev.sh test Release`。以下命令从托管测试导出 R9 存档，默认复跑模拟失焦及八组无头打断。使用带窗口管理器的桌面时，在第一行命令前加 `P507_WINDOW=1`，改跑最小化、十组图形打断和像素检查。实窗使用 960×600、2×、OpenGL 与 Dummy 音频。测试目录由本轮样本覆盖。

```bash
bash tools/cloud/dev.sh run bash -eu <<'BASH'
r="$PWD/artifacts/p5/P5-07-R9"
SPD_P507_BEATS="$r/samples" dotnet test tests/managed -c Release --no-build -m:1 \
  --filter 'FullyQualifiedName~OneWaitKeeps|FullyQualifiedName~ShieldAbsorbsFirstStep|FullyQualifiedName~SavedMagicMissile|FullyQualifiedName~TravelInterruptionTests'
cases=(walk hold focus drag menu touch skip save)
display=(--headless)
mode=simulated
if [[ ${P507_WINDOW:-0} == 1 ]]; then
  cases+=(magic overlap)
  display=()
  mode=native
fi
python3 tests/godot/p507_focus.py --godot "$GODOT" --mode "$mode"
for c in "${cases[@]}"; do
  log="$r/interrupt-$c.log"
  SPD_SAVE_DIR="$r/check-$c" "$GODOT" "${display[@]}" --path . --resolution 960x600 \
    --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 2600 \
    --script res://tests/godot/p507_interrupt_smoke.gd -- "--$c" >"$log" 2>&1
  python3 -B tests/godot/p507_evidence.py --logs "$r" --interrupt "$c"
done
BASH
```

跨应用检查另跑 `bash tools/cloud/dev.sh run bash -c 'python3 tests/godot/p507_focus.py --godot "$GODOT" --mode manual'`。按标题提示切换，在另一个窗口释放 D。自动化驱动时单独注明切窗工具和接收松键的窗口。

Linux 上已导出 R9 样本后，可用以下命令在专用 Xvfb 显示器自动复跑四组跨进程切换。需要 Xvfb、xvfb-run、xauth、dbus-run-session、xfwm4、xdotool 和 xev。脚本按游戏标题切换，检查八次焦点往返及 xev 收到的一次 D 松键。保留 `P5-07-focus/x11-*/focus.log` 指向的四份游戏日志及同目录的 `xev.log`。成功标记为 `P507 X11 PASS`。这是 X11 自动输入，Windows 实体键盘和真人 Alt+Tab 另记。

```bash
bash tools/cloud/dev.sh run bash tests/godot/p507_x11.sh
```

完成 23 组移动和上面的十组**图形**打断后，用同一套请求审计核对两批日志。无头八组缺 magic 和 overlap，不能用于此命令。先核对各进程退出码。touch 单独检查一次等待，原有九组由 `--interrupt-logs` 检查 walk 三次行走、hold 一次单步、magic 一次施法及其余六组各一次等待，拒绝读档重放或额外请求。

```bash
python3 -B tests/godot/test_p507_evidence.py
python3 -B tests/godot/p507_evidence.py --logs artifacts/p5/P5-07-R9 --interrupt touch
python3 -B tests/godot/p507_evidence.py --interrupt-logs artifacts/p5/P5-07-R9
```

### P5-07 仓库发行版对照

R3 获准在 Linux 使用原版仓库 4.0.4 build 937 和隔离测试槽。其他包沿用[各自的实机要求](acceptance/README.md#p5-实机对照)。按[云端桌面对照](execution/submissions/cloud-environment.md#原版桌面对照)准备 Java 副本。两端均用简中系统字体、960×600 客户区、桌面布局、2×，雾边另测 3×。把测试档与截图留在项目外，或在本地证据目录放 `.gdignore`，以免导入原始帧。Linux 必须在启动 Godot 前设置 `SPD_SAVE_DIR`。

[R3 报告](acceptance/reports/P5-07.md)给出测试局、按键、实际承接版本与证据包校验值。解压后将下方 `e` 指到包内 `paired` 目录。使用 Python 3.10 及以上、Pillow 和 NumPy，生成的图表写到单独目录。

```bash
set -eu
e=artifacts/p5/P5-07-R3-linux/paired
out=$(mktemp -d)
python3 -B tests/godot/test_p507_evidence.py
python3 -B tests/godot/p507_desktop.py "$e"
python3 -B tests/godot/p507_fog.py --desktop "$e" --out "$out/fog"
python3 -B tests/godot/p507_typography.py --desktop "$e" --out "$out/type"
```

- `seed` 核对自然开局首个不同格。`views`、`fire`、`combat` 和移动样本分别记录两端 `before`、`after`，另有绑定、保存或恢复的中间档。Java 读 gzip 的 `game.dat` 与 `depthN.dat`，Godot 读 `slot_1.json`，各自核对局标识和时间。每次提交与保存按日志关联。整套脚本只读取证据。
- 双键样本用 `input.json` 与 `trace.tsv` 核对松键、镜头相对位移和落点。连击读取以相对毫秒命名的 PNG，按血盾条、闪避字样和红色通道分拍检查。另看原图中的攻击来源、图标与遮挡。只对照已配平的局面，不据此判断随机序列或所有帧一致。
- `DIFFERENCE` 逐项列出实测差异。报告解释失焦、按住与恢复策略，并将含远处怪物的雷区同消除这项干扰后的操作分开。遇到新差异须重新查证。原有 Steam 图册参数及 `p507_evidence.py --paired` 仍然可用。
- 复跑幽灵时 `--sewer-ghost` 使用 `tests/godot/sewer_ghost_r11.tsv`。旧表仍供 FAST-003 留档对照。第 68 次输入接任务，第 81 次核对腐臭老鼠的巡逻目标，第 93 次击杀，第 121 次打开奖励。托管回归覆盖存档与重载。

### P5-07 读档与场景资源复验

使用隔离检出。先按[打断与失焦](#p5-07-在-linux-复跑打断与失焦)运行 setup、smoke、test Release，再执行以下命令。这里只需要 R9 的样本导出，跳过打断用例循环。若上次留下 `artifacts/p5/P5-07-R9/check-save`，先归档该目录。存档脚本使用固定路径，复验工具遇到已有目录会停止。不要在同一检出并行运行。

```bash
bash tools/cloud/dev.sh run bash -eu <<'BASH'
SPD_P507_BEATS="$PWD/artifacts/p5/P5-07-R9/samples" dotnet test tests/managed -c Release --no-build -m:1 \
  --filter 'FullyQualifiedName~OneWaitKeeps|FullyQualifiedName~ShieldAbsorbsFirstStep|FullyQualifiedName~SavedMagicMissile|FullyQualifiedName~TravelInterruptionTests'
python3 -B tests/godot/p507_lifetime.py --case save --rounds 30
python3 -B tests/godot/p507_lifetime.py --case save --rounds 3 --verbose
python3 -B tests/godot/p507_lifetime.py --case android_touch --rounds 3
python3 -B tests/godot/p507_lifetime.py --case dungeon_view_session --rounds 3
BASH
```

在具备窗口管理器的独立桌面上追加 `bash tools/cloud/dev.sh run python3 -B tests/godot/p507_lifetime.py --case combo --rounds 3`。窗口管理器须支持最小化与恢复。省略 `--case` 会依次运行全部四组。

每轮启动新进程，在 `artifacts/p5/lifetime-*/` 下按轮次和用例保存合并日志、已退出进程的返回码，以及 save 和 combo 的测试档。触控和视图会话脚本会重建各自的测试目录。逐轮核对退出码、唯一 PASS、异常和泄漏，combo 还核对窗口事件和请求配对。出错时查看首个异常行，保留首次失败与补测结果。详细日志中检查 `Disposing tracked instances` 至 `Finished disposing tracked instances` 之间及其后的输出。仅验证判定规则可运行 `python3 -B -m unittest discover -s tests/godot -p 'test_p507_*.py'`。

### P5-07 视野输入复验

使用上述 Debug 游戏和 Release 测试程序集。以下命令从托管用例导出独立存档，图形脚本会将副本放在 R7/view 下。首次检查门、草、火把、灵视及到期重载都要读取真实雾图并生成截图。每个被测格检查四个采样点，正常亮度下可见、记忆和未知的 alpha 分别为 0、153 和 255。

```powershell
$r = Join-Path $PWD 'artifacts/p5/P5-07-R7'
$oldPool, $oldGrass, $oldSight = $env:SPD_P507_POOL, $env:SPD_P507_GRASS, $env:SPD_P507_SIGHT
try {
    $env:SPD_P507_POOL = "$r/samples"
    $env:SPD_P507_GRASS = "$r/samples/grass"
    $env:SPD_P507_SIGHT = "$r/samples/sight"
    dotnet test tests/managed -c Release --no-build --filter 'FullyQualifiedName~GrassFootsteps|FullyQualifiedName~MindVisionProjectionTests|FullyQualifiedName~HeroSightDistanceTests|FullyQualifiedName~PiranhaPoolTests'
    if ($LASTEXITCODE -ne 0) { throw 'Sight export failed' }
} finally {
    $env:SPD_P507_POOL, $env:SPD_P507_GRASS, $env:SPD_P507_SIGHT = $oldPool, $oldGrass, $oldSight
}
foreach ($case in 'door','grass','sight','mind','expired') {
    $log = "$r/sight-$case.log"
    & $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 5000 --script res://tests/godot/p507_sight_smoke.gd -- "--$case" *> $log
    if ($LASTEXITCODE -ne 0 -or !(Select-String -Path $log -SimpleMatch "P507 SIGHT PASS $case") -or (Select-String -Path $log -Pattern '^(SCRIPT ERROR|ERROR)')) { throw "Sight failed, see $log" }
}
```

种子 11 返程使用 [R7 表](../tests/godot/sewer_return_r7.tsv)，种子 51 幽灵使用[首回合修正后的路线](../tests/godot/sewer_ghost_r11.tsv)，种子 295 的托管直连命令使用 [R7 表](../tests/godot/sewer_goo_r7.tsv)，桌面输入使用 [P5-10 表](../tests/godot/sewer_goo_p510.tsv)。原始表保留给历史报告。托管项目将直连表复制到 fixtures 下的稳定名称，切换历史版本复测请重新构建。运行 `desktop_ui_smoke.gd` 分别传 `--sewer-return`、`--sewer-ghost`、`--sewer-goo --export-charge` 和 `--sewer-death`，独立检查四组成功标记和退出码。

本版战士一区的连续通关、冷启、战中存读、死亡重开、幽灵、返层和坠落使用 [FAST-003 源工程回放](../tools/verify/fast_003/README.md#现行源工程)。该入口包含独立的桌面托管参考、日志复核与损坏副本测试。Windows 导出复验需另行适配。

### P5-07 雾边与地格说明复验

上面的六组窗口检查中，fog-normal 和 fog-bright 使用同一张二层存档副本，在 1099、1100、1101 放置未知、仅访问、仅映射的地板，1425 保持可见。逐像素检查每格四个 RGBA 样本。burning、extinguished 和 fields 还从查看按钮进入地格说明，核对魔焰、熄灭后的空地、毒气及关闭后的回合。

下列脚本在已解锁自定义种子的隔离档案中独立新建战士，使用与 Steam 一区第 8 组相同的种子。只清理 P5-07-R4/verify/saves 内的测试档。窗口检查无需历史图片，对照表另需本地 Steam-Sewers-01/frames/0008-3.jpg、P5-07-R4/before 和 Python 的 Pillow、NumPy。

```powershell
$dir = 'artifacts/p5/P5-07-R4'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
& $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3000 --script res://tests/godot/p507_fog_smoke.gd *> "$dir/fog.log"
if ($LASTEXITCODE -ne 0 -or !(Select-String -Path "$dir/fog.log" -SimpleMatch 'P507 FOG PASS')) { throw 'Fog smoke failed' }
python tests/godot/p507_fog.py
if ($LASTEXITCODE -ne 0) { throw 'Fog comparison failed' }
```

对照脚本先比两份 Godot 存档的地形、变化索引、可见、已访问、映射及整张雾图。再按上方砖墙统一配准 Steam 客户区，输出 compare.png 和 fog.csv。三栏图下排是 2× 窗口截图局部放大，实际 3× 窗口另看 verify/zoom.png。水面随时间移动，表中亮度误差只作观察，回归断言使用实际窗口中雾边衰减与全黑位置。

### P5-07 字体截图复验

使用 Python 3、Pillow、NumPy 和[一区审计](research/p5-sewers-audit.md)的本地对照图册。上一节 burning 运行会生成 hero、details、aim 三张图。再用 960×600、简中、系统字体、2× 跑开局。测试宿主使用隔离槽，串行执行。

```powershell
& $godot --path . --resolution 960x600 --max-fps 120 --rendering-method gl_compatibility --audio-driver Dummy --quit-after 3200 --script res://tests/godot/p505_desktop_smoke.gd -- --lang=zhs --size=960x600 --capture
if ($LASTEXITCODE -ne 0) { throw "Desktop capture failed" }
python tests/godot/p507_typography.py
if ($LASTEXITCODE -ne 0) { throw "Typography comparison failed" }
```

核对日志中的 `P5-05 DESKTOP PASS 960x600-zhs`、`P507 VISUAL PASS burning` 和 `P507 TYPOGRAPHY PASS`。输出在 `artifacts/p5/P5-07-R3/review`。目录不同可传 `--reference` 指定图册根目录、`--room` 指定三张房间样图目录、`--hud` 指定开局 PNG、`--out` 指定输出目录。只复查存档证据时，解压 P5-07-R3.zip 后在解压目录运行 README.txt 中的命令。

## P5-08 背包与炼金复跑

在项目根目录运行，使用已构建并导入的 Godot 4.8 .NET。下列命令重建测试用的 `artifacts/smoke-saves`、P5-02 与 P5-03 样本。先走幽灵路线，再导出第零回合。每个图形用例在 `artifacts/p5/P5-08/desktop-*` 下持有独立存档和日志。

```bash
bash tools/cloud/dev.sh run bash -eu <<'BASH'
export SPD_SAVE_DIR="$PWD/artifacts/smoke-saves"
mkdir -p "$SPD_SAVE_DIR"
"$GODOT" --headless --path . --resolution 960x600 --max-fps 120 --audio-driver Dummy \
  --quit-after 30000 --script res://tests/godot/desktop_ui_smoke.gd -- --sewer-ghost --export-ghost
"$GODOT" --headless --path . --resolution 960x600 --script res://tests/godot/p502_canvas_smoke.gd
python3 -B tests/godot/p502_room.py
python3 -B tests/godot/p503_items.py
xvfb-run -a -s '-screen 0 1600x1000x24 -nolisten tcp' python3 -B tests/godot/p508.py --godot "$GODOT"
BASH
```

[桌面脚本](../tests/godot/p508.py)支持多次 `--case`。例如 `--case paid --case catalyst --case notes --case holster` 会运行四组重启，在退出时校验付款、笔记及物品绑定。全量应打印 53 条 `P508 VERIFIED`，包括 6 次新进程继续。定向检查液金绑定、修复、收纳、取消和袋中投石时加 `--case liquid-metal --case metal-pack --case cancel --case holster`，含三次重新启动。metal-pack 在绑定后收纳，读档后移回主包，核对物品 ID、数量、快捷栏和零耗时。即使不消耗回合，也检查请求、命令完成、错误日志和唯一成功标志。

在同一条 Godot 测试命令末尾单独加 `--guide-sizes`，可复跑 720×400、640×380 的 2× 界面和 960×600、1152×720、1280×720 的 3× 界面。每组逐页操作手册、核对加料与回填，读取配置缩放并校验四张 PNG 的实际尺寸。成功时有五行 `P508 GUIDE PASS`。用 `python3 -B tests/godot/p508.py --audit "$P508_REVIEW/regression/sizes" --guide-sizes` 可在下述证据包上复核。

复查历史 46 次回放请在 `022c17e` 的独立副本执行。若持有[交付报告](execution/submissions/P5-08.md)中的私有证据包，将 `P508_REVIEW` 设为解压后的绝对路径，可跳过样本生成。前两条只读检查需要 Python 3.11+、Pillow 和 NumPy。第三条重跑指定的 Godot 输入。第四条通过独立 Xvfb 启动原生窗口，直接使用键鼠，默认与包中原版记录比较。

```bash
python3 -B tests/godot/p508.py --audit "$P508_REVIEW/desktop"
python3 -B tests/godot/p508_desktop.py "$P508_REVIEW/paired"
bash tools/cloud/dev.sh run bash -eu -c 'xvfb-run -a python3 -B tests/godot/p508.py \
  --godot "$GODOT" --replay-from "$1/desktop" --case refill' bash "$P508_REVIEW"
bash tools/cloud/dev.sh run bash tests/godot/p508_x11.sh "$P508_REVIEW" --case holster --case manual
```

[原生窗口脚本](../tests/godot/p508_x11.sh)另需 xauth、dbus-run-session、xfwm4、xdotool、xwininfo。采样固定为简中、960×600、2×。清空 `--case` 选项可对照包内的全部 31 组原版记录。已准备 Java 和经过校验的原版桌面发行版缓存时，可在两端实际重放，示例如下。

```bash
bash tools/cloud/dev.sh run bash -eu -c 'bash tests/godot/p508_x11.sh "$1" \
  --reference "$CLOUD_HOME/reference" --case final --case manual' bash "$P508_REVIEW"
```

参考版的怪物轮换顺序可能变化。`tab-bag` 和 `tab-bag-near`、`angle` 和 `angle-near` 各用相同开局。原版第一次 Tab 若选到另一只老鼠，脚本保留 `java/1-first-tab.png` 并补按一次，日志写入 `second Tab needed`。逐组核对 `1-tab`、`2-aim` 和最终受击者。无法确定身份或第二次仍不符时失败，详见 [Tab 身份检查](research/p5-desktop-source-audit.md#tab-身份检查)。`final` 的 `flight.csv` 以松开鼠标为起点，记录抓帧与写入结束的时间，单位为秒。

在复验包 `P5-08-R2-linux.zip` 的解压目录执行 `sha256sum -c SHA256SUMS`，再按包内 README 运行四条检查。`first` 的第 22、23、25 步必须保留已付费的催化剂和配方箭头，第 27 步领取后才清空。要复测密集换窗后的正常退出，将 `regression/p503/` 中三个 JSON 复制到已构建并导入的测试副本 `artifacts/p5/P5-03-alchemy/`，在该项目根目录执行下面的命令。每次使用独立的 Godot 进程，覆盖指定的测试槽。

```bash
bash tools/cloud/dev.sh run bash -eu -c 'xvfb-run -a bash "$1/verify/exit.sh"' bash "$P508_REVIEW"
```

## P5-09 窗口复跑

先在测试副本运行 `bash tools/cloud/dev.sh setup` 和 `bash tools/cloud/dev.sh smoke` 完成构建与资源导入。以下命令使用 Linux、Xvfb、Python 3.11+ 和 Godot 4.8 .NET。每例只修改新建的测试目录，使用[三个起始样本](../tests/fixtures/presentation/p509/README.md)或空白进度。需要重启的步骤沿用该例的存档目录。输出路径已存在时会拒绝执行。

```bash
bash tools/cloud/dev.sh run bash -eu <<'BASH'
out="$PWD/artifacts/p5/P5-09-$(date -u +%Y%m%dT%H%M%SZ)"
python3 -B tests/godot/p509.py --godot "$GODOT" --xvfb --jobs 2 --output "$out"
python3 -B tests/godot/p509_audit.py "$out"
BASH
```

[回放脚本](../tests/godot/p509.py)按进程检查退出码、成功标记和引擎错误。[事后检查](../tests/godot/p509_audit.py)从完整用例表复核 63 例、78 次启动、逐步日志、截图尺寸与完整性，以及关键存档字段。在以上两条 Python 命令末尾都加 `--case journal-zhs --case spending --case language --case log-eng` 即可只测手册、扣款、切语言及历史消息。复核部分结果时需给出原来选取的全部用例。缺省始终要求全量。

复核历史 59 例、74 次启动的证据包时，在 `9aadf9a` 的独立副本运行当时的检查脚本。当前测试另外要求状态图标、行动转盘、图鉴、徽章滚动的截图，并核对手册长标题完整存读。

定向复跑首局时，两条命令都加 `--case intro-eng --case intro-zhs --case intro-zht`。每种语言以空白进度进入、重启拾取、再重启读页。复核器会查验每个阶段要求的截图、飞行动画的方向与按钮落点、滚动距离和已读进度。截图选择、进程参数与校验脚本取同一提交，旧版截图不能用来补齐新检查。

原版对照的场景、档位准备和可比范围见[窗口研究记录](research/p5-09-windows.md)。私有包 `P5-09-R2-linux.zip` 解压后可按包内说明离线核对原始操作、存档、前序回归和故障样本。R1 是首次交付的开发记录，含旧的截图集和校验规则。原版 Bundle 与本项目的 JSON 分别由各自的程序读取，不能混用。

## P5-10 桌面组合复跑

[实测条件](research/p5-10-desktop.md)列出每组的语言、尺寸、进度、首个差异和输入后状态。私有证据包 `P5-10-R1-linux.zip` 完整解压后，进入含 `index.html` 的目录。使用 Python 3.11 以上、NumPy、Pillow 与 Node.js 18 以上，禁用 `-O`。为故障注入保留临时写入空间。下列命令只读已采结果，故障样本写到临时目录。

```bash
python3 -B verify_all.py
```

定向检查时可分别运行以下命令。使用本仓库的脚本时，将 `verify` 改为仓库中 `tests/godot` 的绝对路径。不要把录制目录指向自己的存档。

```bash
python3 -B verify/p510_evidence.py live/paired17 controls15
python3 -B verify/p510_rejections.py live/paired17 controls15
for check in route interactions search secondary trace_rejections
do
    python3 -B "verify/p510_$check.py" live || exit 1
done
python3 -B verify/p510_groups.py p5-sewers-groups.tsv archive/7 archive/8 archive/9 .
```

`route` 对应首局、同种子雾边、死亡重开与出口存读。`interactions` 核对拾取、投蜂、火场与跳崖等单项。`search` 检查二层门、指南和容器。`secondary` 检查后一次连续路线和二至五层隔离存档。`groups` 保留原表前九列，校验引用和证据分类。归档只带索引所需的上游图，完整重验上游仍用相应包。每次重新采集均应保留初次失败，单独记录改动条件、版本和完整复跑。

复查生成和物品时，使用只读原版仓库，`HEAD` 固定在 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。回到项目根目录执行下列命令。`source_dir` 指向原版。物品目录的历史源树摘要按 CRLF 计算，在 Linux 上只对该进程设置 Git 换行选项。五个依赖的版本与 SHA-256 均由工具固定，首次运行需要 Maven Central 或已校验的 `--cache`。

```bash
source_dir=../shattered-pixel-dungeon
python3 -B tools/reference/generation/replay.py --source "$source_dir" --print-hashes
GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=core.autocrlf GIT_CONFIG_VALUE_0=true \
  python3 -B tools/reference/items/verify_catalog.py --source "$source_dir" --print-hashes
```

## 楼层创建与布局复验

在项目根目录用 [P1-03 / P1-04 复验工具](../tools/verify/p103_creation.py)对照固定版 4.0.3。原版 Git 路径和依赖同上。默认使用当前 HEAD 的归档，可加 `--revision` 指定其他提交。未提交的修改不会进入对照。下面两条分别跑创建计划和房间布局。

```bash
bash tools/cloud/dev.sh run python3 -B tools/verify/p103_creation.py "$source_dir" --cache artifacts/map-probe
bash tools/cloud/dev.sh run python3 -B tools/verify/p103_creation.py "$source_dir" --cache artifacts/map-probe --layout
```

每次都在新临时目录运行，双 JVM 输出需逐行一致并匹配固定摘要。根种子 64–191 各对应一个托管用例，创建覆盖第 1–5 层，布局覆盖第 1–4 层。布局门位按受控顺序抽取，整层绘制另查 P1-05。终端首行给出提交和保留目录，内含 `jvm-1.txt`、`jvm-2.txt`、`dotnet.log` 及 `creation.trx` 或 `layout.trx`。核对 128 项均通过、无跳过、命令退出 0。仅运行工具单测时执行 `python3 -B -m unittest -v tools.verify.test_p103_creation`。

## 设置窗口

从 [SettingsMenu](../scenes/ui/menu/settings_menu/settings_menu.tscn) 调整外框和底部标签栏。标题页和地牢共用此场景。单独打开下列场景即可预览对应内容，横屏内容区为 223 × 86 逻辑像素。

| 页签 | 场景 | 已接入的操作 |
|---|---|---|
| 显示 | [DisplayPanel](../scenes/ui/panel/settings/display_panel.tscn) | 全屏、亮度、网格、镜头跟随 |
| 界面 | [InterfacePanel](../scenes/ui/panel/settings/ui_panel.tscn) | 标题页缩放、菜单字体 |
| 输入 | [InputPanel](../scenes/ui/panel/settings/input_panel.tscn) | 打开键位说明 |
| 网络 | [NetworkPanel](../scenes/ui/panel/settings/data_panel.tscn) | 新闻检查尚未接入 |
| 音频 | [AudioPanel](../scenes/ui/panel/settings/audio_panel.tscn) | 音量、静音、后台音乐 |
| 语言 | [LanguagePanel](../scenes/ui/panel/settings/langs_panel.tscn) | 简中、英文、繁中部分菜单文案及制作名单 |

[通用控件](../scenes/ui/component/settings/) 包含图标标签、按钮、复选框、滑条和共享 Theme。统一调样式时修改原场景或 Theme。单独调整时在 Panel 中编辑实例及其可编辑子节点。复选框只有内部 Toggle 使用从右向左的布局，以保持外层双栏位置。语言格子由 GridContainer 分配宽度。

[SettingsMenu 脚本](../scripts/ui/menu/settings_menu/) 按信号与生命周期、选项绑定、本地化拆分。保留各 Panel 的场景唯一名称，滑条与复选框的实例名对应本地化键。面板切换保留节点实例。上次页签只在当前进程内保留。已接入的桌面设置由 [DesktopPreferences](../scripts/ui/spd/DesktopPreferences.cs) 写入 user://desktop.json，指定 SPD_SAVE_DIR 时改存该隔离目录。首次进入标题时恢复，损坏配置记录警告并回退，删除存档不会重置设置。按 Tab 轮换页签，Esc 或点击窗外关闭当前层。

## 工具、日志与生成文件

- 原版素材：`assets/shattered/`，来源与许可见[来源记录](provenance.md)。
- 素材校验：`tools/assets/verify_shattered_assets.ps1`；帧定义校验：`tools/assets/verify_shattered_slice.ps1`。
- 扩展美术：按 [素材说明](../resource/art/README.md)运行 `python tools/assets/generate_art_resources.py --check`；物品裁片可通过固定原版 JVM 重放独立核对。
- 独立特效：[表现资源说明](../resource/effects/README.md)记录公式、编排选择和限制；`generate_effect_resources.py --check` 检查预设，`export_effect_reference.py --check --source-root ...` 重放原版粒子。材质像素检查必须另以非 headless 模式运行 `effect_resources_smoke.gd`。
- 文案资源：`resource/localization/{eng,zhs,zht}/`；按 [本地化说明](../resource/localization/README.md)生成，`python tools/localization/convert_messages.py --check` 校验。
- 参考数据生成：[tools/reference](../tools/reference/README.md)；独立复验：[tools/verify/shattered](../tools/verify/shattered/README.md)。
- 每次运行写入 `user://logs/<UTC时间>_<随机标识>.jsonl`，控制台打印实际路径，记录命令开始、结果和异常。
- `.godot/`、`bin/`、`obj/`、`artifacts/` 和本地代理配置由 Git 忽略。Godot 脚本 UID、资源 `.import`、许可证跟随源文件提交。
