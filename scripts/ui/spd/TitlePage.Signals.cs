using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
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
        SpdUiAudio.PlayClick(this);
        GetTree().Quit();
    }

    private void OnFadePressed()
    {
        if (_uiState != TitleUiState.Visible)
            return;
        SpdUiAudio.PlayClick(this);
        SetUiHidden(true);
    }
}
