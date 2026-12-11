# R-001：原版参考数据与可重现工具

**状态：[Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md)。** 本轮由用户明确授权的 CommandCode / DeepSeek 4.1 Flash 执行，Codex 独立验收；58 个案例及可复用只读验收入口已冻结。本包不实现 C# 游戏算法，后续更改仍须重新验收。

## 输入与固定基线

- 仓库：`E:/project/GitHub/My-Shattered-Pixel-Dungeon`，先读 AGENTS、docs/README 和 execution/README。
- 只读源码：`E:/project/GitHub/shattered-pixel-dungeon`，提交必须为 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`；核对 source-inventory.json 的 Git blob。
- 必读：[世界与随机研究](../research/world-and-random.md)、[验收规则](../acceptance/README.md)、矩阵 REF、RNG、PATH、FOV 项。
- 从包含 M1-01 `81083e3` 及验收更新的当前分支开工，记录实际基线；产品入口仍为 M0，任何环境缺口如实报告，不假造 JVM 输出。

## 目标产物

1. `tools/reference/`：可指定 SourceRoot / JDK 路径的生成与复验工具及 README。
2. `tests/fixtures/shattered/4.0.3/`：稳定输入、原始输出、结构化 expected 和 provenance manifest。
3. `docs/research/fixture-manifest.md`：覆盖的源码/符号/边界、未覆盖内容、实际运行命令。
4. 按 submission-template 交付分支、提交、环境、退出码和哈希。

只允许修改上述目录及任务自己的交付报告。不得改 `scripts/`、`global/`、场景、现有测试、`.csproj` 或 CI；不得修改原版仓库或其 Git 状态。

## 参考执行方法

必须运行固定原版的 Random / PathFinder / ShadowCaster / 必要 BArray 源文件，不将算法翻译为 C# 或重新写一份 Java 逻辑充当 oracle。

工具可在临时构建目录原样复制这些源文件。若为独立编译需要 Game / ShatteredPixelDungeon 的 reportException 等占位，只允许诊断适配，不允许替代随机、路径、FOV 或规则分支；在报告列出每个占位、理由和限制，并保留原源文件版权。尽量依靠最小 JVM 宿主，不要求先打通 Android 构建。

原版 `Random.scrambleSeed` 是私有实现细节；优先通过公开 pushGenerator 的序列测它，不为方便更改访问级别或算法。非确定性的底层 Random(false) 不生成固定值 golden；记录其与栈的隔离行为或单独分类。

## 必须样本

| 组 | 输入集合 | 保存的输出 |
| --- | --- | --- |
| RNG | seed 0、1、-1、long.Min/Max；混合 Int/Long/Float；bound 1/2/3/17/较大非 2 次幂；0/负 bound；闭/开上界；NormalIntRange | 序列、Float 原始位、消费前后可观察接续；每组同一确定 seed |
| scoped RNG | 父取样→压子源→多次消费→弹栈→父继续；两层嵌套 | 父/子各自序列，对照无子源基线 |
| Path | 带墙外圈的 7×7/9×9：直线、等长岔路、不可达、斜角夹墙、左右边界；from==to；起/终点 mask=false | 完整路径/null、getStep、需要时的完整 distance；方法分别标记 |
| FOV | 足够大的带墙外圈开阔图，距离 0/1/2/20/21；单墙、L 角、廊道、连续墙、镜像；重用旧输出 | 完整可见位图及输入地图，不能只保存 visibleCount |

不要把 ArrayList 路径转换为空数组时丢失 null 与 AlreadyAtTarget 的来源差异。原版非法输入可能依赖前置条件或报告异常；项目输入校验案例分类为 project-contract，不冒充原版既定结果。

## 数据协议

- 每组含 caseId、sourceKind、源码提交/路径/blob、入口方法、完整输入、原始输出、结构化 expected、比较规则、限制。
- 64 位 seed/long 用十进制字符串或固定宽度十六进制字符串，避免 JSON 工具转 double 丢失精度；Float 用 32 位十六进制位模式。
- 日期、机器临时路径等非确定元数据与稳定 expected 分开；两次生成应能比较稳定数据 hash。
- 可复验但不默默重生成 expected；提供明确 generate 与 verify 两个动作。
- 不包含账号凭据、本机绝对缓存和二进制编译产物。

## 验收

可以按 RNG / PATH / FOV 分组提交可复验的冻结数据；每组仍须满足 REF-01–04 和本组来源/运行要求。只有 Codex 对具体 fixture 提交明确验收后才能解锁对应数值包；某组通过不等于 R-001 全包 Accepted。公共生成工具的后续修改若影响已验收组，需重新复验。

必须通过 REF-01–04，并为 RNG-01–07、PATH-01–04、FOV-01–02 提供足够原版样本。这里不是验收 C# 算法，RNG 状态序列化等新增工程行为不由 JVM golden 证明。

Codex 将抽取 seed、地图和 FOV case 独立复验，检查源文件字节/诊断占位和原始输出。任何 expected 来自待验 C# 实现、来源不明、只测数量/统计、篡改原算法或声称未执行的运行结果，均拒收。

## 开工提示词

> 执行本仓库 docs/work-packages/R-001-reference-fixtures.md，先读取其引用的规则和原版符号。仅修改任务允许范围，保持原版仓库只读，不实现游戏生产算法。完成后提交原子 commit，并按 docs/execution/submission-template.md 给出实际命令、环境、退出码、覆盖 caseId 和来源/输出哈希。不要自行合入 main 或修改任务的验收标准。
