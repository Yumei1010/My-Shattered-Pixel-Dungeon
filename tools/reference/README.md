# R-001 原版参考数据工具

本目录把固定的 Shattered Pixel Dungeon 4.0.3 原版 Java 源码原样编译运行，生成
`tests/fixtures/shattered/4.0.3/` 的参考数据。它不是 C# 算法的再实现：随机序列、路径、视野位图都来自
真实执行的原版 `Random` / `PathFinder` / `ShadowCaster`。

## 目录

| 路径 | 用途 |
| --- | --- |
| `reference-tool.ps1` | 生成 / 复验 / 哈希三个动作，负责取源、编译、运行、写 fixture 与清单 |
| `java/runner/` | 参考入口、JSON 写出器、按组 suite（只调用原版 API，不含算法逻辑） |
| `java/stubs/` | 仅为独立编译所需的最小诊断适配（见下文“诊断适配”） |

## 前置条件

- 固定只读原版仓库，提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。
- JDK 21（默认 `C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot`）。
- 无网络、无 Gradle/Android 构建、无依赖下载。

## 命令

```powershell
# 复验：重新编译运行并与已提交 fixture 逐字节比较，不修改任何 expected
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify

# 只复验一组
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group rng

# 生成 / 更新 fixture（会写 tests/fixtures/shattered/4.0.3 与 manifest.sha256）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action generate -Group all

# 打印已提交 fixture 的哈希并核对 manifest（不编译、不运行）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action hash

# 自定义路径
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify `
  -SourceRoot E:/project/GitHub/shattered-pixel-dungeon `
  -JdkPath 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot' `
  -Group all
```

参数：`-Action generate|verify|hash`、`-Group all|rng|path|fov`、`-SourceRoot`、`-JdkPath`、
`-FixtureRoot`、`-BuildRoot`、`-LogRoot`。`-ExpectedCommit` 只是“明确声明固定基线”的冗余参数：
任何不等于固定基线的值都会在读取源码之前被拒绝，不能用来把参考数据改从另一个提交生成。

退出码：`0` 成功；`1` 复验发现内容/清单不一致；`2` 前置条件或构建/运行失败。

## 生成与复验的分离

- `generate` 只写 fixture 根目录与 `manifest.sha256`。
- `verify` 在 `artifacts/reference-build/<UTC>-<随机>` 的独立目录编译运行，再把新输出与已提交
  fixture 做 SHA-256 与逐行比较；**任何不一致都以非零退出并打印首个差异行，绝不回写 expected**。
- `hash` 只读，用于核对 `manifest.sha256`。

`artifacts/` 已在 `.gitignore` 中；构建字节码、日志、JVM/机器信息只落在
`artifacts/reference-build/` 与 `artifacts/reference-logs/`，不进入版本库，也不含本机绝对路径以外的敏感信息。

## 来源固定（REF-01）

固定提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6` 是脚本内的常量 `$baselineCommit`，不是运行参数。
生成前依次核对：

1. 若传入了 `-ExpectedCommit`，它必须与 `$baselineCommit` 完全相同，否则立即失败（退出码 2，不读任何源码）。
2. `git -C <SourceRoot> rev-parse HEAD` 必须等于 `$baselineCommit`。
3. 每个源文件 `git rev-parse <commit>:<path>` 必须等于工具内固定的 blob，且类型为 `blob`。
4. 同一 path 在 `docs/research/source-inventory.json` 里记录的 `gitBlob` 必须与固定 blob 一致。

因此即使把 `SourceRoot` 指向一个 HEAD 在父提交、但四个算法 blob 恰好未变的克隆，并同时传入与 HEAD 匹配的
`-ExpectedCommit`，生成/复验仍会被拒绝。

源码通过 `git cat-file blob <commit>:<path>` 直接从 Git 对象库以**原始字节**导出（不是读取工作区文件），
导出后再用 `git hash-object --no-filters` 复核 blob。这样上游工作区的换行转换（该仓库把 CRLF 检出但
blob 是 LF）或本地脏文件都不会改变 fixture 字节；我们也不会修改只读原版仓库。

## 诊断适配（非算法）

只允许为了“脱离 Android / libGDX 编译”而存在的最小适配，均不含随机、路径、视野或规则逻辑：

| 文件 | 理由 | 限制 |
| --- | --- | --- |
| `java/stubs/com/watabou/noosa/Game.java` | 原版 `Random.popGenerator()` 调用 `com.watabou.noosa.Game.reportException(Throwable)`，真实类会拉起 libGDX/Android 运行时 | 仅把异常记录进内存，供 harness 断言并清理；无任何随机逻辑 |
| `java/stubs/com/shatteredpixel/shatteredpixeldungeon/ShatteredPixelDungeon.java` | 原版 `ShadowCaster.castShadow()` 的 catch 分支调用 `ShatteredPixelDungeon.reportException` | 仅转发到上述记录器，使被吞掉的异常不会静默通过；无视野逻辑 |

