using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SettingsPanelView : Control
{
    internal void RefreshText(string heading, Func<string, string> message)
    {
        GetNode<Label>("%Heading").Text = heading;
        foreach (var option in GetChildren().OfType<Control>())
            if (option.GetNodeOrNull<CheckBox>("%Toggle") is { } toggle)
                toggle.Text = message(option.Name);
        foreach (var option in GetChildren().OfType<ColorRect>())
        {
            if (option.GetNodeOrNull<Label>("%Caption") is not { } caption) continue;
            caption.Text = message(option.Name);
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
                low.Text = message(lowKey);
                high.Text = message(highKey);
            }
            FitSliderCaption(option, caption, low, high);
        }
    }

    internal void RefreshLanguages(Func<string, string> message)
    {
        var grid = GetNode("%Languages");
        foreach (var button in grid.GetChildren().OfType<Button>())
        {
            if (button.Disabled) continue;
            var color = button.Name == Language ? SpdUiAtlas.TitleGold :
                button.Name == "zht" ? new Color("bbbbbb") : Colors.White;
            button.AddThemeColorOverride("font_color", color);
            button.AddThemeColorOverride("font_hover_color", color);
            button.AddThemeColorOverride("font_pressed_color", color);
        }
        GetNode<Label>("%Status").Text = grid.GetNode<Button>(Language).Text + " - " +
            message(Language == "zht" ? "unreviewed" : "completed").Replace("_", "");
        GetNode<Label>("%Attribution").Text = message("transifex").Replace("_", "");
        GetNode<Button>("%Credits").Text = message("credits");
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
