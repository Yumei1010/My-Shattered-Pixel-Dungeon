# UI-002：标题页视觉对齐（2026-12-11）

用户在 UI-001 后继续授权 Codex 将标题页调整至原版外观；本次实现以当前代码 `20e4c7e` 为基线，分支 `codex/title-visual-parity`。不扩展到其他游戏页面、玩法或默认模型协作权限。

## 设计与实现

- `TitlePage.Layout.cs` 承担实际有内聚性的视口、布局、字体和动画构建；原文件保留输入 / 淡隐 / 请求与回调。拆分依据是职责，不是文件数。
- 用原版逻辑尺寸计算标题和 1+3+3 菜单，首行全宽进入、绿色火焰、无框角落控件和精简版本号；尺寸 / 截图差异依据见 [专题](../../research/title-page-visuals.md)。
- 标题页借用窗口视口，退出后恢复原缩放；背景填满实际窗口，前景保持整数像素。原始资源、project.godot、模型、业务 System 和存档格式不变。
- 背景实现七层铺放与回收，使用合法帧、权重和近期排除，保留层级 / 密度 / 亮度 / 速度；仅使用实例内音画随机，释放派生 Atlas 资源。
- Droid Sans Fallback 复制为 Godot 可导入运行字体，保留原始字节、内嵌版权和 Apache-2.0 说明；原 platform 归档仍保持 .gdignore。

## 实际验证

执行目录 `C:/Users/0/.codex/worktrees/spd-title-parity/My-Shattered-Pixel-Dungeon`，.NET 10 / Godot 4.7.2 .NET。

| 检查 | 实际结果 |
| --- | --- |
| `dotnet build My-Shattered-Pixel-Dungeon.sln --verbosity minimal` | 退出 0，0 警告 / 错误 |
| `dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal` | 退出 0，95 通过、0 失败、0 跳过 |
| Godot 资源导入 | 成功完成；运行字体、火焰与背景均实际加载 |
| `title_background_preview_smoke.gd` 无头模式 | 退出 0，PASS，无引擎错误 |
| 同脚本，真实图形 1920×1017 与 capture | 退出 0，PASS，无引擎错误；显示 / 隐藏 / 恢复截图已查看 |
| 图形窗口内切换 960×600、1152×720、1920×1017 | 标题菜单 / 三角居中、背景铺满、过渡退出重入、视口归还通过 |
| `desktop_ui_smoke.gd` | 退出 0，PASS，无引擎错误；包含新局、真实地牢、挂起 / 继续和结束 |
| `smoke_test.gd` | 退出 0，PASS，无引擎错误 |
| 字体 SHA-256 | 运行副本与原始归档一致 |

专项测试通过实际输入验证点击隔离、下一次正常设置点击、原进入 / 退出按钮区域恢复、滚轮 / 右键、过渡反向等。图形测试用真实窗口坐标注入输入并暂时移动鼠标到目标，结束恢复原鼠标位置；无头测试使用虚拟视口坐标。尺寸检查按真实视口，不将旧的 960×600 常量当作所有窗口上限。

报告和三张 PNG 位于 `artifacts/title-parity/`，托管 TRX 在其 `managed/`。专题记录具体随机相位、新闻角标等未承诺差异；本报告不宣称整个游戏 UI 或后续业务内容已完成。
