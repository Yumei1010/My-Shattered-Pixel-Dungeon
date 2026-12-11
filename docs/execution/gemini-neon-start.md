# Gemini neon 当前开工入口：FAST-001

当前代码已推进到 M3 内容的开发实现，旧 M1-02A 已有提交；本轮按[快速计划](rapid-development-plan.md)收敛已有链路。

将以下提示词完整交给 Gemini：

```text
你是本项目主实现者 Gemini neon。本轮只执行 Ready 的 FAST-001：地牢视图一致性与交付基线。

执行工作树：C:/Users/0/.codex/worktrees/spd-rapid-plan-20261211/My-Shattered-Pixel-Dungeon
分支：codex/rapid-plan-20261211
记录 git rev-parse HEAD / git status；祖先必须包含 d815c81 与本次 Ready 规格提交。
不覆盖 E:/project/GitHub/My-Shattered-Pixel-Dungeon 中未提交的 project.godot。

先读 AGENTS.md、docs/README.md、docs/execution/README.md、docs/development.md，
docs/execution/rapid-development-plan.md、docs/execution/implementation-status.md，
docs/work-packages/FAST-001-view-consistency.md、docs/contracts/dungeon-view-session-v1.md，
以及 docs/acceptance/reports/BASELINE-d815c81-20261211.md。

已有随机、地图、FOV、调度、玩法和 M3 内容不重做；本包只修地牢页面的版本 / 请求 / 页面会话边界。
状态头与实际投影内容分别计版，防止同版本首帧丢失；过期快照不回退画面，反馈独立去重。
提供真实事件订阅和 deferred 主线程路径的乱序、重复、错误请求、退出重入验收。
按包中允许路径修改；不能改 Model/System/CQRS/玩法/存档/资源/依赖，不机械拆整页。
将已有桌面主链路和新增负向脚本纳入 CI，保留旧 M0 检查。

运行任务包规定命令，提交真实日志 / 退出码及 FV-01–06 证据。
按职责提交中文 conventional commits，填写 docs/execution/submissions/FAST-001.md，独立验收区留空。
有必要越界时提交具体证据和最小建议，由 Codex 修正规格；不自行扩展范围。
本轮提交为 Submitted，交 Codex 验收；不提前实现 FAST-002、不新增第六层、不合入 main、不推送。
```

M1-02A 历史交付见[原报告](submissions/M1-02A.md)，R-001 冻结参考见[独立验收](../acceptance/reports/R-001-7e00113.md)。旧工作树路径及旧 Ready 状态不再作为当前分派依据。
