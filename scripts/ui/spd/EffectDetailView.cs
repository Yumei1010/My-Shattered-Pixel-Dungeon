// SPD 4.0.3 (0fbf411d), StatusPane.update and Visual.tint. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class EffectDetailView : PanelContainer
{
    internal void Bind(DungeonPage.Effect effect)
    {
        var detail = this;
        var surface = GetParentControl();
        var glyph = detail.GetNode<TextureRect>("Body/Header/Glyph");
        glyph.Texture = effect.Icon.Texture;
        glyph.Modulate = effect.Icon.Tint;
        var title = detail.GetNode<Label>("Body/Header/Title");
        SpdTypography.StyleDialogTitle(title);
        title.Text = effect.Name;
        var scroll = detail.GetNode<ScrollContainer>("Body/Scroll");
        var description = scroll.GetNode<Label>("Description");
        SpdTypography.StyleLabel(description);
        description.Text = effect.Description;
        // WndInfoBuff 的正文宽度为 120，沿用场景含边框的首选尺寸，窄屏再随可用空间收缩。
        float preferredWidth = detail.Size.X;
        void Resize()
        {
            float maximum = Math.Max(28, MenuWidgets.DetailHeight(surface.Size) - 32);
            scroll.CustomMinimumSize = new(0, Math.Min(maximum, description.GetMinimumSize().Y));
            detail.Size = new(Math.Min(preferredWidth, surface.Size.X - 8), detail.GetCombinedMinimumSize().Y);
            detail.Position = ((surface.Size - detail.Size) / 2).Round();
        }
        detail.MinimumSizeChanged += Resize;
        description.MinimumSizeChanged += Resize;
        surface.Resized += Resize;
        TreeExiting += () => surface.Resized -= Resize;
        Resize();
    }
}
