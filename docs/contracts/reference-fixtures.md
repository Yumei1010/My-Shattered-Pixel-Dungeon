# 原版参考数据协议 v1

本协议服务 R-001 以及后续跨语言迁移。它冻结原版可观察行为；产品的输入校验、状态恢复、线程与 Godot 生命周期仍由各实现任务独立验收。正式复刻目标版本的产品决策仍未因此改变。

## 决策与责任

生成、数据和验收分为三个独立入口：`tools/reference/` 实际执行原版并生成文件；`tests/fixtures/upstream/4.0.3/` 保存稳定输入和输出；[独立验收 CLI](../../tools/acceptance/upstream_reference/README.md) 根据保存的输入另行编译调用原版。验收器不复用生成 Suite，也不重写算法。

这样可以分别发现来源漂移、输入登记遗漏、返回值标签错误和执行差异。共享格式可供未来 C# 测试适配器复用；新增适配只处理公开方法和数值编码。当前未实现 C# 适配器，不以这份协议激活 Planned 产品任务。

采用有限的 API 映射和标准库代码生成，保持依赖少、失败可定位；不建立通用脚本引擎。新 API 或 schema 需要新增明确适配和独立审查，未知项必须失败。

## 来源与冻结

- 来源固定为 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`；HEAD 和实际编译的四个 Git blob 都必须匹配。运行参数不能重新指定另一个来源提交。
- 原始源码以二进制 Git blob 导出，保留版权、许可和字节。诊断 stub 仅记录 `reportException`，不能改变算法、私有可见性或规则分支。
- `jvm-executed`、`source-derived`、`project-contract` 分开登记。当前已执行数据由只支持 `jvm-executed` 的验收器检查；后两类不能替代实际原版输出。
- caseId 在版本内唯一，冻结提交和 manifest 都是依赖依据。改动公共工具后复验全部组；更新 expected 必须显式 generate 和重新验收。

## 调用与数值

| 组 | 完整输入 | 比较依据 |
| --- | --- | --- |
| RNG | `input.programs`：具名、有序程序；每条含唯一 callId、API 全签名、字面参数；基线/探针程序也明确登记 | `expected.results` 按 callId 对应；顺序消费、long 精确值、Float 原始位 |
| PATH | `input.maps` 登记本例全部地图；`input.calls` 记录 setMapSize/find/getStep 顺序、mapId、端点 | 路径/null、getStep、每次成功 find/getStep 的完整工作区快照；初始化和预期异常不保存快照 |
| FOV | API、参数次序、mapId、源点、半径、blocking 推导和输出数组初值 | 完整可见位图；计数仅为辅助观测 |

long/seed 使用十进制字符串和 16 位十六进制；Float 使用 8 位 `bitsHex32`，文本仅作诊断。不能经 JSON double 中转。路径 null、空路径和项目的 AlreadyAtTarget 结果必须区分。

非确定 generator 只冻结明确的区间/隔离性质，数值标为未记录；不能冻结一次偶然采样。RNG 拒绝次数是公开探针值推导的观测，不是原版 API 返回值或可恢复状态计数器。

是否允许 `nondeterministic` 由输入程序的随机栈归属及 boolean 路由参数决定，不能由 expected 自行声明。seeded 上下文的数值必须冻结并精确比较；未知初始状态或未知签名不采用默认解释。

## 原版事实与产品语义

- PATH 的工作区会在找到 from 后提前停止；`distance[from]` 可能被重复覆盖，不能用来当作路径长度。from==to 在清理工作区前返回，保留旧值；不可达搜索会重建部分场。
- 18 个带墙外圈案例提供常规迁移依据。`path.open-border-*` 和 `path.all-passable-queue-overflow-7x7` 是底层边界/失败探针；它们不授权本项目网格入口接受无墙外圈地图，也不要求 C# 复制数组溢出。
- M1-03 激活时须明确哪些返回值映射原版工作区，哪些属于项目新增距离 API。不能无说明把部分工作区解释为全图最短距离。
- FOV 只证明 ShadowCaster 基础投射；失明、烟幕、职业/天赋和 mapped/visited 业务仍待后续包。

`expected.assertions` 为标注的推导观测。独立验收比较实际 API 结果，并按各包核对必要观测；不得以一个布尔标记或通过数量代替行为证据。

## 失败与交付

verify 始终只读。篡改 expected、input、来源摘要或 raw 后，即使重新计算 manifest，也必须定位失败且不改写文件。失败记录至少包含 caseId/callId 或文件/行、expected/actual 与实际退出码；临时路径、时间和环境日志保留在 artifacts，不混入稳定数据。

参考数据验收只解除相应样本前置；M1-02/03/05 的 API、项目新增防御、C# 生产行为与集成仍需按任务包激活、实现和独立验收。
