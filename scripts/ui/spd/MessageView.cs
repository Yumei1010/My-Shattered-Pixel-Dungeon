// SPD 4.0.3 (0fbf411d), Window, ShadowBox. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class MessageView : Panel
{
    internal Action Bind(Control surface, string message)
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        var body = BindBody(scroll.GetNode<RichTextLabel>("Body"), message);
        void Layout()
        {
            float height = Math.Min(DetailHeight(surface.Size) - 12, body.GetContentHeight() + 3);
            Size = new(132, height + 12);
            Position = ((surface.Size - Size) / 2).Round();
            scroll.Size = new(120, height);
        }
        body.Resized += Layout;
        return Layout;
    }
}
