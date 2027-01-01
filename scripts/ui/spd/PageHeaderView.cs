// SPD 4.0.3 (0fbf411d), Window, ShadowBox. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class PageHeaderView : Control
{
    [Signal] public delegate void BackRequestedEventHandler();

    internal Action<Vector2> Bind(string title, string icon)
    {
        var heading = FitTitle(GetNode<Label>("Title"), title);
        float textWidth = heading.GetThemeFont("font").GetStringSize(title, fontSize: heading.GetThemeFontSize("font_size")).X;
        var image = GetNode<TextureRect>("Icon");
        image.Texture = ArtTexture(icon);
        var exit = BindButton(GetNode<Button>("BackButton"), () => EmitSignal(SignalName.BackRequested));
        return size =>
        {
            heading.Position = new(size.X / 2 - 42, 0);
            image.Position = new(Mathf.Round((size.X - textWidth) / 2) - 10, 2);
            exit.Position = new(size.X - 20, 0);
        };
    }
}
