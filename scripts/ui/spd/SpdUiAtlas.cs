using System.Text;
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public enum SpdChromeType
{
    Window,
    WindowSilver,
    Toast,
    ToastTr,
    ToastTrHeavy,
    GreyButton,
    GreyButtonTr,
    RedButton,
    TabSet,
    TabSelected,
    TabUnselected
}

public enum SpdIconType
{
    Enter,
    Gold,
    Rankings,
    Badges,
    News,
    Changes,
    Prefs,
    Shpx,
    Journal,
    Exit,
    DisplayLand,
    Data,
    Audio,
    Langs,
    Keyboard,
    ChallengeGrey,
    Seed,
    Chevron,
    Info,
    Close,
    BackpackLarge,
    Magnify,
    Stairs,
    CoinSmall,
    BackpackSmall
}

/// <summary>
/// 原版桌面端 UI 贴图切片、Chrome 九宫格与像素字体加载工具（严格按原版 Chrome.java / Icons.java / BannerSprites.java 坐标）。
/// </summary>
public static class SpdUiAtlas
{
    public const string EnvironmentRoot = "res://assets/shattered/environment/";
    public const string InterfacesRoot = "res://assets/shattered/interfaces/";
    public const string SplashesRoot = "res://assets/shattered/splashes/";
    public const string SpritesRoot = "res://assets/shattered/sprites/";
    public const string SoundsRoot = "res://assets/shattered/sounds/";
    public const string MusicRoot = "res://assets/shattered/music/";

    public static readonly Color TitleGold = new(1.0f, 1.0f, 0.267f, 1.0f);       // 0xFFFF44
    public static readonly Color ShpxPurple = new(0.702f, 0.502f, 1.0f, 1.0f);     // 0xB380FF
    public static readonly Color BodyWhite = new(0.95f, 0.95f, 0.95f, 1.0f);
    public static readonly Color MutedGrey = new(0.79f, 0.81f, 0.76f, 1.0f);       // 0xCACFC2
    public static readonly Color DimGrey = new(0.58f, 0.60f, 0.58f, 1.0f);

    private static Texture2D? _chromeTexture;
    private static Texture2D? _iconsTexture;
    private static Texture2D? _bannersTexture;
    private static Texture2D? _statusPaneTexture;
    private static Texture2D? _toolbarTexture;
    private static Texture2D? _menuPaneTexture;
    private static Texture2D? _menuButtonTexture;
    private static Texture2D? _itemsTexture;
    private static readonly Dictionary<(SpdChromeType Type, int Scale), ImageTexture> ScaledChromeCache = [];

    private static Texture2D? _aimTarget;
    public static Texture2D AimTarget => _aimTarget ??= GD.Load<Texture2D>("res://resource/art/icons/target.tres");
    public static Texture2D ChromeTexture => _chromeTexture ??= GD.Load<Texture2D>(InterfacesRoot + "chrome.png");
    public static Texture2D IconsTexture => _iconsTexture ??= GD.Load<Texture2D>(InterfacesRoot + "icons.png");
    public static Texture2D BannersTexture => _bannersTexture ??= GD.Load<Texture2D>(InterfacesRoot + "banners.png");
    public static Texture2D StatusPaneTexture => _statusPaneTexture ??= GD.Load<Texture2D>(InterfacesRoot + "status_pane.png");
    public static Texture2D ToolbarTexture => _toolbarTexture ??= GD.Load<Texture2D>(InterfacesRoot + "toolbar.png");
    public static Texture2D MenuPaneTexture => _menuPaneTexture ??= GD.Load<Texture2D>(InterfacesRoot + "menu_pane.png");
    public static Texture2D MenuButtonTexture => _menuButtonTexture ??= GD.Load<Texture2D>(InterfacesRoot + "menu_button.png");
    public static Texture2D ItemsTexture => _itemsTexture ??= GD.Load<Texture2D>(SpritesRoot + "items.png");

    public static AtlasTexture GetItemSprite(ItemSpriteRect rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return CreateAtlas(ItemsTexture, 32, 16, 15, 13);
        return CreateAtlas(ItemsTexture, rect.X, rect.Y, rect.Width, rect.Height);
    }

    public static AtlasTexture GetItemSprite(string definitionId)
    {
        var rect = ItemCatalog.TryGet(definitionId, out var def)
            ? def.SpriteRect
            : new ItemSpriteRect(32, 16, 15, 13);
        return GetItemSprite(rect);
    }

