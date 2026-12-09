# 原版参考数据清单（R-001）

固定基线：`00-Evan/shattered-pixel-dungeon`，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，版本 4.0.3（versionCode 932）。
生成与复验工具：[`tools/reference/`](../../tools/reference/README.md)。本页只登记**实际执行过**的原版参考数据，
不把计划或 C# 实现结果写成本页内容。

本页反映 R1 返工后的状态（R1-01 固定来源不可覆盖、R1-02 输入/raw 完整、R1-03 大 bound 拒绝样本、R1-04 断言与实测对应）。

## 当前状态（按组独立验收）

| 组 | 状态 | 用例数 | fixture | 主要覆盖的验收项 |
| --- | --- | ---: | --- | --- |
| RNG | [Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md) | 22 | `tests/fixtures/upstream/4.0.3/rng/` | RNG-01–07（见“未覆盖”） |
| PATH | [Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md) | 22 | `tests/fixtures/upstream/4.0.3/path/` | PATH-01–04 |
| FOV | [Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md) | 14 | `tests/fixtures/upstream/4.0.3/fov/` | FOV-01–02、FOV-03 的“旧输出”部分 |

`manifest.sha256` 是本目录所有 fixture 文件的 SHA-256 清单，`-Action hash` 可只读核对。

## 数据格式约定

- 每组 `cases.json` 顶部有 `programFormat`，说明该组的“完整输入程序”记法；`raw.txt` 是同一执行过程的逐行原始输出。
- 输入侧：`input.programs`（RNG）或 `input.calls` + `input.maps`（PATH）逐条登记 API 全名、字面参数、顺序、
  标签与引用的地图；比较基线是另一个独立登记的 program。
- expected 侧：`expected.results` 按 `callId` 与输入一一对应（`returns: void` 表示无返回值），
  另含 `assertions` 这类跨 program 的事实；PATH 另有 `expected.distanceAfterCall`。
- 64 位量用 `dec` + `hex64`，Float 用 `bitsHex32` + 文本；路径 `null` 与空列表不合并；FOV 保存完整位图。
- 未播种 generator 的数值不冻结，记为 `{nondeterministic: true, recorded: false}` 并只保留结构性质。

## 数据来源与分类

三组数据均为 `jvm-executed`：由固定提交的原版 Java 源码在 JDK 21.0.13.1 上真实执行得到。
本页不包含 `source-derived` 或 `project-contract` 条目；项目新增校验（显式 `AlreadyAtTarget`、跨图工作区隔离、
RNG 状态序列化等）不由原版 golden 证明，需由对应实现任务的测试承担。

逐字节来源：

| 文件 | Git blob | 用途 |
| --- | --- | --- |
| `SPD-classes/src/main/java/com/watabou/utils/Random.java` | `38c1fe541f00b77376cf5492a84972a80b11338a` | RNG 序列、Float 位模式、scoped generator 栈 |
| `SPD-classes/src/main/java/com/watabou/utils/PathFinder.java` | `20a2045ad2f93206da709e2e72f08e902783440c` | 路径、getStep、distance 场 |
| `SPD-classes/src/main/java/com/watabou/utils/BArray.java` | `3ca2d4b70d7da354176884e305218836f871c268` | `setFalse`（FOV 输出清空）与路径辅助 |
| `core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java` | `ad82a88169f8e3da337cf505ab737e51baa6bad5` | 可见位图 |

源码经 `git cat-file blob <commit>:<path>` 以原始字节导出并用 `git hash-object --no-filters` 复核，
与 `docs/research/source-inventory.json` 的 `gitBlob` 一致；诊断占位只有
`com.watabou.noosa.Game.reportException` 与 `com.shatteredpixel.shatteredpixeldungeon.ShatteredPixelDungeon.reportException`
两个记录器，理由与限制见工具 README。

## RNG 组

fixture：`tests/fixtures/upstream/4.0.3/rng/cases.json` 与 `rng/raw.txt`。

覆盖符号：`pushGenerator(long)`、`pushGenerator()`、`popGenerator()`、`resetGenerators()`、`Float()`、
`Float(boolean)`、`Float(float)`、`Float(float,float)`、`NormalFloat(float,float)`、`Int()`、`Int(boolean)`、
`Int(int)`、`Int(int,boolean)`、`Int(int,int)`、`IntRange(int,int)`、`NormalIntRange(int,int)`、`Long()`、`Long(boolean)`。

