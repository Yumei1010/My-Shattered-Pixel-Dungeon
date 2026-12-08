# 首个可玩切片的素材依据

固定源码与素材提交：`0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，v4.0.3。素材在 `assets/upstream/shattered_pixel_dungeon/`，来源/hash 已由 manifest 和校验工具记录；本页补充语义，不修改原图。

## 首批资源范围

图像尺寸从 PNG IHDR 读取；原文件保持不变。所有路径均相对素材库。

| 路径 | 像素尺寸 | 首批用途 / 接入边界 |
| --- | --- | --- |
| `sprites/warrior.png` | 256×128 | 战士 tier 0、1 的原版动画帧 |
| `sprites/rat.png` | 256×64 | 普通 Rat 四组动画 |
| `environment/tiles_sewers.png` | 256×256 | 下水道完整图集；地形语义到变体的映射待 A-003 |
| `environment/water0.png` | 32×32 | 水纹源图，滚动/裁切效果尚未等价移植 |
| `sprites/items.png` | 256×512 | 先登记完整图集；物品帧 ID 在内容包中确定 |
| `interfaces/status_pane.png` | 128×128 | 先登记原图；不按等宽网格擅自分 HUD |
| `interfaces/toolbar.png` | 256×32 | 先登记原图；交互和九宫格需后续依据 |
| `interfaces/chrome.png` | 128×64 | 先登记原图；窗口样式区域后续核对 |
| `interfaces/hero_icons.png` | 128×256 | 先登记原图；职业图标定义后续核对 |
| `interfaces/buffs.png` | 128×64 | 先登记原图；Buff 显示映射后续核对 |

音频首批登记：`music/theme_1.ogg`、`music/sewers_1.ogg`，以及 `sounds/click.mp3`、`step.mp3`、`hit.mp3`、`miss.mp3`、`item.mp3`、`door_open.mp3`。路径和用途来自 [Assets.java 的 Music / Sounds](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Assets.java#L120)；实际游戏触发、循环、混音和事件去重由后续包定义。

共 18 个原始资源条目。全库仍有 469 个运行素材；没有要求重新制作整库目录或给所有物品立即生成占位定义。

## Hero 图集与 tier

[HeroSprite.updateArmor](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/HeroSprite.java#L71) 使用 12×15 帧；先按 tier 选 15px 高的横条，再在条内切帧。[TextureFilm](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/SPD-classes/src/main/java/com/watabou/noosa/TextureFilm.java#L73) 按整数列数编号。

对本次 tier 0、1：frame n 的裁切矩形为 `(12*n, 15*tier, 12, 15)`，n 为 0–20。每行只用到前 252px，不能把剩余 4px 当一帧，也不能用 16×16 等分整张战士图。

[Hero.tier](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/actors/hero/Hero.java#L464) 在无护甲时返回 0，普通护甲返回其 tier，ClassArmor 返回 6。本轮资源名直接使用 tier 数字，不把某行猜测成任意装备名称；其他 tier 尚未纳入首包。

| 动画 | fps | 循环 | 按顺序的 frame index |
| --- | ---: | --- | --- |
| idle | 1 | 是 | 0,0,0,1,0,0,1,1 |
| run | 20 | 是 | 2,3,4,5,6,7 |
| die | 20 | 否 | 8,9,10,11,12,11 |
| attack | 15 | 否 | 13,14,15,0 |
| zap | 15 | 否 | 与 attack 相同，独立动画名称 |
| operate | 8 | 否 | 16,17,16,17 |
| fly | 1 | 是 | 18 |
| read | 20 | 否 | 19,20,20,20,20,20,20,20,20,19 |

重复索引是时间和动作节奏的一部分；Godot SpriteFrames 中保留对应帧槽位，不删除重复项。run 的基础 fps 不等于所有游戏状态下的实际移动速度，原版 sprint 还会调整它。

## Rat 动画

[RatSprite](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/RatSprite.java#L27) 使用 16×15；下表用到的 n 都在首行，裁切为 `(16*n, 0, 16, 15)`。

| 动画 | fps | 循环 | frame index |
| --- | ---: | --- | --- |
| idle | 2 | 是 | 0,0,0,1 |
| run | 10 | 是 | 6,7,8,9,10 |
| attack | 15 | 否 | 2,3,4,5,0 |
| die | 10 | 否 | 11,12,13,14 |

不要把素材存在的其余图行自动解释为另一种怪物或动画。

## 位置与地形映射的边界

[CharSprite.worldToCamera](https://github.com/00-Evan/shattered-pixel-dungeon/blob/0fbf411d7e785c4cd99e2459d5361e2c534d65f6/core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/sprites/CharSprite.java#L181) 按 16px 地图格计算：横向居中，纵向从格子底边减去帧高和默认 6px perspectiveRaise，再作像素对齐。静态预览可用格子底部中心作为父锚点，子图左上角偏移 `(-frameWidth/2, -frameHeight-6)`；这不包含影子、跳跃和完整移动演出。

`Terrain` 的规则编号不是 `tiles_sewers.png` 的图集索引。地板、墙、门、水和邻接变体涉及 DungeonTileSheet / TerrainTilemap 等原版代码；A-001 / A-002 只展示整图和已核对的角色帧，不自行指定完整地形映射。A-003 完成专题与验收后才能将映射用于真实 Level 快照。

本页为静态源码/素材依据。A-001 资源定义在 `5f08974` [验收通过](../acceptance/reports/A-001-5f08974.md)，A-002 开发预览在 `d0f8cfd` [验收通过](../acceptance/reports/A-002-d0f8cfd.md)；真实业务接入仍未实现，不能由本页或预览代替。
