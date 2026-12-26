using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端页面间的纯 UI 导航上下文（传递目标存档槽、英雄展示项与自定义种子，不替代 RunModel 权威状态）。
/// </summary>
public static class SpdSessionNavigation
{
    internal enum Destination { Title, Restart, Rankings }
    internal static Destination AfterRun { get; set; }
    internal static bool PreselectHero { get; set; }
    public const string TitlePagePath = "res://scenes/ui/spd/title_page.tscn";
    public const string HeroSelectPagePath = "res://scenes/ui/spd/hero_select_page.tscn";
    public const string DungeonPagePath = "res://scenes/ui/spd/dungeon_page.tscn";
    // 连续读档复用场景模板，避免销毁旧 HUD 与重新载入共享资源重叠。每次仍实例化新页面。
    private static PackedScene? _dungeonScene;
    internal static PackedScene DungeonScene => _dungeonScene ??= GD.Load<PackedScene>(DungeonPagePath);
#if DEBUG
    public const string AssetPreviewPagePath = "res://scenes/ui/dev/asset_preview/asset_preview_page.tscn";
    public const string ProjectPagePath = "res://scenes/ui/page/project_page/project_page.tscn";

#endif
    public static string SlotId { get; set; } = persistence.SaveFormatConstants.DefaultSlotId;
    public static SpdHeroDefinition SelectedHero { get; set; } = SpdHeroCatalog.Default;
    internal static PlayerProgress Progress { get; set; } = new();
    internal static bool Tutorial => DesktopPreferences.TutorialPending && (Progress.ReadPages & 1) == 0 && Progress.Games == 0;
    internal static bool Unlocked(string hero) => hero == "warrior" ||
        Enum.TryParse<PlayerBadges>(hero, true, out var badge) && Progress.Has(badge);
    public static string CustomSeedInput { get; set; } = string.Empty;
    internal static IReadOnlySet<long> ActiveNaturalSeeds { get; set; } = new HashSet<long>();
    public static long? LastStartedSeed { get; set; }
}