| caseId | 覆盖点 |
| --- | --- |
| `rng.seed.{0,1,neg-1,neg-9223372036854775808,9223372036854775807,20250101}.mixed` | 六个 seed（含 `long.Min/Max`）上的 15 次混合调用；每次调用的 `withinBounds` 逐条登记 |
| `rng.upper-bound.exclusive-vs-inclusive` | `Int(1,5)` 上界不含 vs `IntRange(1,5)` 上界包含 vs `Int(5)` |
| `rng.normal-int-range` | `NormalIntRange(0,10)` 两次 Float 消费、`NormalIntRange(5,5)` 退化区间、`NormalFloat` |
| `rng.int-max.{1,2,3,17,1000}` | 正 bound（含非 2 次幂），保存后续 `Long`/`Int(97)` 接续值 |
| `rng.int-max.rejection-1073741825` | **大 bound 2^30+1 的实际拒绝重试**：scenario 记录 3 次 `Int(1073741825)` + 混合接续，`streamProbe` 记录 12 次 `Int()`；推导出每次调用的底层 next(31) 消费数 `[2,1,3]`，并用接续值交叉校验 |
| `rng.int-max.non-positive.{0,-1,-2147483648}` | `max<=0` 返回 0 且**不消费**：scenario 与同 seed 基线 program 逐值相等（`consumedNothing`） |
| `rng.scoped.parent-child` | 父取样 → 压子源 → 子消费 → 弹栈 → 父继续；父序列等于无子源基线 program |
| `rng.scoped.nested-two-levels` | 两层嵌套（root/mid/leaf），每层弹栈后都等于各自无嵌套基线 program |
| `rng.scoped.unseeded-child` | 真实调用 **`pushGenerator()`（无参）**：未播种子源不推进已播种父源，可正常弹栈 |
| `rng.scoped.pop-last-guard` | 单 generator 栈上 `popGenerator()` 报告 `RuntimeException` 且不弹出，底层 generator 仍可用 |
| `rng.base-generator-isolation` | `Float(false)`/`Int(false)`/`Long(false)`/`Int(17,false)` 不推进已播种栈顶 |

关键冻结事实（均来自执行结果）：

- `Int(max<=0)` 返回 0 且消费 0 次；scenario 接续与基线 program 逐值完全相同。
- scoped 子源不推进父源：单层、两层嵌套、未播种子源三种情形都等于各自的无嵌套基线 program。
- 未播种 generator（`Float(false)` 等与 `pushGenerator()` 子源）的数值不确定，因此不进 golden；
  只冻结“不推进顶层/不改写父序列”的结构性质。
- 每个 Float 以 `bitsHex32` 记录（例如 seed 0 第一次 `Float()` = `0x3EC53784`），比较以位为准。
- 大 bound 拒绝证据（seed 2，bound 1073741825）：第一次调用返回值 `261183522`，而单次取余实现会返回
  `622717541`（`assertions.singleAttemptModuloWouldDiffer = true`），底层消费 2 次 next(31)；
  第二、三次分别为 1 次和 3 次。该计数由公开调用推导（`next(31) = next(32) >>> 1`，再用后续 `Int()`
  对齐校验），不是原版暴露的计数器，也不改写算法或可见性。

RNG 组未覆盖：`chances` / `shuffle` / `element` / `index` / `oneOf` 封装、`Long(long)`、`InvNormalIntRange`；
`Dungeon.seedForDepth`（RNG-09，需要 Dungeon 依赖图）；RNG-08（状态导出/恢复）与 RNG-10（纯表现不消费）
属于项目契约，不由原版 golden 证明。

## PATH 组

fixture：`tests/fixtures/upstream/4.0.3/path/cases.json` 与 `path/raw.txt`。每例在 `input.maps` 中登记所用地图
（ASCII 行，`#` = `passable[]` false，`.` = true），在 `input.calls` 中按顺序登记 `setMapSize`/`find`/`getStep`
及其 `mapId` 与端点；`expected.distanceAfterCall` 保存每次调用后立刻读取的完整 `PathFinder.distance`。

覆盖符号：`PathFinder.setMapSize(int,int)`、`PathFinder.find(int,int,boolean[])`、
`PathFinder.getStep(int,int,boolean[])`、`PathFinder.distance`（只读）。

