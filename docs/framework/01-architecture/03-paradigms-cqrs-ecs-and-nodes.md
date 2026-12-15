# 03 三范式选型与共存规范（CQRS vs Arch ECS vs Godot Node）

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有涉及离散业务、高频批量实体模拟或引擎节点表现分工的项目。

## 1 目的

划清 CQRS/Model、Arch ECS 与 Godot 场景节点各自最擅长的边界，防止纯离散项目盲目堆砌 ECS，也防止混合架构项目出现「Model 与 ECS 双写同一真相源」的灾难。

## 2 三范式选型决策矩阵

| 范式 | 定位 | 适用场景 | 禁用场景 |
| --- | --- | --- | --- |
| **CQRS + Model** | 默认主干 | 低频、强不变量、需事务回滚、存读档或确定性回放的离散状态（棋盘、卡牌、剧本、背包、经济、任务、设置、回合决策） | 每帧数千次更新的弹幕、粒子或连续物理运动 |
| **Arch ECS** | 可选能力（Opt-in） | 高频批量同构实体模拟（弹幕/投射物、大量单位移动与碰撞、工厂传送带、批量 Buff/DoT Tick） | 纯离散回合游戏（如纯 2048、AVG、静态卡牌）不得为架构堆砌而默认启用 |
| **Godot Node / Scene** | 表现与引擎层 | 视觉渲染、UI 布局、Shader、`AnimationPlayer`/Tween、音频/物理播放、输入采集 | 保存权威业务真相、承载核心规则判定 |

## 3 CQRS 与 Arch ECS 共存的三条铁律

当项目同时启用 CQRS 与 Arch ECS（例如「局外经营/回合配置走 CQRS + 局内实时战斗走 ECS」）时，必须严格遵守：

1. **单一真相源（Single Source of Truth）**：每一项游戏状态只能归 CQRS `Model` 或 `Arch World` 之一所有，严禁两边同时维护可独立写入的副本。
2. **CQRS → ECS 单向意图桥接**：玩家或业务系统通过 CQRS Command 表达离散意图（释放技能、切换波次、暂停模拟），由桥接层写入 ECS 命令缓冲，并在**下一个逻辑 Tick 边界**（推荐固定步长 `_PhysicsProcess` 或确定性逻辑时钟）统一生效，禁止在帧中直接修改正在迭代的 World 结构。
3. **ECS → CQRS / UI 分类出口**：
   - 高频帧内演化完全在 `Arch World` 内部闭环，**严禁为每帧实体运动发送 CQRS Command 或记录原子 Trace 日志**；
   - 仅当发生**离散业务里程碑**（单位死亡掉落、Boss 转阶段、关卡胜负结算、经济变化）时，将汇总事实抛回 CQRS 入口命令或领域事件；
   - 纯视觉位置、朝向与血条同步由专用**只读表现同步器（Sync Bridge）**每帧单向读取 ECS 组件刷至 Godot Node / `MultiMesh`，不经过 CQRS 事件总线。

> 工程提示：接入 GFramework `UseArch()` 时注意 ECS 系统收集时机——若业务 ECS 系统在 `InstallModules()` 阶段注册晚于 `ArchEcsModule` 服务收集期，需由统一驱动入口从容器收集 `IArchSystemAdapter<float>` 并按选定步长集中驱动，页面不得私自驱动 ECS 系统。

## 4 常见反例与验收清单

### 常见反例

- 纯 2048 棋盘项目空挂每帧 ECS 更新循环，或将 16 个棋盘格拆成 ECS 实体与 `ChessboardModel` 双写。
- ECS 子弹系统每帧为 500 颗子弹发 `MoveBulletCommand` 刷爆事件总线与 JSON 会话日志文件。
- 表现节点在 `_Process` 里直接修改 ECS 血量组件绕过伤害逻辑。

### 验收清单

- [ ] 项目在自身 `project-profile.md` 中显式声明是否启用 `Arch ECS`。
- [ ] 启用 ECS 时，文档明确标出每项状态的唯一归属（Model 或 World）、意图命令缓冲入口与里程碑上抛清单。
- [ ] ECS 表现同步器对 `Arch World` 保持严格只读，零业务写回。
