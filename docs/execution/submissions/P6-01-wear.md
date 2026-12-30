# P6-01-B · 穿戴提示按界面语言显示

2026-12-30 北京时间，`refactor`。Dot 主任务实施。回退点 `d62d4c3d`，修订 `98cef6743e71033066cf3077c38d04e0e9deaad6`。[独立复核](../../acceptance/reports/P6-01-wear.md)与此前的[神器显示](P6-01-names.md)分别记录。

## 问题和范围

此前圣杯与骷髅钥匙的名称和详情已修订。resume_consumables 用 `96675936` 的真实 HUD 追加英文与繁中复核，10 场操作、40 张窗口截图。校验器退出 1，四次装备成功后日志仍是简中。原始日志只保存了当时的显示名，并无物品身份。沿用同一数据，在 AdventureText 中翻译两种完整穿戴句和可选的固定诅咒提示。名称、等级及未鉴定戒指外观取自当时文字，诅咒提示沿用戒指和神器的语言表。简中、新旧存档字段和回合处理保持原样。仅覆盖当前词表和明确的模板，不推断旧档中未知名称的真实身份。

## 验证

Linux、.NET 10.0.100、Godot 4.8 .NET `6b1d9928d`。私有工程从 `cd2b9a00` 提取，期间除文档仅有七个测试脚本变化，验证最终六项前已同步七脚本。构建 `dotnet build --no-restore -m:1 My-Shattered-Pixel-Dungeon.csproj` 与无头导入退出 0，构建 0 警告、0 错误。隔离 SewerLab 输入为战士 301004 一层，backpack、none、未诅咒、零级，分别用 chalice_of_blood、skeleton_key。

```bash
export SPD_SAVE_DIR="$PWD/artifacts/smoke-artifact-$id"
"$GODOT" --headless --max-fps 30 --resolution 960x600 --audio-driver Dummy --path . \
  --script res://tests/godot/artifact_actions_smoke.gd -- "$fixture" --equip-log "$lang"
```

- 新断言在旧程序集用英文圣杯退出 1，明确缺少对应语言的穿戴记录。修订后 `eng`、`zht`、`zhs` 各两件，6/6。去掉 `--equip-log` 的原圣杯流程也通过。运行前在隔离目录设定语言，实际从背包装备并核对可见日志。
- 外置脚本另跑同组 6 次，附加 6 次诅咒输入，均正常退出。诅咒样本由实验室生成，在临时副本只将目标的 cursed 改为 true。已知根骨之戒和蓄血圣杯显示 +2，未鉴定戒指仅显示蓝宝石外观，无真实属性或 +2。英繁诅咒提示与相应语言表一致。检查日志未见引擎异常及退出泄漏。测试仅使用合成档。

开发补丁 SHA-256 为 `000d3110bfce12d3a04d15d9772dad80f44ef83040383b40247ffa158e6edd5c`。退回原始清单 `ae7987cc124a212b7d0ced7ad91a04a3ee5a7a1193083bdceee6684c4034f254`，内含 119 个经复核的原始文件。

## 测试入口补修

复核者在 `98cef674` 和 `96675936` 的错误输入中观察到拒绝后偶发退出 139。单独延后两帧的私有试验中，24 次均正确打印错误，但 2 次随后收到 SIGSEGV。未依据错误文案判通过，未断言已定位原生崩溃根因。

`e586d5423825ad7dde095b130b812708837f5d0f` 只改脚本，回退点 `46569b32`。启动早期拒绝输入时复用 [特效测试](../../../tests/godot/effect_resources_smoke.gd) 的 [入口探针](../../../tools/verify/dungeon_view/DungeonViewSessionProbe.cs)。等初始化成功后退树释放探针订阅，再按原错误退出。上限 15 秒，超时单独报错，未改变成功路径及产品。

Dot 主任务用 `98cef674` 的程序集、隔离 Godot 4.8 工程核对。无效输入为未鉴定戒指、缺档、诅咒圣杯和未知语言。脚本临时路径每类 6 次，正式相对路径每类 4 次，共 40 次均先打印会话日志，再报指定错误且进程退出 1，未见其他引擎错误。正式路径另重跑三语正常分支 6/6。独立复核另用 `46569b32` 产物核对。
