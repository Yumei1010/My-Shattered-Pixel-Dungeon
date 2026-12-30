# P6-01-B · 炼金、转化及金库锚点复验

2026-12-30 北京时间，`refactor`。Dot 主任务，历史交付见 [P3-07](P3-07.md)。[两段独立复验](../../acceptance/reports/P6-01-alchemy.md)分别由 resume_consumables 和 resume_refs 执行。本批复验历史实现，不改变配方、存档或产品。

## 历史指定提交

在 Linux 的两个隔离检出中使用 .NET 10.0.100、Godot.NET.Sdk 4.7.2，以单进程 Debug 重放。命令均在对应版本和合成档目录内执行。

```bash
dotnet test tests/managed --no-restore -m:1 --filter FullyQualifiedName~P307_VaultExit
dotnet test tests/managed --no-restore -m:1 --filter 'FullyQualifiedName~AlchemyTests|FullyQualifiedName~P307_VaultExit'
```

- `53027c8` 第一条退出 1。金库内设锚后出库，2 项中 1 项失败。原断言位于 Resume 方法的保存步骤。新档临时副本校验拒绝悬挂的炼金状态，尚未覆盖有效旧档。此时无法续接出库后的进度。
- `fb9b2d1` 在 DungeonModel 出库时清理废弃金库锚点。第二条退出 0。TRX 的 AlchemyTests 182 项与金库 2 项全部执行并通过。仅清理失效锚点，已有损坏文件的迁移不在本批范围。

## 引擎回放

`fb9b2d1` 上构建 Debug SewerLab 并执行 Godot 4.7.2 .NET 无头导入。按[历史计划](../../acceptance/reports/P3-07.md#godot-重放)对 301004 一层运行 10 份物品输入和 3 份基础脚本。每个进程预设与脚本对应的 SPD_SAVE_DIR。物品流程用 `dotnet tests/sewer_lab/bin/Debug/net10.0/SewerLab.dll <计划>` 输出目录下的 sewer.json，再用 `--headless --audio-driver Dummy --max-fps 30 --path . --quit-after 3000 --script res://tests/godot/<脚本>_smoke.gd -- <样本>`。核对输入前后摘要。

13 个进程有通过标记，退出 0，未检出引擎错误、异常或资源未释放。复核者逐项核查后发现旧哨卫召唤脚本的最后一条存档摘要缺少完成日志，18 发 17 收。另 12 份日志完整。后续版本换用正常退出，[当前同脚本](../../acceptance/reports/P6-01-aim.md)另核 18/18。保留这次历史缺口，未把它计作完整退出证明。上述 13 组用于核对物品与基础界面，炼金业务由托管用例直接执行。
