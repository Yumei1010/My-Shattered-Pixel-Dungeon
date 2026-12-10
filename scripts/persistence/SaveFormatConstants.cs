namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 本项目稳定边界存档的版本与默认槽位常量（无 Godot 依赖）。
/// SchemaVersion=2 起包含完整 HeroBelongings（武器/护甲/20 格背包/单局类型鉴定表）与装备地面物。
/// </summary>
public static class SaveFormatConstants
{
    public const int CurrentSchemaVersion = 2;
    public const string RuleVersion = "spd-v4.0.3-m3-v1";
    public const string DefaultSlotId = "slot_1";
    public const string SaveDirectoryEnvVar = "SPD_SAVE_DIR";
}
