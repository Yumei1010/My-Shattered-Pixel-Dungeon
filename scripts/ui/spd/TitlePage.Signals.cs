using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private DesktopExit _exit = null!;
    private Control _libraryRow = null!;
    private void BindMenu()
    {
        _libraryRow = _uiLayer.GetNode<Control>("%Library");
        _exit = new DesktopExit(this);
        _uiLayer.ActionRequested += OnMenuAction;
    }

    private void UnbindMenu() => _uiLayer.ActionRequested -= OnMenuAction;

    private void OnMenuAction(string action)
    {
        if (_exit.IsPending || _uiState != TitleUiState.Visible ||
            GetChildren().Any(c => c is MenuLayer or SpdChromeWindow && ((Control)c).Visible)) return;
        // 查询期间以最后一次标题操作为准，避免迟到的摘要把玩家带离设置页。
        _playPending = false;
        switch (action)
        {
            case "enter": OnPlayPressed(); break;
            case "rankings": OnRankingsPressed(); break;
            case "journal": OnJournalPressed(); break;
            case "news": OnNewsPressed(); break;
            case "settings": OnSettingsPressed(); break;
            case "changes": OnChangesPressed(); break;
            case "about": OnAboutPressed(); break;
            case "exit": _exit.Request(); break;
            case "fade": OnFadePressed(); break;
        }
    }

    internal void RefreshMenu()
    {
        _uiLayer.RefreshMenu();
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
