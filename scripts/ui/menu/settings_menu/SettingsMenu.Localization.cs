using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

public partial class SettingsMenu
{
    private static readonly string[] Modules = ["display", "ui", "input", "data", "audio", "langs"];
    private static string Message(Tab tab, string key) => T($"windows.wndsettings${Modules[(int)tab]}tab.{key}");

    private void RefreshText()
    {
        for (int i = 0; i < _panels.Length; i++)
        {
            var panel = _panels[i];
            var heading = Message((Tab)i, "title");
            _tabs[i].TooltipText = heading;
            var tab = (Tab)i;
            panel.RefreshText(heading, key => Message(tab, key));
        }
        Panel(Tab.Input).GetNode<Button>("%KeyBindings").Text = Message(Tab.Input, "key_bindings");
        var langs = Panel(Tab.Language);
        langs.RefreshLanguages(key => Message(Tab.Language, key));
        foreach (var control in FindChildren("*", "Control", true, false).OfType<Control>())
            if (control is Label or Button) SpdTypography.StyleLabel(control, dialog: true);
    }
}
