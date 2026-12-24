# 本地化文案资源

本目录保存 Shattered Pixel Dungeon 的英语原文、简体中文和繁体中文文案，供 GFramework 3.8.0 的 `LocalizationManager` 读取。

## 存储约定

沿用 Bladesmith-2048 的 `resource/localization/<语言码>/<模块>.json`，每个文件为 UTF-8、无 BOM 的扁平 `string → string` 对象。

| 目录 | 语言 | 原版文件后缀 | Godot locale 对应 |
| --- | --- | --- | --- |
| `eng/` | 英语原文 | `.properties` | `en` |
| `zhs/` | 简体中文 | `_zh.properties` | `zh_CN` |
| `zht/` | 繁体中文 | `_zh-hant.properties` | `zh_TW` |

`eng` / `zhs` 沿用参考项目，`zht` 是本项目新增的目录约定。

每种语言包含 9 个模块：`actors`、`items`、`journal`、`levels`、`misc`、`plants`、`scenes`、`ui`、`windows`。文件名作为模块名，key 保留原版完整路径和内部类的 `$`，便于逐条对照原版。

例如 `zhs/scenes.json`：

```json
{
  "scenes.titlescene.enter": "进入地牢"
}
```

调用 `Initialize()` 加载默认语言 `eng` 后，用 `SetLocale("zhs")` 切换至简体中文，通过 `CurrentLocale` 确认当前语言。重复选择当前语言时，`SetLocale` 返回 `false`。按表读取原始文案时使用 `GetText("scenes", "scenes.titlescene.enter")`。

## 内容保真与再生成

来源固定为 Shattered Pixel Dungeon **4.0.3 / `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`**。转换工具读取本仓库 `assets/shattered/messages/` 的原始 properties 文件，生成 27 份 JSON。

- 按 properties 规则解码换行、制表、反斜杠与 Unicode 转义，再以 JSON 编码保存。
- 保留 `%s`、`%1$s`、`%d` 等 Java 格式占位符及 `_强调_` 等文本标记，供后续格式化与渲染适配使用。
- 保留各语言的键集合，清单记录相对英文的缺失键与额外键。当前三种语言各 4,996 个键，键集合一致。
- 输入文件的 SHA256 / Git blob 对照原始素材清单；输出路径、哈希、键数与覆盖差异记录在[本地化清单](../catalog/shattered_localization.json)。

JSON 由转换工具统一生成。直接编辑 JSON 会在再生成时被覆盖；文案修订应先确定来源与转换规则，再更新派生资源。

从仓库根执行（Python 3.10+，仅标准库）：

```powershell
python tools/localization/convert_messages.py
python tools/localization/convert_messages.py --check
dotnet test tests/managed/My-Shattered-Pixel-Dungeon.Tests.csproj --filter FullyQualifiedName~LocalizationDataTests
```

`--check` 以只读方式核对源文件和全部生成结果，遇到哈希不符、内容差异、缺文件或额外 JSON 时以英文消息报错并返回失败。清单存放在 `resource/catalog/`，与语言表分开。

2026-12-11 验证结果：

- 27 份 JSON 与再生成结果一致。
- 使用 JDK 21 的 `java.util.Properties.load(UTF-8 Reader)` 独立解码，14,988 对键值与 JSON 逐条一致。
- GFramework 实际加载三语言全部文案通过，托管回归共 98 项通过。
- 原始素材对照固定 Git 提交校验通过。

CI 执行派生资源一致性检查和框架读取测试。

## 后续接入

当前已完成资源转换与框架读取验证，产品的语言设置、业务和 UI 接线待实现。接入时需要处理以下事项：

- 导出包含 JSON，并为框架的 `System.IO` 读取提供真实文件路径。Bladesmith 的 `LocalizationPathResolver` 在导出态将 PCK 内文案复制到 `user://`，可作为适配参考。
- 将语言设置关联到目录语言码与 Godot locale。
- 适配 Java 格式参数、文本标记，以及原版按类型推导 key 和查找父类 key 的规则。
- 配置 `eng` 为缺译回退语言。

来源、版权和译者信息见 [NOTICE](NOTICE.md) 与[项目来源记录](../../docs/provenance.md)。
