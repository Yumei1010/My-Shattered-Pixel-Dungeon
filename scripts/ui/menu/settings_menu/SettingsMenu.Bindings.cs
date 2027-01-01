using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

public partial class SettingsMenu
{
    private void OpenBindings()
    {
        const string prefix = DesktopBindings.Prefix;
        var layer = MenuLayer.Open(_host, "KeyHelp");
        var original = DesktopBindings.Copy();
        var draft = DesktopBindings.Copy();
        var panel = layer.PanelView("settings/key_bindings");
        layer.Mount(panel);
        Caption(panel, "Action", T(prefix + "ttl_action"), dialog: true);
        for (int i = 0; i < 3; i++)
            Text(panel, T(prefix + "ttl_key" + (i + 1)), 60 + 26 * i, 6, 26, 16, 6);
        var scroll = panel.GetNode<ScrollContainer>("Bindings");
        var rows = Rows(scroll);
        var labels = new Dictionary<string, Label[]>();
        void RefreshRows()
        {
            foreach (var binding in DesktopBindings.Actions)
            {
                for (int i = 0; i < 3; i++)
                {
                    var key = draft[binding.Id].ElementAtOrDefault(i);
                    var label = labels[binding.Id][i];
                    label.Text = DesktopBindings.Label(key);
                    label.GetParent<Button>().TooltipText = binding.Caption + " · " + label.Text;
                    // 只高亮本次改动，空键位用较暗的对应颜色。
                    bool changed = original[binding.Id].ElementAtOrDefault(i) != key;
                    label.Modulate = key == Key.None ? new Color(changed ? "888822" : "888888") :
                        changed ? SpdUiAtlas.TitleGold : Colors.White;
                }
            }
        }
        foreach (var action in DesktopBindings.Actions)
        {
            var row = UiScenes.Add<Control>(rows, "component/settings/binding_row");
            var name = Caption(row, "Action", action.Caption);
            name.TooltipText = action.Caption;
            labels[action.Id] = new Label[3];
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var button = row.GetNode<Button>($"Key{i}");
                button.Name = $"Bind_{action.Id}_{i}";
                BindButton(button, () => EditBinding(action, draft, n, RefreshRows));
                labels[action.Id][i] = Caption(button, "Value", "");
            }
        }
        RefreshRows();
        var reset = Btn(panel, "DefaultBindings", T(prefix + "default"), 6, 0, 135, 16, () =>
        {
            draft = DesktopBindings.Defaults();
            RefreshRows();
        }, "red_button");
        var save = Btn(panel, "SaveBindings", T(prefix + "confirm"), 6, 0, 67, 16, () =>
        {
            if (!DesktopBindings.Load(draft)) throw new InvalidOperationException("Invalid input mapping.");
            DesktopPreferences.Save();
            layer.Close();
        }, "red_button");
        var cancel = Btn(panel, "CancelBindings", T(prefix + "cancel"), 74, 0, 67, 16, layer.Close, "red_button");
        void Layout()
        {
            float h = Math.Min(51 + 13 * DesktopBindings.Actions.Length, layer.Surface.Size.Y - 8);
            panel.Size = new(147, h);
            panel.Position = ((layer.Surface.Size - panel.Size) / 2).Round();
            scroll.Size = new(135, h - 61);
            reset.Position = new(6, h - 39);
            save.Position = new(6, h - 22);
            cancel.Position = new(74, h - 22);
        }
        layer.Surface.Resized += Layout;
        Layout();
    }

    private void EditBinding(DesktopBindings.Binding action, Dictionary<string, Key[]> draft, int slot, Action refresh)
    {
        const string prefix = "windows.wndkeybindings$wndchangebinding.";
        var layer = MenuLayer.Open(_host, "ChangeBinding");
        var panel = layer.PanelView("settings/change_binding");
        layer.Mount(panel);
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
            DesktopBindings.Change(draft, action.Id, slot, candidate);
            refresh();
            layer.Close();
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
        Btn(panel, "CancelBinding", T(prefix + "cancel"), 74, 77, 67, 16, layer.Close, "red_button");
        layer.CaptureKey = key => { if (DesktopBindings.IsAssignable(key)) Capture(key); };
        panel.Size = new(147, 99);
        void Center() => panel.Position = ((layer.Surface.Size - panel.Size) / 2).Round();
        layer.Surface.Resized += Center;
        Center();
    }
}
