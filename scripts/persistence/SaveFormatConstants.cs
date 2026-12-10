namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 本项目稳定边界存档的版本与默认槽位常量（无 Godot 依赖）。
/// </summary>
public static class SaveFormatConstants
{
    public const int CurrentSchemaVersion = 1;
    public const string RuleVersion = "spd-v4.0.3-m2-v1";
    public const string DefaultSlotId = "slot_1";
    public const string SaveDirectoryEnvVar = "SPD_SAVE_DIR";
}
