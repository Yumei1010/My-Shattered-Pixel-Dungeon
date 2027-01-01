using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class KeyBindingsView : Panel
{
    [Signal] public delegate void EditRequestedEventHandler(string id, int slot);
    [Signal] public delegate void SaveRequestedEventHandler();
    [Signal] public delegate void CancelRequestedEventHandler();
    internal Action Refresh { get; private set; } = null!;

    internal void Bind(Control surface, Dictionary<string, Key[]> original, Dictionary<string, Key[]> draft)
    {
        const string prefix = DesktopBindings.Prefix;
        var panel = this;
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
                BindButton(button, () => EmitSignal(SignalName.EditRequested, action.Id, n));
                labels[action.Id][i] = Caption(button, "Value", "");
            }
        }
        Refresh = RefreshRows;
        RefreshRows();
        var reset = Btn(panel, "DefaultBindings", T(prefix + "default"), 6, 0, 135, 16, () =>
        {
            foreach (var (id, keys) in DesktopBindings.Defaults()) draft[id] = keys;
            RefreshRows();
        }, "red_button");
        var save = Btn(panel, "SaveBindings", T(prefix + "confirm"), 6, 0, 67, 16, () =>
        {
            EmitSignal(SignalName.SaveRequested);
        }, "red_button");
        var cancel = Btn(panel, "CancelBindings", T(prefix + "cancel"), 74, 0, 67, 16, () => EmitSignal(SignalName.CancelRequested), "red_button");
        void Layout()
        {
            float h = Math.Min(51 + 13 * DesktopBindings.Actions.Length, surface.Size.Y - 8);
            panel.Size = new(147, h);
            panel.Position = ((surface.Size - panel.Size) / 2).Round();
            scroll.Size = new(135, h - 61);
            reset.Position = new(6, h - 39);
            save.Position = new(6, h - 22);
            cancel.Position = new(74, h - 22);
        }
        surface.Resized += Layout;
        TreeExiting += () => surface.Resized -= Layout;
        Layout();
    }
}
