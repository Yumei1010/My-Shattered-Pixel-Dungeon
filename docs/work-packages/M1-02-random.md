# M1-02：兼容随机源、scope 与恢复

**状态：Planned。M1-01 与 R-001 RNG 组已验收；仍待公共 API、状态恢复及楼层 seed 验收边界激活，不构成编码授权。**

主执行者：Gemini neon；DeepSeek 默认只提供 R-001 参考数据或独立验证，不并改本包生产实现。

## 输入

研究 S01 / S17，读 [随机契约](../contracts/simulation-and-world.md)；使用已冻结的共享身份/状态接口和 R-001 原始 expected。

## 允许范围

`scripts/world/random/` 的纯算法、`scripts/model/random/` 的状态适配、`scripts/cqrs/random/`、对应测试；仅在协调后修改模块接线。最终公共 API 由任务激活时的接口表列明。

禁止依赖 System.Random 充当兼容实现、把 seeded/未 seeded cosmetic 混用、改动参考 expected 或修改本机原版。

## 实现目标

1. 保留 Java Random 序列语义与原版 64 位 seed scramble；覆盖有符号结果、无符号移位、溢出和 nextFloat 位模式。
2. 实现所需 Int/Long/Float/IntRange/NormalIntRange，保留 bound<=0 的“不消费且返回 0”。未授权辅助方法不标完成。
3. scoped 栈可嵌套、异常安全，父/子状态隔离；基础栈错误使用明确项目协议。
4. 导出/恢复全部已支持规则随机状态，标注算法版本；不依赖框架私有反射序列化。
5. 楼层 seed 按 depth + 30*branch 的消费方式核对，不推进父源。
6. 纯音画随机与规则状态隔离；保留可追踪上下文/消费计数，不能用日志计数冒充可恢复状态。

## 必须验收

RNG-01–10、对应 REF 溯源检查。每种 reference API 使用混合调用序列测试，不能只单独测前一个数字。至少验证一次保存状态后长序列继续、恢复后完全重合。

跨语言全地图同 seed、所有 Generator 牌堆和物品选择不属于本包；输出中明确这一区别。交付实现提交、fixture caseId、失败首个索引的 expected/actual 位模式和独立运行命令。
