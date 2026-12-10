namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 本项目稳定边界存档的版本与默认槽位常量（无 Godot 依赖）。
/// SchemaVersion=4 包含完整下水道陷阱状态、巨蟹/苍蝇群/粘咕 Boss 状态、楼层封锁与征服标记。
/// </summary>
public static class SaveFormatConstants
{
    public const int CurrentSchemaVersion = 4;
    public const string RuleVersion = "spd-v4.0.3-m3-v3";
    public const string DefaultSlotId = "slot_1";
    public const string SaveDirectoryEnvVar = "SPD_SAVE_DIR";
}
