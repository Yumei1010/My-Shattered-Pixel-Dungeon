using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class TitleMenuView : Control
{
    [Signal] public delegate void ActionRequestedEventHandler(string action);

    private readonly List<(Button Button, Action Handler)> _bindings = [];
    private readonly List<(Label Caption, string Key, Font? LocalFont)> _captions = [];

    public override void _EnterTree()
    {
        SpdTypography.ApplyBitmap(GetNode<Label>("VersionLabel"));
        Bind("%PlayButton", "enter");
        Bind("%RankingsButton", "rankings");
        Bind("%JournalButton", "journal");
        Bind("%NewsButton", "news");
        Bind("%SettingsButton", "settings");
        Bind("%ChangesButton", "changes");
        Bind("%AboutButton", "about");
        Bind("%ExitButton", "exit", false);
        Bind("%FadeButton", "fade", false);
    }

    private void Bind(string path, string key, bool hasCaption = true)
    {
        var button = GetNode<Button>(path);
        if (hasCaption)
        {
            var caption = button.GetNode<Label>("%Caption");
            var localFont = caption.HasThemeFontOverride("font") ? caption.GetThemeFont("font") : null;
            _captions.Add((caption, "scenes.titlescene." + key, localFont));
        }
        void Press()
        {
            if (IsVisibleInTree()) EmitSignal(SignalName.ActionRequested, key);
        }
        button.Pressed += Press;
        _bindings.Add((button, Press));
    }

    public override void _ExitTree()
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
    }
}
