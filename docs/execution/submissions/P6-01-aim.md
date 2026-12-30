# P6-01-B · 物品回放按实际镜头投递

2026-12-30 北京时间，`refactor`，回退点 `1aee5d55`，修订 `51d4c6ffe25a6565d46b3b22ea1828af4a234e92`。Dot 主任务实施，resume_refs 负责[指定提交复验](../../acceptance/reports/P6-01-aim.md)。仅修改 tests/godot 七份脚本。沿用 `cd2b9a00` 构建，之后产品、资源、工程和依赖无差异。此批未改摄像机、规则、存档或实际输入路径。

## 首错与修订

- 下水道 301004 的英雄在 908。旧脚本假定画布中心就是英雄，960×600 点中心实际为 986，左上为 946，均偏离目标 908 和 868。1920×1017 也会偏移。星花取消失败，羊群符石、蜂蜜罐、普通与奥术炸弹投错格，塞壬目标被拒。龙息旧断言只查起火，往下烧也能通过。
- 星花脚本统一用 DungeonCanvas.CellCenter 经画布全局变换取得视口坐标。反变换经 CellAtPoint 核对后，仍然通过视口发送鼠标按下、抬起。移动光标也用格心。龙息另查重载后的 751、790、829、830 四格与强度 4。初次比较用整数和 JSON 浮点值导致误报，已按解析类型核对。
- 首版投掷等 11 项通过，冰霜、焰浪、解离灌注在确认前失败。同种子法师少了战士的投石，法杖在 Items2，原脚本点 Items3。修正后也跑再生。标题摘要从只等 300 帧改为单调时钟最多 15 秒，离开原标题立即失败。等待存档可用后走已有关闭流程。此限制仅用于异步读盘的脚本判定，不构成运行时性能门槛。

## 复跑

使用私有目录，Godot 4.8 .NET `6b1d9928d`、.NET 10.0.100 和 Dummy 音频。计划见本机开发包 aim/inputs。每项由 SewerLab 生成本轮样本，再传入脚本。例如星花计划为 `{"seed":301004,"depth":1,"terrain":"Empty","action":"none","id":"seed_starflower","quantity":3,"placement":"backpack"}`。

```bash
sample=$(dotnet tests/sewer_lab/bin/Debug/net10.0/SewerLab.dll "$plan" | tail -1)
"$GODOT" --headless --path . --resolution 960x600 --max-fps 60 --quit-after 4200 \
  --audio-driver Dummy --script res://tests/godot/seed_actions_smoke.gd -- "$sample/sewer.json"
```

- 最终无头 15/15，槽位查询 222/222。覆盖星花、龙息、塞壬、羊群、蜂蜜罐、两种炸弹、强化符石、遗忘碎片与树脂两分支、四种灌注。两批 Xvfb 960×600，gl_compatibility，30 帧上限，4+7 项包含神意药剂和附魔符石，摘要 60/60、96/96，检查 19 张图片尺寸并留哈希。进程均返回 0，有预期标识，未检出引擎错误、异常、退出泄漏。窗口使用模拟输入。
- `122668fb` 历史组按原 4.7.2 对照，星花及另 18 项无头和窗口均有成功标记。龙息、神意和附魔符石在历史窗口退出报告资源未释放，复跑仍有，保留 verbose 记录。现版对照均已在上述实窗中补跑。先用新版引擎启动旧场景时的布局、槽位失败也保留。未据此签收历史整套桌面。

## 本地证据

`artifacts/p6/P3-03-51d4c6ff/` 的清单 SHA-256 为 `544fd061ae946cdcb071f837225a835e528f28ae6bb5c36aa079f761536b17ee`。含开发组、星花首错、历史场景、王冠现版补测与独立组，全部回读。原始退回样本见[同格批次](P6-01-order.md)的 independent-before。补丁 SHA-256 为 `ee5322bf8d59512fa23e6eb2ad1633bc19565cb94b2ba45e213b237eadf1acce`。日志与样本仅留本机。
