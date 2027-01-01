using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class DangerButtonView : Button
{
    internal void ShowCount(int count)
    {
        Visible = count > 0;
        GetNode<Label>("Count").Text = count.ToString();
    }
}
