# 架构约定

Model 保存业务权威状态，System 组合流程，Command / Query 提供受控读写，事件驱动视图。规则和业务系统保持 Godot-free。

```mermaid
flowchart LR
    Input[Godot 输入] --> Command[异步业务命令]
    Command --> System[业务 System]
    System --> Operations[Command / Query]
    Operations --> Model[Model]
    System --> Event[事实与快照事件]
    Event --> View[主线程显示与动画]
```

## 职责

| 位置 | 职责 |
| --- | --- |
| `global/`、`scripts/core/` | 启动、架构生命周期与 Godot 接线 |
| `scripts/module/` | 注册依赖；运行时与托管测试共用装配 |
| `scripts/model/` | 业务状态、受控写入和变更版本 |
| `scripts/system/` | 组合命令与查询，组织业务流程 |
| `scripts/cqrs/` | 业务命令、查询、结果与 `events/` |
| `scripts/world/`、`scripts/simulation/` | 世界规则、数值算法、调度和战斗规则 |
| `scripts/persistence/` | 显式存档 DTO、校验、编解码与原子落盘 |
| `scripts/ui/`、`scenes/` | 输入、页面、绘制与动画 |
| `scripts/framework/` | 框架适配、异步异常观察与日志 |

视图发送业务意图，订阅事件后更新显示。系统通过跨域 Command 协作；原子 Command / Query 可以访问所属 Model。类型按实际组合需要拆分。

## 当前装配

[ApplicationModule](../../scripts/module/ApplicationModule.cs) 安装工程状态入口和 RunModule；[RunModule](../../scripts/module/RunModule.cs) 注册 Run、Simulation、Actor、Random、Dungeon 五个 Model，以及 RunSession、DungeonGameplay、RunPersistence 三个 System。

RunModel 拥有单局身份、生命周期和 revision；SimulationModel 拥有逻辑时间和动作状态；ActorModel 保存调度条目；RandomModel 保存规则随机上下文；DungeonModel 保存英雄与楼层状态。具体接口见[契约](../contracts/README.md)，验证状态见[实现台账](../execution/implementation-status.md)。

## 线程与生命周期

- Godot 回调调用异步业务入口；节点操作在主线程执行。
- 初始化成功后发送业务请求。页面先订阅，再请求快照；退出时解绑。
- 后台事件切回主线程后检查节点有效性、页面会话、RunId、RequestId 和版本，规则见[地牢投影契约](../contracts/dungeon-view-session-v1.md)。
- 顶层单局请求串行执行，内部命令沿当前操作组合；部分写入后的异常进入 Faulted 并封锁后续正常输入。
- 可等待的调用正常 await；无法 await 的信号边界使用异常观察入口。运行诊断与异常消息使用英文。

共享身份、不可变快照、随机安全点和失败结果以[共享 API](../contracts/shared-api-v1.md)、[随机契约](../contracts/random-v1.md)为准。框架拆分、依赖升级和通用模板提取根据具体消费者单独决策。
