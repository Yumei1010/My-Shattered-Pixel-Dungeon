# P6-01-B · P4-04 存读、返层与复活

2026-12-30 北京时间。Dot 主任务在 Linux 隔离导出历史版本，.NET 10.0.100、本地依赖、合成存档。保持[原验收](../../acceptance/reports/P4-04.md)的单人归属。[独立复验](../../acceptance/reports/P6-01-restore.md)另列。未改产品、历史用例或个人存档。

## 先重放失败

- `6bc246b` 的 Release 单筛 `P404_InvalidBoundaryNeverActivates`。12/12 失败，旧版会错误激活本应被拒的存档。对应 `91a7a1c` 修改 RunSaveCodec。
- `17eef03` 包含 `01077be` 的普通复活和坏档例，另加返层分支。将 `P404_Invalid`、`P404_Only`、`P404_Returning` 三个全名包含筛选以或连接，Release 共 30 项，19 过、11 败。英雄或怪物越界、楼梯重合、出口丢失、非当前层入口错误、两种计时余量及推迟行动共 8 例，普通复活残留 1 例，返层状态被补扣 2 例。两次预期失败均为进程 1，保留原始 TRX。

## 修订后

`151593c` 修复返层和普通复活，`2552101` 修复读档校验。到 `eb864c578ce7717a13b3d1354e5278c9dd07669c` 仅三个托管测试文件变化，含将弓碎片和闪现石的样本移出楼梯格、慢速返层追加断言。核 Git 的 scripts 目录无差异。

按版本分别 `dotnet restore tests/managed`，隔离目录运行以下命令，Debug 再执行一次。两次均 43/43，退出 0，包括 36 项 P404 和 7 项关联样本。旧版的三条输入与存读分支按当时版本核验，未替换成现版路线。

```bash
dotnet test tests/managed --no-restore -m:1 -c Release \
  --filter 'FullyQualifiedName~P404|FullyQualifiedName~P308_Remains|FullyQualifiedName~P303_BlinkStopsBeforeMobAndChasmsKeepStones'
```

归档含四份 TRX、命令、日志及退出码。复查现版和正式窗口时仍须明确各自的起始状态、输入语义和恢复点。