    public static AtlasTexture GetItemWaterskin() => GetItemSprite(ItemDefinitionId.Waterskin);
    public static AtlasTexture GetItemHealingPotion() => GetItemSprite(ItemDefinitionId.PotionHealing);
    public static AtlasTexture GetItemStrengthPotion() => GetItemSprite(ItemDefinitionId.PotionStrength);
    public static AtlasTexture GetItemUpgradeScroll() => GetItemSprite(ItemDefinitionId.ScrollUpgrade);
    public static AtlasTexture GetItemIdentifyScroll() => GetItemSprite(ItemDefinitionId.ScrollIdentify);
    public static AtlasTexture GetItemRation() => GetItemSprite(ItemDefinitionId.Ration);
    public static AtlasTexture GetItemGold() => GetItemSprite(ItemDefinitionId.Gold);
    public static AtlasTexture GetItemDewdrop() => GetItemSprite(ItemDefinitionId.Dewdrop);

    public static AtlasTexture CreateAtlas(Texture2D atlas, int x, int y, int width, int height) =>
        new()
        {
            Atlas = atlas,
            Region = new Rect2(x, y, width, height),
            FilterClip = true
        };

    public static AtlasTexture GetBannerTitleLand() => CreateAtlas(BannersTexture, 0, 100, 240, 57);
    public static AtlasTexture GetBannerTitleGlowLand() => CreateAtlas(BannersTexture, 240, 100, 240, 57);
    public static AtlasTexture GetBannerGameOver() => CreateAtlas(BannersTexture, 128, 157, 128, 35);

    public static AtlasTexture GetIcon(SpdIconType icon)
    {
        var (x, y, w, h) = icon switch
        {
            SpdIconType.Enter => (0, 0, 16, 16),
            SpdIconType.Gold => (17, 0, 17, 16),
            SpdIconType.Rankings => (34, 0, 17, 16),
            SpdIconType.Badges => (51, 0, 16, 16),
            SpdIconType.News => (68, 0, 16, 15),
            SpdIconType.Changes => (85, 0, 15, 15),
            SpdIconType.Prefs => (102, 0, 14, 14),
            SpdIconType.Shpx => (119, 0, 16, 16),
            SpdIconType.Journal => (136, 0, 17, 15),
            SpdIconType.Exit => (0, 16, 15, 11),
            SpdIconType.DisplayLand => (32, 16, 16, 12),
            SpdIconType.Data => (48, 16, 14, 15),
            SpdIconType.Audio => (64, 16, 14, 14),
            SpdIconType.Langs => (80, 16, 14, 11),
            SpdIconType.Keyboard => (112, 16, 15, 12),
            SpdIconType.ChallengeGrey => (144, 16, 15, 12),
            SpdIconType.Seed => (176, 16, 15, 10),
            SpdIconType.Chevron => (240, 16, 13, 10),
            SpdIconType.Info => (16, 32, 14, 14),
            SpdIconType.Close => (80, 32, 11, 11),
            SpdIconType.BackpackLarge => (0, 48, 16, 16),
            SpdIconType.Magnify => (32, 48, 14, 14),
            SpdIconType.Stairs => (0, 64, 15, 16),
            SpdIconType.CoinSmall => (168, 80, 7, 7),
            SpdIconType.BackpackSmall => (176, 80, 10, 10),
            _ => (0, 0, 16, 16)
        };
        return CreateAtlas(IconsTexture, x, y, w, h);
    }

