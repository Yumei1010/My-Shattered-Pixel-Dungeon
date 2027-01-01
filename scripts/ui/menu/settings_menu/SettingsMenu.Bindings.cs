using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

public partial class SettingsMenu
{
    private void OpenBindings()
    {
        var layer = MenuLayer.Open(_host, "KeyHelp");
        var draft = DesktopBindings.Copy();
        var panel = (KeyBindingsView)layer.PanelView("settings/key_bindings");
        layer.Mount(panel);
        panel.Bind(layer.Surface, DesktopBindings.Copy(), draft);
        panel.EditRequested += (id, slot) =>
            EditBinding(DesktopBindings.Actions.First(a => a.Id == id), draft, slot, panel.Refresh);
        panel.SaveRequested += () =>
        {
            if (!DesktopBindings.Load(draft)) throw new InvalidOperationException("Invalid input mapping.");
            DesktopPreferences.Save();
            layer.Close();
        };
        panel.CancelRequested += layer.Close;
    }

    private void EditBinding(DesktopBindings.Binding action, Dictionary<string, Key[]> draft, int slot, Action refresh)
    {
        var layer = MenuLayer.Open(_host, "ChangeBinding");
        var panel = (ChangeBindingView)layer.PanelView("settings/change_binding");
        layer.Mount(panel);
        panel.Bind(layer.Surface, action, draft, slot);
        layer.CaptureKey = panel.CaptureKey;
        panel.TreeExiting += () => layer.CaptureKey = null;
        panel.Confirmed += key =>
        {
            DesktopBindings.Change(draft, action.Id, slot, (Key)key);
            refresh();
            layer.Close();
        };
        panel.CancelRequested += layer.Close;
    }
}
