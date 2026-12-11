# 分支与工作树管理

## 常驻分支

| 分支 | 职责 | 集成边界 |
| --- | --- | --- |
| `main` | 已验收的主线 | 只接收已有独立验收结论、且完成集成验证的变更 |
| `gemini-neon/m1-core-accelerated` | 当前开发集成线，主目录正在使用 | 已包含下水道及部分 M3 开发实现；合入规划文档不代表玩法通过验收 |
| `codex/archive-legacy-202608` | 重建前的旧版历史 | 只读保留，不作为新任务基线，不合回新历史 |

当前开发目录为 `E:/project/GitHub/My-Shattered-Pixel-Dungeon`。分支名沿用既有交付引用；不能从名称中的 M1 推断当前实现范围，实际状态见[实现台账](implementation-status.md)。

## 临时分支的退出条件

1. 一个独立任务使用一个临时分支；只有存在并行工作或必须隔离时才增加工作树。已验收的任务合入 `main`；尚待验收的修订只在开发线集成。
2. 删除前同时检查提交祖先关系、独有提交和工作区状态。cherry-pick 后 SHA 不同，必须核对补丁等价，并确保分支上没有夹带的独有文档。
3. 独有内容先集成或保留引用。需要保留原 SHA 时使用 `archive/<日期>/<任务>` 标签；标签仅供追溯，不表示 Accepted 或发布版本。
4. 工作树的截图、日志等忽略文件也属于交付证据；先备份，再用 `git worktree remove` 移除干净工作树。未提交改动不得通过强制删除丢弃。
5. 最后删除已结束的任务分支。远端必须先刷新、重新核对并保全引用；网络失败时只整理本地，不依据缓存删除远端分支。旧版归档和旧 stash 保留。

## 2026-12-11 整理记录

- `codex/rapid-plan-20261211` 的 `114f3d0`、`2a5b388` 以 merge 保留原提交并收拢到开发线；同时保留已集成的 UI-001 / UI-002 文档和实现。
- `codex/m1-02a-random-kernel` 的终点 `631627e` 已是开发线祖先；移除本地任务分支不改变其 Submitted 状态。
- 两个标题页分支的 UI 提交与开发线补丁等价。背景预览分支还包含规划提交，因此必须先集成规划，再移除分支。

| 本地任务分支 | 保留原 SHA 的标签 | 原终点 |
| --- | --- | --- |
| `codex/m1-02a-random-kernel` | `archive/2026-12-11/m1-02a-random-kernel` | `631627e` |
| `codex/rapid-plan-20261211` | `archive/2026-12-11/rapid-plan` | `2a5b388` |
| `codex/title-background-preview` | `archive/2026-12-11/title-background-preview` | `c1e27d1` |
| `codex/title-visual-parity` | `archive/2026-12-11/title-visual-parity` | `2c6e969` |

外部备份位于 `C:/Users/0/.codex/backups/My-Shattered-Pixel-Dungeon/2026-12-11-branch-cleanup/`：`all-refs.bundle` 已通过 `git bundle verify`，覆盖整理前的分支、远端缓存、stash 与完整历史；`working-tree.patch` / `project.godot` 保留未提交配置；`title-ui-artifacts.tar`、`title-parity-artifacts.tar`、`rapid-plan-artifacts.tar` 保留三个临时工作树的截图和测试日志。

两个 fetch 尝试分别因连接重置和服务器空响应失败。本轮没有推送，也没有修改远端分支；远端 `develop` 仍按重建记录保留，缓存不能证明 GitHub 的实时状态。

恢复某个已清理的任务分支，可执行：

```powershell
git branch codex/title-visual-parity archive/2026-12-11/title-visual-parity
```

完整独立恢复应从 bundle 克隆到新的空目录，避免覆盖当前工作区。历史验收报告中的旧工作树路径保留为执行现场记录，证据现归上述备份；当前开工入口以[提示词](gemini-neon-start.md)为准。