    public static StyleBoxTexture CreateChromeStyle(
        SpdChromeType type,
        int pixelScale = 3,
        Color? modulate = null,
        float contentMarginX = 10f,
        float contentMarginY = 6f)
    {
        var (x, y, w, h, ml, mt, mr, mb) = type switch
        {
            SpdChromeType.Window => (0, 0, 20, 20, 6, 6, 6, 6),
            SpdChromeType.WindowSilver => (86, 0, 22, 22, 7, 7, 7, 7),
            SpdChromeType.Toast => (20, 0, 9, 9, 4, 4, 4, 4),
            SpdChromeType.ToastTr => (20, 9, 9, 9, 4, 4, 4, 4),
            SpdChromeType.GreyButtonTr => (20, 9, 9, 9, 4, 4, 4, 4),
            SpdChromeType.ToastTrHeavy => (29, 9, 9, 9, 4, 4, 4, 4),
            SpdChromeType.RedButton => (38, 0, 6, 6, 2, 2, 2, 2),
            SpdChromeType.GreyButton => (38, 6, 6, 6, 2, 2, 2, 2),
            SpdChromeType.TabSet => (64, 0, 20, 20, 6, 6, 6, 6),
            SpdChromeType.TabSelected => (65, 22, 8, 13, 3, 7, 3, 5),
            SpdChromeType.TabUnselected => (75, 22, 8, 13, 3, 7, 3, 5),
            _ => (20, 9, 9, 9, 4, 4, 4, 4)
        };

        var safeScale = Math.Clamp(pixelScale, 1, 4);
        var scaledTex = GetOrBuildScaledChrome(type, x, y, w, h, safeScale);

        // 预切出独立近邻放大贴图，保证 TextureMargin 严格位于贴图自身边界内，杜绝图集越界采样。
        var style = scaledTex is not null
            ? new StyleBoxTexture
            {
                Texture = scaledTex,
                RegionRect = new Rect2(0, 0, w * safeScale, h * safeScale),
                TextureMarginLeft = ml * safeScale,
                TextureMarginTop = mt * safeScale,
                TextureMarginRight = mr * safeScale,
                TextureMarginBottom = mb * safeScale,
                ContentMarginLeft = contentMarginX,
                ContentMarginTop = contentMarginY,
                ContentMarginRight = contentMarginX,
                ContentMarginBottom = contentMarginY,
                AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
                AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
                ModulateColor = modulate ?? Colors.White
            }
            : new StyleBoxTexture
            {
                Texture = ChromeTexture,
                RegionRect = new Rect2(x, y, w, h),
                TextureMarginLeft = ml,
                TextureMarginTop = mt,
                TextureMarginRight = mr,
                TextureMarginBottom = mb,
                ContentMarginLeft = contentMarginX,
                ContentMarginTop = contentMarginY,
                ContentMarginRight = contentMarginX,
                ContentMarginBottom = contentMarginY,
                AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
                AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch,
                ModulateColor = modulate ?? Colors.White
            };
        return style;
    }

    private static ImageTexture? GetOrBuildScaledChrome(SpdChromeType type, int x, int y, int w, int h, int scale)
    {
        var key = (type, scale);
        if (ScaledChromeCache.TryGetValue(key, out var cached))
            return cached;

        var source = ChromeTexture.GetImage();
        if (source is null)
            return null;

        var slice = source.GetRegion(new Rect2I(x, y, w, h));
        if (scale > 1)
            slice.Resize(w * scale, h * scale, Image.Interpolation.Nearest);

        var tex = ImageTexture.CreateFromImage(slice);
        ScaledChromeCache[key] = tex;
        return tex;
    }

    // 原生屏幕像素窗口使用放大后的图集，避免直接拉伸九宫格边角。
    internal static void StyleChromeButton(Button button, SpdChromeType chrome, int scale, bool compact = false)
    {
        float x = compact ? 4 : 10, y = compact ? 4 : 6;
        float bright = compact ? 1.2f : 1.16f;
        var hover = CreateChromeStyle(chrome, scale, new Color(bright, bright, bright), x, y);
        float pressed = compact ? .85f : .86f;
        button.AddThemeStyleboxOverride("normal", CreateChromeStyle(chrome, scale, Colors.White, x, y));
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("focus", hover);
        button.AddThemeStyleboxOverride("pressed", CreateChromeStyle(chrome, scale,
            new Color(pressed, pressed, pressed), x, compact ? y : y + 1));
        if (!compact) button.AddThemeStyleboxOverride("disabled",
            CreateChromeStyle(chrome, scale, new Color(.55f, .55f, .55f, .7f), x, y));
    }

    public static RichTextLabel CreatePixelRichText(string spdMarkup, int fontSize, Color? baseColor = null)
    {
        var rtl = UiScenes.Create<RichTextLabel>("component/common/chrome_text");
        rtl.Text = FormatSpdMarkupToBbcode(spdMarkup);
        rtl.AddThemeFontOverride("normal_font", SpdTypography.Text);
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", baseColor ?? BodyWhite);
        rtl.AddThemeColorOverride("font_outline_color", Colors.Black);
        rtl.AddThemeConstantOverride("outline_size", SpdTypography.ScreenOutline(fontSize));
        return rtl;
    }

    /// <summary>
    /// 将原版 messages_*.properties 中的 _高亮词_ 语法转换为 Godot BBCode 金色高亮。
    /// </summary>
    public static string FormatSpdMarkupToBbcode(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length + 32);
        var inHighlight = false;
        foreach (var ch in raw)
        {
            if (ch == '_')
            {
                sb.Append(inHighlight ? "[/color]" : "[color=#ffff44]");
                inHighlight = !inHighlight;
            }
            else
            {
                sb.Append(ch);
            }
        }

        if (inHighlight)
            sb.Append("[/color]");

        return sb.ToString();
    }
}
