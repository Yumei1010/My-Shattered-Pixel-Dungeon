# 2026-12-08 重建记录

## 本轮范围

按用户确认：参考 `E:/project/GitHub/Bladesmith-2048`，重建工程、架构和路线；游戏分阶段实现。完整归档旧版，创建全新根历史，并替换远端 `main`。

旧 `main` 为 `ed8ac492004ef830c32e27d0d408a43c45a8db34`，共 44 个提交。旧版在本次环境下构建并通过 78 项测试；这些测试主要覆盖地牢算法，不证明战斗、物品与整局流程完成。

## 归档与本地恢复

- Git 归档分支：`codex/archive-legacy-202608`，保留旧 `main` 全部提交。
- 旧远端 `develop`：`84983df9b96648bab4f672a5cd1ffb43aaca6e41`，本次保留，不删除、不重写。
- 外部备份目录：`C:/Users/0/.codex/backups/My-Shattered-Pixel-Dungeon/2026-12-08-rebuild/`。

| 文件 | 内容 | SHA256 |
| --- | --- | --- |
| `legacy-all-refs.bundle` | 旧仓库全部 refs 与完整历史，已通过 `git bundle verify` | `1357898fe2bf62d595e6ce65a0702248bd39ccd92f3cb7f747d16f9325aae9f8` |
| `legacy-worktree.tar` | 重建前工作区，包含未提交与本地文件，排除 `.git` / `.godot` / `bin` / `obj` | `0414b06b5d3ea0ebeadf7ed2a40b44ec172039c678d6a48502311bf466a8ba24` |
| `working-status.txt` | 重建前未提交文件清单 | — |

未提交内容为项目 SDK 升至 4.7.2、Godot feature 升至 4.7，以及 `My-Shattered-Pixel-Dungeon.csproj.old`。备份已覆盖它们；新工程直接采用 4.7.2，旧文件不混入新根提交。

查看旧代码可执行：

```powershell
git log codex/archive-legacy-202608
git show codex/archive-legacy-202608:scripts/dungeon/LevelGenerator.cs
```

独立恢复历史，不覆盖当前工作目录：

```powershell
git clone 'C:/Users/0/.codex/backups/My-Shattered-Pixel-Dungeon/2026-12-08-rebuild/legacy-all-refs.bundle' E:/tmp/spd-legacy
```

工作区 tar 也应解压到新的空目录，避免把旧代码混进新工程。外部备份只在本机存在，远端归档分支保存的是已提交旧版。

## 新历史与更新方式

重建在独立工作树 `C:/Users/0/.codex/worktrees/spd-rebuild/My-Shattered-Pixel-Dungeon` 的孤立分支 `codex/rebuild-foundation` 中完成，没有继承旧提交为父节点。

提交按可独立审阅的职责划分：基础工程与启动链路、架构与阶段路线、自动验证流水线。先验证新代码，再使用精确旧 `main` 提交作为 `--force-with-lease` 预期值，将归档分支和新 `main` 原子推送；远端有新提交时更新会被拒绝。

替换历史后，其他旧检出应先保存本地修改，再重新克隆或切换至归档分支检查；不要把旧 `main` 直接 merge 回新历史。
