# 06 自动化静态守卫与仓库一致性检查清单

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有接入 `.editorconfig`、Roslyn/Meziantou 分析器与 `RepositoryConsistencyTests` 反射守卫的项目。

## 1 目的

把架构规范中可稳定静态判定的结构性不变量沉淀为编译期与毫秒级单测守卫，防止架构在迭代中静默腐化。

## 2 硬性不变量

1. **结构性不变量交给静态守卫，行为语义交给行为测试**：严禁用脆弱的正则字符串扫描冒充完整业务闭环测试；静态守卫只盯类型、依赖、命名、元数据与配置结构。
2. **零警告构建基线**：每次提交前必须通过 `dotnet build` 0 警告 0 错误与全量仓库一致性守卫。

## 3 第一道防线：`.editorconfig` 与编译期分析器

| 检查类别 | 规范落地内容 |
| --- | --- |
| 编码与格式 | UTF-8、LF、文件末尾换行、去行尾空格；C# 4 空格、Allman、控制流强制大括号；JSON/YAML 2 空格 |
| 代码质量分析器 | 启用 Meziantou / Roslyn 分析器守护方法行数上限（如 `MA0051`）、单文件单顶层类型（`MA0048`）、异步与参数校验 |
| Godot 特化抑制 | 显式关闭 `MA0004`（保护 Godot 主线程 `SynchronizationContext`，不盲目 `ConfigureAwait(false)`）、关闭 `CS1591`（按需注释）；每条抑制必须写明理由 |

## 4 第二道防线：仓库一致性守卫六组必检项（`RepositoryConsistencyTests`）

纯反射 + 文件系统扫描，无 Godot 引擎依赖，每次 `dotnet test` 毫秒级执行；新项目复用本框架时直接复用此六组守卫：

| 守卫分组 | 自动化断言规则 | 对应规范 |
| --- | --- | --- |
| **1. 消息与载荷契约** | 所有 `ICommand` / `IAsyncCommand` / `IQuery` / `IAsyncQuery` / `ICommandInput` / `Event` 均为 `sealed class`，禁止 `struct`；共享事件公开集合属性不得为可变 `T[]` / `List<T>` / `Dictionary<,>` | [06 CQRS 分层](../01-architecture/06-cqrs-layering-and-contracts.md)、[01 UI 事件驱动](../03-ui-and-presentation/01-ui-event-driven-and-sync-modes.md) |
| **2. 架构分层越权** | ① `scripts/ui/` 类型禁止直接引用 `AbstractModel` 子类或业务 `AbstractSystem` 子类（白名单仅放行 L6 平台基础设施接口如 `IUiRouter`、`ILocalizationManager`）；<br>② `scripts/ui/` 类型禁止声明自定义业务/请求 CLR `event`；<br>③ `AbstractModel` 子类禁止引用 Godot 节点、业务 `System`、`ICommand`、`IEventBus`；<br>④ 业务 `System` 之间禁止直接字段/属性互相引用 | [01 依赖权限矩阵](../01-architecture/01-layers-and-dependency-matrix.md) |
| **3. 领域算法纯洁性** | `scripts/domain/` 下所有类型不继承 `AbstractSystem`、类名不以 `System` 结尾、零引用 Godot 与 `AbstractModel` | [05 领域算法边界](../01-architecture/05-domain-algorithms-and-systems.md) |
| **4. 命名与目录一致** | `scripts/` 目录下全部目录名符合 `snake_case`；所有生产类型命名空间与项目相对目录逐段一致 | [01 C# 命名规范](01-csharp-naming-conventions.md) |
| **5. 源生成器接线成对** | 使用 `[GetNode]`、`[BindNodeSignal]`、`[GetSystem]`、`[GetModel]`、`[GetUtility]` 的类型必须在同类型分部中调用对应 `__*_Generated()`；`[ContextAware]` 与 `[Log]` 成对校验 | [02 模块与生命周期](../01-architecture/02-modules-and-application-lifecycle.md) |
| **6. 资产、配置与本地化** | ① `.tscn`/`.tres` 引用的 `res://scripts/...` `uid=` 与对应 `.cs.uid` 完全一致；<br>② `resource/{theme,material,font,animation,bus}` 下全部 `.tres`/`.res` 文件名以规定完整角色后缀结尾；<br>③ 各语言本地化 JSON 键集合一致；全部业务 YAML 通过对应 Schema 校验 | [04 资源角色后缀](04-godot-resources-and-theme-naming.md)、[04 数据与配置](../02-execution-and-data/04-data-classification-config-and-settings.md) |

## 5 常见反例与验收清单

### 常见反例

- 规范里写了“UI 不得直接访问 Model”，却没有反射守卫，半年后三个新页面偷偷加上了 `[GetModel]` 无人察觉。
- 守卫测试只对 `IsClass` 做预筛，结果有人把 `CommandInput` 写成 `struct` 绕过了检查（应按接口筛选后再断言 `!t.IsValueType`）。
- 用正则扫描某函数体文本试图证明“事件晚于写入”，代码一重构就误报漏报。

### 验收清单

- [ ] `RepositoryConsistencyTests` 完整落地上述六组静态守卫并在 CI / 本地测试必跑。
- [ ] `CommandInput` 守卫先按接口筛选再断言 `!IsValueType && IsSealed`。
- [ ] 新增 L6 平台基础设施接口时显式加入分层守卫白名单并写明理由。
