# P3-09 物品证据审计

从仓库根目录运行。使用 [P1-02 R2](../../../docs/acceptance/reports/P1-02-R2.md) 的固定原版、JDK 和依赖。旧清单只检验当时的 90 个定义常量。当前定义由 ItemCatalog.All 双向核对，包括所有 partial 和动态注册项。Release 的 JSON 只复制到测试宿主，产品程序集仍须通过 B_DisabledProductionRun。

```powershell
$dir = 'artifacts/p309'
New-Item -ItemType Directory -Force $dir | Out-Null
git show c06babd:scripts/world/items/ItemDefinitionId.cs | Set-Content -Encoding utf8 "$dir/ids.cs"
python tools/reference/items/verify_catalog.py --csharp-ids "$dir/ids.cs" --print-hashes --report-json "$dir/catalog.json"
if ($LASTEXITCODE) { throw 'Reference mismatch' }
python tools/reference/items/audit_actions.py
if ($LASTEXITCODE) { throw 'Action mismatch' }
python -m unittest discover -s tools/verify/items -v
if ($LASTEXITCODE) { throw 'Audit tests failed' }
$filter = 'FullyQualifiedName~.items.|FullyQualifiedName~.magic.|FullyQualifiedName~B_DisabledProductionRun|FullyQualifiedName~CreationMatchesJvmBeforeLayout|FullyQualifiedName~Piranha_Mimic_Chest'
foreach ($config in 'Debug','Release') {
    dotnet test tests/managed -c $config --filter $filter --logger "trx;LogFileName=$config.trx" --results-directory $dir
    if ($LASTEXITCODE) { throw "$config tests failed" }
}
python tools/verify/items/audit.py $dir
```

`audit.py` 要求 JVM 双跑与本地快照、清单哈希匹配。测试失败、缺行或构建间观测不一致时抛错，旧输出不可用。输出完整后退出 1 表示仍有 OPEN 或仅宿主状态可用的投放项。退出 0 才表示这些缺口为零。使用同一提交的新结果，禁止拼接不同产品版本。

## 输出

在 `artifacts/p309/audit` 生成五张可排序的 TSV。原始输入保留在上一级。所有样本使用十进制值。

- `items.tsv` 每行一个清单 ID，记录主归属、族、运行时表示、Debug 投放用例、双构建行为用例、原版动作、配方及未闭合来源。行为列是定位用例的入口，动作列是原版声明。两者不能推导所有交互已逐动作等价。
- `sources.tsv` 每个 ID 与每个来源单独列一行。证据为用例名或实际观测。OPEN 表示没有满足该来源要求的证据。其他途径取得同一 ID 不抵扣。组合条件只验证部分时仍保留 OPEN。
- `transforms.tsv` 按清单的转化输出关系展开。清单按类关联，可能同时列出同一类的基础形态和变体。item_transformation 有任一路径命中即有来源证据，此表另查每种转化。
- `observed.tsv` 保留 AcquisitionAuditTests 在两构建一致的原始观测。floor 为种子/深度/格号，later 为固定种子 301004 的深度/格号，gear 为区域起始深度/轮号，goo 为数量/格号，starter 为职业。transmute、recycle 和 artifact 给出初始物品/轮号或跳过的随机数，catalyst 为制作轮号/选项下标。轮次从零起。只记录实际出现的结果，出现过不证明权重正确。
- `excluded.tsv` 保留 68 个排除类、分类、理由和 Git blob。固定来源校验由原版验证器完成。

测试入口见 [逐项投放](../../../tests/managed/items/ItemAuditTests.cs)、[正式获取](../../../tests/managed/items/AcquisitionAuditTests.cs) 与 [边界样本](../../../tests/managed/items/SourceBoundaryTests.cs)。
