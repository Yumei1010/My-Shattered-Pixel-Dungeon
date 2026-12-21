using System.Text;
using Godot;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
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
    public const string PixelFontPath = "res://assets/fonts/ark-pixel-12px-proportional-zh_hans.ttf";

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
    private static Texture2D? _largeBuffsTexture;
    private static Font? _pixelFont;
    private static readonly Dictionary<(SpdChromeType Type, int Scale), ImageTexture> ScaledChromeCache = [];

    public static Font PixelFont => _pixelFont ??= GD.Load<Font>(PixelFontPath);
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
    public static Texture2D LargeBuffsTexture => _largeBuffsTexture ??= GD.Load<Texture2D>(InterfacesRoot + "large_buffs.png");

    /// <summary>
    /// 按原版 BuffIndicator.java + large_buffs.png (256x128, 16x16 栅格, 16 列) 裁切状态图标。
    /// </summary>
    public static AtlasTexture GetLargeBuffIconByIndex(int iconIndex)
    {
        var col = iconIndex % 16;
        var row = iconIndex / 16;
        return CreateAtlas(LargeBuffsTexture, col * 16, row * 16, 16, 16);
    }

    public static AtlasTexture GetBuffIcon(BuffKind kind) => kind switch
    {
        BuffKind.MindVision => GetLargeBuffIconByIndex(0),    // MIND_VISION
        BuffKind.Levitation => GetLargeBuffIconByIndex(1),    // LEVITATION
        BuffKind.Burning => GetLargeBuffIconByIndex(2),       // FIRE
        BuffKind.Poison => GetLargeBuffIconByIndex(3),        // POISON
        BuffKind.Paralysis => GetLargeBuffIconByIndex(4),     // PARALYSIS
        BuffKind.Ooze => GetLargeBuffIconByIndex(8),          // OOZE
        BuffKind.Terror => GetLargeBuffIconByIndex(10),       // TERROR
        BuffKind.Invisibility => GetLargeBuffIconByIndex(12), // INVISIBLE
        BuffKind.Chill => GetLargeBuffIconByIndex(15),        // FROST
        BuffKind.Frost => GetLargeBuffIconByIndex(15),        // FROST
        BuffKind.Blindness => GetLargeBuffIconByIndex(16),    // BLINDNESS
        BuffKind.BlobImmunity => GetLargeBuffIconByIndex(25), // IMMUNITY
        BuffKind.Bleeding => GetLargeBuffIconByIndex(26),     // BLEEDING
        BuffKind.Recharging => GetLargeBuffIconByIndex(34),   // RECHARGING
        BuffKind.Bless => GetLargeBuffIconByIndex(37),        // BLESS
        BuffKind.Haste => GetLargeBuffIconByIndex(41),        // HASTE
        BuffKind.Healing => GetLargeBuffIconByIndex(44),      // HEALING
        BuffKind.MagicCharge => GetLargeBuffIconByIndex(50),  // UPGRADE
        _ => GetLargeBuffIconByIndex(44)
    };

    public static AtlasTexture GetHungerBuffIcon(HungerStatus status) => status switch
    {
        HungerStatus.Starving => GetLargeBuffIconByIndex(6), // STARVATION (96, 0)
        _ => GetLargeBuffIconByIndex(5)                      // HUNGER (80, 0)
    };

    public static Color GetBuffTint(BuffKind kind) => kind switch
    {
        BuffKind.Poison => new Color(0.68f, 0.30f, 0.72f, 1f),
        BuffKind.Chill => new Color(0.55f, 0.85f, 1.0f, 1f),
        BuffKind.Frost => new Color(0.32f, 0.72f, 1.0f, 1f),
        BuffKind.MagicCharge => new Color(0.75f, 0.60f, 1.0f, 1f),
        _ => Colors.White
    };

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

    public static Button CreateStyledButton(
        string text,
        SpdIconType? icon = null,
        SpdChromeType chrome = SpdChromeType.GreyButtonTr,
        Color? textColor = null,
        int fontSize = 20,
        int iconScale = 2,
        int chromeScale = 3)
    {
        var btn = new Button
        {
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ClipText = false
        };

        var normal = CreateChromeStyle(chrome, chromeScale, Colors.White, 10f, 6f);
        var hover = CreateChromeStyle(chrome, chromeScale, new Color(1.16f, 1.16f, 1.16f, 1f), 10f, 6f);
        var pressed = CreateChromeStyle(chrome, chromeScale, new Color(0.86f, 0.86f, 0.86f, 1f), 10f, 7f);
        var disabled = CreateChromeStyle(chrome, chromeScale, new Color(0.55f, 0.55f, 0.55f, 0.7f), 10f, 6f);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("disabled", disabled);
        btn.AddThemeStyleboxOverride("focus", hover);

        var hbox = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        hbox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        hbox.AddThemeConstantOverride("separation", 8);

        if (icon is { } iconType)
        {
            var iconAtlas = GetIcon(iconType);
            var texRect = new TextureRect
            {
                Texture = iconAtlas,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                CustomMinimumSize = new Vector2(iconAtlas.Region.Size.X * iconScale, iconAtlas.Region.Size.Y * iconScale),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            hbox.AddChild(texRect);
        }

        if (!string.IsNullOrEmpty(text))
        {
            var label = CreatePixelLabel(text, fontSize, textColor ?? BodyWhite);
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            hbox.AddChild(label);
        }

        btn.AddChild(hbox);
        return btn;
    }

    public static Button CreateIconOnlyButton(
        SpdIconType icon,
        string tooltip,
        int iconScale = 3,
        SpdChromeType? chrome = null)
    {
        var btn = new Button
        {
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            TooltipText = tooltip
        };

        if (chrome is { } chromeType)
        {
            var normal = CreateChromeStyle(chromeType, 2, Colors.White, 4f, 4f);
            var hover = CreateChromeStyle(chromeType, 2, new Color(1.2f, 1.2f, 1.2f, 1f), 4f, 4f);
            var pressed = CreateChromeStyle(chromeType, 2, new Color(0.85f, 0.85f, 0.85f, 1f), 4f, 4f);
            btn.AddThemeStyleboxOverride("normal", normal);
            btn.AddThemeStyleboxOverride("hover", hover);
            btn.AddThemeStyleboxOverride("pressed", pressed);
            btn.AddThemeStyleboxOverride("focus", hover);
        }
        else
        {
            var empty = new StyleBoxEmpty();
            btn.AddThemeStyleboxOverride("normal", empty);
            btn.AddThemeStyleboxOverride("hover", empty);
            btn.AddThemeStyleboxOverride("pressed", empty);
            btn.AddThemeStyleboxOverride("focus", empty);
        }

        var atlas = GetIcon(icon);
        var rect = new TextureRect
        {
            Texture = atlas,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        btn.AddChild(rect);
        btn.CustomMinimumSize = new Vector2(atlas.Region.Size.X * iconScale + 12, atlas.Region.Size.Y * iconScale + 12);
        return btn;
    }

    public static Label CreatePixelLabel(
        string text,
        int fontSize,
        Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        };
        label.AddThemeFontOverride("font", PixelFont);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? BodyWhite);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.85f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        return label;
    }

    public static RichTextLabel CreatePixelRichText(string spdMarkup, int fontSize, Color? baseColor = null)
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Text = FormatSpdMarkupToBbcode(spdMarkup)
        };
        rtl.AddThemeFontOverride("normal_font", PixelFont);
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeColorOverride("default_color", baseColor ?? BodyWhite);
        rtl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.85f));
        rtl.AddThemeConstantOverride("shadow_offset_x", 2);
        rtl.AddThemeConstantOverride("shadow_offset_y", 2);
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