| caseId | 覆盖点 |
| --- | --- |
| `path.straight-7x7` / `path.straight-9x9` | 带墙外圈的直线走廊；完整路径 + getStep + distance |
| `path.left-edge-7x7` / `path.left-edge-9x9` | 沿列 1 的纵向路径：这是**贴着墙内圈**的行走，**不会**让搜索展开 x==0 的格子，因此不覆盖行首裁剪分支 |
| `path.right-edge-7x7` / `path.right-edge-9x9` | 沿列 width-2 的纵向路径：同样不展开 x==width-1 的格子，不覆盖行尾裁剪分支 |
| `path.open-border-left-trim-7x7` | 「上/下行为墙、中间行整行可走」的边界列地图，目标在列 0：搜索真正展开 x==0 的格子，行首裁剪分支执行 |
| `path.open-border-right-trim-9x9` | 同上，目标在列 8：行尾裁剪分支执行 |
| `path.open-border-wrap-guard-7x7` | 目标在 (0,1)：验证 `n >= 0` 越界保护与列 0 展开同时成立 |
| `path.all-passable-queue-overflow-7x7` | 完全无墙地图上的真实异常：`ArrayIndexOutOfBoundsException: Index 49 out of bounds for length 49`（定长队列容量 = width*height） |
| `path.equal-branches-9x9` | 三格墙桩造成上下两条等长路线；冻结按 `dirLR` 次序实际选中的完整序列 |
| `path.diagonal-corner-pinch-7x7` / `-9x9` | 两侧正交格都是墙时的斜向一步；证明原版**没有**反斜穿规则 |
| `path.unreachable-7x7` / `path.unreachable-9x9` | 不可达：`find` 返回 null、`getStep` 返回 -1，并保存失败搜索留下的 distance |
| `path.from-equals-to-7x7` / `-9x9` | `from == to`：`buildDistanceMap` 立即返回 false，distance 未被触碰（此处为 setMapSize 刚分配的全零数组） |
| `path.start-mask-false-7x7` / `-9x9` | `passable[from] == false` 仍产出路径（原版 `n == from` 特例） |
| `path.target-mask-false-7x7` / `-9x9` | `passable[to] == false` 仍产出路径（原版入队即置距离 0） |
| `path.search-reset-7x7` | 同一静态工作区：可达搜索 → 换图失败搜索 → `from==to` → 重复搜索；四次调用、两张地图、四个 distance 全部登记 |

关键冻结事实（均来自执行结果）：

- `from == to` 与不可达都返回 `path: null`（不是空数组）且 `getStep = -1`。
- `PathFinder.setMapSize` 只分配 `distance`（全零），只有 `buildDistanceMap` 才用 `maxVal` 填充；因此“未构建”与
  “尝试构建后失败”的 distance 内容不同（全零 vs 部分 `2147483647`）。
- 起/终点 `passable` 为 false 时低层仍给路径；业务合法性属于项目层。
- 斜角夹墙时路径就是一步斜走，未附加任何“两侧正交墙禁止斜走”的修正。
- 等长岔路选定 `38,30,22,23,33,43`（经上方），换成“任意邻居集合”会改变该序列。
- **`distance[from]` 不等于最短步数**：`buildDistanceMap` 对 `n == from` 无条件赋值而不做改进比较，后处理的邻居会覆盖它。
  `path.straight-7x7` 中 `distance[from] = 5`，而返回路径只要 4 步、最优邻居距离为 3（独立探针复核过），
  因此不能用 `distance[from]` 校验路径长度。
- 边界列用例的 `assertions.distanceEqualsChebyshevExceptFrom = true`：所有被搜索到的格子（除 `from`）的距离等于
  到目标的 Chebyshev 距离；若缺少行首/行尾裁剪，换行泄漏会让该性质失败。
  `borderColumnCellsWithFiniteDistance` 列出被展开的外圈列格子，是“分支确实执行”的可核对证据。
- 完全可走地图会让定长队列溢出：原版隐含假设外圈不可走。该异常被记录为观测值，不作为“非法输入”结论。

PATH 组未覆盖：`getStepBack`、`buildEscapeDistanceMap`、多目标 `buildDistanceMap(from, boolean[] to, boolean[])`、
有限范围 `buildDistanceMap(to, passable, limit)` 已编译但未被用例调用；PATH-05（两张不同尺寸地图交替查询）属于
项目契约，单个静态工作区无法证明。`find` 的贪心回溯对 `from` 没有边界检查，因此所有用例的 `from` 都在地图内部。

