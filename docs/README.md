# 项目文档

[P6 重构准备](work-packages/phases/p6.md)已收尾。下一项是 [P7-01 职责盘点与迁移设计](work-packages/phases/p7.md#p7-01)，从背包选物试点推进 Godot 场景与节点重构。

## 规划与交付

[P5-10 单人复验](acceptance/reports/P5-10.md)通过，P5 已完成 10/10。[P6-01 复核](acceptance/reports/P6-01.md)保留原结论，历史补证不再阻塞 P7。[实测记录](research/p5-10-desktop.md)与[离线复跑](development.md#p5-10-桌面组合复跑)列出当前桌面证据和覆盖边界。

| 要查的问题 | 文档 |
| --- | --- |
| 本阶段做什么、哪些内容延后 | [开发路线](roadmap.md) |
| 哪些任务可以领取、历史规格在哪里 | [任务索引](work-packages/README.md) |
| 哪些功能已有实现、还有哪些差异 | [实现台账](execution/implementation-status.md) |
| 如何开工、交付和复核 | [协作流程](execution/README.md) · [交付模板](execution/submission-template.md) · [交付记录](execution/README.md#交付记录) |
| 如何准备环境、运行测试与截图 | [开发说明](development.md) |
| 哪个提交通过了哪些检查 | [验收规则与报告](acceptance/README.md) · [用例矩阵](acceptance/matrix.md) |

## 研究与设计

| 文档 | 使用范围 |
| --- | --- |
| [原版研究](research/README.md) | 固定版本、源码证据、参考数据与界面对照 |
| [架构约定](architecture/README.md) · [领域契约](contracts/README.md) | 当前实现遵循的状态归属、接口、线程、生命周期与持久化规则 |
| [地牢选型](project/project-profile.md) · [验证索引](project/verification.md) | 对照现行规则、代码与测试，识别待验证的设计 |
| [Godot 与 GFramework 通用组件](components.md) | 分层状态机、行为树、动作队列、补间树与命名频段的使用和测试 |
| [通用架构修订提案](framework/README.md) | 28 篇候选规范。采纳范围以项目现行约定为准 |

## 资源与来源

| 文档 | 用途 |
| --- | --- |
| [素材映射](assets/shattered-slice-usage.md) | 资源 ID、原图和动画的对应关系 |
| [生物序列帧](../resource/animation/README.md) | 扩展生物素材、特殊状态、生成与加载校验 |
| [其余美术素材](../resource/art/README.md) | 物品、界面、地形、背景、特效和全量美术覆盖 |
| [独立特效与材质](../resource/effects/README.md) | 原版粒子/图像效果、动态材质、独立预览及 JVM/渲染验证 |
| [本地化文案](../resource/localization/README.md) | 英语、简繁中文 JSON 存储、转换和校验 |
| [来源记录](provenance.md) | GPL、第三方许可及移植来源 |
| [重建记录](rebuild.md) | 旧版归档和恢复方式 |
