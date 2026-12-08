# 首批原版素材目录与动画使用清单（A-001）

本清单对应任务包 [A-001](../work-packages/A-001-asset-definitions.md) 与 [首批素材依据](../research/asset-slice.md)。

- **固定来源基线**：Shattered Pixel Dungeon `v4.0.3`（`appVersionCode = 932`），固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，原始许可 GPL-3.0-or-later（见 [原版素材库说明](../../assets/upstream/shattered_pixel_dungeon/README.md) 与 [LICENSE.txt](../../assets/upstream/shattered_pixel_dungeon/LICENSE.txt)）。
- **目录定义文件**：[upstream_slice.json](../../resource/catalog/upstream_slice.json)（`schema_version: 1`，共 21 个条目 = 18 个原始登记条目 + 3 个派生 `SpriteFrames` 条目）。
- **验收状态**：A-001 对 `5f08974` [验收通过](../acceptance/reports/A-001-5f08974.md)；A-002 独立开发预览对 `d0f8cfd` [验收通过](../acceptance/reports/A-002-d0f8cfd.md)，表内预览状态据此更新，业务接入仍为 0。
- **只读原则**：所有原素材均原样引用自 `assets/upstream/shattered_pixel_dungeon/`，未重绘、未转码、未裁切导出新图。派生 `SpriteFrames` 条目的 `source_sha256` 字段记录其底层原始 PNG 的 SHA256，不以派生 `.tres` 文件的 hash 冒充原始素材 hash。

> 状态区分说明：**目录登记（`registered`）**、**帧定义映射（`mapped`）**、**独立预览（A-002）**、**真实业务接入（M2+）**严格分列记录，互不替代。当前阶段没有任何条目接入 M1/M2 游戏玩法或主场景。

## 目录条目总表（21 项）

