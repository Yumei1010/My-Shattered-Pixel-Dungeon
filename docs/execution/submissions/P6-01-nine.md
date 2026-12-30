# P6-01-B · 逐项审计及猎手射击按钮重放

2026-12-30 北京时间，`refactor`。Dot 主任务重放 [P3-09](P3-09.md) 的 Godot 回归，resume_bomb [独立核对清单及托管、JVM 审计](../../acceptance/reports/P6-01-nine.md)。本批不改产品。旧脚本 `4eabb0b5`，修订 `5d879515`，报告版 `dacc1c56`。

## 同版构建与输入

在私有 Git 归档核旧脚本至修订只变 dungeon_view_session_smoke.gd，修订至报告版只变文档。复用复核者在报告版编译的 Debug 输出，复制前后及重放后对 20 个文件逐一验 SHA-256，主 DLL 为 `4cf84014ba8e36359520b9cfbcc9f12ad14b751cc71311e499f2609518c652cb`。导入、重放均使用 Linux Godot 4.7.2.stable.mono.official.ed1daf0bf。为每个脚本分别指定隔离存档根，次序为旧脚本、启动、视图、桌面。禁止使用个人档。

```bash
"$GODOT" --headless --editor --path . --import --quit
for script in application_cqrs dungeon_view_session desktop_ui
do
    case "$script" in
        application_cqrs) dir=smoke-saves-cqrs ;;
        dungeon_view_session) dir=smoke-saves-view-session ;;
        desktop_ui) dir=smoke-saves ;;
    esac
    SPD_SAVE_DIR="$PWD/artifacts/$dir" "$GODOT" --headless --path . --quit-after 2000 \
        --script "res://tests/godot/${script}_smoke.gd"
done
```

## 退回与重试

旧脚本通过外置 `--script` 运行两次，均在猎手背包误点绒布袋，缺少 ActionShoot，退出 1。第一次共用进程外的隔离根，留下 slot_1.json。后续视图和桌面在等待 HeroSelectPage 时超时，视图原参数重跑及两者 30 帧上限重跑均未消除。旧目录单独留存，未覆盖。改为启动进程前把路径设为各自脚本实际使用的根，启动脚本另设独立根。确认最初的合成存档摘要不变。第二次旧脚本仍旧失败，修订脚本用绑定图标查找唯一射击入口后成功。

导入及最终三项均退出 0，逐条检查通过标记、引擎错误、异常与泄漏。保留已有 MicrosoftDiContainer 警告。此为历史 Linux 无头回放，未复跑 Windows 原机。原始 35 项记录清单 SHA-256 为 `a6969fc1504a25b59a4361ff08804c09bdc8fb06fb9f4c56a12919f0f1339ed4`。
