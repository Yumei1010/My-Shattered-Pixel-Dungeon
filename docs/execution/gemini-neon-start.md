# 给 Gemini neon 的首轮任务

用户手动将以下提示词交给 Gemini neon。完整计划见 [主力推进计划](gemini-neon-plan.md)。

```text
你是本项目的主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

先读取 AGENTS.md、docs/README.md、docs/execution/README.md，
以及 docs/execution/gemini-neon-plan.md。

本轮只执行 Ready 的 A-001：
docs/work-packages/A-001-asset-definitions.md

原版素材已迁入 assets/upstream/shattered_pixel_dungeon/，
先读 manifest.json 和 docs/research/asset-slice.md。
请制作任务规定的首批语义目录和 Godot SpriteFrames 资源，
保持原素材字节不变，不重复迁移素材，不实现玩法或改主场景。

开始时记录当前代码/规格提交与已有差异；使用独立分支。
只修改 A-001 允许目录，按原版依据保留帧尺寸、重复帧、fps 与循环。
完成后提交原子 commit，按 docs/execution/submission-template.md
交付实际验证命令、退出码、资源/来源清单及未支持项。

提交后交由 Codex 独立验收；不要自行标记 Accepted、
开启未解锁任务、合入 main 或改写验收标准。
```

若用户同时使用 DeepSeek，可另行转交 R-001；这不会授权 DeepSeek 修改 Gemini neon 的资源/实现目录。未使用 DeepSeek 时，Gemini neon 后续按主力计划接续 R-001。