| ID | 类型 (`kind`) | 资源路径 (`resource_path`) | 原版路径 (`source_path`) | 原版符号 (`source_symbol`) | 目录状态 (`status`) | 映射 / 语义边界 | 预览 (A-002) | 业务接入 (M2+) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `texture.hero.warrior` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png` | `core/src/main/assets/sprites/warrior.png` | `Assets.Sprites.WARRIOR` | `registered` | 仅登记整图（256×128）；tier 0/1 帧由派生 `SpriteFrames` 定义 | 已验收（开发预览） | 未接入 |
| `texture.mob.rat` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/sprites/rat.png` | `core/src/main/assets/sprites/rat.png` | `Assets.Sprites.RAT` | `registered` | 仅登记整图（256×64）；首行普通 Rat 由派生 `SpriteFrames` 定义，其余行未映射 | 已验收（开发预览） | 未接入 |
| `texture.environment.sewers` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/environment/tiles_sewers.png` | `core/src/main/assets/environment/tiles_sewers.png` | `Assets.Environment.TILES_SEWERS` | `registered` | 仅登记整图（256×256）；Terrain→图集映射待 A-003 | 已验收（开发预览） | 未接入 |
| `texture.environment.water0` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/environment/water0.png` | `core/src/main/assets/environment/water0.png` | `Assets.Environment.WATER_SEWERS` | `registered` | 仅登记整图（32×32）；滚动/裁切效果未移植 | 已验收（开发预览） | 未接入 |
| `texture.items` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/sprites/items.png` | `core/src/main/assets/sprites/items.png` | `Assets.Sprites.ITEMS` | `registered` | 仅登记整图（256×512）；物品帧 ID 待后续内容包 | 已验收（开发预览） | 未接入 |
| `texture.ui.status_pane` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/interfaces/status_pane.png` | `core/src/main/assets/interfaces/status_pane.png` | `Assets.Interfaces.STATUS` | `registered` | 仅登记整图（128×128）；HUD 区域待后续依据 | 已验收（开发预览） | 未接入 |
| `texture.ui.toolbar` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/interfaces/toolbar.png` | `core/src/main/assets/interfaces/toolbar.png` | `Assets.Interfaces.TOOLBAR` | `registered` | 仅登记整图（256×32）；九宫格与交互待后续依据 | 已验收（开发预览） | 未接入 |
| `texture.ui.chrome` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/interfaces/chrome.png` | `core/src/main/assets/interfaces/chrome.png` | `Assets.Interfaces.CHROME` | `registered` | 仅登记整图（128×64）；窗口样式区域待后续依据 | 已验收（开发预览） | 未接入 |
| `texture.ui.hero_icons` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/interfaces/hero_icons.png` | `core/src/main/assets/interfaces/hero_icons.png` | `Assets.Interfaces.HERO_ICONS` | `registered` | 仅登记整图（128×256）；职业图标定义待后续依据 | 已验收（开发预览） | 未接入 |
| `texture.ui.buffs` | `texture` | `res://assets/upstream/shattered_pixel_dungeon/interfaces/buffs.png` | `core/src/main/assets/interfaces/buffs.png` | `Assets.Interfaces.BUFFS_SMALL` | `registered` | 仅登记整图（128×64）；Buff 显示映射待后续依据 | 已验收（开发预览） | 未接入 |
| `audio.music.theme_1` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/music/theme_1.ogg` | `core/src/main/assets/music/theme_1.ogg` | `Assets.Music.THEME_1` | `registered` | 仅登记音频（OGG）；触发/循环/混音策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.music.sewers_1` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/music/sewers_1.ogg` | `core/src/main/assets/music/sewers_1.ogg` | `Assets.Music.SEWERS_1` | `registered` | 仅登记音频（OGG）；触发/循环/混音策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.click` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/click.mp3` | `core/src/main/assets/sounds/click.mp3` | `Assets.Sounds.CLICK` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.step` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/step.mp3` | `core/src/main/assets/sounds/step.mp3` | `Assets.Sounds.STEP` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.hit` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/hit.mp3` | `core/src/main/assets/sounds/hit.mp3` | `Assets.Sounds.HIT` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.miss` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/miss.mp3` | `core/src/main/assets/sounds/miss.mp3` | `Assets.Sounds.MISS` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.item` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/item.mp3` | `core/src/main/assets/sounds/item.mp3` | `Assets.Sounds.ITEM` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `audio.sfx.door_open` | `audio` | `res://assets/upstream/shattered_pixel_dungeon/sounds/door_open.mp3` | `core/src/main/assets/sounds/door_open.mp3` | `Assets.Sounds.OPEN` | `registered` | 仅登记音频（MP3）；触发与去重策略未定义 | 已验收（开发预览） | 未接入 |
| `animation.hero.warrior.tier_0` | `sprite_frames` | `res://resource/animation/actors/warrior_tier_0.tres` | `core/src/main/assets/sprites/warrior.png` | `HeroSprite.updateArmor` | `mapped` | 已核对帧定义（tier 0，12×15，8 组动画）；依赖 `texture.hero.warrior` | 已验收（开发预览） | 未接入 |
| `animation.hero.warrior.tier_1` | `sprite_frames` | `res://resource/animation/actors/warrior_tier_1.tres` | `core/src/main/assets/sprites/warrior.png` | `HeroSprite.updateArmor` | `mapped` | 已核对帧定义（tier 1，12×15，8 组动画）；依赖 `texture.hero.warrior` | 已验收（开发预览） | 未接入 |
| `animation.mob.rat` | `sprite_frames` | `res://resource/animation/actors/rat.tres` | `core/src/main/assets/sprites/rat.png` | `RatSprite` | `mapped` | 已核对帧定义（首行，16×15，4 组动画）；依赖 `texture.mob.rat` | 已验收（开发预览） | 未接入 |

## 已映射 SpriteFrames 详情

### 战士 `warrior_tier_0.tres` / `warrior_tier_1.tres`

