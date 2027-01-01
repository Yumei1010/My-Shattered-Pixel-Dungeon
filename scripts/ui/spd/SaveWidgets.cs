using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class SaveWidgets
{
    internal static void StyleSaveText(Control view)
    {
        // 存档行会随排序重建。只覆盖当前实例，保留场景中的字号、颜色和布局。
        foreach (var control in view.FindChildren("*", "Control", owned: false).OfType<Control>())
            if (control is Label or Button { Text.Length: > 0 })
                SpdTypography.StyleLabel(control, dialog: control.GetThemeFontSize("font_size") == 9);
    }

    internal static void BindAction(Control view, string name, Action action, string? text = null)
    {
        var button = view.GetNode<Button>("%" + name);
        if (text != null)
        {
            if (button.GetNodeOrNull<Label>("Content/Caption") is { } caption) caption.Text = text;
            else button.Text = text;
        }
        void Press()
        {
            if (!view.IsVisibleInTree() || view.IsQueuedForDeletion()) return;
            SpdUiAudio.PlayClick(view);
            action();
        }
        button.Pressed += Press;
        button.TreeExiting += () => button.Pressed -= Press;
    }

    internal static string SaveText(string key) => T("windows.wndgameinprogress." + key);
}
