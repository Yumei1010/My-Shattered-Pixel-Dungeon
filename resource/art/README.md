# 非生物美术素材

本目录将物品、界面、地形和背景整理为 Godot 原生资源，可在编辑器中查看和引用。[独立特效与动态材质](../effects/README.md)使用单独清单维护。

来源为 Shattered Pixel Dungeon **4.0.3**，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Copyright (C) 2012–2015 Oleg Dolya; Copyright (C) 2014–2026 Evan Debenham。派生定义适用 **GPL-3.0-or-later**，见 [LICENSE](../../assets/shattered/LICENSE.txt)、[NOTICE](../../assets/shattered/NOTICE.md) 和 [来源记录](../../docs/provenance.md)。资源直接引用 `assets/shattered/` 原图。

## 资源组织

共 **1695 个派生资源：1648 AtlasTexture、22 StyleBoxTexture、23 TileSet、2 SpriteFrames**。图标名沿用源符号的小写 snake_case。

| 路径 | 内容与定义 |
| --- | --- |
| `items/`、`item_icons/` | 360 个物品符号、60 个附属小图标；保存原版实际宽高、同索引别名及范围初始化的覆盖 |
| `icons/` | 116 个 UI 图标及变体；深度图标分 normal/seeded/daily/daily_replay，DISPLAY 分横竖版 |
| `buffs_small/`、`buffs_large/` | 各 89 个具名图标，分别使用 7×7 和 16×16 网格 |
| `hero_icons/`、`talents/` | 93 个职业/技能图标、167 个天赋定义，包含 Cleric action 版和 HEROIC_ENERGY 的职业/Ratmogrify 变体 |
| `badges/`、`change_icons/` | 98 个有视觉编号的徽章、277 个历史更新图标，保留原尺寸 |
| `chrome/`、`hud/` | 22 个九宫格，保存源区域和 left/top/right/bottom；content_margin 取原版边距 |
| `status_pane/`、`boss_hp/`、`toolbar/`、`menu_*`、`radial_menu/` | 状态栏、Boss 血条、快捷栏、菜单与环形菜单裁片 |
| `banners/`、`title_background/`、`surface/`、`avatars/` | 横竖标题及光晕、52 个背景裁片、地表云草和六职业肖像 |
| `environment/` | 23 套 TileSet，共 3684 个 16px 单元，含原图保留和透明单元 |
| `effects/`、`specks/`、`spell_icons/`、`text_icons/` | 效果图、16 个基础粒子图、法术与战斗文字图标；HIT 破甲图保留 Char 的 +18 偏移 |
| `pixel_font/` | LATIN_FULL 的 96 个字形裁片，按 BitmapText.Font.splitBy 的透明列确定宽度 |
| `textfield/` | 原始 atlas 的 cursor、selection 和 cursor 九宫格 |
| [animation/effects](../animation/effects/) | 两套 Fireball：47×47 / 61×61，24fps，24 帧循环 |

物品符号描述美术外观；单局识别表决定其业务类型。Speck 的 100+ 编号描述复用基础图的程序效果，裁片仍使用基础图索引。字体裁片的排版需要另配 FontFile、baseline 和 tracking。

## 地形索引与使用

TileSet 的 atlas source ID 为 0，alternative ID 为 0。每格的 `source_index = y * columns + x`，可据此追溯原版图集坐标。

`source_symbols` 记录 DungeonTileSheet 常量别名、陷阱形状/颜色、植物及区域装饰名称，未声明名称的单元为空字符串。同一索引在不同区域图上使用各自画面，例如矿区晶体与巨石共用部分索引。自动拼接、遮挡、碰撞和导航需要结合地图规则配置。

图集资源保存完整裁片；血条填充、冷却、背景滚动、染色和控件布局由显示组件处理。第二火球的翻转与 12 帧相位偏移也由调用方设置。

## 原图覆盖

[shattered_art.json](../catalog/shattered_art.json) 覆盖全部 **152 张运行时原图（141 PNG、11 JPEG）**，记录 hash、尺寸、来源符号、源码消费者、处理状态和派生路径。生物帧见 [shattered_actors.json](../catalog/shattered_actors.json)。

| 状态 | 原图数 | 内容 |
| --- | ---: | --- |
| `actor_frames` | 73 | 生物帧清单覆盖，包含技能源码中的灵鹰和忍者替身 |
| `derived` | 56 | 具名裁片、九宫格、地形单元、字形或特效序列 |
| `whole_texture` | 21 | 5 张水纹、2 张光标、2 张 Archs 背景、11 张职业/区域 JPG 和 Amulet，直接使用源路径 |
| `upstream_unused` | 2 | `interfaces/locked_badge.png`、`sprites/pet.png`；固定 core/SPD Java 中未找到消费者，保留整图 |

本清单管理运行时美术。音频、本地化和平台宣传图分别维护；历史 A-001 资源登记见 `shattered_slice.json`。

## 生成与验证

```powershell
# JDK 21：重放原版物品静态初始化。
python tools/assets/export_item_art.py --source-root E:/project/GitHub/shattered-pixel-dungeon --check

python tools/assets/generate_art_resources.py
python tools/assets/generate_art_resources.py --check --source-root E:/project/GitHub/shattered-pixel-dungeon
python tools/assets/generate_actor_frames.py --check

$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --headless --path . --script res://tools/assets/verify_art_resources.gd
& $godot --headless --path . --script res://tools/assets/verify_actor_frames.gd
pwsh -NoProfile -File tools/assets/verify_shattered_assets.ps1
```

物品工具从固定 Git blob 读取 ItemSpriteSheet.java / Assets.java 并执行静态初始化。最小 TextureFilm 宿主捕获网格与 add 覆盖，将结果写入 `shattered_item_art.json`；主生成器逐项核对符号、索引和矩形。带版权头的原始 Java 位于忽略的 artifacts 构建目录。

生成器先验证全量图片覆盖、hash、引用、矩形与九宫格边界，再写确定性资源。`--check` 比较输出字节；`--source-root` 核对固定源码 blob/hash。Godot 实际加载原图和资源，检查尺寸、引用、区域、边距、地形索引/名称及动画序列。裁片语义通过源码审阅和联系图检查。

2026-12-11 验证通过：物品 JVM 重放、确定性检查、Godot 导入/加载、589 个原始素材 hash 及既有资源回归。另抽查 246 个裁片联系图，未发现裁切错位。检查范围为素材定义、加载和裁切。
