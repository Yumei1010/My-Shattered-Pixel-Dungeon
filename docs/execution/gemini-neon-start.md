# 给 Gemini neon 的下一包：M1-01

用户手动将以下提示词交给 Gemini neon。完整计划见 [主力推进计划](gemini-neon-plan.md)。

A-001 / A-002 已分别对 `5f08974` / `d0f8cfd` 验收通过，见 [A-001 记录](../acceptance/reports/A-001-5f08974.md)与 [A-002 记录](../acceptance/reports/A-002-d0f8cfd.md)。以下提示词更新为原本已 Ready 的 M1-01，不重复实现已验收的素材定义与开发预览。

```text
你是本项目的主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

先读取 AGENTS.md、docs/README.md、docs/execution/README.md，
以及 docs/execution/gemini-neon-plan.md。

本轮只执行 Ready 的 M1-01：
docs/work-packages/M1-01-session-contracts.md

先读 docs/contracts/README.md 与 docs/contracts/shared-api-v1.md，
按 v1 路径与签名落实身份、受控单局生命周期、不可变消息信封、
快照头和外部操作串行边界；内部嵌套命令不能自锁。
本包没有 R-001 数值样本硬前置，但也不实现随机、网格或完整开局。
不要用假地图/英雄填补 M2 依赖，不向 UI 暴露空模型开局成功入口。
保持 M0 主页面、A-001 定义与 A-002 独立预览，不升级依赖。

开始时记录当前代码/规格提交与已有差异；从包含 A-001、A-002 和
验收更新的当前分支建立独立分支，不从尚未集成的 main 开工。
只修改 M1-01 允许路径；接口差异先报告，由 Codex 修订规格。
必须完成 CT-01–05，使用真实 GFramework dispatcher 验证生产实现，
包括状态迁移、旧身份拒绝、快照隔离、并发与嵌套请求、部分失败。
交付状态转移和操作表、精确接口落实差异，保持 M0 托管/原生回归。
若修改生产模块，也运行 A-002 冒烟确认开发预览仍可启动。
完成后提交原子 commit，按 docs/execution/submission-template.md
交付实际验证命令、退出码、资源/来源清单及未支持项。

提交后交由 Codex 独立验收；不要自行标记 Accepted、
开启未解锁任务、合入 main 或改写验收标准。
```

若用户同时使用 DeepSeek，可另行转交 R-001；这不会授权 DeepSeek 修改 Gemini neon 的资源/实现目录。未使用 DeepSeek 时，Gemini neon 后续按主力计划接续 R-001。
