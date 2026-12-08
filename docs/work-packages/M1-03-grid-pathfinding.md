# M1-03：网格、地形标志与反向距离图

**状态：Planned，依赖 R-001 的 PATH 参考组与 M1-01 验收。主执行者：Gemini neon。** 默认在随机包后分包推进；另行分派并行实现时必须冻结接口和不重叠路径，禁止同时改共享接线。

## 输入与范围

研究 S13 / S14 / S16 / S18 以及 [世界契约](../contracts/simulation-and-world.md)。允许 `scripts/world/grid/`、`scripts/world/pathfinding/`、最小 `model/world` 数据和对应测试。模块接线与共享 DTO 只能按已冻结表实施。

不实现 UI、Actor AI、自动行走、逃跑、多目标路径、全房间生成或所有 Blob。相应重载保持未实现状态，不创建返回固定值的占位入口。

## 目标

- 行优先坐标转换、有效索引/内部格子校验、两种距离与邻居次序。
- 固定 Terrain ID 与各独立标志，明确关闭门同时 solid/passable 的含义。
- 地图边框规则与已支持局部修改；Trap/Blob 等未接入部分准确标明，不假装全部 flags 修饰已覆盖。
- 反向 BFS 的单目标 Find/next step/distance；保留原方向扫描和低层起终点规则。
- 结果区分 already-there / no-path / invalid-input，返回值映射在接口表中固定。
- 多实例、不同尺寸地图和历史结果互不污染；不用单个全局静态数组作为隐式单地图上下文。

## 必须验收

GRID-01–03、PATH-01–05；GRID-03 中尚需 Trap/Blob 的部分明确挂起，不把它们标通过。对照路径完整序列和下一步，验证重复查询无残留、边界不跨行以及对角规则。

拒收：改 A*、不同对角代价、加入未授权 corner-cut 限制、只测最短长度、公开可变内部 distance 数组、在视图决定通行性。

交付中列出每个 flags 修饰支持子集与未实现项，为 M1-05 / 06 和未来角色移动包提供明确边界。
