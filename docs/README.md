# 项目研究、约定与实施入口

本项目采用以下分工：**Gemini neon 为产品实现主力，DeepSeek 为可选参考/验证支援，Codex 研究原版、维护规格并独立验收。** 默认人工转交；2026-12-09 用户单次授权 CommandCode / DeepSeek 执行 R-001，该授权不扩展到后续任务。

## 阅读顺序

1. [快速开发计划](execution/rapid-development-plan.md)、[实现与验收台账](execution/implementation-status.md)和[当前开工入口](execution/gemini-neon-start.md)：已有下水道与部分 M3 实现；Gemini 当前执行 FAST-001，后续依独立验收解锁。
2. [协作与交付协议](execution/README.md)：如何领取任务、划定改动、提交证据和返工。
3. [原版研究索引](research/README.md)：固定源码基线、已研究主链路和未研究范围；新增[首批素材依据](research/asset-slice.md)。
4. [迁移约定](contracts/README.md)：状态归属、消息、时间、随机、地图、存档与视图契约。
5. [验收规则与用例矩阵](acceptance/README.md)：Codex 如何判断可合入。
6. [任务包队列](work-packages/README.md)：区分素材准备、共享契约与数值依赖，按状态领取。

| 文档 | 用途 |
| --- | --- |
| [开发路线](roadmap.md) | M0–M6 的最终范围与阶段门槛 |
| [当前架构](architecture/README.md) | 架构约定、历史基线与当前实现边界 |
| [开发说明](development.md) | 已验证的构建、托管测试和 Godot 冒烟命令 |
| [来源记录](provenance.md) | 代码、资源及研究版本来源 |
| [重建记录](rebuild.md) | 旧历史和未提交文件的恢复方式 |

## 状态用语

- **源码事实**：在固定提交、具体文件和符号中核对过的行为；不表示已运行原版验证。
- **迁移约定**：本轮给执行者使用的实现边界；若与源码语义有差异必须登记，不能暗改。
- **待决策**：尚不足以承诺的产品或技术行为，相关任务保持阻塞。
- **待执行 / 待验收 / 返工 / 已验收**：分别记录实现和独立验收状态。

2026-12-11 的代码入口已是桌面标题页，存在 M1 / M2 和部分 M3 实现；95 项托管测试与基本 Godot 流程已复跑。后续整包仍缺独立验收，具体边界见[基线复核](acceptance/reports/BASELINE-d815c81-20261211.md)。源码清单、实现提交和测试总数不能代替全量复刻完成证据。
