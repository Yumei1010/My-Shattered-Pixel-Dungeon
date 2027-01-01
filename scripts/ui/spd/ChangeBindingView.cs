using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class ChangeBindingView : Panel
{
    [Signal] public delegate void ConfirmedEventHandler(long key);
    [Signal] public delegate void CancelRequestedEventHandler();
    internal Action<Key> CaptureKey { get; private set; } = null!;

    internal void Bind(Control surface, DesktopBindings.Binding action, Dictionary<string, Key[]> draft, int slot)
    {
        const string prefix = "windows.wndkeybindings$wndchangebinding.";
        var panel = this;
        string[] names = ["desc_first", "desc_second", "desc_third"];
        string Format(string key, string label) => T(prefix + key).Replace("%s", label);
        var prompt = BindBody(panel.GetNode<RichTextLabel>("Prompt"), Format(names[slot], action.Caption));
        var current = BindBody(panel.GetNode<RichTextLabel>("Current"),
            "[center]" + Format("desc_current", DesktopBindings.Label(draft[action.Id].ElementAtOrDefault(slot))) + "[/center]");
        var next = BindBody(panel.GetNode<RichTextLabel>("NextBinding"), "");
        var warning = BindBody(panel.GetNode<RichTextLabel>("BindingWarning"), "");
        Key candidate = Key.None;
        var ok = Btn(panel, "ConfirmBinding", T(prefix + "confirm"), 6, 77, 67, 16, () =>
        {
            EmitSignal(SignalName.Confirmed, (long)candidate);
        }, "red_button");
        void Capture(Key key)
        {
            candidate = key;
            next.Text = "[center]" + SpdUiAtlas.FormatSpdMarkupToBbcode(Format("changed_bind", DesktopBindings.Label(key))) + "[/center]";
            var owner = DesktopBindings.Actions.FirstOrDefault(b => draft[b.Id].Contains(key));
            warning.Text = owner == null ? "" : owner == action ? T(prefix + "error") :
                SpdUiAtlas.FormatSpdMarkupToBbcode(Format("warning", owner.Caption));
            warning.AddThemeColorOverride("default_color", owner == action ? Colors.Red : new Color("ff8800"));
            ok.Disabled = owner == action;
            ok.Modulate = ok.Disabled ? Colors.Gray : Colors.White;
        }
        ok.Disabled = true;
        ok.Modulate = Colors.Gray;
        Btn(panel, "Unbind", T(prefix + "unbind"), 6, 60, 135, 16, () => Capture(Key.None), "red_button");
        Btn(panel, "CancelBinding", T(prefix + "cancel"), 74, 77, 67, 16, () => EmitSignal(SignalName.CancelRequested), "red_button");
        CaptureKey = key => { if (DesktopBindings.IsAssignable(key)) Capture(key); };
        panel.Size = new(147, 99);
        void Center() => panel.Position = ((surface.Size - panel.Size) / 2).Round();
        surface.Resized += Center;
        TreeExiting += () => surface.Resized -= Center;
        Center();
    }
}
