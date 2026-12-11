# My Shattered Pixel Dungeon

使用 Godot 4.7.2 .NET、C# / .NET 10 和 GFramework 0.7.1，学习并分阶段复刻 [Shattered Pixel Dungeon（破碎的像素地牢）](https://github.com/00-Evan/shattered-pixel-dungeon)。

本项目采用 [GNU GPL v3.0 或更新版本](LICENSE)（`GPL-3.0-or-later`）。原版代码与资源保留版权和来源声明；第三方许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

当前已有桌面标题页、下水道 1–5 层开发切片、战斗、背包、存档和部分物品 / 状态效果实现。各模块的实现与验收状态见[实现台账](docs/execution/implementation-status.md)。

原版研究基线为 **v4.0.3**，固定提交 [`0fbf411d`](https://github.com/00-Evan/shattered-pixel-dungeon/tree/0fbf411d7e785c4cd99e2459d5361e2c534d65f6)。重构时对照原版的状态归属、调用顺序和规则行为，使用 Godot 的输入、节点与动画机制承接表现层。

```powershell
dotnet build My-Shattered-Pixel-Dungeon.sln
dotnet test My-Shattered-Pixel-Dungeon.sln --no-build
# 使用 Godot 4.7.2 .NET 导入 project.godot 后运行
```

- [开发说明](docs/development.md)：环境、运行与验证命令。
- [研究、约定与任务总览](docs/README.md)：原版研究、契约与任务入口。
- [架构约定](docs/architecture/README.md)：分层、消息链路、线程与生命周期。
- [开发路线](docs/roadmap.md)：从原版基线到全量复刻的范围及验收条件。
- [来源记录](docs/provenance.md)：参考项目、原版版本和资源许可。
- [原版素材库](assets/shattered/README.md)：已迁入 589 个原始素材/平台配套文件，含校验清单与许可。

代码位于 `scripts/`，场景位于 `scenes/`，生产模块在 `scripts/module/` 装配。托管测试使用与运行时相同的 `ApplicationModule`，Godot 冒烟测试验证真实场景与输入回调。
