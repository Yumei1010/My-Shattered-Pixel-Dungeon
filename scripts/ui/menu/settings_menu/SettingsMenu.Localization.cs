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
            panel.GetNode<Label>("%Heading").Text = heading;
            foreach (var option in panel.GetChildren().OfType<Control>())
                if (option.GetNodeOrNull<CheckBox>("%Toggle") is { } toggle)
                    toggle.Text = Message((Tab)i, option.Name);
            foreach (var option in panel.GetChildren().OfType<ColorRect>())
            {
                if (option.GetNodeOrNull<Label>("%Caption") is not { } caption) continue;
                caption.Text = Message((Tab)i, option.Name);
                var endpoints = option.Name.ToString() switch
                {
                    "brightness" => ("dark", "bright"),
                    "camera_follow" => ("low", "high"),
                    "visual_grid" or "screenshake" or "movement_sensitivity" => ("off", "high"),
                    "ui_mode" => ("mobile", "full"),
                    _ => (null, null)
                };
                if (endpoints is (string low, string high))
                {
                    option.GetNode<Label>("%Low").Text = Message((Tab)i, low);
                    option.GetNode<Label>("%High").Text = Message((Tab)i, high);
                }
            }
        }
        Panel(Tab.Input).GetNode<Button>("%KeyBindings").Text = Message(Tab.Input, "key_bindings");
        var langs = Panel(Tab.Language);
        var grid = langs.GetNode("%Languages");
        foreach (var button in grid.GetChildren().OfType<Button>())
        {
            if (button.Name == Language) button.AddThemeColorOverride("font_color", SpdUiAtlas.TitleGold);
            else button.RemoveThemeColorOverride("font_color");
        }
        langs.GetNode<Label>("%Status").Text = grid.GetNode<Button>(Language).Text + " - " +
            Message(Tab.Language, Language == "zht" ? "unreviewed" : "completed").Replace("_", "");
        langs.GetNode<Label>("%Attribution").Text = Message(Tab.Language, "transifex").Replace("_", "");
        langs.GetNode<Button>("%Credits").Text = Message(Tab.Language, "credits");
        foreach (var control in FindChildren("*", "Control", true, false).OfType<Control>())
        {
            if (control is not (Label or Button)) continue;
            if (MenuWidgets.SystemFont) control.RemoveThemeFontOverride("font");
            else control.AddThemeFontOverride("font", MenuWidgets.Font);
        }

        foreach (var panel in _panels)
        foreach (var option in panel.GetChildren().OfType<ColorRect>())
        {
            if (option.GetNodeOrNull<Label>("%Caption") is not { } caption) continue;
            FitSliderCaption(caption, option.GetNode<Label>("%Low"), option.GetNode<Label>("%High"));
        }
    }

    // 刻度两端与标题共用一行，按当前字体实测两侧留白。
    private static void FitSliderCaption(Label caption, Label low, Label high)
    {
        static float Width(Label label) => label.GetThemeFont("font")
            .GetStringSize(label.Text, fontSize: label.GetThemeFontSize("font_size")).X;
        var margin = Math.Max(Width(low), Width(high)) + 3;
        var available = Math.Min(caption.Size.X, high.GetRect().End.X - low.Position.X - 2 * margin);
        for (int size = 9; size >= 6; --size)
        {
            caption.AddThemeFontSizeOverride("font_size", size);
            if (Width(caption) <= available) break;
        }
    }
}
