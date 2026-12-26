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
    private Control? _welcome;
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
        _welcome = new Control { Name = "Welcome" };
        _uiLayer.AddChild(_welcome);
        _welcome.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        const string prefix = "scenes.welcomescene.";
        string message = _fresh ? T("journal.document.intros.dungeon.body") :
            DesktopPreferences.LastVersion > DesktopPreferences.CurrentVersion ? T(prefix + "what_msg") :
            T(prefix + "patch_intro") + "\n\n" + T(prefix + "patch_bugfixes") + "\n" + T(prefix + "patch_translations");
        var scroll = Put(_welcome, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 0, 0, 300, 80);
        var text = Rich(scroll, message);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var enter = Btn(_welcome, "WelcomeContinue", "", 0, 0, _fresh ? 232 : 115, 20, () => AcceptWelcome(false));
        if (_fresh) Art(enter, "enter", 88, 3, 14);
        Text(enter, T(_fresh ? "scenes.titlescene.enter" : prefix + "continue"), _fresh ? 14 : 0, 0,
            _fresh ? 218 : 115, 20);
        Button? changes = null;
        if (!_fresh)
        {
            changes = Btn(_welcome, "WelcomeChanges", "", 0, 0, 115, 20, () => AcceptWelcome(true));
            Art(changes, "changes", 24, 3, 14);
            Text(changes, T("scenes.titlescene.changes"), 14, 0, 101, 20);
        }

        void Layout()
        {
            var size = _welcome.Size;
            float y = Mathf.Round(size.Y * .683f) - 10;
            float width = Math.Min(size.X - 20, _fresh ? 300 : 232);
            float height = Math.Max(28, y - size.Y * .225f - 36);
            enter.Position = new(Mathf.Round(size.X / 2) - 116, y);
            if (changes != null) changes.Position = enter.Position + new Vector2(117, 0);
            scroll.Size = new(width, height);
            scroll.Position = new(Mathf.Round((size.X - width) / 2), y - height);
            float actual = Math.Min(height, text.GetContentHeight() + 3);
            scroll.Position += new Vector2(0, Mathf.Floor((height - actual) / 2));
            scroll.Size = new(width, actual);
        }
        _welcome.Resized += Layout;
        text.Resized += Layout;
        Layout();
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
