# 01 六层逻辑架构与依赖访问权限矩阵

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有基于 GFramework + Godot（.NET）的客户端项目。

## 1 目的

确立客户端的逻辑分层与单向依赖底线，将「平台基础设施服务」与「业务编排系统」清晰拆开，防止服务定位器被滥用导致跨层越权和循环依赖。

## 2 六层逻辑架构

```text
┌───────────────────────────────────────────────────────────────────────┐
│  L1 表现与输入适配层（Godot Scene / UI Page / Component / Sync Bridge）│
│     输入采集 → 桥接入口 Command；订阅事件 / 只读同步渲染；局部动效      │
└───────────────────┬───────────────────────────────▲───────────────────┘
                    │ 发送入口 Command               │ 订阅领域/结果事件（或 ECS 只读投影）
                    ▼                               │
┌───────────────────────────────────────────────────────────────────────┐
│  L2 应用编排层（CQRS 入口 / 业务 System / 操作命令 / 执行门 / 状态机） │
│     业务准入、串行与恢复、跨步骤编排、事件发布                         │
└───────────┬──────────────────────────┬────────────────────────┬───────┘
            │ 经原子读写 Command/Query  │ 同步纯调用             │ 离散意图桥接（可选）
            ▼                          ▼                        ▼
┌───────────────────────┐  ┌───────────────────────┐  ┌─────────────────┐
│  L3 权威状态层         │  │  L4 纯领域算法层       │  │ L5 高频模拟层    │
│  (Model / 数据模型)    │  │  (Domain Algorithms)  │  │ (Arch ECS, 可选) │
│  • 权威业务事实        │  │  • 纯同步规则/几何/寻路│  │ • 批量实体组件   │
│  • 局部数据不变量      │  │  • 无 Godot/CQRS 依赖  │  │ • 固定步长 Tick  │
│  • 纯派生与回滚快照    │  │  • 不带 System 后缀   │  │ • 仅里程碑上抛   │
└───────────────────────┘  └───────────────────────┘  └─────────────────┘
            ▲                          ▲                        ▲
            └──────────────────────────┴────────────────────────┘
┌───────────────────────────────────────────────────────────────────────┐
│  L6 基础设施与平台层（Utility / 只读 Config / Storage / Random /       │
│                      EventBus / Localization / UiRouter / SceneRouter）│
└───────────────────────────────────────────────────────────────────────┘
```

核心区分：**平台基础设施服务**（如 `IEventBus`、`ILocalizationManager`、`IUiRouter`、`ISceneRouter`、`IStorage`）与**业务编排系统**（领域 `*System`）分属 L6 与 L2，不得因同在容器内注册而混为一谈。

## 3 依赖访问权限矩阵（硬性不变量）

下表规定各层经容器或服务定位器允许访问的边界，可直接作为静态反射/源码守卫规则（见 [静态守卫清单](../04-engineering-and-quality/06-static-guardrails-and-consistency.md)）：

| 层次 | 允许访问 | 明确禁止 |
| --- | --- | --- |
| L1 表现与输入层（UI / 节点 `IController`） | 发送入口 Command、订阅领域/结果事件、访问 L6 平台基础设施（`IUiRouter`、`ILocalizationManager`、输入设备服务、主题协调器等） | `GetModel`、`GetSystem<业务System>`、主动发 Query 刷新业务事实、发布自定义业务或请求事件 |
| L2 业务入口 Command | `GetSystem<对应业务System>`（仅做请求路由） | 直接 `GetModel` 写状态、自行编排多步业务流程 |
| L2 可组合操作 Command | 嵌套原子 Command/Query、调用 L4 纯领域算法、取只读 `IUtility` | 发布领域事件、开启无关业务分支、持有 Godot 节点 |
| L2 原子写 Command / Query | `GetModel`（**唯一允许直接访问业务 Model 的层**） | `GetSystem<业务System>`、发布领域事件、编排跨步骤流程 |
| L2 业务 System | 发送嵌套 Command/Query、调用 L4 纯领域算法、取 L6 只读 `IUtility`、持有非业务执行门、发布领域/结果事件 | 直接 `GetSystem<其他业务System>`（跨业务协作走 Command/Query）、持有 Godot 节点引用、保存第二份业务事实 |
| L3 业务 Model | 持有自身权威事实、值对象、局部数据不变量、纯派生、快照/回滚 | 反向调用 Command/Query/Event、解析其他 Model 或 System、依赖 Godot 节点 |
| L4 纯领域算法（`scripts/domain/`） | 显式入参、纯同步计算、不可变只读缓存 | 容器解析、Godot/CQRS 依赖、注册为 System 或使用 `System` 后缀 |
| L6 基础设施与平台层 | 引擎 API、文件/网络 IO、序列化、只读配置、日志管线 | 反向依赖业务 Model 或业务 System |

## 4 常见反例与验收清单

### 常见反例

- UI 节点为图省事直接 `[GetModel]` 读盘面，或直接 `[GetSystem]` 调用业务 System 绕过入口 Command。
- 把 `LocalizationManager`、`UiRouter` 当成业务 System 禁止 UI 注入，或反向把业务 System 混进基础设施放开给 UI。
- Model 为“方便通知”反向引用 `IEventBus` 或调用另一个 Model。

### 验收清单

- [ ] 静态反射守卫能自动拦截 UI 引用业务 Model/System、Model 反向依赖 CQRS、业务 System 互相直连。
- [ ] 容器中明确区分 L6 平台基础设施接口与 L2 业务 System，白名单只放行 L6 接口。
