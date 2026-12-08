# 给 Gemini neon 的下一包：A-002

用户手动将以下提示词交给 Gemini neon。完整计划见 [主力推进计划](gemini-neon-plan.md)。

A-001 已对提交 `5f08974` [独立验收通过](../acceptance/reports/A-001-5f08974.md)，以下提示词已更新为 A-002；不重新执行 A-001。

```text
你是本项目的主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

先读取 AGENTS.md、docs/README.md、docs/execution/README.md，
以及 docs/execution/gemini-neon-plan.md。

本轮只执行 Ready 的 A-002：
docs/work-packages/A-002-asset-preview.md

A-001 在 5f089745eb126419d41c28957a9219fb6771f4e3 已验收通过，
先读 docs/acceptance/reports/A-001-5f08974.md、
docs/assets/upstream-slice-usage.md 和 docs/research/asset-slice.md。
消费已有 resource/catalog/upstream_slice.json 和三份 SpriteFrames，
制作独立“素材验收台”：角色/动画选择、整数缩放、暂停/单帧、
格子与锚点、完整图集和音频播放/停止，退出清理。
保持原素材与 A-001 定义不变，不实现玩法或改主场景。

开始时记录当前代码/规格提交与已有差异；从包含 A-001 与本次
验收/Ready 更新的当前分支建立独立分支，不从尚未集成的 main 开工。
只修改 A-002 允许路径；发现 A-001 问题先报告，不另建重复帧定义。
用 headless 测试驱动真实按钮验证切换和进退树，并提供三个角色/tier
的实际截图、独立场景运行命令及音频控制结果。保持 M0 冒烟通过。
完成后提交原子 commit，按 docs/execution/submission-template.md
交付实际验证命令、退出码、资源/来源清单及未支持项。

提交后交由 Codex 独立验收；不要自行标记 Accepted、
开启未解锁任务、合入 main 或改写验收标准。
```

若用户同时使用 DeepSeek，可另行转交 R-001；这不会授权 DeepSeek 修改 Gemini neon 的资源/实现目录。未使用 DeepSeek 时，Gemini neon 后续按主力计划接续 R-001。
