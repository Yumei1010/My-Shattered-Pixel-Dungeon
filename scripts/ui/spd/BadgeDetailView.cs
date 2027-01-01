// SPD 4.0.3 (0fbf411d), Badges, BadgesGrid, BadgesList, WndBadge, WndJournal. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class BadgeDetailView : Panel
{
    [Signal] public delegate void DismissRequestedEventHandler();
    internal void Bind(string id, string title, string desc, bool earned)
    {
        var surface = GetParentControl();
        var font = SpdTypography.DialogFont(9);
        float w = Math.Clamp(MathF.Ceiling(Math.Max(font.GetStringSize(title, fontSize: 9).X,
            MenuWidgets.Font.GetStringSize(desc, fontSize: 6).X)), 32, 117);
        var panel = this;
        panel.Size = new(w + 20, 80);
        var icon = panel.GetNode<TextureRect>("Icon");
        icon.Texture = ArtTexture("badges/" + id);
        icon.Position = new(Mathf.Round((panel.Size.X - 32) / 2), 10);
        if (!earned) icon.Modulate = Colors.White.Darkened(.6f);
        var header = Caption(panel, "BadgeTitle", title, dialog: true);
        header.Size = new(w, 12);
        if (!earned) header.AddThemeColorOverride("font_color", Color.FromHtml("888822"));
        header.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        header.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var label = Caption(panel, "Description", desc);
        label.Size = new(w, 10);
        if (!earned) label.AddThemeColorOverride("font_color", Color.FromHtml("888888"));
        label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var close = BindButton(panel.GetNode<Button>("DismissBadge"), () => EmitSignal(SignalName.DismissRequested));
        void SizeDetail()
        {
            header.Size = new(w, Math.Max(12, header.GetMinimumSize().Y));
            label.Position = new(10, header.Position.Y + header.Size.Y + 4);
            label.Size = new(w, Math.Max(8, label.GetMinimumSize().Y));
            panel.Size = new(w + 20, label.Position.Y + label.Size.Y + 10);
            close.Size = panel.Size;
            panel.Position = ((surface.Size - panel.Size) / 2).Round();
        }
        header.MinimumSizeChanged += SizeDetail;
        label.MinimumSizeChanged += SizeDetail;
        surface.Resized += SizeDetail;
        TreeExiting += () => surface.Resized -= SizeDetail;
        SizeDetail();
    }
}
