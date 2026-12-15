# 02 模块装配顺序与五阶段应用生命周期

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有基于 GFramework + Godot 的架构装配入口（`GameArchitecture`、`GameEntryPoint` 与各 `IArchitectureModule`）。

## 1 目的

确保架构模块安装顺序严格单调向前，消除「业务 Model 反向依赖业务 System」的装配扭曲，并固化覆盖启动前、注册、初始化、异步就绪与受管退出的五阶段应用生命周期。

## 2 模块依赖与装配示例

安装时只访问已经就绪的依赖，业务 Model 不反向依赖编排 System。下表给出一种按职责拆分的方案。按业务域装配时可合并模块，在模块内部维持相同的依赖方向。

```text
UtilityModule
  → ConfigModule
  → InfrastructureModule
  → ModelModule
  → SystemModule
  → StateModule
  → EcsModule（可选，仅启用高频模拟时挂载）
```

| 模块 | 职责内容 | 允许依赖范围 |
| --- | --- | --- |
| `UtilityModule` | 纯工具、序列化、存储、随机源、输入设备/改键服务、UI/Scene 注册表与工厂 | 仅引擎与第三方基础库 |
| `ConfigModule` | 静态配置表加载（Schema/YAML/JSON）、只读配置注册表及只读派生目录 | `UtilityModule` |
| `InfrastructureModule` | 平台与框架基础设施服务：`EventBus`、本地化、`UiRouter`、`SceneRouter`、`SettingsSystem` 等 | `UtilityModule`、`ConfigModule` |
| `ModelModule` | 权威业务状态 Model 与框架设置 Model（含引擎侧 Applicator 绑定） | 前三层（只读配置与平台服务，不依赖业务 System） |
| `SystemModule` | 纯业务编排 System 与执行协调门 | 前四层 |
| `StateModule` | 应用级状态机与顶层应用状态注册 | 前五层 |
| `EcsModule`（可选） | Arch ECS World 扩展与高频模拟 System 注册 | 按 [三范式共存铁律](03-paradigms-cqrs-ecs-and-nodes.md) 接入 |

装配约束：`Install()` 阶段仅完成依赖注册与启动必需的静态配置装载，**不执行业务流程、不触碰 Godot 场景树节点**；跨组件运行时依赖解析推迟至 `OnInit()`。

## 3 通用五阶段应用生命周期

| 阶段 | 名称 | 核心动作与失败契约 |
| --- | --- | --- |
| Phase 0 | 引导前（Pre-Boot） | 初始化日志管线与底层回退出口（**早于架构创建**），确保后续任意阶段崩溃均有记录 |
| Phase 1 | 装配注册（Install） | 按第 2 节单调顺序执行 `InstallModules()` 与 `Configurator` 容器替换（事件总线、追踪执行器）；仅加载启动必需配置表 |
| Phase 2 | 同步初始化（Initialize） | 执行 `Architecture.Initialize()`，按框架生命周期触发 `Utility → Model → System` 的 `OnInit()`；核心配置或必需依赖失败记 `Fatal` 并终止启动 |
| Phase 3 | 异步就绪与首态切入（Ready） | **先注册启动事件订阅**（如设置就绪、UI 根就绪），再触发异步加载（玩家设置、存档索引等）；架构就绪后经 `WaitUntilReadyAsync()` 放行页面并切入初始 `AppState` |
| Phase 4 | 受管退出（Shutdown） | 屏蔽新输入 → 取消可取消等待 → 完成必需退出收尾（如保存设置）→ 释放 ECS 与架构资源 → **最后统一 `Flush()` 并 `Dispose()` 日志输出端** |

## 4 常见反例与验收清单

### 常见反例

- 将 `LocalizationManager`、`UiRouter` 混装在 `SystemModule`，迫使 `SystemModule` 排在 `ModelModule` 之前安装。
- 先异步触发 `SettingsModel.InitializeAsync()` 再注册 `SettingsInitializedEvent`，导致快速完成时错过回调。
- 在 `_ExitTree()` 里先 `Flush()` 日志再发送保存设置命令，导致退出保存期间的诊断或报错丢失。

### 验收清单

- [ ] 从空宿主启动，所有安装期依赖在首次使用前可用，测试和生产使用相同的业务装配入口。
- [ ] Phase 0 在创建架构前完成日志初始化；核心配置损坏在 Phase 2 记 `Fatal` 并阻止进入受损态。
- [ ] Phase 4 保证受管业务收尾完成后才执行日志最终 `Flush()` 与 `Dispose()`。
