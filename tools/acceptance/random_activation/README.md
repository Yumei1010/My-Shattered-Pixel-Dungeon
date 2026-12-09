# 随机激活参考与编译门槛

`reference.py` 是 Codex 的验收准备工具，使用固定原版 Random.java 公共调用组合核对楼层 seed 与四个 Float 边界。没有编译整个 Dungeon；43 个 floor / 4 个 Float 向量准确标为 source-derived，推导边界见 [研究说明](../../../docs/research/random-activation.md)。

```powershell
python tools/acceptance/random_activation/reference.py --action verify `
  --source-root E:/project/GitHub/shattered-pixel-dungeon `
  --jdk-path 'C:/Program Files/Eclipse Adoptium/jdk-21.0.13.10002-hotspot'
```

仅显式 `--action generate` 写补充 fixture；verify 在新 artifacts 目录运行并逐字节比较，不写 expected。`--fixture-root` 可用于独立篡改副本。SourceRoot HEAD 与两个源 blob 必须匹配固定值；源仓库不能用作输出目录。工具不下载依赖、不改原版、不改 R-001 数据。

内核实现后运行：

```powershell
dotnet build tests/random_kernel_compile/RandomKernelCompile.csproj
```

该宿主只编译真实 `scripts/world/random/` 与纯值 FloorId，没有 Godot/GFramework 引用。缺少生产内核时故意失败；它不替代托管行为测试。
