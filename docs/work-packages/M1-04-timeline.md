# M1-04：Actor 时间线与暂停边界

**状态：Planned。** M1-01 的会话 / 动作基础已在 `81083e3` 验收；本包仍等待随机接口激活冻结，不将共享基础通过等同为本包 Ready。

主执行者：Gemini neon；Codex 独立验收调度与生命周期，DeepSeek 可按分派补充边界证据。

## 输入与范围

完整读 S04，结合 S05 / S09 / S25 和 [时间线契约](../contracts/simulation-and-world.md)。允许 `scripts/simulation/`、`model/actor`、`model/simulation`、对应 CQRS 与测试；共享文件按协调表修改。

本包使用最小的可编程 Actor 行为用于验证生产调度器，不实现完整 Hero/Mob/Buff 体系，也不挂接真实动画或发明攻击结算位置。

## 必须实现

1. 时间升序 / 优先级降序 / 本项目稳定注册序号的排序。
2. 注册、重复注册、延迟加入、移除、ID 恢复与冲突策略；clear 与 reset 的不同范围。
3. spend / spendConstant / postpone、冷却和整点修正规则；fixTime 的相对状态保持。
4. 显式运行、等待输入、等待表现、结束、异常状态；无输入不推进也不忙转。
5. 动作完成/取消身份检查、重复去重、旧局失效与确定终态。
6. 处理中增删 Actor、英雄结束/死亡中止、步数预算与合法零代价序列。
7. 无进展循环的可诊断保护；保护触发不写成正常动作成功。

## 验收

TURN-01–09、CT-01/02/04/05。用真实生产调度器运行脚本化行动，记录 ActorId、time、priority、ActionId、结果和当前阶段；期望基于源码事实或 project-contract 区分。

不要求在 JVM 上制造原版未定义的完全同键固定顺序。必须测试不同 pump 预算、重开/保存恢复和 pending 表现回调导致的潜在死锁。

拒收：把 `_Process(delta)` 当规则时钟、英雄一轮再遍历所有怪物、bool 混用成功/等待/失败、通过 sleep 等节点动画而阻塞主线程、重复完成导致二次执行。
