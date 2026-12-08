# 给 Gemini neon 的当前任务：M1-01 返工 R2

用户手动将以下提示词交给 Gemini neon。完整计划见 [主力推进计划](gemini-neon-plan.md)。

M1-01 对 `f5de233` 的 R1 复检仍为 **Rework**，见[最新复检报告](../acceptance/reports/M1-01-f5de233.md)。F1 / F3 / F5 已关闭；本轮聚焦剩余 R2-01 / R2-02。A-001 / A-002 的结论保持有效；依赖包未解锁。

```text
你是本项目的主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

先读取 AGENTS.md、docs/README.md、docs/execution/README.md，
以及 docs/execution/gemini-neon-plan.md。

本轮在 gemini-neon/m1-01-session-contracts 原分支执行 M1-01 返工 R2，
不要另做平行实现，不开启 M1-02 / M1-03 / M1-04 或 M2。
先记录当前 HEAD 和工作区差异；保留本次 Codex 验收提交及新增回归，
不要重置到 f5de233 丢掉本次复检用例，也不要覆盖其他未提交改动。

阅读 docs/work-packages/M1-01-session-contracts.md、
docs/contracts/README.md、docs/contracts/shared-api-v1.md，重点读：
docs/acceptance/reports/M1-01-f5de233.md
tests/My-Shattered-Pixel-Dungeon.Tests/run/M101R1AcceptanceRegressionTests.cs
tests/My-Shattered-Pixel-Dungeon.Tests/run/M101AcceptanceRegressionTests.cs

修订两项剩余问题：
1. R2-01：原子命令推进 NextRegistrationOrder 后抛错，调用者尚未
   MarkMutated 时仍必须识别部分写入，进入 Faulted，StateChanged=true。
   核对全部现有可变模拟事实（含 Now 等），或使用统一写入跟踪，
   不依赖命令必须先成功返回才知道它是否写过状态。
2. R2-02：revision 耗尽时不得跳过故障转换。进行中版本应预留
   Ended / Faulted 的处理余量；在无法保证安全终止前无写入拒绝。
   发生部分写入后须清理 PendingAction 并封锁正常请求。
   shared-api-v1.md 已明确此约束；可调整自己原先允许激活到 MaxValue
   的测试，但不得放宽 Codex 的无写入拒绝、故障封锁及非负版本期望。

保留已修复的身份 / 通知阶段隔离、嵌套对外入口拒绝、SimulationModel
单一归属与无负数计数。不要重做已关闭项或引入完整调度器。

范围仍限原 M1-01 允许路径。不改 M0 主页面、A-001 定义、A-002 预览、
原素材、依赖、CI 或验收期望来绕过问题。接口变化先提出证据与最小建议，
由 Codex 修订契约，不自行冻结增量。

保留首轮四项和本轮两项 Codex 回归期望，补注册 / 时间等现有模拟写入
后异常与取消、相邻版本值、故障后拒绝、挂起动作清理及单次结果用例。
运行完整托管测试、Godot 导入、
M0 与 A-002 原生冒烟，记录真实版本、命令、退出码和日志。
按职责提交中文 conventional commits，追加修订交付报告，列出新提交
和 R2-01 / R2-02 的对应证据。追加 R2 交付，不覆盖首轮 / R1 记录。

提交后交由 Codex 独立验收；不要自行标记 Accepted、
开启未解锁任务、合入 main 或改写验收标准。
```

R-001 仍可由用户独立转交 DeepSeek；未使用时，Gemini neon 在本包修订验收后按主力计划接续。没有数值样本不阻碍这次返工，也不免除后续数值验收。
