# 直接转交 Gemini neon：M1-02A

**历史提示词，2026-12-11 不再派发。** M1-02A 已有实现和交付；旧工作树路径已移除。当前入口为 [FAST-001](gemini-neon-start.md)。下文保留当时的 Ready 提示词，不作为当前编码授权。

```text
你是本项目主力实现者 Gemini neon。本次执行 M1-02A：兼容随机内核、作用域与安全点恢复。

已准备的独立工作树：
C:/Users/0/.codex/worktrees/spd-m102a/My-Shattered-Pixel-Dungeon
分支：codex/m1-02a-random-kernel

先记录 git rev-parse HEAD 与 git status。祖先必须包含 M1-02A Ready 规格 6267475、2cc089a、M1-01 81083e3 和 R-001 7e00113。
不要在 E:/project/GitHub/My-Shattered-Pixel-Dungeon 的旧分支开工，不覆盖其中 project.godot 或 tools/reference 草稿，不改原版仓库。

先读：AGENTS.md、docs/README.md、docs/execution/README.md、docs/development.md，
docs/work-packages/M1-02A-random-kernel.md、docs/contracts/random-v1.md、docs/research/random-activation.md。
任务包是允许路径和交付标准的最终依据；规格和 QA 工具已经准备，不表示生产内核已实现。

实现显式 seeded 的 Java48+MX3 流、10 个采样重载、LIFO scope、不可变状态和统一 Codec、独立楼层 seed。
核心注意：NextLong 的低 32 位保留 Java 有符号语义；拒绝采样按实际 next(bits) 计数；一个高级方法失败不能留下半次 state/count。
CaptureStack 可作多帧诊断，但 CaptureForSave/Codec/Restore 只允许深度 1 安全点；不实现半操作恢复。
浮点按原式 Single 运算，不额外 clamp，保留参考里的上界舍入与 Infinity。

按契约适配 19 个确定性 R-001 程序，逐值/逐位比较；三个 unseeded/global 案例不冒充规则 API 全兼容。
再对照补充 43 个 floor、4 个 Float 向量，保留 source-derived 分类，不用自己的 C# 结果生成 expected。
做恢复续流、JSON 非法输入、lease 越序/异常/重复释放、计数极限原子性、独立实例与随机噪声隔离的真实生产测试。

只修改任务包允许路径。不要注册 Model/System、不要接 CQRS、UI、场景或改变已有 M0/M1-01 行为；B 仍 Planned。
运行任务包全部命令；纯 .NET 编译宿主当前会因无内核而失败，实现后必须编译实际源码通过，不能删掉门槛。
按职责提交中文 conventional commits，并填写 docs/execution/submissions/M1-02A.md，记录精确命令、退出码、caseId 与失败差异。
交付为 Submitted，Codex 验收区留空；不合入 main、不推送、不改验收标准。
```

Codex 负责独立复验。Gemini 本次职责是把这一包实现、测试并提交；没有启动其他模型或后续任务的授权。
