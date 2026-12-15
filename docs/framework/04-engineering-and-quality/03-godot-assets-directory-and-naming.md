# 03 Godot 原始素材目录与文件命名规范

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：`assets/` 目录下的图像贴图、音频、字体、着色器源码与原始数据文件。

## 1 目的

统一原始素材的顶层分类与命名格式，保证音频、贴图、着色器按清晰语义归档，同时守护第三方字体与素材包的商用许可证可追溯性。

## 2 硬性不变量

1. **小写 `snake_case` + 清晰英文语义**：所有自有素材目录与文件名禁止空格、禁止仅靠大小写区分、禁止 `new`/`final`/`v2`/`copy` 等临时版本字样（编辑历史交由 Git 管理）。
2. **第三方素材保留上游原名与许可证**：第三方字体（如 `ark-pixel-12px-proportional-zh_hans.ttf`、`SpaceGrotesk.ttf`、`JetBrainsMono.ttf`）、素材包及其 `LICENSE.txt` / `OFL.txt` 必须保留可追溯的上游文件名，严禁改名或删掉许可证文件。
3. **`.import` 与 `.uid` 随资产完整维护**：严禁当临时文件删除；移动或重命名资产时同步更新场景、资源、代码引用与导入数据。

## 3 `assets/` 标准顶层目录分工

音频统一收拢至 `assets/audio/{bgm,sfx,ambience}`（不散落为孤立的 `music/` 与 `sound/`）：

```text
assets/
    texture/
        ui/<scope>/<subject>_<purpose>.png
        world/<scope>/<subject>_<variant>.png
        shortcut/<device>/<key>.png
    audio/
        bgm/<scope>_bgm.ogg
        sfx/<scope>/<action>_01.wav
        ambience/<scene>_ambience_loop.ogg
    shaders/
        <effect_name>.gdshader
    fonts/
        <upstream_family>/<UpstreamFontFile>.ttf
        <upstream_family>/OFL.txt（或 LICENSE.txt）
    data/
```

## 4 原始素材命名格式

基本形式：`主体_用途或变体_状态或序号.扩展名`

- 主体置前，便于目录排序与全局检索；
- 扩展名已说明格式时，不重复添加 `_png`、`_wav` 等格式后缀；`icon`、`background`、`decoration`、`loop` 等表达实际用途的词予以保留；
- 序号仅用于真实存在的帧序列或同类变体，使用固定宽度且默认从 `01` 开始（工具或帧协议另有要求时从其约定）；
- 分辨率、尺寸、语言或风格若需同时并存，作为有意义的变体写入名称。

| 素材类别 | 规范文件名示例 |
| --- | --- |
| 菜单背景 / 装饰 | `title_menu_background.png`、`title_menu_knife_decoration.png` |
| 道具/矿石图标与贴图 | `ore_hematite_icon.png`、`ore_hematite_small.png` |
| UI 音效 / 交互音效 | `button_confirm_01.wav`、`hammer_strike_01.wav` |
| 循环环境声 / BGM | `forge_ambience_loop.ogg`、`title_menu_bgm.ogg` |
| 着色器源码 | `klein_blueprint_bg.gdshader`、`blueprint_grid.gdshader` |

## 5 常见反例与验收清单

### 常见反例

- 菜单装饰图命名为 `knife_0.png`，脱离目录完全看不出用途，且并无 `knife_1` 序列。
- 把开源字体 `SpaceGrotesk.ttf` 改名为 `ui_font.ttf` 并删掉 `OFL.txt`，日后商用合规审计无法溯源。
- 音频一部分丢在 `assets/music/`、一部分丢在 `assets/sound/`，环境循环声无处安放。

### 验收清单

- [ ] 所有自有素材均位于规范目录并遵循 `snake_case` 与用途命名，无临时后缀。
- [ ] 所有第三方字体与素材均保留上游文件名和同目录许可证文件。
- [ ] 所有资产配套 `.import` / `.uid` 完好，Godot 无丢失依赖警告。
