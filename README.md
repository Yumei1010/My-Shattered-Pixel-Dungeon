# My Shattered Pixel Dungeon

使用 Godot 4.7.2 .NET、C# / .NET 10 和 GFramework 0.7.1 分阶段复刻《破碎的像素地牢》。

2026-12-08 从新的根提交重新开始，架构参考 [Bladesmith-2048](https://github.com/Yumei1010/Bladesmith-2048) 的已确认方向与实际基础设施。

**当前为 M0：可启动的基础工程，不包含可玩的地牢。** 启动页已验证「按钮 → 命令 → 系统 → 查询 → 事件 → 视图」链路；完整游戏按里程碑逐步实现。

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build
# 使用 Godot 4.7.2 .NET 导入 project.godot 后运行
```

- [开发说明](docs/development.md)：环境、运行与验证命令。
- [Gemini neon 主力推进计划](docs/execution/gemini-neon-plan.md)：素材准备、模拟核心与可玩切片的分批分工。
- [Gemini neon 执行提示词](docs/execution/gemini-neon-start.md)：M1-01 复检剩余 R2-01 / R2-02，当前聚焦故障封锁；DeepSeek 可独立准备 R-001。
- [研究、约定与任务总览](docs/README.md)：Codex 研究/规划/验收，Gemini neon 实现，DeepSeek 可选支援。
- [架构约定](docs/architecture/README.md)：分层、消息链路、线程与生命周期。
- [开发路线](docs/roadmap.md)：从原版基线到全量复刻的范围及验收条件。
- [重建记录](docs/rebuild.md)：旧版归档、历史切换与恢复方式。
- [来源记录](docs/provenance.md)：参考项目、原版版本和资源许可。
- [原版素材库](assets/upstream/shattered_pixel_dungeon/README.md)：已迁入 589 个原始素材/平台配套文件，含校验清单与许可。

代码位于 `scripts/`，场景位于 `scenes/`，生产模块在 `scripts/module/` 装配。托管测试使用与运行时相同的 `ApplicationModule`，Godot 冒烟测试验证真实场景与输入回调。

原版研究固定在本地 v4.0.3 提交，已形成核心调用链研究、迁移约定、验收矩阵和分批任务。当前是静态研究；尚未运行原版生成参考数据，也没有 M1 游戏实现通过验收。

本项目以 [GPL-3.0-or-later](LICENSE) 发布；保留基础设施的 [Apache-2.0 许可](LICENSES/Apache-2.0.txt)及[字体许可](assets/fonts/LICENSE.txt)。原版源码和素材的引入范围持续记录在来源文档中。
