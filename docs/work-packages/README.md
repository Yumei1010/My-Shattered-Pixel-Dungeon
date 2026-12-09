# 执行任务队列 v2

**Gemini neon 为主力；DeepSeek 可选支援；Codex 研究、规划与独立验收。** 先读 [主力推进计划](../execution/gemini-neon-plan.md)和[协作协议](../execution/README.md)。A-001 / A-002 / M1-01 已验收；M1-01 通过满足共享身份 / 动作部分前置，其他包仍按各自条件激活。产品入口仍为 M0。

## 当前队列与所有者

| ID | 包 | 主执行者 | 硬前置 / 解锁条件 | 状态 |
| --- | --- | --- | --- | --- |
| A-001 | [首批素材目录与角色动画](A-001-asset-definitions.md) | Gemini neon | 已迁入素材和已发布帧依据 | **[Accepted · 5f08974](../acceptance/reports/A-001-5f08974.md)** |
| R-001 | [原版参考数据与复现工具](R-001-reference-fixtures.md) | DeepSeek（本轮明确授权）；Codex 独立验收 | 固定源码快照与完整执行证据 | **[Accepted · 7e00113](../acceptance/reports/R-001-7e00113.md)** |
| M1-01 | [单局身份与共享契约](M1-01-session-contracts.md) | Gemini neon | v1 共享基础；不等待数值样本 | **[Accepted · 81083e3](../acceptance/reports/M1-01-81083e3.md)** |
| A-002 | [Godot 素材验收台](A-002-asset-preview.md) | Gemini neon | A-001 已验收；不依赖 M1 | **[Accepted · d0f8cfd](../acceptance/reports/A-002-d0f8cfd.md)** |
| A-003 | [下水道地形语义与 TileSet](A-003-sewer-tile-mapping.md) | Gemini neon | A-001；Codex 补齐原版地形视觉映射 | Planned / 研究阻塞 |
| M1-02 | [兼容随机源与状态（父包）](M1-02-random.md) | Gemini neon | 按 A/B 分包验收；父包尚未完成 | A Ready / B Planned |
| M1-02A | [纯随机内核与安全点恢复](M1-02A-random-kernel.md) | **Gemini neon，当前唯一 Ready 实现包** | M1-01 / R-001；random-v1 与补充依据已发布 | **Ready，未实现** |
| M1-02B | [单局 Model/CQRS 接入](M1-02B-random-business.md) | Gemini neon | A Accepted + 本包业务 API 激活 | Planned |
| M1-03 | [网格、地形与距离图](M1-03-grid-pathfinding.md) | Gemini neon | M1-01 / R-001 PATH 已满足；仍待网格/地形/路径接口和支持子集激活 | Planned |
| M1-04 | [Actor 时间线](M1-04-timeline.md) | Gemini neon | 会话 / 动作基础已验收；仍需 M1-02B 业务随机边界及本包 API 激活 | Planned |
| M1-05 | [基础 FOV](M1-05-fov.md) | Gemini neon | R-001 FOV 已满足；仍待 M1-03 | Planned |
| M1-06 | [最小房间与生成](M1-06-level-generation.md) | Gemini neon | M1-02/03/05；Codex 补齐具体生成专题 | Planned / 研究阻塞 |
| M2-* | [首个可玩闭环分解](M2-playable-slice.md) | Gemini neon | 各包 M1 与素材/消息契约依赖 | 尚未发包 |

R-001 已成为 M1-02A 新工作树的祖先，主工作区旧修改仍保留。Gemini neon 当前只领取 M1-02A；[具体提示词](../execution/gemini-m1-02a.md)包含路径和提交要求。A 尚未实现，B 及其他 Planned 包不构成编码授权；M1-04 仍需业务随机边界。真实地图 / 角色 / HUD 仍满足 M2 门槛，A-003 等待视觉映射专题。

数值参考按组交付、按组验收：R-001 可仍处于 Submitted，而某组已有 Codex 明确的 Accepted 结论。下游只引用相应组的冻结 fixture 提交；其他组不得因此提前宣称通过。

## 两条准备线与核心会合

```mermaid
flowchart LR
    A1[A-001 素材定义] --> A2[A-002 独立预览]
    A1 --> A3[A-003 地形映射]
    C[M1-01 共享契约] --> G[M1-02 随机]
    C --> P[M1-03 网格寻路]
    C --> T[M1-04 时间线]
    R[R-001 原版参考] --> G
    R --> P
    R --> V[M1-05 FOV]
    P --> V
    G --> L[M1-06 生成]
    P --> L
    V --> L
    L --> Gate[M1 集成验收]
    T --> Gate
    Gate --> M[M2 真实可玩接线]
    A2 --> M
    A3 --> M
```

素材/共享身份准备无需等待全部 JVM 样本。R-001 是数值对照前置，不是所有工作前的全局锁。A-003 和 M1-06 的研究门槛仍有效，图中依赖箭头不等于已解锁。

## 推荐分配

- Gemini neon 主线：A-001 → A-002 / M1-01 → 随机、网格、FOV、时间线 → 最小生成与地形映射 → M2。
- DeepSeek 可与 A-001 并行处理 R-001；后续只在指定独立路径做参考/边界验证，默认不并改生产代码。
- 只用 Gemini neon：按主力计划接续 R-001，不需要等待另一个模型参与；也不能跳过其技术验收。
- 共享 Model / DTO、Module、主场景、autoload、`.csproj` 和 CI 默认由 Gemini neon 在获准包中串行处理。每包允许范围仍是最终边界。

## 所有包通用规则

- 记录 `git rev-parse HEAD` 和规格提交；不从旧归档开工。
- 原始素材只读，派生定义和场景单独保存；提交时素材校验仍通过。
- 不同执行者使用独立分支/工作树；不覆盖别人的未提交改动。
- 原版与 Bladesmith 只读，无自动账号调用、依赖升级或历史改写。
- 实现交付为 Submitted，只有 Codex 独立验收才能标记 Accepted；没有执行的检查如实写未运行。
- “已登记”“已映射”“预览通过”“业务接入”“原版对照通过”分别记录，不能互相代替。

## 阶段门槛

M1 的参考数据、共享身份、随机、网格、FOV、时间线和最小生成分别验收并在同一基线集成。A-001 / A-002 可更早交付，但不提升玩法阶段；M2 仍要证明输入→业务→事件→表现、死亡重开和存读的完整链路。
