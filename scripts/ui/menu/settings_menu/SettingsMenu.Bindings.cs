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
        var panel = Box(layer.Surface, "window", 0, 0, 147, 180);
        layer.Mount(panel);
        Text(panel, T(prefix + "ttl_action"), 6, 6, 54, 16, 9, font: SpdTypography.DialogFont(9));
        for (int i = 0; i < 3; i++)
            Text(panel, T(prefix + "ttl_key" + (i + 1)), 60 + 26 * i, 6, 26, 16, 6);
        var scroll = Put(panel, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 6, 22, 135, 120);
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
            var row = Row(rows, 12);
            var name = Text(row, action.Caption, 0, 0, 53, 12, 6, null, HorizontalAlignment.Left);
            name.ClipText = true;
            name.MouseFilter = MouseFilterEnum.Pass;
            name.TooltipText = action.Caption;
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            labels[action.Id] = new Label[3];
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var button = Btn(row, $"Bind_{action.Id}_{i}", "", 54 + i * 26, 0, 26, 12,
                    () => EditBinding(action, draft, n, RefreshRows), "");
                var value = Text(button, "", 1, 0, 25, 12, 6, null, HorizontalAlignment.Left);
                value.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                value.ClipText = true;
                labels[action.Id][i] = value;
                Put(button, new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 1, 12);
            }
            Put(row, new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 132, 1);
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
        var panel = Box(layer.Surface, "window", 0, 0, 147, 90);
        layer.Mount(panel);
        string[] names = ["desc_first", "desc_second", "desc_third"];
        string Format(string key, string label) => T(prefix + key).Replace("%s", label);
        var prompt = Rich(panel, Format(names[slot], action.Caption));
        prompt.Position = new(6, 6);
        prompt.Size = new(135, 18);
        var current = Rich(panel, "[center]" + Format("desc_current", DesktopBindings.Label(draft[action.Id].ElementAtOrDefault(slot))) + "[/center]");
        current.Position = new(6, 23);
        current.Size = new(135, 9);
        var next = Rich(panel, "");
        next.Name = "NextBinding";
        next.Position = new(6, 32);
        next.Size = new(135, 9);
        var warning = Rich(panel, "");
        warning.Name = "BindingWarning";
        warning.Position = new(6, 43);
        warning.Size = new(135, 17);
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
