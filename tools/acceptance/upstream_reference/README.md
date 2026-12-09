# 原版参考数据独立验收

这是 Codex 维护的只读验收入口。它读取已冻结的输入程序，独立导出原版 Git blob、生成 Java 直调程序并比较结果；不导入 `tools/reference/java/runner/`，也不包含 RNG、BFS 或阴影投射算法。

## 运行

环境：Windows、Python 3.11+、PowerShell 7、Git、JDK 21；只使用标准库与本机工具，不下载依赖。

```powershell
python tools/acceptance/upstream_reference/verify.py `
  --source-root E:/project/GitHub/shattered-pixel-dungeon `
  --jdk-path 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot'
```

可用 `--fixture-root` 指定待验数据副本，`--artifacts-root` 指定报告父目录。两项默认位于当前仓库；报告目录禁止落入原版或 fixture 目录。

退出码 0 表示整套验收通过，1 表示失败；缺少 CLI 必需参数由 argparse 返回 2。结果写入 `artifacts/acceptance/upstream_reference/<id>/result.json`，附实际 Java 程序、编译/执行输出、每项检查日志。失败会保留现场，不重写输入或期望值。

## 三层保证

1. **来源与格式**：固定 HEAD、四个源码 blob、六份文件的 manifest、唯一 case/call ID、调用与结果归属、long/Float 无损编码、原始输出和位图一致性。按输入 push/pop 追踪 seeded 归属，禁止把确定性结果标为非确定来跳过比较；未知 FOV 初值也直接拒绝。
2. **独立复放**：只根据 `input.programs` / `input.calls` / FOV 参数调用原版 API，比较每条结果、路径、距离快照、完整位图及已登记的非确定值区间性质。诊断 stub 仅收集原版报告的异常；无意外诊断可被忽略。
3. **工具回归**：向两个独立目录生成，要求字节与冻结数据一致；复验原始数据；分别篡改 expected/input/源码摘要/来源分类/raw，并更新 manifest 后仍要求失败且文件不变；错误 HEAD、错误来源参数以及两者配合覆盖也必须拒绝。

生成器每次创建新的短路径编译目录；验收报告单独保存。这个分离避开 Windows Git 的路径长度限制，也避免验收依赖上次编译结果。工具不递归清理任何目录。

## 维护边界

- `verify.py` 负责来源、协议与故障矩阵；`replay.py` 只适配明确支持的公开签名和诊断。
- 当前支持 R-001 / 4.0.3 的 `jvm-executed` 数据。新 schema、来源类别或 API 签名必须明确扩展并审查，不能静默跳过。
- `expected.assertions` 中的推导观测还需按案例核对；本工具的比较数不代表完整游戏、C# 状态恢复、地形合法性或特殊视觉已验收。
- 已知异常探针只证明原版在该输入上发生异常，不授权产品接受这类输入。

数据格式与消费者责任见 [参考数据协议](../../../docs/contracts/reference-fixtures.md)。生成/常规复验入口见 [tools/reference](../../reference/README.md)。
