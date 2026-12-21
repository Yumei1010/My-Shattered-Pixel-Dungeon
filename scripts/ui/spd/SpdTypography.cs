// SPD 4.0.3 (0fbf411d), PixelScene.pixelFont, StatusPane, ItemSlot, DesktopPlatformSupport.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// GPL-3.0-or-later
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class SpdTypography
{
    private static readonly FontFile Smooth = GD.Load<FontFile>("res://assets/fonts/droid_sans_fallback.ttf");
    private static readonly FontVariation Pixel = new()
    {
        BaseFont = GD.Load<FontFile>("res://assets/shattered/fonts/pixel_font.ttf"),
        Fallbacks = [Smooth]
    };
    private static FontFile? _numbers;

    public static Font Text => MenuWidgets.SystemFont ? Smooth : Pixel;

    // 位图已经自带描边。固定字号避免小字号在 HUD 缩放前重新栅格化。
    public static void ApplyHud(Control hud)
    {
        foreach (var node in hud.FindChildren("*", "Label", owned: false))
        {
            var label = (Label)node;
            if (label.Name.ToString() is not ("Badge" or "HpLabel" or "ExpLabel" or "LevelLabel"
                or "Count" or "Quantity" or "GoldLabel" or "DepthLabel")) continue;
            ApplyBitmap(label);
        }
        var version = hud.GetNode<Label>("MenuPane/Version");
        var depth = hud.GetNode<Label>("MenuPane/DepthLabel");
        ApplyBitmap(version);
        version.Scale = depth.Scale = Vector2.One * .5f;
        depth.PivotOffset = new Vector2(depth.Size.X / 2, 0);
        version.Modulate = depth.Modulate = new Color("cacfc2");
    }

    public static void ApplyBitmap(Label label)
    {
        label.AddThemeFontOverride("font", _numbers ??= BuildBitmap());
        label.AddThemeFontSizeOverride("font_size", 8);
        label.AddThemeConstantOverride("outline_size", 0);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
    }

    private static FontFile BuildBitmap()
    {
        var font = new FontFile { FixedSize = 8, AllowSystemFallback = false, Fallbacks = [Smooth] };
        var size = new Vector2I(8, 0);
        var sheet = GD.Load<Texture2D>("res://assets/shattered/fonts/pixel_font.png");
        using var image = sheet.GetImage();
        font.SetTextureImage(0, size, 0, image);
        font.SetCacheAscent(0, 8, 6);
        font.SetCacheDescent(0, 8, 2);
        for (int code = 32; code <= 126; code++)
        {
            var glyph = GD.Load<AtlasTexture>($"res://resource/art/pixel_font/u{code:x4}.tres");
            var rect = glyph.Region;
            font.SetGlyphTextureIdx(0, size, code, 0);
            font.SetGlyphUVRect(0, size, code, rect);
            font.SetGlyphSize(0, size, code, rect.Size);
            font.SetGlyphOffset(0, size, code, new Vector2(0, -6));
            font.SetGlyphAdvance(0, 8, code, new Vector2(rect.Size.X - 1, 0));
        }
        return font;
    }
}
