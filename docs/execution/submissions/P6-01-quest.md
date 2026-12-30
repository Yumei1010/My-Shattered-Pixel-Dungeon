# P6-01-B · 任务物品、钥匙与金库的历史复验

2026-12-30 北京时间，`refactor`。Dot 主任务重放 [P3-08 交付](P3-08.md)，resume_bomb 负责[独立复核](../../acceptance/reports/P6-01-quest.md)。本批不改产品，历史退回点 `7565b127`，修订 `ef4e3dd1`，交付后对照 `dfc2d3a`。当前对照从 `1aee5d55` 取产品，`51d4c6ff` 仅调整测试脚本。

## 重放方法和结果

使用两个隔离检出、独立的 HOME、SPD_SAVE_DIR 和临时目录。按历史工程和工具链恢复包，以 .NET 10.0.100、Linux Debug 顺序跑下列两条，分别保留 TRX。第一条在退回点执行，第二条在修订点执行。

```bash
dotnet test tests/managed --no-restore -m:1 --filter FullyQualifiedName~P308_Audit
dotnet test tests/managed --no-restore -m:1 --filter FullyQualifiedName~QuestItemTests
```

退回点 25 项中 17 败，命令退出 1。含寄存损坏、唯一奖励、镜像、溢出、无站点结算、预留神器、主线原件和重复钥匙。相同测试文件在修订点连同原有 52 项共 77/77，退出 0。独立复核额外对照 43 项及原版金库数值。此次未重做历史 Windows 全量。

## 窗口退出仍有历史异常

- 在 `ef4e3dd1` 用 Godot 4.7.2 .NET、Dummy 音频、30 帧上限，3 项基础无头及 5 份实验室输入各跑无头和 1280×800 Xvfb，13 次均有通过标记并退出 0。汇总检查退出 1。王冠窗口退出报告 4 个 ObjectDB 实例、2 个资源未释放。原参数另跑两次均复现，加 `--verbose` 的一次未复现。保留容器警告。未据此签收历史整套桌面。
- 当前复用同一玩法计划 `kings_crown.json` 生成隔离存档，用 Godot 4.8 .NET、60 帧上限、Dummy 音频，分别无头和 Xvfb 1280×800 的 gl_compatibility 运行 `--script res://tests/godot/quest_actions_smoke.gd -- <实验室存档>`。均正常退出，摘要 18/18，未见上述异常。当前脚本已正常关闭地牢，仅记录本次实测，不推定旧引擎根因。

## 本机证据

`artifacts/p6/P3-08-ef4e3dd1/` 清单 SHA-256 为 `482863c2c6d55563b5df5c987ef49d32ed19ff1556ba4cb8c236690161f19523`，含开发命令、TRX、桌面首错、重试和独立复核 118 项，后者清单 `2b51e2e4486525677764d4bb406ac7158976e1edc48d783fbacb273bc7655abb`。当前王冠补测日志在[地图取点批次](P6-01-aim.md)的 `questcurrent.tar.gz`。原始材料留本机。
