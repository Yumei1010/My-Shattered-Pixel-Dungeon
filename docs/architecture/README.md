# 架构约定

本项目按 2026-12-08 的重建范围实施基础工程。依据是 Bladesmith 架构主题 01、02、07、09 中已确认的方向；该项目的建议稿与当前代码偏差均不作为自动迁移要求。

后续原版研究和实施规格见 [文档总览](../README.md)、[迁移契约](../contracts/README.md) 与 [共享接口表](../contracts/shared-api-v1.md)。本页的“当前实例”描述已有 M0；后续接口是规划，不能混同为已实现。Gemini neon 主力实现，DeepSeek 可选支援，Codex 维护规格与独立验收。

## 核心链路

```mermaid
flowchart LR
    Input[Godot 输入或信号] --> Command[异步业务命令]
    Command --> System[业务系统]
    System --> Operations[组合 Command / Query]
    Operations --> Model[Model 权威状态]
    System --> Event[事实或快照就绪事件]
    Event --> View[主线程视图更新]
```

视图接收输入并发送业务意图，不能自行组合原子写操作或在命令之后直接查询刷新。系统组织流程，通过查询读取、命令写入，完成后发布事件。Model 保存唯一状态，不调用系统。命令和查询允许高度原子化，按组合需求拆分。

当前实例为 `RequestProjectStatusCommand → ProjectStatusSystem → GetProjectStatusQuery → ProjectStatusReadyEvent → ProjectPage`。查询读取 `ProjectModel` 并返回独立的不可变快照；查询自身不广播视图更新。该实例只报告工程状态，不模拟已完成的游戏开局。

## 代码位置

| 位置 | 职责与边界 |
| --- | --- |
| `global/` | 启动、失败终止、架构生命周期与会话日志 |
| `scripts/core/` | Godot 架构接线；不写游戏规则 |
| `scripts/module/` | 注册 Model / System / Utility；运行时和测试复用装配 |
| `scripts/model/<domain>/` | 业务状态及受控写入，不含节点 |
| `scripts/system/<domain>/` | 业务流程组合，不直接依赖兄弟系统 |
| `scripts/cqrs/<domain>/` | `command/`、`query/`、`query/result/`、`events/` |
| `scripts/ui/<kind>/<page>/` | Godot 节点、输入、显示、动画 |
| `scripts/framework/` | 框架接入、最终异常观察和日志输出 |
| `scenes/` | 对应节点脚本的场景路径 |
| `tests/` | 真实 CQRS 托管测试及 Godot 场景验证 |

按 Bladesmith 的 Model / System 分域方式开始，不套用旧模板的封闭顶层目录规则。未来的纯算法放在对应业务域；出现第二个真实消费者时再提取通用组件。

## 线程、初始化与退出

- 只使用异步 CQRS 入口。纯业务代码可用 `ConfigureAwait(false)`；Godot 节点逻辑不得假定 await 后仍在主线程。
- 架构初始化完成前不发送业务请求；必要初始化失败时记录原始异常并终止启动。
- 页面先订阅，再发初始快照请求。初始展示同样通过系统事件交付；这是本轮基础工程采用的具体方案，不表示 Bladesmith 的建议稿已被整体确认。
- 当前页面用 `Guid` 关联回复，并在 `CallDeferred` 内检查节点存活、进树状态和请求标识，丢弃旧请求的迟到回复。游戏状态版本和跨局标识尚待 M1 设计。
- 退出页面时解绑信号和事件；架构销毁、日志刷新由入口负责。运行时自有诊断使用英文，中文注释只保留原因和必要约束。
- `SendCommandDetached` 仅用于无法 await 的信号边界，负责记录命令开始、结束和失败；可等待的业务调用正常 await。当前没有声称实现完整原子追踪、自动回放或事务。

## 后续决策与状态

| 事项 | 当前决定 | 何时评估 |
| --- | --- | --- |
| 游戏权威状态 | 先以 Model 为默认；不引入 Arch World | M1 用 Actor 调度与存档用例评估是否需要 ECS |
| 原子能力 | 按实际组合需求拆 Command / Query | 各里程碑的用例设计 |
| 业务并发 | M0 只有只读请求，无游戏写事务 | M1 定义单局串行入口、嵌套调用和失败边界 |
| 随机算法 | 尚未选型；不使用 `Random.Shared` 承诺重放 | M1 固定算法、状态、流与消费顺序 |
| 应用导航 | M0 单页，不加入路由与多余自动加载 | M2 出现菜单 / 游戏 / 结算流程时接入 |
| 配置与本地化 | 只有内置工程状态与中文启动页 | M1 确定规则数据格式，M2 引入界面语言表 |
| 存档与事件版本 | 尚未实现 | M1 定义状态边界，M2 实现首个版本 |
| 通用战棋模板 | 暂不抽离 | 游戏已有稳定消费者和回归证据后评估 |

每项新决策需记录用例、取舍、实施范围和验证结果，避免把“计划采用”写成“已有能力”。