`Random.java` / `PathFinder.java` / `BArray.java` / `ShadowCaster.java` 均为原版逐字节副本，保留原始版权头，
没有任何访问级别、算法或断言的改动。若需要观察私有实现细节（如 `scrambleSeed`），本工具改为通过公开
`pushGenerator` 的可观察序列取证，而不是放宽可见性。

## 分支覆盖与已知边界

- `Random.pushGenerator()`（无参）由 `rng.scoped.unseeded-child` 真实调用：子源不推进已播种父源、可正常弹栈；
  子源自身的数值不确定，只冻结“不推进顶层”的结构性质。
- `PathFinder` 的 `step % width == 0` / `(step+1) % width == 0` 行首/行尾裁剪分支，只有在搜索展开 x==0 或
  x==width-1 的格子时才会执行。带墙外圈的地图（包括既有的“左/右边界”用例）不会展开这些格子；
  真实覆盖来自 `path.open-border-*`：上/下行为墙、中间行整行可走的“边界列”地图。
- 完全可走（无任何墙）的地图会让 `PathFinder` 的定长队列溢出（`ArrayIndexOutOfBoundsException`），
  这是原版对“外圈不可走”地图的隐含容量假设；该异常作为 `path.all-passable-queue-overflow-7x7` 的
  观测值记录，不用它冒充“非法输入”。
- 大 bound `1073741825`（2^30+1）的拒绝采样路径由 `rng.int-max.rejection-1073741825` 覆盖：内部重试次数
  只能从公开调用推导（另一段 `Int()` 探针程序 + 后续接续值交叉校验），不是原版暴露的计数器。

## 数据约定

- 64 位量：十进制字符串 `dec` + 16 位大写十六进制 `hex64`，不用 JSON number 以免经 double 丢精度。
- Float：8 位大写IEEE-754 原始位 `bitsHex32` + `Float.toString()` 文本；比较以位为准。
- 路径 `null`（原版 `find` 返回 null）与空列表严格区分，不互相转换。
- 视野保存完整位图（逐行 `o`/`.`），不只保存计数。
- JSON 由工具内固定顺序写出器生成（UTF-8 无 BOM、LF），不使用 `Map.of` 之类的无序集合，保证两次运行
  字节一致；日期、JVM 版本、绝对路径等易变信息只写入 `artifacts/reference-logs/<run>/environment.txt`。
- 每组数据都标注 `sourceKind`：`jvm-executed` / `source-derived` / `project-contract`。当前三组全部为
  `jvm-executed`；项目契约类期望不冒充原版结果。
- 非确定性来源（未播种的底层 generator）不生成 golden，只记录“结构隔离”布尔观察。

## 复验失败时怎么看

`verify` 输出示例：

```text
[reference] MISMATCH: content mismatch for rng/cases.json: regenerated <hash>, fixture <hash>; first difference at line 42; generated: ... | fixture: ...
[reference] MISMATCH: fixture file does not match manifest: rng/cases.json (manifest <hash>, actual <hash>)
```

- “content mismatch … first difference” = 当前工具/源码/环境重新算出的值与已提交 expected 不同。
- “does not match manifest” = 文件被改动但 `manifest.sha256` 未同步，或清单缺失/多余文件。
- 两种情况都保持 fixture 不变，需要人工判断是环境漂移、源码漂移还是篡改。

## 负向验证怎么做（执行者与验收者都适用）

前置条件失败发生在创建构建目录/日志目录之前，所以负向检查必须在调用方显式捕获控制台输出：

```powershell
$neg = 'artifacts/reference-negative'
New-Item -ItemType Directory -Force -Path $neg | Out-Null

# 1) 父提交 HEAD + 匹配的覆盖参数：必须被拒绝（退出码 2）
git clone --shared --quiet <upstream> "$neg/source-clone-at-parent"
git -C "$neg/source-clone-at-parent" checkout --quiet --detach 4c25345d7a10c8d02aa6788450b09a1adf2d4c5f
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group rng `
  -SourceRoot "$neg/source-clone-at-parent" `
  -ExpectedCommit 4c25345d7a10c8d02aa6788450b09a1adf2d4c5f *> "$neg/pin-override.log"
$LASTEXITCODE  # 2

# 2) 只给错误 HEAD，不给参数：同样拒绝（退出码 2）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group rng `
  -SourceRoot "$neg/source-clone-at-parent" *> "$neg/head-mismatch.log"

# 3) 正确 HEAD，但把参数改成另一个提交：立刻拒绝（退出码 2）
pwsh -NoProfile -File tools/reference/reference-tool.ps1 -Action verify -Group rng `
  -ExpectedCommit 4c25345d7a10c8d02aa6788450b09a1adf2d4c5f *> "$neg/pin-other.log"
```

篡改矩阵（expected / input / raw / sourceKind / manifest 各改一处）应在每次 `verify` 后退出 1，
并且被篡改文件的哈希在 `verify` 前后不变（不自行修复）。`artifacts/reference-negative/` 是本机证据目录，不入库。