## FOV 组

fixture：`tests/fixtures/upstream/4.0.3/fov/cases.json` 与 `fov/raw.txt`。地图统一为 41×41（带墙外圈，源点 20,20），
只在地图表中存一次，用例通过 `mapId` 引用；每例登记 `input.api`、`argumentOrder`、`visibleArrayBeforeCall`
与 `blockingArray` 的推导方式；可见位图按行以 `o`（可见）/`.`（不可见）保存，不只保存计数。

覆盖符号：`ShadowCaster.castShadow(int,int,int,boolean[],boolean[],int)`、`ShadowCaster.MAX_DISTANCE`、
`ShadowCaster.rounding`（静态表内容一并冻结）。

| caseId | 覆盖点 |
| --- | --- |
| `fov.open-d0` / `-d1` / `-d2` / `-d20` | 开阔图上距离 0、1、2、20 的完整位图（1 / 9 / 25 / 1337 个可见格） |
| `fov.open-d21-clamped` | 距离 21 被裁剪到 `MAX_DISTANCE`，位图与距离 20 逐格相同（`equalsDistance20OpenBitmap`） |
| `fov.single-wall-d2` | 距离 2 时单墙自身与墙后格 |
| `fov.single-wall-d20` | 距离 20 单墙遮挡（1046 对比全开阔 1337） |
| `fov.l-corner-d20` | L 角墙形的遮挡与拐角漏光 |
| `fov.corridor-d20` | 一格宽廊道：沿廊可见、穿过隔墙不可见 |
| `fov.continuous-wall-d20` | y=10..30 连续长墙，墙自身可见、墙后形成阴影 |
| `fov.mirror-x-left-d20` / `-right-d20` / `-up-d20` | 障碍集与 X/Y 镜像；三张位图 + 镜像等价观测 |
| `fov.reuse-clears-d20` | 输出数组先全置 true 再调用，结果与全新数组完全一致（旧值全被清掉） |

关键冻结事实（均来自执行结果）：

- 距离 2 有补角：开阔图上可见格为 25（完整 5×5），距离 1 为 9，距离 0 只有源点。
- 距离 21 与 20 位图完全相同，即 `distance >= MAX_DISTANCE` 被截到 20。
- 墙自身可见（`visibleWallCells` 均非 0），墙后形成阴影；开阔图上 28 个外圈墙格在 20 视距内可见。
- 镜像障碍集得到的位图互为镜像（`mirrorObservations` 两项均为 true）——这是执行观测，不是假设。
- `reuse-clears-d20`：预填 true 的 1337 个格子恰好等于最后一次可见集，证明 `BArray.setFalse` 先清空。

圆整表敏感性：`ShadowCaster.rounding` 依赖 `Math.cos/asin/round`，JVM 规范不要求跨平台位级一致。
本组把整张表与最小圆整边界距（0.00342，i=20、j=16）一并冻结，平台 libm 漂移会被 `verify` 直接报出。

FOV 组未覆盖：`Level.updateFieldOfView` 的失明/阴影、角色可见、草丛/烟幕/天赋、视距修正；FOV-04
（失明与恢复、mapped/visited）属于项目层；非法数组/源点的错误协议属于项目契约。

## 实际运行命令与结果

```powershell
# 依次生成三组（R1 返工后：先生成一次）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group all
# 同一输入再生成一次，确认稳定数据 hash 不变
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group all
# 全量复验 + 只读哈希
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group all
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action hash
```

两次 `generate -Group all` 的 `manifest.sha256` 相同
（`e4379d42797e44f95fa61dee60aeb9d69b4633cdfd4134b7dcc54151b8e0597c`），随后 `verify -Group all` 退出码 0。

环境：Windows，PowerShell 7.6.9，`javac 21.0.13.1`（Temurin 21.0.13.1+2-LTS）。JVM/机器信息另存
`artifacts/reference-logs/<UTC>-<id>/environment.txt`，不进入 fixture。

