// SPD 4.0.3 (0fbf411d), Window, ShadowBox. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class DetailView : Panel
{
    internal Action Bind(Control surface, string title, string icon, string description, bool story,
        Action<Control>? footer, float width, Action<TextureRect>? configureIcon)
    {
        var scroll = GetNode<ScrollContainer>("Scroll");
        scroll.Position = new(6, story ? 12 : 6);
        scroll.Size = new(width - 12, 40);
        var rows = Rows(scroll);
        var heading = rows.GetNode<Control>("Heading");
        var image = heading.GetNode<TextureRect>("Icon");
        image.Texture = ArtTexture(icon);
        configureIcon?.Invoke(image);
        var caption = heading.GetNode<Label>("Title");
        caption.Size = new(width - 30, 20);
        if (story)
        {
            caption.Text = title;
            caption.AddThemeFontOverride("font", MenuWidgets.Font);
            caption.AddThemeColorOverride("font_color", Colors.Black);
            caption.AddThemeConstantOverride("outline_size", 0);
        }
        else FitTitle(caption, title);
        BindBody(rows.GetNode<RichTextLabel>("Description"), description, story);
        footer?.Invoke(rows);
        void Layout()
        {
            float margin = story ? 24 : 12;
            float h = Math.Min(DetailHeight(surface.Size), rows.GetCombinedMinimumSize().Y + margin);
            Size = new(width, h);
            Position = ((surface.Size - Size) / 2).Round();
            scroll.Size = new(width - 12, h - margin);
        }
        rows.MinimumSizeChanged += Layout;
        return Layout;
    }
}
