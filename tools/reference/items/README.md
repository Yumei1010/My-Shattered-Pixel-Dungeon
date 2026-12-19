# 物品与配方清单构建与只读验证工具（P1-02）

本目录保存基于固定原版 Shattered Pixel Dungeon **4.0.3**（提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`，1,306 个 Java 文件）真实 JVM 执行的物品与配方参考快照、规范物品/配方清单构建器、严格只读验证器以及离线回归测试套件。

完整物品与配方研究文档见 [item-catalog.md](../../../docs/research/item-catalog.md)。

## 历史映射

P1-02 的 90 项常量由 `c06babd:scripts/world/items/ItemDefinitionId.cs` 逐行提取到 [p1-02-ids.cs.txt](p1-02-ids.cs.txt)。构建器、验证器和离线测试都默认读取这一份。自定义对照仍可传 `--csharp-ids`。历史声明与当前 C# 源文件均受输出路径保护。现行定义、工厂、动态注册和状态宿主见 [P3-09](../../verify/items/README.md)。

## 文件清单

| 路径 | 职责 |
| --- | --- |
| `ItemCatalogProbe.java` | 冻结的只读无头 Java 探针，内省 SPD 4.0.3 全部 372 个 `Item` 子类、41 个 `Recipe` 子类、6 个静态映射表、23 个 `Generator.Category` 表与 22 个 `Catalog` 分组 |
| `probe-snapshot.json` | 冻结的双次 JVM 探针基线快照（310,306 字节，SHA-256 `ac63ed1988808c5a85af5f9e7241b624ed7d28229801f1c41c01fb73bd8901aa`） |
| `catalog_metadata.py` | 静态、确定性的源码派生与项目契约元数据表（17 个 Catalog 外可游玩类、68 个排除项、8 个多态变体家族、14 个自定义配方规则、23 个非炼金转化含 `Dart+Seed` 涂毒飞镖、48 个附魔/铭文修饰器、90 个 `ItemDefinitionId.cs` 映射与 P3 归属规则） |
| `catalog_builder.py` | 确定性生成 `item-catalog.json`（按 `Generator.Category` 实际正权重 `default_probs > 0` 与静态映射展开随机产出池，支持 `--check` 只读逐字节比对，不含时间戳与本地绝对路径） |
| `item-catalog.json` | 规范机器可读物品与配方清单（372 类 = 287 `Catalog` + 17 `Catalog` 外 + 68 排除；+30 变体 = 334 条可游玩条目；41 配方；23 非炼金转化；48 修饰器；90 C# ID 映射） |
| `verify_catalog.py` | 严格只读验证器：核对 `REF-01` 固定提交与 1,306 Java 树哈希、`ItemCatalogProbe.java` 哈希、依赖 JAR 哈希、双次独立 JVM 探针重放、`probe-snapshot.json` 哈希、双向引用完整性、权重驱动随机产出与商店来源语义、68 项排除审计、90 项 C# ID 一对一映射及 `REF-03` 来源分类，并内置 `--report-json` 路径冲突/别名守卫 |
| `test_catalog.py` | 离线 `unittest` 回归套件，覆盖 `P1-02-A` 全量校验、零权重随机产出排除与 `Sungrass` 正例、`HolyDart`/`HealingDart` 行为分支、`P1-02-B` 三类注入篡改（删除产物、重复 ID、缺失/不匹配源码）、68 项排除审计、`REF-01` 错误 `HEAD`/树哈希、`REF-02` 双次 JVM 不一致、构建器 `--check` 与 `--report-json` 路径别名守卫 |
| `audit_actions.py` | 从固定 Git 归档提取 51 个有动作增删的 Java 方法，沿冻结 JVM 父类链检查 334 条记录，独立于生成器的动作规则表 |
| `README.md` | 本目录文件清单、使用方式、确定性检查与退出码说明 |

## 动作核对

`behavior.actions` 汇总不同状态下的动作。`action_conditions` 记录装备、职业、等级、充能、免疫及任务条件。先运行 `python tools/reference/items/audit_actions.py` 检查原版动作名和继承，再用下列核验器检查条件和引用。可用 `--catalog` 指定临时副本。差异退出 1，逐行输出条目和动作。

源码检查限固定版本的字面量增删语句，跳过通用 DROP 和 THROW，保留矿层外镐的动作，过滤已祝福十字架的 BLESS。灵能短弓与投掷武器移除了装备入口。检查不执行游戏菜单，动态条件由源码复核和离线反例覆盖。

## 常用命令

```powershell
# 1. 全量双次独立 JVM 验证 + 打印 SHA-256 + 写入确定性报告（严格只读）
python tools/reference/items/verify_catalog.py --print-hashes --report-json artifacts/p1-02/verify-run1.json

