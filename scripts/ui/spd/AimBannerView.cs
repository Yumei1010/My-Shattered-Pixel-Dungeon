using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class AimBannerView : PanelContainer
{
    internal Label Prompt => GetNode<Label>("Prompt");
    internal void Bind()
    {
        Hide();
        AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(
            SpdChromeType.ToastTrHeavy,
            pixelScale: 2,
            modulate: new Color(0.95f, 0.78f, 0.42f, 0.92f),
            contentMarginX: 12f,
            contentMarginY: 4f));


        Prompt.AddThemeFontOverride("font", SpdTypography.Text);
        Prompt.Text = MenuWidgets.Local("瞄准中", "瞄準中", "Aiming");
    }

    internal void Place(float width, Vector2 zoom, bool boss)
    {
        Scale = zoom / 2;
        Position = new Vector2((width - Size.X * Scale.X) / 2, (boss ? 38 : 23) * zoom.Y).Round();
    }
}
