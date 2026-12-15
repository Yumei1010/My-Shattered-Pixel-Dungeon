# 01 C# 目录、标识符与 CQRS/事件命名规范

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有项目自有 C# 源码、测试代码与脚手架模板的命名约定。

## 1 目的

统一目录、命名空间、普通字段、Godot 节点字段与 CQRS/事件/领域类型命名，消除跨文件切换时的认知摩擦，并为静态守卫提供明确依据。

## 2 目录、文件与命名空间

| 对象 | 规范规则 | 示例 |
| --- | --- | --- |
| 业务脚本目录 | `snake_case`，按领域与职责组织，避开 C# 关键字 | `scripts/cqrs/board/command`、`scripts/domain/board` |
| C# 源码文件 | 与主类型同名，`PascalCase`；每生产消息类型独立文件 | `SetBoardRemainingCommand.cs` |
| partial 文件 | 类型名 + 职责后缀 | `TitleMenu.Signals.cs`、`Tile.Styles.cs` |
| 命名空间 | 与项目内相对目录逐段严格一致 | `MyGame.scripts.cqrs.board.command` |
| 场景与配置数据文件 | `snake_case`，保留复合格式后缀 | `main_page.tscn`、`tile_recipe.schema.json` |
| Godot 场景节点 | `PascalCase`，体现含义与必要控件角色 | `StartButton`、`RemainingLabel`、`TileLayer` |

## 3 C# 标识符规范

| 对象 | 规范规则 | 示例 |
| --- | --- | --- |
| 类型、公开成员、属性、方法 | `PascalCase` | `BoardModel`、`Remaining`、`ResetBudget` |
| 接口 | `I` + `PascalCase` | `IInputBindingCommitter`、`IOperationGate` |
| 私有普通实例字段（含 `[GetSystem]`/`[GetModel]`/`[GetUtility]` 字段） | `_camelCase` | `_remaining`、`_uiRouter` |
| **私有节点引用字段（`[GetNode]`）** | **`PascalCase`（与场景节点完全同名）** | `StartButton`、`TileLayer` |
| 私有静态字段（含 `private static readonly`） | `_camelCase` | `_sharedCache` |
| 常量（含私有 `const`） | `PascalCase` | `SwipeThreshold` |
| 参数、局部变量 | `camelCase` | `remaining`、`profileId` |
| 布尔属性与判断方法 | 自然判断语义 | `IsEmpty`、`CanMove`、`HasNoElements`、`Allows` |
| 自定义 `Task` / `ValueTask` 方法 | `Async` 后缀 | `TryMoveAsync`、`ApplyProfileAsync` |
| 泛型参数 | `T` 或 `T` + 含义 | `TInput`、`TResult` |

- **`[GetNode]` 字段 `PascalCase` 理由**：与 Godot 场景节点名称保持 1:1 完全一致（如 `private Button StartButton = null!;`、`nameof(StartButton)`），防止对照场景树写信号绑定或路径时误写；普通私有字段与注入服务字段继续保持 `_camelCase`。
- **缩写与语言**：缩写按普通词处理（`Ui`、`Cqrs`、`Id`），保留外部引擎/框架 API 原名（`GD`、`_Ready`、`_Input`）；禁止无意义缩写（`mgr`、`ctx`）；业务标识符统一英文，中文仅用于文档、注释及**行为描述式测试方法名**（如 `命令类_必须全部为_sealed`）。
- **外部数据键独立契约**：JSON/YAML 键、本地化键、控制台命令 ID 与存档字段遵守各自 Schema 契约，改名时同步 Schema、生成类型与迁移器。

## 4 CQRS、领域算法、事件与回调命名

| 类型 / 成员 | 规范形式 | 示例 |
| --- | --- | --- |
| 业务入口 / 操作 / 原子命令 | 动词 + 领域对象及目标 + `Command` | `SetBoardRemainingCommand`、`MoveBoardCommand` |
| 查询 | `Get` + 领域对象及目标 + `Query` | `GetBoardRemainingQuery` |
| 命令/查询输入 | 消息名 + `Input` | `MoveBoardCommandInput` |
| 读取投影 | 领域对象及内容 + `View` | `BoardTilesView`、`SettingsView` |
| 业务编排系统（注册为 System） | 领域对象 + 业务能力 + `System` | `BoardMoveSystem`、`RunSessionSystem` |
| 纯领域算法（不注册为 System） | 领域职责名，**严禁带 `System` 后缀** | `GridGeometry`、`BoardMerger`、`GridPathfinder` |
| 状态模型 | 领域对象 + `Model` | `BoardModel` |
| 已发生业务事实事件 | 领域对象 + 过去时事实 + `Event` | `BoardChangedEvent` |
| 快照交付事件 | 领域对象 + `SnapshotReadyEvent` | `BoardSnapshotReadyEvent` |
| 顶层请求回执事件 | 领域对象 + `RequestResultEvent` | `BoardRequestResultEvent` |
| 节点信号回调方法 | `On` + 来源与信号含义 | `OnStartButtonPressed` |
| 业务事件响应方法 | `On` + 业务事实 | `OnBoardChanged` |

## 5 常见反例与验收清单

### 常见反例

- 同一个项目里模板用 `_startButton` 而生产页面用 `StartButton`。
- 独立纯计算类未注册为 System 却命名为 `MergeSystem` 或 `GeometrySystem`。
- 接收目标布尔参数的设置命令命名为 `ToggleFullscreenCommand`（应为 `SetFullscreenCommand`）。

### 验收清单

- [ ] 静态守卫校验 `scripts/` 目录全 `snake_case`、命名空间与目录逐段一致、`scripts/domain/` 零 `System` 后缀。
- [ ] 生产页面与 `script_templates/` 中的 `[GetNode]` 字段统一为 `PascalCase`。
