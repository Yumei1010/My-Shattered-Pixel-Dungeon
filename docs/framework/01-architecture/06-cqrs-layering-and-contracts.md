# 06 CQRS 消息分层、原子粒度与结果契约

> 改编自 Bladesmith-2048（2026-12-14）。[本地修订提案](../README.md)，适用范围见[地牢选型卡](../../project/project-profile.md)。

适用范围：所有 Command、Query、Input、Result 与 Projection View 类型。

## 1 目的

在「允许高度原子化、组合优先」的方向下，用清晰的三层消息边界、状态完整性规则和统一动词词典，避免入口命令沦为第二套 System、避免 UI 绕过业务系统拼装原子写命令。

## 2 硬性不变量

1. **高度原子化、组合优先**：Command / Query 可细到单字段，不以脚本数量限制拆分；同时禁止用字符串字段名或反射万能写命令替代强类型消息。
2. **Godot 侧统一异步 CQRS 入口**：凡可能由场景或异步流程调用的 Command / Query 统一异步接口（遵守 `GuardSyncCqrs` 防护）；纯领域算法保持同步方法。
3. **UI 与外部入口只能发业务入口命令**：原子写命令仅供业务 System 与可组合操作命令内部复用，禁止 UI 直接拼装多条原子写命令。
4. **拆分消息绝不造第二份状态**：字段级写入、局部查询与组合查询操作同一个权威 Model；派生属性只建查询不建独立写命令。
5. **所有消息与输入声明为 `sealed class`**：Command、Query、Input、Event 均为 `sealed class`，禁止 `struct`。

## 3 三层消息职责边界

| 层次 | 典型示例 | 允许职责 | 明确禁止 |
| --- | --- | --- | --- |
| **L1 业务入口命令（Entry Command）** | `MoveBoardCommand`、`StartNewRunCommand`、`ApplyRulesCommand`、`RequestBoardSnapshotCommand` | UI 与控制台唯一允许发送的入口；**职责仅限将请求路由给对应业务 System**（环境准入等业务判断均放 System 内，确保统一产出拒绝结果与 Trace） | 直接访问 Model、自己编排多步业务、静默吞掉拒绝 |
| **L2 可组合操作命令（Operation Command）** | `MergeBoardCommand`、`SpawnTileCommand`、`ConsumeMoveCommand`、`ResetBudgetCommand` | 封装「读 → 调纯领域算法 → 原子写」的可复用步骤，返回结构化结果；仅在跨系统复用或需独立 Trace 时建立 | **发布领域事件**、自行触发其他业务分支、充当外部入口 |
| **L3 原子写命令与查询（Atomic Command / Query）** | `SetRemainingMovesCommand`、`SetBoardCellCommand`、`ReplaceBoardCellsCommand`、`GetBoardSnapshotQuery` | **唯一允许直接访问 Model 的层**；经 Model 受控方法完成单步读写并保护返回值所有权 | 编排业务流程、发布事件、返回 Model 内部可变引用 |

## 4 写入完整性与读取一致性

- **字段级写入与整体写入并存**：独立字段拆单字段命令；存在不可分割结构不变量的关联字段（如尺寸与格子数组、整盘替换）保留整体原子写命令，不强行拆出非法中间态。
- **局部查询与一致快照并存**：单值需求直接返回标量或值对象；跨多字段要求同一时刻一致性的组合视图（如盘面 + 剩余次数 + `StateVersion`），必须在同一执行门租约内一次性读取，严禁门外串联多个小查询拼装对外快照。

## 5 统一操作动词词典与目录组织

| 动词 | 精确语义 | 说明 |
| --- | --- | --- |
| `Set` | 写入调用方给定的明确目标值 | 接收布尔目标值的全屏命令应叫 `SetFullscreenCommand` 而非 `ToggleFullscreenCommand` |
| `Toggle` | 读取当前布尔状态并取反（无目标值入参） | — |
| `Reset` | 恢复到已定义的默认或初始值 | — |
| `Consume` / `Add` | 按业务语义增减资源或预算 | — |
| `Apply` | 将已有设置、规则或配置应用到目标作用域/引擎 | 与「写入 Model 目标值」明确区分 |
| `Request` | 发起只读快照交付或显式异步请求 | 不伪装为写操作 |

目录组织固定按领域拆分，每生产消息类型独立文件且类名自带领域对象（脱离目录亦可辨识）：

```text
scripts/cqrs/<domain>/
    command/ (input/, result/)
    query/   (input/, result/)
    events/
```

## 6 常见反例与验收清单

### 常见反例

- 在入口命令 `SetRulesCommand` 中直接 `if (!IsDev) return;`，导致非开发环境静默返回、无拒绝回执也无 Trace。
- UI 按钮回调里依次发送 `ResetCellsCommand`、`ResetBudgetCommand`、`SpawnTileCommand`，把业务编排泄到表现层。
- 可组合操作命令 `MergeCommand` 写完盘面就发一次 `BoardChangedEvent`，随后 `MoveSystem` 生成完又发一次，引起界面双闪。

### 验收清单

- [ ] 静态守卫断言全部 Command、Input、Query、Event 均为 `sealed class`。
- [ ] 仅原子 Command / Query 直接访问 Model；入口命令不绕过 System 写 Model。
- [ ] 操作命令与原子写命令零发布领域变化事件；组合快照在执行门内生成不可变投影。