# 2. 再次执行全量双次 JVM 验证并确认两次输出报告逐字节一致
python tools/reference/items/verify_catalog.py --print-hashes --report-json artifacts/p1-02/verify-run2.json

# 3. 跳过 JVM 编译与执行（仅做 REF-01 源码树、快照哈希、Schema、双向引用与排除审计）
python tools/reference/items/verify_catalog.py --skip-jvm --print-hashes --report-json artifacts/p1-02/verify-skip-jvm.json

# 4. 使用临时篡改副本验证 P1-02-B 篡改定位（严禁修改提交基线文件）
python tools/reference/items/verify_catalog.py --skip-jvm --catalog artifacts/p1-02/tampered-catalog.json --report-json artifacts/p1-02/tamper-report.json

# 5. 检查 item-catalog.json 是否与确定性构建逐字节一致（不写入文件）
python tools/reference/items/catalog_builder.py --check

# 6. 运行离线回归测试套件（不启动 javac/java，验证基线文件字节不被修改）
python -m unittest discover -s tools/reference/items -v
```

## 确定性与只读保护

- **双次独立 JVM 确定性**：`verify_catalog.py` 使用 `-J-XX:TieredStopAtLevel=1 -J-Duser.language=en -J-Duser.country=US -encoding UTF-8` 编译 1,306 个原版 `.java` 与 `ItemCatalogProbe.java`，并在两个独立 JVM 进程（`-Duser.language=en -Duser.country=US -Dfile.encoding=UTF-8`）中执行 `ItemCatalogProbe`，要求 `run1_sha256 == run2_sha256 == probe-snapshot.json SHA-256`（`ac63ed1988808c5a85af5f9e7241b624ed7d28229801f1c41c01fb73bd8901aa`）。
- **零时间戳与零绝对路径**：`item-catalog.json` 与 `--report-json` 报告均采用 UTF-8 + LF（`\n`）与固定键排序输出，不包含任何墙钟时间或本地绝对文件系统路径。
- **`--report-json` 路径冲突/别名守卫**：在预检阶段和写入前均校验目标路径（含 `.` / `..`、大小写变体、硬链接、符号链接、目录联接、`\\?\` / `\\.\` 前缀与尾部点/空格），禁止覆盖 `probe-snapshot.json`、`ItemCatalogProbe.java`、`item-catalog.json`、`ItemDefinitionId.cs`、自定义 `--snapshot`/`--catalog`/`--csharp-ids` 或任何目录。
- **构建器防误写保护**：`catalog_builder.py` 在未传 `--check` 时拒绝将 `--out` 写入任何受保护文件或其路径别名。

## 退出码约定（`verify_catalog.py`）

- `0`：全部预检与核验通过（来源固定、双次 JVM 一致、计数精确、双向引用完整、68 项排除与 90 项 C# ID 全部匹配）。
- `1`（`MISMATCH:` / `TAMPER:`）：`probe-snapshot.json` 哈希篡改、双次 JVM 输出不一致、计数/Schema/来源/排除/双向引用/C# 映射存在缺陷；输出定位到 `[section] id=... field=...` 的首个错误并保持所有输入文件只读。
- `2`（`PREFLIGHT ERROR:`）：`--report-json` 指向受保护文件/路径别名或目录、缺失输入文件、`ItemCatalogProbe.java` SHA-256 不匹配、原版仓库 `HEAD != 0fbf411d7e785c4cd99e2459d5361e2c534d65f6`、原版 Java 文件数 `!= 1306` 或树哈希 `!= b608b04f86a04b8a0f9a247945faaff4c4fb9102ab491b27f72c41a4bfda31d4`，或依赖 JAR SHA-256 不匹配。
- 依赖 JAR 缓存于被 Git 忽略的 `artifacts/map-probe/`，所有测试与报告文件应写入独立路径（如 `artifacts/p1-02/`），不进入版本库。
