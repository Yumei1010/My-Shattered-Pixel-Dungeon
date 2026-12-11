# M1-02A：兼容随机内核、作用域与安全点恢复

**状态（2026-12-11）：已有实现及交付报告，待 Codex 独立验收。** 下文保留原 A 规格，当前不重派从零实现；调度以[任务队列](README.md)为准。

父包 M1-02 拆成 A 纯内核与 B 单局 Model/CQRS 接入。先独立证明数值、消费和恢复，再接业务生命周期；A 通过不等于父包 Accepted。

## 基线与必读

- 从本 Ready 规格提交开工，祖先包含 `2cc089a`、M1-01 `81083e3` 和 R-001 冻结 `7e00113`。记录实际 HEAD，不使用主目录仍在 `4efb538` 的旧分支。
- 已准备执行工作树：`C:/Users/0/.codex/worktrees/spd-m102a/My-Shattered-Pixel-Dungeon`，分支 `codex/m1-02a-random-kernel`。用户转交本文件后在此实现；不覆盖旧工作区 `project.godot` / 参考草稿。
- 读 AGENTS、docs/README、execution/README、development；[随机契约 v1](../contracts/random-v1.md)、[补充参考依据](../research/random-activation.md)、[R-001 报告](../acceptance/reports/R-001-7e00113.md)、矩阵 RNG/REF 项。

## 实现范围

仅允许：

- `scripts/world/random/`：契约中公开类型及必要内部实现；自动生成的本目录 .uid 如有则一并提交。
- `tests/My-Shattered-Pixel-Dungeon.Tests/random/`：真实生产内核与 fixture 适配测试。
- `tests/My-Shattered-Pixel-Dungeon.Tests/My-Shattered-Pixel-Dungeon.Tests.csproj`：仅加入参考 JSON 的复制/嵌入，不改版本或现有测试。
- `docs/execution/submissions/M1-02A.md`；移植来源登记 `docs/provenance.md` 的本包增量。

不得修改已冻结 fixture、Codex 验收工具、旧测试或本规格，不改 scripts/model、cqrs、system、module、global、场景、UI、依赖、CI、主 csproj 或 solution。无需接线，也不把空 Model/Command/Query 加入工程。原版和 Bladesmith 只读。

## 必须交付

1. 实现契约中的兼容流、显式 Context、LIFO lease、不可变状态、统一 Codec 与 FloorSeedRules；只做明确支持的 10 个采样重载。
2. 精确对照 19 个确定性 R-001 RNG 程序，不改 expected；位比较 Float，保留 Long 符号和拒绝采样消费。三个原版 unseeded/global 案例不冒充已直译支持。
3. 导出/恢复与 JSON 往返后，连续混合采样、数值和推进计数完全重合；恢复 state 不再次 scramble。
4. 保存只在深度 1；活动 scope 诊断快照不等于可恢复业务续体。LIFO 错误、失败后重试、重复 Dispose、异常退出和不同 Context 互不污染。
5. 单次高级方法计数溢出/非法范围失败前后状态一致。临近 UInt64.Max 的两次采样或拒绝重试不能留下半次推进。
6. ForFloor 对照全部 43 个补充向量，并测试多次/换序查询不改正在使用的 Context；最大有效 offset 有界完成，非法 depth/branch/溢出在消费前拒绝。
7. 四个补充 Float 边界按原始位/接续 Long 对照，保留舍入命中上界、有限参数产生 Infinity 和零跨度仍消费等事实。
8. 调用测试过程中的非规则随机噪声前后，规则 CaptureStack 与基线一致；这里只关闭 A 的隔离项，不声称音画接入完成。

不得以只断言范围/计数代替序列，不用测试实现生成 expected，不依赖反射读取私有状态或 System.Random 兼容算法。仅记录使用过的 API/边界，未支持函数不建占位入口。

## 验收清单

| 编号 | 必须证据 |
| --- | --- |
| A-RNG-01 | 19 个原版确定程序全步骤一致；min/max seed、混合 Int/Long/Float、bound 0/负/大数、NormalIntRange |
| A-RNG-02 | 大 bound 的实际推进为原始 next(bits) 次数；构造/Push/Pop/非正 bound 不推进，Long=2、Float=1、Normal=2 |
| A-RNG-03 | 单层/两层 scope 与无子源基线相同；异常路径、越序 Dispose 不变后可重试、旧已关闭 lease 不影响 restore 后新帧 |
| A-RNG-04 | Capture/JSON/Restore 后至少 1000 步混合序列和值/计数一致；修改另一个快照或输入数组不影响原 Context |
| A-RNG-05 | 非法算法/schema/hex/空帧/未知或重复 JSON 字段都拒绝；当前或目标活动 scope 不被默默丢弃 |
| A-RNG-06 | UInt64.Max、Max-1 等边界：复合采样和拒绝重试失败不改 state/count；Int(0) 仍成功且不消费 |
| A-RNG-07 | 43 个 floor 向量、4 个 Float 边界；源版本/类别未篡改，父流不变，大 branch 不线性循环 |
| A-RNG-08 | 两实例交替/并行独立、非规则噪声隔离；不承诺同实例并发安全 |
| A-RNG-09 | 纯 .NET 编译宿主使用真实生产源码，无 Godot/GFramework 引用；现有托管测试回归通过 |

## 实际验证命令

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build --verbosity minimal
dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj
python tools/acceptance/random_activation/reference.py --action verify --source-root E:/project/GitHub/shattered-pixel-dungeon --jdk-path 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot'
python tools/acceptance/upstream_reference/verify.py --source-root E:/project/GitHub/shattered-pixel-dungeon --jdk-path 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot'
```

独立编译宿主在生产内核缺失时故意失败，不能把当前的规格/工具验证写成内核已通过。A 不改变启动、节点、线程或场景，无新增 Godot 冒烟要求；如果发现必须越界，先提交证据，不能自行扩大任务。

按职责提交中文 conventional commits，交付 API/fixture caseId、命令、环境、退出码和首个差异的位模式。提交为 Submitted，Codex 验收区留空；不改 main、不推送、不启用 B。