- 源纹理：`res://assets/upstream/shattered_pixel_dungeon/sprites/warrior.png`（256×128，SHA256 `a8825d5f67bff1464f2bdffcf41590a39b087e21a113d811191d08a0323f71d3`）。
- 依据：`HeroSprite.updateArmor`、`HeroSprite.tiers`、`Hero.tier`、`TextureFilm`。
- 裁切公式：帧尺寸 `12×15`，帧 `n ∈ [0, 20]` 对应 `Rect2(12 * n, 15 * tier, 12, 15)`；每行仅使用前 `252px`，末尾 `4px` 不作为帧。`tier_0` 行偏移 `y = 0`，`tier_1` 行偏移 `y = 15`。

| 动画名 | fps | 循环 | 帧槽位数量 | 帧索引序列（保留重复槽位） |
| --- | ---: | --- | ---: | --- |
| `idle` | 1 | 是 | 8 | `0, 0, 0, 1, 0, 0, 1, 1` |
| `run` | 20 | 是 | 6 | `2, 3, 4, 5, 6, 7` |
| `die` | 20 | 否 | 6 | `8, 9, 10, 11, 12, 11` |
| `attack` | 15 | 否 | 4 | `13, 14, 15, 0` |
| `zap` | 15 | 否 | 4 | `13, 14, 15, 0`（独立动画名称） |
| `operate` | 8 | 否 | 4 | `16, 17, 16, 17` |
| `fly` | 1 | 是 | 1 | `18` |
| `read` | 20 | 否 | 10 | `19, 20, 20, 20, 20, 20, 20, 20, 20, 19` |

### 普通鼠 `rat.tres`

- 源纹理：`res://assets/upstream/shattered_pixel_dungeon/sprites/rat.png`（256×64，SHA256 `96eb45389f49db2f4cd74840ec6200cb714acfa061fd3f2a1984f9ebe30c6f8b`）。
- 依据：`RatSprite`、`TextureFilm`。
- 裁切公式：帧尺寸 `16×15`，帧 `n ∈ [0, 14]` 对应 `Rect2(16 * n, 0, 16, 15)`（仅首行；图集其余行不在本包定义）。

| 动画名 | fps | 循环 | 帧槽位数量 | 帧索引序列（保留重复槽位） |
| --- | ---: | --- | ---: | --- |
| `idle` | 2 | 是 | 4 | `0, 0, 0, 1` |
| `run` | 10 | 是 | 5 | `6, 7, 8, 9, 10` |
| `attack` | 15 | 否 | 5 | `2, 3, 4, 5, 0` |
| `die` | 10 | 否 | 4 | `11, 12, 13, 14` |

## 明确不支持 / 留待后续包

- **不包含**：Hero `tier 2–6`、其他职业精灵、`rat.png` 非首行变体、除首批 18 项外的其余 451 个运行素材目录条目。
- **不包含语义映射**：`tiles_sewers.png` 的 Terrain→变体→图集坐标（留待 A-003）、`water0.png` 滚动/裁切、`items.png` 物品 ID、`interfaces/*` 九宫格与 HUD 切片。
- **A-001 范围之外**：目录消费与独立开发验收台已由 A-002 实现并验收；游戏音频触发/混音策略、任何 M1/M2 游戏状态或业务动画完成协议仍未实现。

## 生成与复验命令

```powershell
pwsh -NoProfile -File tools/assets/verify_upstream_assets.ps1
pwsh -NoProfile -File tools/assets/verify_upstream_assets.ps1 -SourceRoot E:/project/GitHub/shattered-pixel-dungeon
pwsh -NoProfile -File tools/assets/verify_upstream_slice.ps1

$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --headless --path . --script res://tools/assets/verify_upstream_slice.gd
```

重新生成本包派生文件（确定性输出，无需手动修改）：

```powershell
pwsh -NoProfile -File tools/assets/generate_upstream_slice.ps1
```
