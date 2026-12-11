# A-003：下水道地形语义与 Godot TileSet

**状态校正（2026-12-11）：已有地形视觉映射，待原版对照与独立验收。主执行者 Gemini neon，Codex 研究 / 验收。** 后续按[快速计划](../execution/rapid-development-plan.md)收敛。 不因素材已导入而自动 Ready。

## 激活前的规格

Codex 先核对原版 DungeonTileSheet、TerrainTilemap / 墙体层相关实现，以及 Sewer Painter 的对应用法，发布首批 Terrain→visual variant→图集坐标表。包含普通地面、墙、关闭/打开门、入口出口、水；特殊地形未核对的部分保持不支持。

规格必须区分 terrain 规则 ID、图集 cell 和邻接视觉变体；注明地面/墙体/装饰/水的层及最小邻接案例。不能令执行者自行用 Terrain 枚举值当 atlas index。

## 预定交付

- `resource/tile_set/sewers.tres` 和独立映射数据，复用已登记的 sewers / water0 原图。
- 对应的纯视觉映射函数/资源接口和 fixture 驱动验证场景；不读取或写入实际 Run Model。
- 静态拓扑 fixture：走廊、外墙、转角、门、入口/出口、水边。说明不支持的视觉变体。

具体修改路径和接口在激活时冻结；不同时修改 M1 世界模型和生成算法。可在 M1 数值包期间推进，但真实 Level 快照接入留给 M2-03。

## 验收

ASSET-01/02/08；原版表项与 Godot TileSet 对照、邻接变体、边缘/门切换、分层和固定场景截图。先完成源映射和视觉 fixture，再验收实际游戏投影。

拒收：猜测图块、只比较图像大致相似、把未覆盖地形统一画成地板而不标差异、为贴图需要改变规则可走性。
