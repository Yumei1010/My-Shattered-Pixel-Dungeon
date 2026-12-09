namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端页面间的纯 UI 导航上下文（仅保存当前选中的英雄展示项与界面自定义种子文本，不替代 RunModel 权威状态）。
/// </summary>
public static class SpdSessionNavigation
{
    public const string TitlePagePath = "res://scenes/ui/spd/title_page.tscn";
    public const string HeroSelectPagePath = "res://scenes/ui/spd/hero_select_page.tscn";
    public const string DungeonPagePath = "res://scenes/ui/spd/dungeon_page.tscn";
    public const string AssetPreviewPagePath = "res://scenes/ui/dev/asset_preview/asset_preview_page.tscn";
    public const string ProjectPagePath = "res://scenes/ui/page/project_page/project_page.tscn";

    public static SpdHeroDefinition SelectedHero { get; set; } = SpdHeroCatalog.Default;
    public static string CustomSeedInput { get; set; } = string.Empty;
    public static long? LastStartedSeed { get; set; }
}
