// SPD 4.0.3 (0fbf411d), PixelScene.pixelFont, StatusPane, ItemSlot, DesktopPlatformSupport.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// GPL-3.0-or-later
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class SpdTypography
{
    private static readonly FontVariation Smooth = GD.Load<FontVariation>("res://scenes/ui/panel/dungeon/desktop_text.tres");
    private static readonly FontVariation Pixel = new()
    {
        BaseFont = GD.Load<FontFile>("res://assets/shattered/fonts/pixel_font.ttf"),
        Fallbacks = [Smooth]
    };
    private static FontFile? _numbers;

    public static Font Text => MenuWidgets.SystemFont ? Smooth : Pixel;

    // RenderedTextBlock 逐字排中文。大号标题和按钮留出描边间隔，正文保留自然换行。
    private static readonly FontVariation Spaced = new()
    {
        BaseFont = Smooth.BaseFont, VariationEmbolden = Smooth.VariationEmbolden,
        BaselineOffset = Smooth.BaselineOffset, SpacingGlyph = 1
    };

    public static Font DialogFont(int size) =>
        size >= 8 && MenuWidgets.SystemFont && MenuWidgets.Language is "zhs" or "zht" ? Spaced : Text;

    public static int FitDialogSize(string text, float width)
    {
        int size = 9;
        while (size > 6 && DialogFont(size).GetStringSize(text, fontSize: size).X > width) size--;
        return size;
    }

    // 先由场景或内容决定字号，再应用偏好。颜色由各控件保留，例如自定义种子和禁用按钮。
    public static void StyleLabel(Control control, bool dialog = false)
    {
        int size = control.GetThemeFontSize("font_size");
        control.AddThemeFontOverride("font", dialog ? DialogFont(size) : Text);
        control.AddThemeColorOverride("font_outline_color", Colors.Black);
        control.AddThemeConstantOverride("outline_size", Outline(size));
    }

    public static void StyleDialogTitle(Label title)
    {
        StyleLabel(title, dialog: true);
        title.AddThemeColorOverride("font_color", SpdUiAtlas.TitleGold);
    }

    // 原版按实际像素字号无微调栅格化。HUD 在逻辑坐标下布局，按窗口倍率更新字形缓存。
    public static void SetTextZoom(float zoom)
    {
        var font = (FontFile)Smooth.BaseFont;
        if (font.Hinting != TextServer.Hinting.None) font.Hinting = TextServer.Hinting.None;
        var pixels = Math.Max(1, Mathf.CeilToInt(zoom));
        if (font.Oversampling != pixels) font.Oversampling = pixels;
    }

    // 逻辑字号 6 / 8 / 9 在 2× 下分别对应 2 / 3 / 3。原生像素控件另按实际字号计算。
    public static int Outline(int size) => Math.Max(1, Mathf.RoundToInt(size / 3f));
    public static int ScreenOutline(int pixels) => Math.Max(1, Mathf.RoundToInt(pixels / 5f));

    // RenderedTextBlock 按单个汉字排版，描边后的字距约多 1/3 个逻辑像素。
    // 让排版器分配小数余量，保留原始字符串和字形宽度。
    public static float CaptionWidth(Label label)
    {
        float width = label.GetCombinedMinimumSize().X;
        string text = label.Text;
        if (text.Length < 2 || !text.All(c => c is >= '\u4e00' and <= '\u9fff'))
        {
            label.HorizontalAlignment = HorizontalAlignment.Left;
            return width;
        }
        label.HorizontalAlignment = HorizontalAlignment.Fill;
        label.JustificationFlags = TextServer.JustificationFlag.WordBound;
        return Mathf.Max(width, Mathf.Round(text.Length * (label.GetThemeFontSize("font_size") + 1f / 3)));
    }

    // 位图已经自带描边。固定字号避免小字号在 HUD 缩放前重新栅格化。
    public static void ApplyHud(Control hud)
    {
        foreach (var node in hud.FindChildren("*", "Label", owned: false))
        {
            var label = (Label)node;
            if (label.Name.ToString() is not ("HpLabel" or "ExpLabel" or "LevelLabel"
                or "Count" or "Quantity" or "GoldLabel" or "EnergyCount" or "DepthLabel")) continue;
            ApplyBitmap(label);
        }
        var version = hud.GetNode<Label>("MenuPane/Version");
        var depth = hud.GetNode<Label>("MenuPane/DepthLabel");
        ApplyBitmap(version);
        version.Scale = depth.Scale = Vector2.One * .5f;
        depth.PivotOffset = new Vector2(depth.Size.X / 2, 0);
        version.Modulate = depth.Modulate = new Color("cacfc2");
    }

    // 常驻与弹窗物品格在首次测量角标宽度前共用同一套位图字形。
    public static void ApplySlotBadges(Button slot)
    {
        ApplyBitmap(slot.GetNode<Label>("Badge"));
        ApplyBitmap(slot.GetNode<Label>("StrengthBadge"));
        ApplyBitmap(slot.GetNode<Label>("UpgradeBadge"));
    }

    public static void ApplyBitmap(Label label)
    {
        label.AddThemeFontOverride("font", _numbers ??= BuildBitmap());
        label.AddThemeFontSizeOverride("font_size", 8);
        label.AddThemeConstantOverride("outline_size", 0);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
    }

    // BitmapText 的字距为 -1，末尾没有下一字与之重叠。
    public static float BitmapWidth(Label label) => label.Text.Length == 0 ? 0
        : label.GetThemeFont("font").GetStringSize(label.Text, fontSize: 8).X + 1;

    private static FontFile BuildBitmap()
    {
        // 仅供 ASCII 数字与版本号使用。正文回退字体的上升部会抬高整行的最小高度。
        var font = new FontFile { FixedSize = 8, AllowSystemFallback = false };
        var size = new Vector2I(8, 0);
        var sheet = GD.Load<Texture2D>("res://assets/shattered/fonts/pixel_font.png");
        using var image = sheet.GetImage();
        font.SetTextureImage(0, size, 0, image);
        font.SetCacheAscent(0, 8, 6);
        font.SetCacheDescent(0, 8, 2);
        for (int code = 32; code <= 126; code++)
        {
            // 只复制区域。单独加载描述资源供本轮释放，外部引用的字体底图仍由引擎共享。
            using var glyph = ResourceLoader.Load<AtlasTexture>(
                $"res://resource/art/pixel_font/u{code:x4}.tres", cacheMode: ResourceLoader.CacheMode.Ignore);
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
