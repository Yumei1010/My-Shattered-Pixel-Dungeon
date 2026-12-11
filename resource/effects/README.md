# 独立特效与动态材质

本包提供 **38 套独立效果、12 套材质、预览页和验证工具**。效果以局部坐标播放，游戏接入方负责触发、目标坐标和业务完成通知。

来源为 Shattered Pixel Dungeon **4.0.3**，固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。派生代码、shader 和资源适用 **GPL-3.0-or-later**，保留 Copyright (C) 2012–2015 Oleg Dolya / Copyright (C) 2014–2026 Evan Debenham。见 [LICENSE](../../assets/shattered/LICENSE.txt)、[NOTICE](../../assets/shattered/NOTICE.md)、[来源记录](../../docs/provenance.md)；逐文件 blob/hash 见 [效果清单](../catalog/shattered_effects.json)。

## 结构与播放

原版粒子使用分段透明度、非线性缩放和逐帧随机尺寸。采样核逐项实现这些公式，使预览、重播和数值检查共用同一套更新过程。

| 层 | 职责 |
| --- | --- |
| [effect_motion.gd](../../scripts/presentation/effects/effect_motion.gd) | 粒子初始化、单步运动和精灵曲线 |
| [effect_preset.gd](../../scripts/presentation/effects/effect_preset.gd) + `presets/` | 可编辑定义：纹理、混合、时长、端点和发射参数；播放器读取定义 |
| [effect_player.gd](../../scripts/presentation/effects/effect_player.gd) + `scenes/` | Node2D 绘制、60Hz 时钟、实例 RNG、重播和退出清理 |
| [material_clock.gd](../../scripts/presentation/effects/material_clock.gd) | 复制 ShaderMaterial，以实例的 elapsed_seconds 驱动材质 |
| [预览页](../../scenes/ui/dev/effect_preview/effect_preview_page.tscn) | 展示全部效果/材质，支持暂停与重播，每 5 秒开始新一轮 |

`play()` 重置并播放，`seek(seconds)` 按固定步重放，`stop()` 清空粒子；`completed` 表示视觉排空。根节点由调用者管理。退出树时停止处理并清空粒子，重新入树后显式 play。节点操作在 Godot 主线程执行。

采样先更新速度、再更新位置，沿用原版 Visual 的积分顺序，步长为 1/60 秒。该积分依赖步长，因此数值比对使用相同步长和输入；seek 向下取整到完整步。本地 RNG 保留原版随机范围，使用独立预览种子。测试数值容差为 1e-4，颜色允许一个 8-bit 通道级差。

默认 8×8 发射范围、1 秒 pour、burst=24、种子 403、端点 `(64, 0)`、Flare 的 8 射线/24 半径属于预览编排。Flame 的 0.06 秒间隔取自 CharSprite.BURNING，Toxic 的 0.4 秒取自 ToxicGas；导弹采用原版 200px/s、0.01 秒间隔及各类型发射范围。

时长或路径结束后停止发射，存活粒子继续消散。每实例最多 4096 个粒子，超限报错并停止；预设时长和 seek 上限为 120 秒。

## 效果与关键公式

| 类别 | 资源与定义 |
| --- | --- |
| 像素粒子 | flame、elmo、smoke/smoke_spew、poison/poison_splash、corrosion/corrosion_splash、spark/spark_static、blast、blood/blood_burst、leaf；保留颜色、速度/加速度范围、寿命、尺寸、透明度及混合方式 |
| MagicMissile 内嵌粒子 | magic、white、ward/ward_up；white 初始 alpha 为 0.5 |
| Speck | healing、toxic、corrosion_gas、paralysis_gas、steam；保留裁片、速度、旋转、尺度和颜色变化 |
| 图像效果 | ripple 为 0.5s 扩散；wound/surprise 为 1s sqrt 淡出及非等比缩放 |
| 光束 | death_ray/light_ray/health_ray/sun_ray，时长 0.5/1/0.75/1s，沿端点拉伸并逐渐变细、淡出 |
| Lightning | 0.3s，两个纹理段，中点每步 ±4px 抖动；保留原版 Image 原点造成的半纹理高度纵向偏移 |
| Flare | 五色线性梯度、45° 初角、180°/s，按有限时长执行分段缩放/alpha |
| 导弹 | missile_flame/magic/poison/corrosion/white/ward，沿路径发射并排空尾迹 |