| 文件 | SHA-256 |
| --- | --- |
| `rng/cases.json` | `96296ddfaa7f2a335a8e103786011efbcfbc3018e84446d3aeabca7d21b8e951` |
| `rng/raw.txt` | `82fedc6adf0ca075367177ae3fb4424acf4aab9ea05f9e1a14e3a38b7f466b81` |
| `path/cases.json` | `00212a09c02718bc45c2eb7c0874493042eac17294d18b7f90068c26bf8ad7b9` |
| `path/raw.txt` | `99b5956dde1e6a30100a475b501ab4debe1748a821b618faef93f4fd93a32433` |
| `fov/cases.json` | `6da35b9cded03bcf0ff6b6587c87136430e3375c1d5dbd93f5eb1de8fd280d66` |
| `fov/raw.txt` | `a241df01734072b4180b084331e7931f2e04ffabd7b6e6912b174d2c14b86357` |
| `manifest.sha256` | `9b2f515bce413d8de417a415a2aab3056e01ba012fc2b82d3c6e953e1d4d1774` |

## 来源固定与篡改检测（REF-01 / REF-04 实测）

负向检查的控制台日志由调用方显式保存（前置条件失败发生在创建构建/日志目录之前），本机证据目录
`artifacts/reference-negative/`（不入库）：

| 检查 | 命令要点 | 退出码 | 日志 |
| --- | --- | ---: | --- |
| 父提交 HEAD + 与 HEAD 匹配的 `-ExpectedCommit` | `-SourceRoot artifacts/reference-negative/source-clone-at-parent -ExpectedCommit 4c25345d…` | 2 | `preflight/pin-override-matching-expected.log` |
| 父提交 HEAD，不给覆盖参数 | 同上但不传 `-ExpectedCommit` | 2 | `preflight/pin-override-absent.log` |
| 正确 HEAD，覆盖到另一个提交 | `-ExpectedCommit 4c25345d…` | 2 | `preflight/pin-override-other-commit.log` |

第一条的输出为
`R1-01: the R-001 reference baseline is fixed at 0fbf411d… and cannot be re-pinned; rejected -ExpectedCommit '4c25345d…' before reading any source`，
即修改参数不再能把参考来源换成别的提交。

篡改矩阵（`tamper/*.log`，均在 `-Group all` 下执行）：改 expected 值、改 input（`mapId` m2→m1）、改 `sourceKind`、
改 `raw.txt` 的返回值、改 `manifest.sha256` 的文件名 —— 五次 `verify` 全部退出码 1，且被改文件在 `verify`
前后哈希不变（不自行修复）；恢复后 `verify -Group all` 退出码 0。

## Codex 抽取复验建议

- 任取一个 seed 的 `rng.seed.*.mixed`，按 `input.programs.scenario` 顺序调用原版 API，逐值对照 `expected.results`。
- 取一个 `rng.int-max.non-positive.*`，确认返回值 0 且 scenario 接续与 `baseline` program 相同。
- 取 `rng.int-max.rejection-1073741825`：先用 `streamProbe` 的 `Int()` 值复算 `x >>> 1`，核对
  `assertions.perCallUnderlyingNext31Draws` 与 `singleAttemptModuloValueForFirstCall`。
- 任取一张 `path` 地图，按 `input.calls` 顺序重放，核对 `expected.results` 的 path/getStep 与
  `distanceAfterCall` 的整张表；特别检查 `path.equal-branches-9x9` 是否仍选中经上方那条。
- 核对 `path.open-border-*` 的 `borderColumnCellsWithFiniteDistance` 是否覆盖列 0 / 列 width-1。
- 任取一张 `fov` 地图与距离，用原版 `castShadow` 重算，逐行对照 `visibleBitmap` 与 `visibleBitsSha256`
  （对 `boolean[]` 按行优先 1 字节/格取 SHA-256）。

## Codex 元数据澄清与独立验收入口

DeepSeek R1 的双生成记录对应实现提交 `43b888a` 与 manifest `e4379d4…`。随后 Codex 仅澄清快照范围、from==to 与不可达的区别、边界探针地图条件，并重新生成元数据；所有实际 API 返回值与位图保持一致。上方 SHA 表为当前文件。

参考格式已沉淀为 [协议 v1](../contracts/reference-fixtures.md)；[仓库独立验收 CLI](../../tools/acceptance/upstream_reference/README.md) 直接按保存的输入调用原版，不复用生成 Suite。编译、复放、双生成、篡改与来源拒绝的实际记录由 Codex 验收报告归档。
