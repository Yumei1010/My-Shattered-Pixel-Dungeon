# P6-01-B · 现版交互、反馈、窗口与入口

2026-12-30 北京时间。Dot 主任务提交 [独立复核](../../acceptance/reports/P6-01-desktop47.md)。指定 `e586d542`，产品 `46569b32`。运行副本另含 `b667c483` 的 Android 脚本，本组不调用。Linux x86_64、.NET 10.0.100、Godot 4.8 Mono `6b1d9928d` Debug。隔离 SPD_SAVE_DIR、XDG 和临时目录，不使用个人档。Xvfb 使用软件渲染和 Dummy 音频。未修改产品。

## 新跑与复算

- [P5-03](P6-01-bag.md) 用 SewerLab 和 `suite-live.py` 转录历史 PowerShell 全部 40 组，十类、种子 301004，4.8 无头、120 FPS 上限。先前 `families` 按旧路径找工具，首例前退出 1，保留原脚本，修正路径再跑。40 进程返回 0，75 次动作均接受，摘要 600 次派发、600 次完成。哨卫和时光沙漏各一次在通过标记后才完成。
- [P5-04](P5-04.md) 从 `p502_room.py`、`p503_items.py`、`p504_room.py` 生成当前夹具。960×600 图形窗口，反馈默认、接近、跳过及小键盘跳过、菜单、早按、保存和退出八组，加默认、静音和音量零三组音频，均退出 0。总计 18 次英雄命令。移动中受击白像素 146，飞行保存续玩仍在格 1037，回合 1、投石 2。默认有 miss、hit_strong、hit 三个播放事件，两种静音均零。
- [P5-05](P5-05.md) 在 `p505_desktop_smoke.gd` 用简中、繁中、英文各跑 720×400、1152×720、1280×720。初测 `--review --capture` 和另加详细日志的独立新局各 9 次，每次 17 帧，18 个不同局号。全程退出 0。保留正式核验对 X11 的拒绝，仅在隔离复算中变更显示后端判据。两组 V-Sync 警告保留。
- [P5-06](P5-06.md) 无头运行 `p502_canvas_smoke.gd`、`p502_room.py`、`p506_room.py`，22 次 `p506_input_smoke.gd`，menu 后紧跟 resume，末尾跑 `p506_evidence.py`。业务和脚本通过。再核日志，keys、menu、replay、jump、gold、rest-full、rest-recover 在回标题后各少一次存档摘要完成。保留原始失败，退回用例等待与审计。
- [P5-07](P5-07.md) 按 R3 允许的只读 Java 4.0.4 build 937 桌面可视参考，首次启动器缺 gzip，修正后在合成进度打开自定义种子 CJN-SKV-JPY，简中、960×600、2×、静音，暂停返回并关闭。记录 7 次输入及 Escape、8 帧和入口存档。与 `p507_fog_smoke.gd` 的首层比较。只核入口。测试配置预置 VICTORY，未测徽章解锁。

## 恢复和边界

本机 `artifacts/p6/P5-03-07-e586d542/` 运行 `sha256sum -c SHA256SUMS`。清单 SHA-256 为 `1620240e8f56b0fe980ec02368b9e623238a86ba4ceec90581993fdd22dfd58a`。dev 保留 40 组命令和输出，graphics、fixture、reference 含图形与无头记录、隔离档及入口，capture 记帧校验。九个详细样本的 153 帧另存本机临时 `nine-verbose.tar.xz`，摘要 `eb7a4ae036c624c79483efb98b40cb0f16fd1cd79ae5c12d11360a7b7d32cb81`。截图不随 Git 分发，临时卷失效后按原输入重采。Windows、Steam、真实音频、真机及整包签收均不在本批。
