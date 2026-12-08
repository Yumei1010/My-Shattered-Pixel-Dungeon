# M1-01：单局身份、状态与共享契约

**状态：Rework（R1 复检）。主执行者：Gemini neon。验收：Codex。** 2026-12-08 对 `f5de233` 复检，F1 / F3 / F5 已关闭，故障封锁仍有 R2-01 / R2-02，见[最新复检报告](../acceptance/reports/M1-01-f5de233.md)及[首轮记录](../acceptance/reports/M1-01-88a88cd.md)。共享接口以 [v1 表](../contracts/shared-api-v1.md) 为准，未冻结生产增量。本包不依赖 R-001 数值样本。

## 目的与边界

把 [迁移约定](../contracts/README.md) 中的身份、状态归属和消息信封落实为最小可用类型，为并行算法包提供共同接口。不是完整新局玩法，也不增加可玩的英雄/地图。

按 v1 表落实共享类型的路径/签名、单局生命周期、快照头、操作串行化与内部命令边界；交付时列出状态转移和操作表供验收，不能由两个执行者各自定义不同版本。R-001 仅为后续数值算法提供对照，不作为身份/请求类型的硬前置。

本包落实生命周期的受控方法和守卫：NoRun→Starting、Starting→Active、Active→Transitioning→Active、活动局→Ended/Faulted；Ended/Faulted 不能用旧 RunId 恢复 Active，重开使用新身份。Active 的实际世界/角色准备由 M2 开局协调器保证，本包不向 UI 暴露“空模型即开局成功”的入口。通过纯 Model fixture 验证转换，不为填补依赖生成假地图/英雄。

## 计划产物

| 内容 | 路径 / 要求 |
| --- | --- |
| RunId、ActorId、FloorId、RequestId、ActionId、revision | `scripts/model/` / 对应 CQRS DTO 路径按接口表固定；不可放 Godot 类型 |
| 单局生命周期状态 | `scripts/model/run/`；新建、继续、关闭的身份边界明确 |
| 请求结果/快照信封 | `scripts/cqrs/run/`；不可变，失败类型和关联字段清楚 |
| 串行外部操作入口 | `scripts/system/run/`，不串行化每个嵌套原子命令造成自锁 |
| 生产模块接线 | 仅明确授权的 `scripts/module/` 文件，其他包不得同时改 |
| 测试 | `tests/.../run/`，复用真实 GFramework 分发验证 |

不得顺手重写 ProjectPage、替换旧 M0 演示、升级 GFramework 或引入 ECS。不得一次性生成 inventory/AI/Boss 的占位模型。

## 行为要求

- 新局使用新 RunId；继续恢复身份，重开使旧请求/完成失效。
- 只有模型受控入口写权威状态；快照既不别名 Model，也不能被订阅者互相污染。
- 查询不改变 revision、不触发变化通知；拒绝请求有确定结果，状态变化通知不能伪造。
- 测试两个外部请求交错与内部嵌套请求，确认执行次序及不自锁；不用 UI 按钮禁用来证明串行性。
- 部分失败按约定进入可诊断故障状态，不假定事务回滚。

## 验收与交付

必须 CT-01–05；既有 M0 托管测试和原生启动保持可运行。提交精确接口表落实差异、状态转移测试、实际命令和日志，供 Codex 冻结后续依赖。

接口差异先登记并由 Codex 修订规格；本包验收后解锁引用这些契约的后续任务，不能据此宣布 M1 完成。
