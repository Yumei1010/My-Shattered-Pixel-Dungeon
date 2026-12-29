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
                var low = option.GetNode<Label>("%Low");
                var high = option.GetNode<Label>("%High");
                if (endpoints is (string lowKey, string highKey))
                {
                    low.Text = Message((Tab)i, lowKey);
                    high.Text = Message((Tab)i, highKey);
                }
                FitSliderCaption(option, caption, low, high);
            }
        }
        Panel(Tab.Input).GetNode<Button>("%KeyBindings").Text = Message(Tab.Input, "key_bindings");
        var langs = Panel(Tab.Language);
        var grid = langs.GetNode("%Languages");
        foreach (var button in grid.GetChildren().OfType<Button>())
        {
            if (button.Disabled) continue;
            var color = button.Name == Language ? SpdUiAtlas.TitleGold :
                button.Name == "zht" ? new Color("bbbbbb") : Colors.White;
            button.AddThemeColorOverride("font_color", color);
            button.AddThemeColorOverride("font_hover_color", color);
            button.AddThemeColorOverride("font_pressed_color", color);
        }
        langs.GetNode<Label>("%Status").Text = grid.GetNode<Button>(Language).Text + " - " +
            Message(Tab.Language, Language == "zht" ? "unreviewed" : "completed").Replace("_", "");
        langs.GetNode<Label>("%Attribution").Text = Message(Tab.Language, "transifex").Replace("_", "");
        langs.GetNode<Button>("%Credits").Text = Message(Tab.Language, "credits");
        foreach (var control in FindChildren("*", "Control", true, false).OfType<Control>())
            if (control is Label or Button) SpdTypography.StyleLabel(control, dialog: true);
    }

    // 原版 OptionSlider 的标题超过滑杆宽度六成时切到 6 号，同时给本地化的两端刻度留白。
    private static void FitSliderCaption(Control slider, Label caption, Label low, Label high)
    {
        static float Width(Label label) => SpdTypography.Text
            .GetStringSize(label.Text, fontSize: label.GetThemeFontSize("font_size")).X;
        var margin = Math.Max(Width(low), Width(high)) + 3;
        var available = Math.Min(slider.Size.X * .6f, high.GetRect().End.X - low.Position.X - 2 * margin);
        float width = SpdTypography.DialogFont(9).GetStringSize(caption.Text, fontSize: 9).X;
        caption.AddThemeFontSizeOverride("font_size", width > available ? 6 : 9);
    }
}
