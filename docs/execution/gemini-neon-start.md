# Gemini neon 当前开工入口：M1-02A

**可直接转交：[M1-02A 开工提示词](gemini-m1-02a.md)。** 公共 API、安全点保存、floor seed 参考与纯 .NET 编译门槛已发布；任务状态 Ready，生产实现尚未开始。

执行工作树：`C:/Users/0/.codex/worktrees/spd-m102a/My-Shattered-Pixel-Dungeon`，分支 `codex/m1-02a-random-kernel`。该基线已包含 R-001 验收成果；不需要覆盖旧主工作区才能开工。Gemini 只执行 A，Model/CQRS 接入 B 仍 Planned。

## R-001 交接记录

R-001 已由本轮用户授权的 CommandCode / DeepSeek 4.1 Flash 完成，Codex 对 `7e00113` [复检通过](../acceptance/reports/R-001-7e00113.md)。无需再次执行下方历史提示词。

- 分支：`codex/r001-reference-deepseek`；工作树：`C:/Users/0/.codex/worktrees/spd-r001-deepseek/My-Shattered-Pixel-Dungeon`。
- 冻结提交：`7e001139d9b7461d01492faa856c835f1c9603e9`；后续验收/队列提交不改变参考数据。
- 成果：[协议 v1](../contracts/reference-fixtures.md)、[只读验收器](../../tools/acceptance/upstream_reference/README.md)、三组 58 个案例。

主工作区仍在 `gemini-neon/r-001-reference-fixtures`，`project.godot` 的未提交修改和 `tools/reference/` 四个旧草稿已保留。尚未合并或推送 main；主线协调集成时必须先保留和核对这些内容。

R-001 的数据与代码已经成为上述 A 工作树的祖先。当前新增编码授权只来自 Ready 的 M1-02A 任务包，不自动启动任何模型。

## 历史 R-001 提示词（已完成，不再派发）

```text
你是本项目主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

本轮只执行 Ready 的 R-001：
docs/work-packages/R-001-reference-fixtures.md

先读 AGENTS.md、docs/README.md、docs/execution/README.md、
docs/execution/gemini-neon-plan.md、R-001 引用的研究和验收规格，
以及 docs/acceptance/reports/M1-01-81083e3.md。

从包含 M1-01 与最新验收更新的当前分支建立独立实现分支，记录 HEAD、
规格提交、已有差异与实际 JDK / 工具版本；不要从尚未集成的 main 开工。
不要重置已有历史或覆盖未提交改动。

原版只读仓库：E:/project/GitHub/shattered-pixel-dungeon
固定提交：0fbf411d7e785c4cd99e2459d5361e2c534d65f6
先核对 source-inventory.json 的 blob，不修改源仓库、算法或其访问级别。

按任务包建立最小 JVM 参考宿主，实际运行固定原版的 Random、PathFinder、
ShadowCaster 和必要 BArray。可将原文件原样复制到隔离构建目录；诊断占位
只适配 reportException 等外围依赖，逐项记录，不替代算法或规则分支。
环境缺口如实报告，不伪造 JVM 输出，不用 C# 待验实现生成 expected。

只修改 tools/reference/、tests/fixtures/upstream/4.0.3/、
docs/research/fixture-manifest.md 与自己的交付报告，不修改 scripts、
场景、现有测试、依赖、CI、原素材或本机原版。

按 RNG / PATH / FOV 分组交付，先 RNG，再接续 PATH 与 FOV。
保存完整输入、原始输出、结构化 expected 和源码/输出 provenance；
64 位整数与 Float 位模式使用任务规定的无损格式，区分 null 与空路径。
提供独立 generate / verify 动作；篡改验证不能静默重生成 expected。
验证固定样本重复生成的稳定 hash 与 REF-01–04，列出覆盖和未覆盖 case。

按独立职责提交中文 conventional commits，按交付模板记录实际命令、
版本、退出码、来源和哈希。每组需 Codex 对具体提交验收才能供下游使用；
不能用某组通过声明整个 R-001 已验收，不提前实现 M1-02 / M1-03 / M1-05。
不要自行 Accepted、合入 main、推送或改变验收期望。
```

若用户另行分派 DeepSeek，可由其领取整个 R-001 或经协调的独立参考组；避免同时写公共生成工具与同一份未提交 fixture。Codex 不自动调用执行模型。
