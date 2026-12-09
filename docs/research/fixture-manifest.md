# 原版参考数据清单（R-001）

固定基线：`00-Evan/shattered-pixel-dungeon`，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，版本 4.0.3（versionCode 932）。
生成与复验工具：[`tools/reference/`](../../tools/reference/README.md)。本页只登记**实际执行过**的原版参考数据，
不把计划或 C# 实现结果写成本页内容。

## 当前状态（按组独立验收）

| 组 | 状态 | 用例数 | fixture | 主要覆盖的验收项 |
| --- | --- | ---: | --- | --- |
| RNG | 已生成（2/3 号检查点，未变更） | 20 | `tests/fixtures/upstream/4.0.3/rng/` | RNG-01–07（见“未覆盖”） |
| PATH | 已生成（2 号检查点，未变更） | 18 | `tests/fixtures/upstream/4.0.3/path/` | PATH-01–04 |
| FOV | 已生成（3 号检查点） | 14 | `tests/fixtures/upstream/4.0.3/fov/` | FOV-01–02、FOV-03 的“旧输出”部分 |

`manifest.sha256` 是本目录所有 fixture 文件的 SHA-256 清单，`-Action hash` 可只读核对。

## 数据来源与分类

三组数据的目标分类均为 `jvm-executed`：由固定提交的原版 Java 源码在 JDK 21.0.13.1 上真实执行得到。
本页不包含 `source-derived` 或 `project-contract` 条目；项目新增校验（如显式 `AlreadyAtTarget`、跨图工作区隔离、
RNG 状态序列化）不由原版 golden 证明，需由对应实现任务的测试承担。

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

fixture：`tests/fixtures/upstream/4.0.3/rng/cases.json`（结构化输入/expected/比较规则/限制）与
`rng/raw.txt`（JVM 逐行原始输出，含每个 Float 的位模式）。

覆盖符号：`pushGenerator(long)`、`pushGenerator()`、`popGenerator()`、`resetGenerators()`、`Float()`、
`Float(boolean)`、`Float(float)`、`Float(float,float)`、`NormalFloat(float,float)`、`Int()`、`Int(boolean)`、
`Int(int)`、`Int(int,boolean)`、`Int(int,int)`、`IntRange(int,int)`、`NormalIntRange(int,int)`、`Long()`、`Long(boolean)`。

| caseId | 覆盖点 |
| --- | --- |
| `rng.seed.{0,1,neg-1,neg-9223372036854775808,9223372036854775807,20250101}.mixed` | 六个 seed（含 `long.Min/Max`）上的 15 步 Int/Long/Float 混合序列；同 seed 的 `Int(max)` 区间观测 |
| `rng.upper-bound.exclusive-vs-inclusive` | `Int(1,5)` 上界不含 vs `IntRange(1,5)` 上界包含 vs `Int(5)` |
| `rng.normal-int-range` | `NormalIntRange(0,10)` 两次 Float 消费、`NormalIntRange(5,5)` 退化区间、`NormalFloat` |
| `rng.int-max.{1,2,3,17,1000}` | 正 bound（含非 2 次幂），保存后续 `Long`/`Int(97)` 接续值以间接约束拒绝采样消费次数 |
| `rng.int-max.non-positive.{0,-1,-2147483648}` | `max<=0` 返回 0 且**不消费**：与同 seed 去掉该调用的基线序列逐值相等（`consumedNothing`） |
| `rng.scoped.parent-child` | 父取样 → 压子源 → 子消费 → 弹栈 → 父继续；父序列等于无子源基线 |
| `rng.scoped.nested-two-levels` | 两层嵌套（root/mid/leaf），每层弹栈后都等于各自无嵌套基线 |
| `rng.scoped.pop-last-guard` | 单 generator 栈上 `popGenerator()` 报告 `RuntimeException` 且不弹出，底层 generator 仍可用 |
| `rng.base-generator-isolation` | `Float(false)`/`Int(false)`/`Long(false)`/`Int(max,false)` 不推进已播种栈顶 |

关键冻结事实（均来自执行结果）：

- `Int(max<=0)` 返回 0 且消费 0 次；接续序列与基线完全相同。
- scoped 子源不推进父源：父序列在弹栈后与无子源基线逐值一致（单层与两层嵌套均成立）。
- 未播种底层 generator 的数值不确定，因此不进 golden；只冻结“不推进顶层”的隔离性质。
- 每个 Float 以 `bitsHex32` 记录（例如 seed 0 第一个 `Float()` = `0x3EC53784`），比较以位为准。

