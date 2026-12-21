using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private DesktopExit _exit = null!;
    private Control _libraryRow = null!;
    private readonly List<(Button Button, Action Handler)> _bindings = [];
    private readonly List<(Label Caption, string Key, Font? LocalFont)> _captions = [];

    private void BindMenu()
    {
        _libraryRow = _uiLayer.GetNode<Control>("%Library");
        SpdTypography.ApplyBitmap(_uiLayer.GetNode<Label>("VersionLabel"));
        Bind("%PlayButton", OnPlayPressed, "enter");
        Bind("%RankingsButton", OnRankingsPressed, "rankings");
        Bind("%JournalButton", OnJournalPressed, "journal");
        Bind("%NewsButton", OnNewsPressed, "news");
        Bind("%SettingsButton", OnSettingsPressed, "settings");
        Bind("%ChangesButton", OnChangesPressed, "changes");
        Bind("%AboutButton", OnAboutPressed, "about");
        _exit = new DesktopExit(this);
        Bind("%ExitButton", _exit.Request);
        Bind("%FadeButton", OnFadePressed);
    }

    private void Bind(string path, Action handler, string? key = null)
    {
        var button = _uiLayer.GetNode<Button>(path);
        if (key != null)
        {
            var caption = button.GetNode<Label>("%Caption");
            var localFont = caption.HasThemeFontOverride("font") ? caption.GetThemeFont("font") : null;
            _captions.Add((caption, "scenes.titlescene." + key, localFont));
        }
        void Press()
        {
            if (_exit.IsPending || !_uiLayer.IsVisibleInTree() || _uiState != TitleUiState.Visible ||
                GetChildren().Any(c => c is MenuLayer or SpdChromeWindow && ((Control)c).Visible)) return;
            // 查询期间以最后一次标题操作为准，避免迟到的摘要把玩家带离设置页。
            _playPending = false;
            handler();
        }
        button.Pressed += Press;
        _bindings.Add((button, Press));
    }

    private void UnbindMenu()
    {
        foreach (var (button, handler) in _bindings)
            button.Pressed -= handler;
        _bindings.Clear();
        _captions.Clear();
    }

    internal void RefreshMenu()
    {
        foreach (var (caption, key, localFont) in _captions)
        {
            caption.Text = MenuWidgets.T(key);
            var font = MenuWidgets.SystemFont ? localFont : MenuWidgets.Font;
            if (font == null)
                caption.RemoveThemeFontOverride("font");
            else
                caption.AddThemeFontOverride("font", font);
        }
        LayoutTitleUi();
    }

    private void OnFadePressed()
    {
        if (_uiState != TitleUiState.Visible)
            return;
        SpdUiAudio.PlayClick(this);
        SetUiHidden(true);
    }
}
