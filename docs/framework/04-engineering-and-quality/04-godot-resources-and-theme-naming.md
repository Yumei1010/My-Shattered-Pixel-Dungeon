# 04 Godot `.tres`/`.res` 资源角色后缀与 Theme 内部命名

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：`resource/` 下所有 Godot 文本/二进制资源（`.tres`、`.res`）及 `Theme` 内部变体与属性键。

## 1 目的

解决 Godot 项目中大量 `.tres`/`.res` 共享扩展名导致的全局搜索撞名与资源类型歧义问题，并划清外部文件名与 Theme 内部键两套独立命名规则。

## 2 硬性不变量

1. **`resource/` 顶层按资源类别拆分**：表现与引擎配置资源严格分入 `theme/`、`material/`、`font/`、`animation/`、`bus/`（不混堆于模糊的 `style/` 目录）；业务数据维持 `config/`、`localization/`、`schemas/`。
2. **`.tres` / `.res` 必须同时具备「主体前缀 + 完整角色后缀」**：即便放在组件或皮肤子目录下，**也不省略主体前缀与完整角色后缀**（禁止出现裸 `normal.tres`、`hover.tres`），确保在 Godot `Ctrl+Shift+O` 快速搜索时零重名、一眼识别类型。
3. **单次场景私有资源可内嵌**：仅在单个场景使用一次的资源可保留为 `SubResource`（由 Godot 管理 ID）；一旦抽离为独立外部文件，即必须遵守本规范。

## 3 `resource/` 标准目录与完整角色后缀表

```text
resource/
    theme/
        project_theme.tres
        common/
            button_rounded_normal_style_box.tres
            button_rounded_hover_style_box.tres
            button_rounded_pressed_style_box.tres
        <page_or_component>/<variant>/
            <subject>_<variant>_<state>_style_box.tres
            <page>_theme.tres
    material/
        <scope>/<effect>_material.tres
    font/
        <family>_<weight_or_role>_font_variation.tres
    animation/
        <component>/<action>/<subject>_<action>_animation.res
    bus/
        project_bus_layout.tres
    config/
    localization/
    schemas/
```

基本文件名形式：`主体或作用域_用途或变体_状态_资源角色.tres`（`.res` 沿用同一规则，仅扩展名不同）：

| Godot 资源类型 | 强制完整角色后缀 | 规范文件名示例 |
| --- | --- | --- |
| `Theme` | `_theme` | `project_theme.tres`、`title_menu_theme.tres` |
| `StyleBox*` | `_style_box` | `button_rounded_normal_style_box.tres`、`tile_dev_normal_style_box.tres` |
| `ShaderMaterial` / `Material` | `_material` | `blueprint_grid_material.tres` |
| `FontVariation` | `_font_variation` | `space_grotesk_bold_font_variation.tres` |
| `Gradient` / `GradientTexture*` | `_gradient` | `forge_heat_gradient.tres` |
| `Curve` | `_curve` | `tile_merge_scale_curve.tres` |
| `Animation` | `_animation` | `tile_hover_h_animation.res` |
| `AudioBusLayout` | `_bus_layout` | `project_bus_layout.tres` |

## 4 Theme 内部命名规则（与文件名规则独立）

| 对象 | 规范规则 | 示例 |
| --- | --- | --- |
| Theme 文件名 | `snake_case` + `_theme` | `title_menu_theme.tres` |
| Godot 内置控件类型 | 保持引擎原名 | `Button`、`Label`、`PanelContainer` |
| 自定义 `Theme Type Variation` | **`PascalCase`**，描述用途或风格 | `TitleMenuButton`、`DangerButton`、`BlueprintCard` |
| 内置样式项与属性键 | 保持引擎原名 | `normal`、`hover`、`pressed`、`font_size` |
| 自定义主题项键 | **`snake_case`** | `accent_color`、`panel_padding` |
| 外部资源可选 `resource_name` | 若填写，与文件名主体一致 | `button_rounded_normal_style_box` |

## 5 常见反例与验收清单

### 常见反例

- 在 `tile/dev/` 和 `grid_cell/dev/` 下各放一个 `normal.tres`、`hover.tres`，搜索 `normal.tres` 撞出一排重名且看不出属于哪个组件。
- 把 `FontVariation`、`Theme` 与 `StyleBoxFlat` 全部混在 `resource/style/` 中，且文件名不带 `_font_variation` / `_style_box` 后缀。
- 在文件管理器里直接改名 `.tres` 却未同步场景 `ext_resource` 路径与 `.uid`。

### 验收清单

- [ ] `resource/{theme,material,font,animation,bus}` 下全部 `.tres`/`.res` 文件均包含主体前缀与完整角色后缀（可由仓库一致性测试自动扫描）。
- [ ] 所有改名/迁移后执行 `Godot --headless --import` 与全量测试零失效 UID、零加载报错。