RNG 组未覆盖：`chances` / `shuffle` / `element` 封装；`Dungeon.seedForDepth`（RNG-09，需要 Dungeon 依赖图）；
`nextInt(bound)` 的内部拒绝采样次数不可从公开 API 直接观测，只能由接续值间接约束；RNG-08（状态导出/恢复）
与 RNG-10（纯表现不消费）属于项目契约，不由原版 golden 证明。

## PATH 组

fixture：`tests/fixtures/upstream/4.0.3/path/cases.json` 与 `path/raw.txt`。地图以 ASCII 行记录（`#` = `passable[]`
为 false，`.` = 可走），行优先下标 `cell = x + y * width` 与原版一致。每组用例先调用
`PathFinder.setMapSize(width,height)`，再执行 `find` / `getStep` 并读取 `PathFinder.distance` 字段。

覆盖符号：`PathFinder.setMapSize(int,int)`、`PathFinder.find(int,int,boolean[])`、
`PathFinder.getStep(int,int,boolean[])`、`PathFinder.distance`（只读）。

| caseId | 覆盖点 |
| --- | --- |
| `path.straight-7x7` / `path.straight-9x9` | 直线走廊；完整路径 + getStep + 完整 distance |
| `path.left-edge-7x7` / `path.left-edge-9x9` | 左墙列行走，触发 `step % width == 0` 行首边界分支 |
| `path.right-edge-7x7` / `path.right-edge-9x9` | 右墙列行走，触发 `(step+1) % width == 0` 行尾边界分支 |
| `path.equal-branches-9x9` | 三格墙桩造成上下两条等长路线；冻结原版按 `dirLR` 次序实际选中的完整序列 |
| `path.diagonal-corner-pinch-7x7` / `-9x9` | 两侧正交格都是墙时的斜向一步；证明原版**没有**反斜穿规则 |
| `path.unreachable-7x7` / `path.unreachable-9x9` | 不可达：`find` 返回 null、`getStep` 返回 -1，并保存失败搜索留下的 distance |
| `path.from-equals-to-7x7` / `-9x9` | `from == to`：`buildDistanceMap` 立即返回 false，distance 完全未被触碰（此处为 setMapSize 刚分配的全零数组） |
| `path.start-mask-false-7x7` / `-9x9` | `passable[from] == false` 仍产出路径（原版 `n == from` 特例） |
| `path.target-mask-false-7x7` / `-9x9` | `passable[to] == false` 仍产出路径（原版入队即置距离 0） |
| `path.search-reset-7x7` | 同一静态工作区依次做可达搜索、失败搜索、`from==to`、重复搜索；重复结果与首次逐格相同，`from==to` 不改写 distance |

关键冻结事实（均来自执行结果）：

- `from == to` 与不可达都返回 `path: null`（不是空数组）且 `getStep = -1`；二者靠输入区分为不同用例。
- `PathFinder.setMapSize` 只分配 `distance`（全零），只有 `buildDistanceMap` 才会用 `maxVal` 填充；因此“未构建”与“尝试构建后失败”的 distance 内容不同（全零 vs 部分 `2147483647`）。
- 起/终点 `passable` 为 false 时低层仍给路径；业务合法性属于项目层，需另立案。
- 斜角夹墙时路径就是一步斜走，未附加任何“两侧正交墙禁止斜走”的修正。
- 等长岔路选定 `38,30,22,23,33,43`（经上方），换成“任意邻居集合”会改变该序列。
- **`distance[from]` 不等于最短步数**：`buildDistanceMap` 对 `n == from` 无条件赋值而不做改进比较，后处理的邻居会覆盖它。
  `path.straight-7x7` 中 `distance[from] = 5`，而返回路径只要 4 步、最优邻居距离为 3（已用独立探针复核），
  因此不能用 `distance[from]` 校验路径长度；路径正确性以完整 cell 序列为准。

PATH 组未覆盖：`getStepBack`、`buildEscapeDistanceMap`、多目标 `buildDistanceMap(from, boolean[] to, boolean[])`、
有限范围 `buildDistanceMap(to, passable, limit)` 已编译但未被用例调用；PATH-05（两张不同尺寸地图交替查询）属于
项目契约，单个静态工作区无法证明，留待实现任务。

## FOV 组

