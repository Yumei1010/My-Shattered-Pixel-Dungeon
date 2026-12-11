# Shattered Pixel Dungeon 原版素材库

本目录按用户要求预先迁入源项目素材。来源为本地 `E:/project/GitHub/shattered-pixel-dungeon` 的固定 Git 提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，版本 **4.0.3 / code 932**。

使用 Git 对象原始字节复制，避开工作区换行转换；没有重绘、转码、裁切、重命名或格式转换。589 个素材/平台配套文件合计 **80,135,724 字节（约 76.42 MiB）**，另保留上游 LICENSE.txt。来源与逐文件 SHA256 / Git blob 见 [manifest.json](manifest.json)。

## 目录与路径映射

`core/src/main/assets/<path>` 映射为本目录 `<path>`，完整保留 469 个文件。

| 目录 | 文件数 | 内容 |
| --- | ---: | --- |
| `effects/` | 6 | 效果与图标图集 |
| `environment/` | 28 | 地形、水、墙体、区域与特殊场景图集 |
| `fonts/` | 2 | pixel_font.png 和 pixel_font.ttf |
| `gdx/` | 5 | 原版光标、textfield 图像 / atlas / JSON |
| `interfaces/` | 21 | HUD、按钮、徽章、状态/天赋等图集 |
| `messages/` | 216 | 原版各语言 Java properties 文本 |
| `music/` | 31 | OGG 音乐 |
| `sounds/` | 67 | MP3 音效 |
| `splashes/` | 15 | 插画与标题/结局相关图像 |
| `sprites/` | 78 | 角色、怪物、物品及其他精灵图集 |

另外 120 个文件放入 `platform/<原仓库路径>`：桌面字体/图标 9 个，Android 主版/调试版图标与适配 XML 44 个，iOS 图标/音频/配套描述 57 个，商店图片 10 个。`platform/.gdignore` 使它们作为参考保存，不进行 Godot 自动导入。

## Godot 使用

运行素材的 PNG / JPG / OGG / MP3 / TTF 由 Godot 导入，共 251 个资源；对应 `.import` 文件随素材提交，`.godot/imported` 缓存不提交。当前项目已采用 nearest 纹理过滤，像素素材无需在此复制时改变图像。

例如地形图路径为：

```text
res://assets/shattered/environment/tiles_sewers.png
```

这里保存的是完整图集；帧矩形、锚点、动画、声音触发和业务资源 ID 仍由后续表现任务定义。Hero 12×15、Rat 16×15、地形格 16×16 的已核对事实不能推广为全部图片尺寸。

`messages/` 的 properties 保留原格式，英语与简繁中文在 [resource/localization](../../resource/localization/README.md) 派生为 JSON。`gdx` 的 atlas / JSON 保留原版格式。平台区的字体、替代音频、图标和描述作为参考资源保存，实际接入时记录采用范围与许可。

## 许可与校验

保留 [原版许可证](LICENSE.txt) 和 [署名 / 字体独立许可说明](NOTICE.md)。当前 M0 的 Ark Pixel 字体仍在上一级独立字体目录，与本目录原版字体分开。

从仓库根执行：

```powershell
pwsh -File tools/assets/verify_shattered_assets.ps1
pwsh -File tools/assets/verify_shattered_assets.ps1 -SourceRoot E:/project/GitHub/shattered-pixel-dungeon
```

第一条离线核对全部复制文件的大小和 SHA256；第二条额外核对固定提交中完整来源集合和 Git blob。校验不要求切换或修改源仓库。派生素材应放到新目录，避免破坏可追溯的原始素材。
