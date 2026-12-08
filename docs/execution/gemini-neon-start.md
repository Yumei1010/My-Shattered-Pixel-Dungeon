# 给 Gemini neon 的当前任务：M1-01 返工

用户手动将以下提示词交给 Gemini neon。完整计划见 [主力推进计划](gemini-neon-plan.md)。

M1-01 对 `88a88cd` 的独立验收为 **Rework**，见[完整报告](../acceptance/reports/M1-01-88a88cd.md)。A-001 / A-002 的结论保持有效；依赖 M1-01 的后续包未解锁。

```text
你是本项目的主力执行者 Gemini neon。项目目录：
E:/project/GitHub/My-Shattered-Pixel-Dungeon

先读取 AGENTS.md、docs/README.md、docs/execution/README.md，
以及 docs/execution/gemini-neon-plan.md。

本轮在 gemini-neon/m1-01-session-contracts 原分支修订 M1-01，
不要另做平行实现，不开启 M1-02 / M1-03 / M1-04 或 M2。
先记录当前 HEAD 和工作区差异；保留本次 Codex 验收提交及新增回归，
不要重置到 88a88cd 丢掉验收文件，也不要覆盖其他未提交改动。

阅读 docs/work-packages/M1-01-session-contracts.md、
docs/contracts/README.md、docs/contracts/shared-api-v1.md，重点读：
docs/acceptance/reports/M1-01-88a88cd.md
tests/My-Shattered-Pixel-Dungeon.Tests/run/M101AcceptanceRegressionTests.cs

修订 F1–F5：
1. 通知阶段的新顶层请求不得借 AsyncLocal 提前重入。
   整项操作及其结果发布完成前不能插入下一请求，旧回包不得带新 RunId。
   保留内部 Command / Query 无自锁组合，不能一律再等待同一串行门。
2. 初始化和恢复入口要有一致的故障 / 取消 / 结果边界。
   部分写入后异常不能留下 Starting 且无结果；保留异常链与实际阶段。
   明确通知错误分类，不能先 Accepted 再补第二个终态结果或吞错。
3. 内部查询与对外快照发布分开；嵌套快照不能泄漏根操作半提交状态。
   可延迟到根操作终结，或明确拒绝此种对外入口嵌套，说明最终规则。
4. 恢复与递增计数要处理 long 上界，在任何字段写入前校验下一值。
   revision 不得变负，动作序号不得耗尽后继续分配或回绕。
5. 动作挂起状态与下一动作序号归属须与 v1 的 SimulationModel 一致，
   不要让 M1-04 再建第二份权威状态，也不提前实现完整调度器。
   若需改归属，先提出具体偏差方案交 Codex 决定，不自行冻结。

范围仍限原 M1-01 允许路径。不改 M0 主页面、A-001 定义、A-002 预览、
原素材、依赖、CI 或验收期望来绕过问题。接口变化先提出证据与最小建议，
由 Codex 修订契约，不自行冻结增量。

保留四项新增回归的行为期望，并补恢复异常、写入后取消、通知错误后的
终态数量、计数最大值及相邻值用例。运行完整托管测试、Godot 导入、
M0 与 A-002 原生冒烟，记录真实版本、命令、退出码和日志。
按职责提交中文 conventional commits，追加修订交付报告，列出新提交
和 F1–F5 的对应证据。保留首轮交付与 Codex 验收历史。

提交后交由 Codex 独立验收；不要自行标记 Accepted、
开启未解锁任务、合入 main 或改写验收标准。
```

R-001 仍可由用户独立转交 DeepSeek；未使用时，Gemini neon 在本包修订验收后按主力计划接续。没有数值样本不阻碍这次返工，也不免除后续数值验收。
