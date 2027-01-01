// Shattered Pixel Dungeon 4.0.3 (0fbf411d), WelcomeScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private RequestId? _profileRequest;
    private WelcomeView? _welcome;
    private bool _fresh;
    private bool _readyForMenu;

    private void OnProgressReady(PlayerProgressReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree()) return;
            if (message.RunId == null && message.RequestId == _profileRequest)
            {
                _profileRequest = null;
                SpdSessionNavigation.Progress = message.Progress;
                if (message.Diagnostic != null) GD.PushWarning(message.Diagnostic);
                FinishLoading();
            }
            else if (message.RunId == null && _reading.Remove(message.RequestId))
            {
                var previous = SpdSessionNavigation.Progress;
                SpdSessionNavigation.Progress = message.Progress with { ReadPages = previous.ReadPages | message.Progress.ReadPages };
                if (message.Diagnostic != null) GD.PushWarning(message.Diagnostic);
            }
            else if (message.RunId != null && message.RequestId == _loadRequestId)
            {
                SpdSessionNavigation.Progress = message.Progress;
                if (message.Diagnostic != null) GD.PushWarning(message.Diagnostic);
            }
        }).CallDeferred();
    }

    private void FinishLoading()
    {
        if (_readyForMenu || _pendingSlots.Count != 0 || _profileRequest != null) return;
        _readyForMenu = true;
        var progress = SpdSessionNavigation.Progress;
        _fresh = DesktopPreferences.LastVersion == 0 && _slots.Count == 0 &&
            progress.Rankings.Length == 0 && progress.Pages == 0 && progress.Badges == 0;
        if (_fresh || DesktopPreferences.LastVersion != 0 && DesktopPreferences.LastVersion != DesktopPreferences.CurrentVersion)
        {
            _playPending = false;
            ShowWelcome();
            return;
        }
        if (DesktopPreferences.LastVersion == 0) DesktopPreferences.Acknowledge(false);
        var destination = SpdSessionNavigation.AfterRun;
        SpdSessionNavigation.AfterRun = SpdSessionNavigation.Destination.Title;
        if (destination == SpdSessionNavigation.Destination.Rankings)
        {
            OnRankingsPressed();
            return;
        }
        if (destination == SpdSessionNavigation.Destination.Restart && _slots.Count < SlotIds.Length)
        {
            SpdSessionNavigation.PreselectHero = true;
            StartNewAdventure();
            return;
        }
        if (!_playPending) return;
        _playPending = false;
        EnterDungeonMenu();
    }

    private void ShowWelcome()
    {
        foreach (var child in _uiLayer.GetChildren().OfType<Control>()) child.Visible = child.Name == "Banner";
        _welcome = UiScenes.Add<WelcomeView>(_uiLayer, "menu/title_menu/welcome");
        _welcome.Accepted += AcceptWelcome;
        _welcome.Bind(_uiLayer.GetNode<Control>("Banner"), _fresh);
    }

    private void AcceptWelcome(bool changes)
    {
        if (_welcome == null) return;
        DesktopPreferences.Acknowledge(_fresh);
        _welcome.Hide();
        _welcome.QueueFree();
        _welcome = null;
        if (_fresh)
        {
            StartNewAdventure();
            return;
        }
        foreach (var child in _uiLayer.GetChildren().OfType<Control>())
            if (!child.IsQueuedForDeletion()) child.Show();
        if (changes) OnChangesPressed();
    }
}