BloodParticle.resetBurst 设置 `left=0.5`，沿用构造时的 `lifespan=0.8`；Blast 用绝对剩余时间计算透明度；Spark 每步随机尺寸；Beam 在扣除本帧时间前采样；Flare 使用常量 `1.333`。这些差异会直接改变效果节奏。

SunRay 的强度为 1 的 tint 将 RGB 乘数设为 0、加数设为 `(1, 1, 0.25)`，保留纹理 alpha。PixelParticle 使用 1px 白色几何和原版 `+0.5px` 中心偏移。

## 材质

材质位于 [resource/materials](../materials/)，独立样例位于 `material_samples/`。MaterialClock 为每个实例复制材质并维护时间，重播时重设 `elapsed_seconds`。

| 材质 | 公式与参数 |
| --- | --- |
| normal / additive | NoosaScript 的 `texture * color_mul + color_add`；混合分别为 SRC_ALPHA/ONE_MINUS_SRC_ALPHA 和 SRC_ALPHA/ONE |
| invert | Visual.invert：RGB 乘 -1、加 1，alpha 沿用原纹理 |
| half_lightness | 样例使用 Visual.lightness(0.25)，RGB 乘 0.5 |
| white_flash | CharSprite.flash：RGB 加 1，持续 0.05s，纹理 alpha 保持原值 |
| invisibility | CharSprite 的 AlphaTweener：样例在 0.4s 内从 alpha=1 变为 0.4 |
| fade_out | AlphaTweener 线性淡出，样例时长 1s |
| water_0..4 | 五张原始水纹，采用 GameScene 的 `(0, -5px/s)` 位移和 SkinnedBlock 周期采样 |

water 的 `surface_size_px` 应等于表面逻辑尺寸，使用完整原图和 0..1 UV；样例采用 TextureRect。Shader vec4 参数保存为 Vector4，以保留 invert 的负乘数。

## 预览与验证

```powershell
$godot = 'C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --path . res://scenes/ui/dev/effect_preview/effect_preview_page.tscn

python tools/assets/generate_effect_resources.py --check --source-root E:/project/GitHub/shattered-pixel-dungeon
python tools/assets/export_effect_reference.py --check --source-root E:/project/GitHub/shattered-pixel-dungeon
& $godot --headless --path . --script res://tests/godot/effect_resources_smoke.gd

# 图形模式执行材质像素校验。
& $godot --path . --rendering-method gl_compatibility --script res://tests/godot/effect_resources_smoke.gd
& $godot --path . --rendering-method gl_compatibility --script res://tools/capture/effect_preview_capture.gd
```

生成工具维护 presets/scenes/materials/catalog，`--check` 比较输出字节。首次生成或来源集合改变时使用 `--source-root`，从固定 Git blob 核对来源。

JVM 工具执行 9 个原版粒子类的 14 种 reset 组合及原始 PixelParticle、ColorMath，采样第 1/6/18 步，共 42 组。Visual 运动、无纹理宿主和 Random 使用最小替身，Random.Float 固定取中点。该参考覆盖粒子 reset/update 数值；原版渲染器和 Emitter 不在宿主中执行。内嵌粒子、Speck 和图像曲线另检查源码推导的关键值。

Godot 检查资源加载、种子重放、快照隔离、实例时钟/材质、自然排空、重播和退出清理。图形模式实测颜色乘加、半透明加色、闪白结束、隐身 alpha，以及 0.2s 后水纹位移一源像素。headless 模式检查数值与生命周期，材质像素检查使用 GL Compatibility。

2026-12-11 上述检查通过。截图位于 `artifacts/effects/gallery.png`，统一采样 0.3s：Lightning 已结束；Toxic 的首次发射时间由 0..0.4s 的随机延迟决定。

## 接续范围

当前提供局部表现资源。目标追踪、命中、状态组合和业务完成通知由游戏接入层处理。接续效果包括吸引/追随型粒子、其余 MagicMissile 变体与锥形编排、Blob 密度、Chain/Halo/IceBlock/DarkBlock、冻住/解冻和完整死亡演出；各项需按对应源码补充定义与验证。
