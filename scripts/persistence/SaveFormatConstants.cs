namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 本项目稳定边界存档的版本与默认槽位常量（无 Godot 依赖）。
/// SchemaVersion=3 包含完整 HeroBelongings、饥饿度、时间线 Buff、投掷武器耐久与怪物黏附飞刀状态。
/// </summary>
public static class SaveFormatConstants
{
    public const int CurrentSchemaVersion = 3;
    public const string RuleVersion = "spd-v4.0.3-m3-v2";
    public const string DefaultSlotId = "slot_1";
    public const string SaveDirectoryEnvVar = "SPD_SAVE_DIR";
}
