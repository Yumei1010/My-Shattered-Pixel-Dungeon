# 架构验证索引

按[地牢选型](project-profile.md)定位证据。下表记录静态核对到的入口和用例。执行结论见[验收报告](../acceptance/README.md)。新增场景仅为提案。

| 规范 | 生产入口 | 已有用例或待补场景 |
| --- | --- | --- |
| [互斥与重入](../framework/02-execution-and-data/02-operation-gate-and-concurrency.md) | [RunOperationGate](../../scripts/system/run/RunOperationGate.cs) | [CT04](../../tests/managed/run/RunContractDispatcherTests.cs) 核对并发串行和嵌套请求。[操作边界](../../tests/managed/run/RunOperationBoundaryTests.cs)覆盖事件触发新请求。两者不证明 FIFO。 |
| [部分写入](../framework/02-execution-and-data/03-failure-recovery-results-and-cancel.md) | [RunOperationScope](../../scripts/system/run/RunOperationScope.cs) | [失败用例](../../tests/managed/run/RunMutationFailureTests.cs)覆盖写后故障与版本耗尽。 |
| [随机恢复](../framework/02-execution-and-data/06-deterministic-random-streams.md) | [RandomModel](../../scripts/model/random/RandomModel.cs) | [随机集成](../../tests/managed/random/RandomSessionIntegrationTests.cs)覆盖写后封锁、安全点续跑和装饰流隔离。 |
| [投影交付](../framework/03-ui-and-presentation/01-ui-event-driven-and-sync-modes.md) | [DungeonPage](../../scripts/ui/spd/DungeonPage.cs) | 按 [FAST-001](../work-packages/FAST-001-view-consistency.md)检查退出后回调、同版本头与内容、迟到反馈。 |
| [设置重试](../framework/02-execution-and-data/04-data-classification-config-and-settings.md) | 候选策略，待确认保留目标还是回退 | 保留目标时，第一次应用失败、第二次同值成功、第三次同值跳过。检查一次目标变更和两次应用。 |
| [保存顺序](../framework/02-execution-and-data/05-save-load-savepoints-and-migrations.md) | [RunPersistenceSystem](../../scripts/system/persistence/RunPersistenceSystem.cs) | [存档用例](../../tests/managed/persistence/RunPersistenceTests.cs)。提议让旧写入晚于新写入结束，检查正式槽位保留新内容。跨局重复此例，避免误用局内版本排序。 |

新增验收证据时，记录被测提交、生产入口、故障注入点、期望事件顺序和报告链接。状态变化、请求回执、可重试操作分别断言。
