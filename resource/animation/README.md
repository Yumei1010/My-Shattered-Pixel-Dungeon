# 生物序列帧素材

本目录提供 219 套 Godot `SpriteFrames`，引用 73 张原图，包含 1134 个动作、5279 个帧槽位。范围覆盖六职业、怪物、NPC、召唤物、机关，以及技能源码中的灵鹰和忍者替身。[非生物美术](../art/README.md)另列火焰序列和其他图集。

来源为 Shattered Pixel Dungeon **4.0.3**，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。Copyright (C) 2012–2015 Oleg Dolya; Copyright (C) 2014–2026 Evan Debenham。派生定义适用 **GPL-3.0-or-later**，见 [LICENSE](../../assets/shattered/LICENSE.txt)、[NOTICE](../../assets/shattered/NOTICE.md) 和 [来源记录](../../docs/provenance.md)。AtlasTexture 直接引用原图，素材字节保持不变。

## 使用与维护

将 `actors/*.tres` 赋给 `AnimatedSprite2D.sprite_frames` 即可在编辑器预览。像素素材使用 nearest 过滤；过滤设置、阴影和地图锚点由显示节点配置。

[shattered_actors.json](../catalog/shattered_actors.json) 记录资源路径、纹理 hash、源码路径/blob、尺寸、帧索引、fps 和 loop。动画名由原版字段转为 snake_case，例如 `pumpAttack` → `pump_attack`。`zap`、`cast`、`crumple` 各自保留独立动作。

重复帧决定动作节奏，因此每个槽位逐项保留，duration 均为 1。fps 使用原版基础帧率，包含菌核、菌哨兵和腐莓藤的 0 fps 静态帧。

常规图集按以下公式切片：

```text
columns = floor(texture_width / frame_width)
region(n) = (n % columns * w, floor(n / columns) * h + row_offset_y, w, h)
```

英雄先选取 15px 高的 tier 条带，每行使用前 252px。`regions` 字段直接记录 `[x, y, width, height]`，用于 Ward 的非等尺寸裁片和 Sentry 的 uvRect。

维护清单后运行生成工具。新增动作的尺寸、索引和时序以固定源码定义为依据。

```powershell
python tools/assets/generate_actor_frames.py
python tools/assets/generate_actor_frames.py --check
python tools/assets/generate_actor_frames.py --check --source-root E:/project/GitHub/shattered-pixel-dungeon

$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --path . --script res://tools/assets/verify_actor_frames.gd
```

生成器先核对纹理 hash、索引和矩形边界，再写资源；`--check` 比较输出字节，`--source-root` 从固定 Git 提交核对 Java blob/hash。Godot 校验实际加载每套资源，检查动作集合及每槽纹理、区域、时长、fps 和 loop。

## 状态与变体

| 资源 | 原版定义 |
| --- | --- |
| 六职业 `*_tier_0..6` | 每套八动作，包含 fly/read |
| `mirror_<职业>_tier_0..6` | MirrorSprite 四动作；死亡使用静态帧 0 |
| `dm300_normal` / `dm300_enraged` | 狂暴替换 idle/run/attack；slam 保留首次非狂暴 attack 克隆，charge/zap/die 保持原序列 |
| `gnoll_geomancer_normal` / `armored` | 偏移 0/21，idle 基础 fps 为 2/1 |
| `statue_tier_0..5` | 偏移 0/21/32/43/54/65；死亡均使用无甲序列 |
| `crystal_spire_<颜色>_stage_0..3` | 对应生命比例 >0.9、>0.67、>0.33、其余；死亡为颜色 offset+4 |
| `rat_king_normal/ratmogrify/april_fools/winter_holidays` | 偏移 0/8/16/24，高度 16/16/17/17 |
| `skeleton` / `skeleton_vault` | 普通帧高 15；Vault 帧高 16，偏移 21 |
| `ward_tier_1..6` | 六个 uvRect，包含 idle/run/attack/die 克隆 |
| `pylon` | 普通 idle 与 active_idle 分别命名 |
| PrismaticSprite | 与 `mirror_*` 共用帧定义，棱光来自运行时染色 |
| `spirit_hawk` / `ninja_log` | 来源为 `actors/hero/abilities/` 中的 HawkSprite / NinjaLogSprite |

其余普通、稀有及任务变体逐套列于清单。共享原图的类按各自源码保留帧定义，例如 `elemental_newborn_fire` 与 `newborn_elemental`。VaultBossElemental 覆盖 Fire/Frost/Shock；UNSTABLE 在原版标为未使用。

这些资源定义动画帧和基础时序。状态选择、移动变速、位置锚定及动作完成由调用方处理；粒子和材质见[独立特效](../effects/README.md)。

## 验证记录（2026-12-11）

- 确定性生成与固定 Java 来源校验通过：219 套资源、73 张纹理。
- Godot 4.7.2 导入及加载通过：1134 个动作、5279 个帧槽位。
- 589 个原始素材文件 hash 校验通过；既有 21 条 A-001 清单校验通过。
- `rat.tres`、`warrior_tier_0.tres`、`warrior_tier_1.tres` 与基线字节一致。
- 核对动作声明及初始化后的改帧位置，重点检查 CrystalSpire 和 Statue；检查全部 idle 首帧联系图的裁切。

验证覆盖资源定义和加载；完整演出随表现接入检查。历史验收记录见 [A-001 清单](../../docs/assets/shattered-slice-usage.md)。
