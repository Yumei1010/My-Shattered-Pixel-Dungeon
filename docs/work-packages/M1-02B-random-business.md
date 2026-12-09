# M1-02B：单局随机状态与 CQRS 接入

**状态：Planned，禁止编码。** 前置：M1-02A 独立验收及本包业务 API 激活。Gemini neon 为实现主力，Codex 后续补契约。

本包承接父 M1-02 尚未实施的职责：

- RandomModel 私有拥有已验收 RuleRandomContext；单局 RunId、root seed 与恢复状态保持唯一归属，不复制可独立写入的随机状态。
- 冻结内部采样命令/快照查询、初始化/恢复/结束边界；复用 RunSessionSystem 串行根操作和身份，不自建第二个串行门。
- 将随机状态写入纳入 mutation/fault/revision 检测；旧局、取消、失败、部分写入和通知顺序独立验证。
- 明确独立 cosmetic provider 及其消费者边界，规则状态/存档不受其消费影响。实际 Godot 音画消费者仍随 M2 验收。
- 验证安全点 CaptureForSave 与业务操作阶段一致，不允许把活动 scope 诊断值当作可恢复存档。

以上均为待细化目标，不是已存在类型或编码授权。允许路径、完整签名、结果事件、错误优先级和验收用例须在 A 通过后由 Codex 发布；未冻结前不批量生成 Model/System/Command/Query 占位类型。

父包仅在 A 与 B 都通过相应验收后关闭；A 的纯算法通过不代表单局接入、存档系统、时间线或 M1 已完成。
