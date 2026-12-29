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
        var banner = _uiLayer.GetNode<Control>("Banner");
        var scroll = Put(_welcome, new ScrollContainer
        {
            Name = "WelcomeText",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        }, 0, 0, 300, 80);
        var text = Rich(scroll, message);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        float lineWidth = text.GetParsedText().Split('\n').Max(line => MenuWidgets.Font.GetStringSize(line, fontSize: 6).X);
        float messageWidth = Math.Min(300, Mathf.Ceil(lineWidth) + 2);
        var enter = Btn(_welcome, "WelcomeContinue", _fresh ? "" : T(prefix + "continue"),
            0, 0, _fresh ? 232 : 115, 20, () => AcceptWelcome(false));
        Button? changes = null;
        if (_fresh)
            WelcomeCaption(enter, "enter", T("scenes.titlescene.enter"));
        else
        {
            changes = Btn(_welcome, "WelcomeChanges", "", 0, 0, 115, 20, () => AcceptWelcome(true));
            WelcomeCaption(changes, "changes", T("scenes.titlescene.changes"));
        }

        void Layout()
        {
            var size = _welcome.Size;
            // 横版欢迎页按标题区底部定位入口。窄窗和三倍缩放时不能沿用固定屏高比例。
            float topRegion = Math.Max(banner.Size.Y - 6, size.Y * .45f);
            float y = Mathf.Round(Math.Min(topRegion + 60, size.Y - 24));
            enter.Position = new(Mathf.Round(size.X / 2) - 116, y);
            if (changes != null) changes.Position = enter.Position + new Vector2(116, 0);
            float width = Math.Min(size.X - 20, messageWidth);
            float top = Mathf.Ceil(banner.Position.Y + banner.Size.Y) + 2;
            float space = Math.Max(1, y - top - 2);
            float height = Math.Min(space, text.GetContentHeight() + 3);
            scroll.Size = new(width, height);
            scroll.Position = new(Mathf.Round((size.X - width) / 2), top + Mathf.Floor((space - height) / 2));
        }
        _welcome.Resized += Layout;
        text.Resized += Layout;
        Layout();
    }

    private static void WelcomeCaption(Button button, string icon, string caption)
    {
        const float gap = 2;
        const float iconSize = 14;
        var font = SpdTypography.DialogFont(9);
        float width = Math.Min(button.Size.X - iconSize - gap, Mathf.Ceil(font.GetStringSize(caption, fontSize: 9).X) + 2);
        float left = Mathf.Floor((button.Size.X - width - iconSize - gap) / 2);
        Art(button, icon, left, 3, iconSize);
        Text(button, caption, left + iconSize + gap, 0, width, button.Size.Y, font: font);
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
