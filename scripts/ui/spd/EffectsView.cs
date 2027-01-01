using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class EffectsView : ScrollContainer
{
    internal void Bind(Action<Control> render)
    {
        var rows = GetNode<Control>("Rows");
        foreach (var child in rows.GetChildren())
        {
            rows.RemoveChild(child);
            child.QueueFree();
        }
        render(rows);
        ScrollVertical = 0;
    }
}
