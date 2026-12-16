# 生成参考样本重放与差异定位工具（P1-01 / FAST-004）

本目录保存基于固定原版 Shattered Pixel Dungeon **4.0.3**（提交 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`）真实 JVM 执行的 10 份生成参考样本、6 个 Java 探针，以及双次重放与差异定位脚本。

完整分阶段证据索引、真实/固定输入标记、未比较字段和首个偏差清单见 [sewer-generation-evidence.md](../../../docs/research/sewer-generation-evidence.md)。

## 文件清单

| 路径 | 职责 |
| --- | --- |
| `replay.py` | 校验固定提交与依赖 JAR 哈希，从 Git 对象导出源码编译运行，对全部 10 份样本执行双次独立 JVM 重放，核对输入/输出 SHA-256，并与预期只读比对 |
| `diff_locator.py` | 按 10 份样本各自格式解析首个差异，输出 `stage`（阶段）、`seed`（种子/上下文）、`field`（字段或格位坐标）、行号与期望/实际值 |
| `test_replay.py` | 离线单元测试，覆盖全部 10 份样本格式篡改与截断定位，验证原始样本字节不变 |
| `*.java`（6 份） | `RoomChecks.java`、`SewerProbe.java`、`RegionalPaintChecks.java`、`SideRoomChecks.java`、`SewerBossChecks.java`、`TileSheetChecks.java` |
| `*.txt`（10 份） | `room-rolls.txt`、`sewer-depth3.txt`、`layouts.txt`、`regional-layouts.txt`、`base-paint.txt`、`regional-paint.txt`、`regional-rooms.txt`、`side-rooms.txt`、`sewer-boss.txt`、`tile-sheet.txt` |

## 常用命令

```powershell
# 1. 全量双次重放 + 打印输入/输出 SHA-256 + 写入报告（默认只读，不修改任何 .txt）
python tools/reference/generation/replay.py --print-hashes --report-json artifacts/p1-01/replay-run1.json

# 2. 选择子集重放并对比临时预期目录（用于 P1-01-B 篡改定位验证）
python tools/reference/generation/replay.py --only regional-paint --expected-dir artifacts/p1-01/tamper-dir --report-json artifacts/p1-01/tamper-report.json

# 3. 运行离线差异定位单测（不启动 JVM）
python -m unittest discover -s tools/reference/generation -v

# 4. 仅在明确更新样本时覆盖写入（不可与自定义 --expected-dir 混用）
python tools/reference/generation/replay.py --generate
```

## 退出码与边界

- `0`：来源固定匹配、所有选中样本两次 JVM 重放逐字节一致且与预期文件匹配。
- `1`：两次 JVM 重放不一致，或实际输出与预期文件存在差异；标准错误输出 `[sample] stage=... seed=... field=... line=...: expected=... actual=...`，且绝不修改预期文件。
- `2`：前置条件失败（原版仓库 `HEAD` 不等于 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`、依赖 JAR 哈希不匹配、缺少预期文件、非法 `--only` 键，或 `--report-json` 指向默认/自定义样本目录下的任一样本文件或其路径别名）。
- 依赖 JAR 缓存于被 Git 忽略的 `artifacts/map-probe/`，所有运行报告写入独立路径（如 `artifacts/`），严禁覆盖任何样本文件，不进入版本库。
