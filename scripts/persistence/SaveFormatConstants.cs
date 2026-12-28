namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 本项目稳定边界存档的版本与默认槽位常量（无 Godot 依赖）。
/// SchemaVersion=6 新增楼层生成状态，保留法杖充能与鉴定进度、双戒指装备槽、单局药水/卷轴/戒指识别表与快捷槽绑定。新存档写入 6 格，旧版 7 格按绑定内容迁移。
/// </summary>
public static class SaveFormatConstants
{
    public const int CurrentSchemaVersion = 6;
    public const string RuleVersion = "spd-v4.0.3-m3-v4";
    public const string DefaultSlotId = "slot_1";
    public const string SaveDirectoryEnvVar = "SPD_SAVE_DIR";
}
