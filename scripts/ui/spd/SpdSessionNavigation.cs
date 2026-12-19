namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端页面间的纯 UI 导航上下文（传递目标存档槽、英雄展示项与自定义种子，不替代 RunModel 权威状态）。
/// </summary>
public static class SpdSessionNavigation
{
    public const string TitlePagePath = "res://scenes/ui/spd/title_page.tscn";
    public const string HeroSelectPagePath = "res://scenes/ui/spd/hero_select_page.tscn";
    public const string DungeonPagePath = "res://scenes/ui/spd/dungeon_page.tscn";
#if DEBUG
    public const string AssetPreviewPagePath = "res://scenes/ui/dev/asset_preview/asset_preview_page.tscn";
    public const string ProjectPagePath = "res://scenes/ui/page/project_page/project_page.tscn";

#endif
    public static string SlotId { get; set; } = persistence.SaveFormatConstants.DefaultSlotId;
    public static SpdHeroDefinition SelectedHero { get; set; } = SpdHeroCatalog.Default;
    public static string CustomSeedInput { get; set; } = string.Empty;
    public static long? LastStartedSeed { get; set; }
}
