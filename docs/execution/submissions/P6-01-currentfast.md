# P6-01-B · FAST-003 当前战士一区回放

2026-12-30 北京时间。Dot 主任务。指定 `e586d5423825ad7dde095b130b812708837f5d0f`，产品 `46569b32`。前后两次测试提交分别改穿戴和模拟触控脚本，不参与 FAST-003。只核[现行源工程](../../../tools/verify/fast_003/README.md#现行源工程)，[独立复核](../../acceptance/reports/P6-01-currentfast.md)与[旧工具复核](../../acceptance/reports/FAST-003-desktop.md)分列。

## 本次实际执行

- Linux，.NET 10.0.100，Godot 4.8 .NET `6b1d9928d`。导出同版工程、校验输入与导入。Debug DLL 与 `46569b32` 复用，产品字节和依赖未变。按分段隔离临时目录与保存槽。通过 `bash tools/cloud/dev.sh run` 执行 Release 参考筛选 `P404_SameRunAtEveryInput|FAST003|B_DisabledProductionRun`。9/9，TRX 摘要 `824384b6395b141c0f69dc020e3241cb1b1e4e3a0cafd822b65f9d8a0f6c5bcc`。
- 重跑 `desktop.py <trx> <新目录>`，直通、冷启、首领分段、阵亡重开、幽灵、返层、坠落七条路线。21 个进程、8 局，1,634 个输入、1,640 个英雄请求，另 104 个会话请求。逐个检查日志和退出。原目录 `--audit` 通过，`check_desktop.py` 再验七路并拒绝 49 份损坏副本，三条命令均返回 0。
- 开发归档 dev.tar.gz 保留命令、TRX、引擎导入、版本核对及首错。包括同期模拟触屏失败和补测，触屏另见[测试修订](P6-01-touch.md)，不计为该路线的成功或失败。routes.tar.gz 仅含本次七路合成数据、日志和退出记录。

相对 `334b0cb8` 后续规则、收纳与事件可能影响路径，故新跑全七路。历史 503233d9 只作对照，没有借用其路线通过数。正式 Windows 驱动的旧快照与绑定仍不适用，未修改或执行 Windows 正式包。
