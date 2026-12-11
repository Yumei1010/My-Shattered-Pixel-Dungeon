# A-001：首批素材目录与角色动画资源

**状态：Accepted。主执行者：Gemini neon。验收：Codex。** 2026-12-08 验收提交 `5f08974`，见[独立验收记录](../acceptance/reports/A-001-5f08974.md)。不依赖 R-001 或 M1，不实现玩法规则。

## 输入

读 AGENTS、[协作协议](../execution/README.md)、[首批素材依据](../research/asset-slice.md) 与素材 manifest。素材已在基线 `000e3e1` 迁入，无须再次搬运、下载或制作。

## 交付范围

| 路径 | 交付 |
| --- | --- |
| `resource/catalog/shattered_slice.json` | schema v1，18 个原始条目 + 3 个 SpriteFrames 条目 |
| `resource/animation/actors/warrior_tier_0.tres` | Hero tier 0 的八组 SpriteFrames 动画 |
| `resource/animation/actors/warrior_tier_1.tres` | Hero tier 1 的同组动画 |
| `resource/animation/actors/rat.tres` | Rat 的四组动画 |
| `docs/assets/shattered-slice-usage.md` | ID、路径、来源、已接入/仅登记/待映射的清单 |
| `tools/assets/` | 必要的数据生成/校验工具，可选；不改已有素材校验标准 |

另可提交任务自己的交付报告。禁止修改原始素材库、游戏 Model/System/CQRS、启动场景、自动加载、Module、依赖与 CI；生成缓存不提交。

## 目录格式

JSON 顶层使用 `schema_version:1`、固定 `source_commit` 和 `entries`。每个条目至少包含 `id`、`kind`、`resource_path`、`source_path`、`source_sha256`、`source_symbol`、`status`；派生动画额外给 `tier`（Rat 不需要）和使用的源纹理。source_path 与 manifest 的 source_path 相同（含 core/src/main/assets/ 前缀），sha256 指该原始素材，不给派生 `.tres` 冒填原始 hash。

| ID | 对应文件 / 说明 |
| --- | --- |
| `texture.hero.warrior` / `texture.mob.rat` | sprites/warrior.png / rat.png |
| `texture.environment.sewers` / `texture.environment.water0` | environment/tiles_sewers.png / water0.png |
| `texture.items` | sprites/items.png |
| `texture.ui.status_pane` / `toolbar` / `chrome` / `hero_icons` / `buffs` | interfaces 中对应五个 PNG，后四个沿用同一前缀 |
| `audio.music.theme_1` / `audio.music.sewers_1` | 对应两个 OGG |
| `audio.sfx.click` / `step` / `hit` / `miss` / `item` / `door_open` | 对应六个 MP3，后五个沿用同一前缀 |
| `animation.hero.warrior.tier_0` / `animation.hero.warrior.tier_1` / `animation.mob.rat` | 对应三个 SpriteFrames |

kind 为 texture / audio / sprite_frames。status 为 registered（只登记整图/音频）、mapped（本包核对完成的动画）；不能把全部整图标为业务已接入。

## 实现要求

- AtlasTexture 引用原图，无重绘/转码/另存裁片 PNG；Rect 按素材依据中的公式。
- 完整保留动画名、fps、loop 和重复帧槽位；zap 仍有独立名称。
- Godot 原生 SpriteFrames 是本包的动画定义，不新造一套动画运行框架。
- JSON 不含本机绝对路径，使用稳定 res:// 路径；所有原始 hash 对应 manifest。
- 物品、HUD、水和地形在本包只登记整图，不猜测物品 ID、九宫格或 Terrain→atlas 映射。
- 此包不实现目录加载器或游戏 UI；后续包消费这些数据，避免为登记素材大改代码。

## 验收

必须 ASSET-01–04。Codex 核对 21 个条目、原图尺寸、两个 Hero tier 和 Rat 的每个动画序列，并实际加载三个 `.tres`。同时运行已有素材 hash 校验，确认没有污染素材库。

交付提交、资源清单、加载命令/日志及支持范围。缺少来源、越界帧、删除重复帧、用错误尺寸切图或把整图登记标为玩法完成均返工。