fixture：`tests/fixtures/upstream/4.0.3/fov/cases.json` 与 `fov/raw.txt`。地图统一为 41×41（带墙外圈，源点 20,20），
只在地图表中存一次，用例通过 `mapId` 引用；可见位图按行以 `o`（可见）/`.`（不可见）保存，不只保存计数。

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
- 镜像障碍集得到的位图互为镜像（`mirrorObservations` 两项均为 true）——这是执行观测，不是假设；
  若为 false 会如实记录，不会替原版“修正”。
- `reuse-clears-d20`：预填 true 的 1337 个格子恰好等于最后一次可见集，证明 `BArray.setFalse` 先清空。

圆整表敏感性：`ShadowCaster.rounding` 依赖 `Math.cos/asin/round`，JVM 规范不要求跨平台位级一致。
本组把整张表与最小圆整边界距（0.00342，i=20、j=16）一并冻结，平台 libm 漂移会被 `verify` 直接报出，
而不是静默改变位图。

FOV 组未覆盖：`Level.updateFieldOfView` 的失明/阴影、角色可见、草丛/烟幕/天赋、视距修正；FOV-04
（失明与恢复、mapped/visited）属于项目层；非法数组/源点的错误协议属于项目契约，不由原版 golden 证明。

## 实际运行命令

```powershell
# 生成 RNG 组（1 号检查点）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group rng
# 生成 PATH 组（2 号检查点）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group path
# 生成 FOV 组（3 号检查点）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group fov
# 复验（两次生成稳定 + 与提交内容一致）；可在任一组或全量上重复
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group all
# 只读哈希
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action hash
```

环境：Windows，PowerShell 7.6.9，`javac 21.0.13.1`（Temurin 21.0.13.1+2-LTS）。JVM/机器信息另存
`artifacts/reference-logs/<UTC>-<id>/environment.txt`，不进入 fixture。

| 文件 | SHA-256 |
| --- | --- |
| `rng/cases.json` | `c9b2bca3198c23020d43e7338258fb6a47f8dd2bde069d2cea3386378e02a5b5` |
| `rng/raw.txt` | `2dc01b39929a30e4d7c4325e1b1aec86c81c64232a41f69094d633a224fda7bb` |
| `path/cases.json` | `d2d08f4a60724c0620969797954db4fd131e37d92369554bccce9b92c91ee4c1` |
| `path/raw.txt` | `950acab92611624222ac9c9dd398fea0f1540ccd64359fa4e9194b4467df394e` |
| `fov/cases.json` | `1e17a778063b41d215c518642897cf6e4f6c29819819b23541fea2d09cbed631` |
| `fov/raw.txt` | `a241df01734072b4180b084331e7931f2e04ffabd7b6e6912b174d2c14b86357` |
| `manifest.sha256` | `73889abfcc70fc2c91d8f0b20d8c053c886c51942bc1755ab186ccf35e2e84d0` |

## 篡改与漂移检测（REF-04 实测）

1. 把 `rng/cases.json` 中 `"returnsZero": true` 改为 `false` 后复验：退出码 1，输出
   `content mismatch ... first difference at line 2680` 与 `fixture file does not match manifest`，fixture 未被改写。
2. 用不匹配的 `-ExpectedCommit` 复验：退出码 2，输出 `REF-01: refusing to generate reference data from a moving checkout`。
3. 生成 PATH 组后重新复验 RNG 组仍为 `VERIFY OK`：说明共享工具改动没有移动已冻结的 RNG 数据。

## Codex 抽取复验建议

- 任取一个 seed 的 `rng.seed.*.mixed`，用原版 `pushGenerator(seed)` 按 `input.steps` 顺序调用，逐值对照。
- 取一个 `rng.int-max.non-positive.*`，确认返回值 0 且接续值与基线相同。
- 核对 `raw.txt` 中的 `bitsHex32` 与 `cases.json` 的 `expected` 一致。
- 任取一张 `path` 地图，用原版 `setMapSize` + `find` 重算，确认 `path.cells` 与 `distanceAfterFind` 整张表一致；
  特别检查 `path.equal-branches-9x9` 是否仍选中经过上方的那条。
- 任取一张 `fov` 地图与距离，用原版 `castShadow` 重算，逐行对照 `visibleBitmap` 与 `visibleBitsSha256`
  （对 `boolean[]` 按行优先 1 字节/格取 SHA-256）。
