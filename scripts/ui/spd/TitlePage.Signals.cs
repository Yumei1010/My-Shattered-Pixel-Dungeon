using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private SceneTreeTimer? _exitTimer;
    private Control _libraryRow = null!;
    private readonly List<(Button Button, Action Handler)> _bindings = [];
    private readonly List<(Label Caption, string Key, Font? LocalFont)> _captions = [];

    private void BindMenu()
    {
        _libraryRow = _uiLayer.GetNode<Control>("%Library");
        Bind("%PlayButton", OnPlayPressed, "enter");
        Bind("%RankingsButton", OnRankingsPressed, "rankings");
        Bind("%JournalButton", OnJournalPressed, "journal");
        Bind("%NewsButton", OnNewsPressed, "news");
        Bind("%SettingsButton", OnSettingsPressed, "settings");
        Bind("%ChangesButton", OnChangesPressed, "changes");
        Bind("%AboutButton", OnAboutPressed, "about");
        Bind("%ExitButton", OnExitPressed);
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
        button.Pressed += handler;
        _bindings.Add((button, handler));
    }

    private void UnbindMenu()
    {
        if (_exitTimer != null)
        {
            _exitTimer.Timeout -= FinishExit;
            _exitTimer = null;
        }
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

    private void OnExitPressed()
    {
        if (_exitTimer != null) return;
        if (!_musicPlayer.Playing)
        {
            FinishExit();
            return;
        }

        _uiLayer.ProcessMode = ProcessModeEnum.Disabled;
        _musicPlayer.Stop();
        // Stop 由混音线程消费。为停止和释放各留一轮混音，驱动挂起时也能退出。
        double period = AudioServer.GetTimeSinceLastMix() + AudioServer.GetTimeToNextMix();
        _exitTimer = GetTree().CreateTimer(Math.Clamp(2 * period, 0.05, 0.25), ignoreTimeScale: true);
        _exitTimer.Timeout += FinishExit;
    }

    private void FinishExit() => GetTree().Quit();

    private void OnFadePressed()
    {
        if (_uiState != TitleUiState.Visible)
            return;
        SpdUiAudio.PlayClick(this);
        SetUiHidden(true);
    }
}
