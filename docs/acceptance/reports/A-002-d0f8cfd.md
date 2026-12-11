# A-002 独立验收：Accepted

## 基线与范围

| 项目 | 本次记录 |
| --- | --- |
| 日期 / 验收者 | 2026-12-08 / Codex |
| 执行者 | Gemini neon；[交付报告](../../execution/submissions/A-002.md) |
| 规格与代码基线 | `7d71202ba59de6653abafcd3487a3c5f60de8e36` |
| 验收提交 | `d0f8cfda16186915b39aff7b5be754351b837256` |
| 交付集合 | `1769cbd`、`1e2faec`、`b23de28`、`d0f8cfd` |
| 前置 | [A-001 · 5f08974 已验收](A-001-5f08974.md)，其资源及校验工具本次没有修改 |
| 固定原版 | `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，v4.0.3 / code 932 |
| 独立验收环境 | Windows；PowerShell 7.6.9；Godot `4.7.2.stable.mono.official.ed1daf0bf`；.NET SDK 10.0.400 |

对照基线新增 / 修改 17 个文件，限于独立预览场景、对应 C# 控制器及 UID、两个 Godot 验证脚本及 UID、开发说明和交付报告。主场景、ProjectPage、autoload、Module、业务代码、依赖、CI、原始素材库和 A-001 资源定义未变。验收开始时工作区干净。

## 必须项结果

| 用例 | 结果 | 独立核对 |
| --- | --- | --- |
| ASSET-05 真实控制与资源消费 | PASS | 直接读取 A-001 目录和原生 SpriteFrames。独立鼠标输入覆盖全部 20 个动画、104 个帧槽的单步遍历、60 次动画到角色切换、暂停和非循环结束后重播。10 张整图均可选择，8 条音频的选择 / 播放 / 停止使用单一播放器；默认不自动播放，换条目立即停上一条。 |
| ASSET-06 像素比例和基线 | PASS | 三个角色 / tier 在 1×/2×/4× 下的实际画布变换正确，图集 30 组实际尺寸均为原图尺寸乘整数倍率。Nearest 过滤；Warrior `(-6,-21)`、Rat `(-8,-21)` 对齐 16px 格底中心和 6px 抬升线。实际复拍并查看三个角色 / tier 及下水道整图截图，完整图集明确为 registered。 |
| ASSET-07 退出与重开 | PASS | 交付冒烟覆盖动画与音乐同时播放时销毁。独立补验 5 轮音乐播放中销毁并重新实例化：无残留播放器、退树后节点访问或重复步进。M0 原生回归通过。 |
| UI-01 本场景生命周期 | PASS | 首次进入、释放、重新实例化、默认状态及信号数量通过实际场景检查。本包无业务异步请求或事件回包。 |
| UI-04 本包适用部分 | PASS | 复用已验收的 12×15 / 16×15 裁切与时序；锚点、逐帧槽位、动画结束及重播符合预览要求。业务 ActionId / 唯一结算完成协议仍待 M2，不在本次通过范围。 |
| 来源与前置回归 | PASS | 589 个原素材 / 平台文件、许可证及来源覆盖校验通过；21 项目录校验与 A-001 原生加载校验通过。 |

独立检查加载生产场景，经 `Viewport.push_input` 注入鼠标按钮事件，验证实际按钮命中与处理结果；卷动列表中的整图条目和音频下拉选项通过其真实节点信号驱动。没有用另写的预览实现替代生产控制器。

## 实际命令与证据

项目根下本机证据目录为 `artifacts/codex-a002-d0f8cfd-c7cde0e8/`（下称 `$review`）。临时检查脚本、JSON、日志和 PNG 按项目约定忽略，不随本验收文档提交。

`$godot` 为 `C:/Program Files/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`，`$dotnet` 为 `C:/Program Files/dotnet/dotnet.exe`。

| 命令 | 退出码 | 结果 / 本机证据 |
| --- | ---: | --- |
| `git diff --check 7d71202..d0f8cfd` | 0 | 无空白错误；另核对文件范围及冻结资源无差异 |
| `pwsh -NoProfile -File tools/assets/verify_shattered_assets.ps1 -SourceRoot E:/project/GitHub/shattered-pixel-dungeon` | 0 | 589 文件 / 80,135,724 字节；含来源覆盖 PASS |
| `pwsh -NoProfile -File tools/assets/verify_shattered_slice.ps1` | 0 | 21 项，18 registered + 3 mapped，PASS |
| `& $dotnet test My-Shattered-Pixel-Dungeon.sln --configuration Debug --verbosity minimal` | 0 | 构建成功，4/4 测试通过；`$review/managed-tests.log` |
| `& $godot --headless --path . --script res://tests/godot/asset_preview_smoke.gd` | 0 | ASSET PREVIEW SMOKE PASS；`$review/delivered-smoke.log` |
| `& $godot --headless --path . --quit-after 3000 --script res://artifacts/codex-a002-d0f8cfd-c7cde0e8/independent_interactions.gd` | 0 | 20 动画 / 60 次切换 / 10 图集 / 8 音频 / 5 轮重开，failures=[]；`$review/independent-interactions.log`、`independent-interactions.json` |
| `& $godot --path . --resolution 960x600 --script res://tests/godot/asset_preview_capture.gd -- --output-dir artifacts/codex-a002-d0f8cfd-c7cde0e8/captures` | 0 | CAPTURE PASS；`$review/capture.log`，`captures/warrior_tier_0.png`、`warrior_tier_1.png`、`rat.png`、`atlas_sewers_registered.png`，均为实际渲染的 960×600 PNG |
| `& $godot --path . --quit-after 600 --script res://artifacts/codex-a002-d0f8cfd-c7cde0e8/inspect_render.gd` | 0 | 默认 1152×720 窗口 / 960×600 逻辑视口下，1×/2×/4× 画布变换正确；`$review/render-inspection.log`、`render-inspection.json`、`default-window-scale-*.png` |
| `& $godot --headless --path . --script res://tools/assets/verify_shattered_slice.gd` | 0 | SLICE PASS；`$review/a001-regression.log` |
| `& $godot --headless --path . --script res://tests/godot/smoke_test.gd` | 0 | SMOKE PASS；`$review/m0-regression.log` |

以上完成的原生检查日志无 `ERROR:` / `SCRIPT ERROR:`。M0 容器退出时已有的 `Cannot clear frozen container` 警告与本任务无关。

## 结论与边界

**Accepted：A-002 必须项通过，未发现需要返工的问题。** 验收针对提交 `d0f8cfd`；修改场景、资源或生命周期后需重验对应部分。

- 此结论覆盖独立开发验收台，原始目录的 registered / mapped 状态保持不变，业务接入仍为 0。
- 音频按任务要求核对资源加载与播放控制，headless 使用 Dummy 驱动；不据此验收游戏触发、循环或混音策略。
- 进退树检查使用销毁后重新实例化，与交付使用方式一致；未把缓存同一节点后重新挂树声明为已验证能力。
- 未执行全新克隆导入、远端 CI、移动端或手柄验证，不声称玩法已进入 M1。
- 下一包推荐原本已 Ready 的 M1-01；R-001 仍 Ready，A-003 的视觉映射研究及其他数值依赖门槛保持有效。
- 本次仅记录验收与队列状态，不合并或推送 main。
