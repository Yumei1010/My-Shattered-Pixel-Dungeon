using System.Text.Json;
using Godot;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 桌面偏好独立于六个游戏槽。仅在进入标题时首次读取，不持久化窗口、焦点或选中页。
internal sealed record DesktopPreferences
{
    internal const int CurrentVersion = 2;
    internal static int LastVersion { get; private set; }
    internal static bool TutorialPending { get; private set; }
    public int Version { get; init; } = CurrentVersion;
    public bool Intro { get; init; } = TutorialPending;
    internal static long? RankingSeed { get; set; }
    public long? CopiedSeed { get; init; } = RankingSeed;

    internal static void Acknowledge(bool intro)
    {
        LastVersion = CurrentVersion;
        TutorialPending = intro;
        Save();
    }

    internal static bool SortByLevel { get; set; } = true;
    public Dictionary<string, Key[]>? Bindings { get; init; } = DesktopBindings.Copy();
    public bool ByLevel { get; init; } = SortByLevel;
    public string Language { get; init; } = MenuWidgets.Language;
    public bool SystemFont { get; init; } = MenuWidgets.SystemFont;
    public int? Zoom { get; init; } = MenuWidgets.PreferredZoom;
    public int? UiScalePercent { get; init; } = MenuWidgets.UiScalePercent;
    public bool Fullscreen { get; init; } = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
    public int Brightness { get; init; } = MenuDisplay.Brightness;
    public int Grid { get; init; } = MenuDisplay.GridLevel;
    public bool Vibration { get; init; } = MenuDisplay.Vibration;
    public int MovementSensitivity { get; init; } = MenuDisplay.MovementSensitivity;
    public int Follow { get; init; } = MenuDisplay.FollowLevel;
    public int ScreenShake { get; init; } = MenuDisplay.ScreenShake;
    public bool MusicMuted { get; init; } = SpdUiAudio.MusicMuted;
    public bool EffectsMuted { get; init; } = SpdUiAudio.SfxMuted;
    public bool BackgroundMusic { get; init; } = SpdUiAudio.BackgroundMusic;
    public float Music { get; init; } = SpdUiAudio.MusicVolumeLinear;
    public float Effects { get; init; } = SpdUiAudio.SfxVolumeLinear;

    private static string? _file;

    internal static void LoadOnce()
    {
        if (_file != null) return;
        var folder = OS.GetEnvironment(SaveFormatConstants.SaveDirectoryEnvVar);
        _file = Path.Combine(string.IsNullOrWhiteSpace(folder) ? OS.GetUserDataDir() : folder, "desktop.json");
        if (!File.Exists(_file)) return;
        // 旧版已写入设置且没有 Version，按回访处理。
        LastVersion = CurrentVersion;
        try
        {
            var settings = JsonSerializer.Deserialize<DesktopPreferences>(File.ReadAllText(_file))
                ?? throw new JsonException("Expected desktop settings.");
            if (settings.Language is "zhs" or "zht" or "eng") MenuWidgets.Language = settings.Language;
            if (!DesktopBindings.Load(settings.Bindings))
                GD.PushWarning("Invalid key bindings. Using defaults.");
            LastVersion = settings.Version;
            TutorialPending = settings.Intro;
            SortByLevel = settings.ByLevel;
            RankingSeed = settings.CopiedSeed is >= 0 and < cqrs.run.DungeonSeed.Count ? settings.CopiedSeed : null;
            MenuWidgets.SystemFont = settings.SystemFont;
            if (settings.Zoom is { } zoom) MenuWidgets.PreferredZoom = Math.Clamp(zoom, 2, 32);
            if (settings.UiScalePercent is { } percent)
                MenuWidgets.UiScalePercent = Math.Clamp(percent, MenuWidgets.MinScalePercent, 100);
            else if (OS.HasFeature("android") && MenuWidgets.PreferredZoom is { } old)
            {
                // 老安装首启会把当时的整倍数（最高 5 倍）写入设置。保留主动缩小的选择。
                var size = DisplayServer.WindowGetSize();
                int previousDefault = Math.Clamp(Math.Min(size.X / 360, size.Y / 200), 2, 5);
                MenuWidgets.UiScalePercent = old >= previousDefault ? 100 : MenuWidgets.ScalePercent(size);
            }
            MenuDisplay.Brightness = Math.Clamp(settings.Brightness, -2, 2);
            MenuDisplay.GridLevel = Math.Clamp(settings.Grid, 0, 3);
            MenuDisplay.Vibration = settings.Vibration;
            MenuDisplay.MovementSensitivity = Math.Clamp(settings.MovementSensitivity, 0, 4);
            MenuDisplay.FollowLevel = Math.Clamp(settings.Follow, 1, 4);
            MenuDisplay.ScreenShake = Math.Clamp(settings.ScreenShake, 0, 4);
            SpdUiAudio.MusicMuted = settings.MusicMuted;
            SpdUiAudio.SfxMuted = settings.EffectsMuted;
            SpdUiAudio.BackgroundMusic = settings.BackgroundMusic;
            SpdUiAudio.MusicVolumeLinear = Math.Clamp(settings.Music, 0, 1);
            SpdUiAudio.SfxVolumeLinear = Math.Clamp(settings.Effects, 0, 1);
            if (!SpdUiAudio.IsHeadless && settings.Fullscreen)
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            GD.PushWarning($"Cannot read desktop settings: {e.Message}");
        }
    }

    internal static void Save()
    {
        if (_file == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var temp = _file + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new DesktopPreferences()));
            File.Move(temp, _file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Cannot save desktop settings: {e.Message}");
        }
    }
}
