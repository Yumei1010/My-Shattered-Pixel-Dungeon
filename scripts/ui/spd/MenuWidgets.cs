using Godot;
using System.Text.Json;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class MenuDisplay
{
    internal static int GridLevel { get; set; } = 1;
    internal static int MovementSensitivity { get; set; } = 3;
    internal static bool Vibration = true;
    internal static void HeldFeedback()
    {
        if (Vibration && (OS.HasFeature("android") || OS.HasFeature("ios")))
            Input.VibrateHandheld(50);
    }

    internal static int FollowLevel { get; set; } = 4;
    internal static int ScreenShake { get; set; } = 2;
    internal static int Brightness;
    internal static void ApplyBrightness(Control host)
    {
        float factor = 1f / (1f - Brightness / 10f);
        host.Modulate = new Color(factor, factor, factor);
    }
}

internal static class MenuWidgets
{
    // 旧版 Zoom 是绝对倍率。新设置按可用空间的比例保存，地图仍按整数像素缩放。
    public static int? PreferredZoom;
    public static int? UiScalePercent;
    public const int MinScalePercent = 50;
    public static bool SystemFont = true;
    // HUD 左侧状态栏 160、右侧背包 187，预留间距和标题、过场所需的高度。
    private static float Fit(Vector2 size) => Math.Max(.01f, Math.Min(size.X / 360, size.Y / 200));
    public static int MapZoom(Vector2 size) => Math.Max(1, Math.Min(PreferredZoom ?? int.MaxValue, (int)Fit(size)));

    public static float Zoom(Vector2 size)
    {
        float fit = Fit(size);
        if (UiScalePercent == null && PreferredZoom != null)
            return Math.Min(fit, MapZoom(size));
        return fit * (UiScalePercent ?? 100) / 100f;
    }

    // 弹窗沿用界面倍率。长文只增加滚动范围，给上下留出看地图和点按关闭的空间。
    public static float DetailHeight(Vector2 space) => Mathf.Floor(space.Y * .72f);

    public static int ScalePercent(Vector2 size) => UiScalePercent ??
        Math.Clamp(Mathf.RoundToInt(100 * Zoom(size) / Fit(size)), MinScalePercent, 100);
    public static string Language = "zhs";

    // 项目专属文案。原版消息仍用 T 读取本地化表。
    public static string Local(string zhs, string zht, string eng) => Language switch
    {
        "eng" => eng,
        "zht" => zht,
        _ => zhs
    };

    private static readonly Dictionary<string, Dictionary<string, string>> Tables = [];
    public static Dictionary<string, string> Table(string module, string? language = null)
    {
        var path = $"res://resource/localization/{language ?? Language}/{module}.json";
        if (!Tables.TryGetValue(path, out var data))
            Tables[path] = data = JsonSerializer.Deserialize<Dictionary<string, string>>(Godot.FileAccess.GetFileAsString(path))
                ?? throw new InvalidDataException($"Invalid menu table: {path}");
        return data;
    }
    public static string T(string key) => Table(key.Split('.')[0])[key];
    public static string TitleCase(string text) => Language == "eng"
        ? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text) : text;
    public static Font Font => SpdTypography.Text;
    public static U Put<U>(Node host, U c, float x, float y, float w, float h) where U : Control
    {
        host.AddChild(c);
        if (host is HBoxContainer) c.CustomMinimumSize = new(w, h);
        c.Position = new Vector2(x, y).Round();
        c.Size = new(w, h);
        return c;
    }
    // 标题、存档和选角页会交替引用同一批图标。保留资源的托管引用，不缓存页面节点。
    private static readonly Dictionary<string, Texture2D> ArtTextures = [];
    internal static Texture2D ArtTexture(string icon)
    {
        if (!icon.Contains('/')) icon = "icons/" + icon;
        if (!ArtTextures.TryGetValue(icon, out var texture))
            ArtTextures[icon] = texture = icon.StartsWith("actors/", StringComparison.Ordinal)
                ? GD.Load<SpriteFrames>($"res://resource/animation/{icon}.tres").GetFrameTexture("idle", 0)
                : GD.Load<Texture2D>($"res://resource/art/{icon}.tres");
        return texture;
    }
    public static TextureRect Art(Node host, string icon, float x, float y, float size)
    {
        var image = UiScenes.Create<TextureRect>("component/common/icon");
        image.Texture = ArtTexture(icon);
        return Put(host, image, x, y, size, size);
    }

    public static TextureRect InventoryIcon(Control panel, ItemSpriteRect rect, float x, float y)
    {
        var icon = Art(panel, "backpack", x, y, 16);
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        icon.Texture = SpdUiAtlas.GetItemSprite(rect);
        return icon;
    }

    public static Label Caption(Node host, string path, string text, bool dialog = false)
    {
        var label = host.GetNode<Label>(path);
        label.Text = text;
        SpdTypography.StyleLabel(label, dialog);
        return label;
    }

    public static Label FitTitle(Label label, string text)
    {
        label.Text = text;
        label.AddThemeFontSizeOverride("font_size", SpdTypography.FitDialogSize(text, label.Size.X));
        SpdTypography.StyleLabel(label, dialog: true);
        return label;
    }

    public static Label Text(Node host, string text, float x, float y, float w, float h, int size = 9, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Center, Font? font = null)
    {
        var label = UiScenes.Create<Label>("component/common/label");
        label.Text = text;
        label.HorizontalAlignment = align;
        label.AddThemeFontOverride("font", font ?? Font);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        label.AddThemeConstantOverride("outline_size", color == Colors.Black ? 0 : SpdTypography.Outline(size));
        return Put(host, label, x, y, w, h);
    }

    // 单行标题先按原版 9 号排版，窄弹窗按本地化文字的实际宽度缩小。
    public static Label DialogTitle(Node host, string title, float x, float y, float w, float h,
        HorizontalAlignment align = HorizontalAlignment.Center)
    {
        int size = SpdTypography.FitDialogSize(title, w);
        return Text(host, title, x, y, w, h, size, SpdUiAtlas.TitleGold, align, SpdTypography.DialogFont(size));
    }

    // 物品与日志角标用字形的实际宽度，避免多个数字被正文的省略号截断。
    public static Label ItemDigits(Control host, string text, float x, float y, string name = "Quantity", Color? color = null)
    {
        var label = UiScenes.Create<Label>("component/common/digits");
        label.Name = name;
        label.Text = text;
        SpdTypography.ApplyBitmap(label);
        label.AddThemeColorOverride("font_color", color ?? Colors.White);
        return Put(host, label, x, y, SpdTypography.BitmapWidth(label), 8);
    }

    // 宽度含最后一个字形的描边。右侧角标按实际字宽定位，保留正负号和问号。
    public static void RightItemDigits(Control host, string name, string text, Color color, float top, float inset)
    {
        var digits = ItemDigits(host, text, 0, top, name, color);
        digits.Position = new(host.Size.X - inset - digits.Size.X, top);
    }

    internal static ShaderMaterial SelectedIcon()
    {
        // 原版 tint 替换图标颜色，直接乘黄色会保留蓝灰底色的低亮度。
        var tint = new ShaderMaterial { Shader = GD.Load<Shader>("res://resource/shaders/noosa_color.gdshader") };
        tint.SetShaderParameter("color_mul", new Vector4(0, 0, 0, 1));
        tint.SetShaderParameter("color_add", new Vector4(1, 1, 0, 0));
        return tint;
    }

    public static void Skin(Button b, string style)
    {
        b.Theme ??= GD.Load<Theme>("res://scenes/ui/theme.tres");
        b.ThemeTypeVariation = style == "" ? "flat" : style;
        BindGlow(b);
    }

    private static void BindGlow(Button b)
    {
        // StyledButton.onPointerDown 只提亮底板，不让文字和图标一起过曝。切换标签会重复换肤。
        if (b.HasMeta("press_glow")) return;
        b.SetMeta("press_glow", true);
        Color? restore = null;
        void Release()
        {
            if (restore is not { } old) return;
            b.SelfModulate = old;
            restore = null;
        }
        b.ButtonDown += () =>
        {
            if (b.Disabled) return;
            restore ??= b.SelfModulate;
            b.SelfModulate = restore.Value * new Color(1.2f, 1.2f, 1.2f);
        };
        b.ButtonUp += Release;
        b.MouseExited += Release;
        b.VisibilityChanged += Release;
    }
    public static Button Btn(Node host, string name, string caption, float x, float y, float w, float h, Action? action,
        string style = "grey_button_tr", bool highlightOnHover = true)
    {
        var b = UiScenes.Create<Button>("component/common/button");
        b.Name = name;
        // 滚轮默认可穿过按钮，触摸则需要逐层传给 ScrollContainer。开始滚动时它会取消按钮按下状态。
        for (var node = host; node is Control parent; node = parent.GetParent())
        {
            if (parent is ScrollContainer)
            {
                b.MouseFilter = Control.MouseFilterEnum.Pass;
                break;
            }
            if (parent.MouseFilter == Control.MouseFilterEnum.Stop) break;
        }
        Skin(b, style);
        Put(host, b, x, y, w, h);
        return BindButton(b, action, caption, highlightOnHover);
    }

    public static Button BindButton(Button b, Action? action, string caption = "", bool highlightOnHover = true)
    {
        b.Disabled = action == null;
        BindGlow(b);
        float w = b.Size.X, h = b.Size.Y;
        if (caption != "")
        {
            var font = SpdTypography.DialogFont(9);
            // 窄按钮优先保留完整文案。
            if (font != Font && font.GetStringSize(caption, fontSize: 9).X > w) font = Font;
            Text(b, caption, 0, 0, w, h, font: font);
        }
        if (action != null)
        {
            if (highlightOnHover)
            {
                b.MouseEntered += () => { if (!b.Disabled) b.Modulate = new Color(1.25f, 1.25f, 1.25f); };
                b.MouseExited += () => { if (!b.Disabled) b.Modulate = Colors.White; };
            }
            b.ButtonDown += () => SpdUiAudio.PlayClick(b);
            b.Pressed += action;
        }
        else b.Modulate = new Color(.65f, .65f, .65f);
        return b;
    }
    public static ScrollContainer ListView(Node host, float x, float y, float w, float h)
        => Put(host, UiScenes.Create<ScrollContainer>("component/common/scroll_list"), x, y, w, h);

    public static VBoxContainer Rows(ScrollContainer sc)
    {
        var bar = sc.GetVScrollBar();
        // 隐藏滚动条后仍按可滚动范围判断，保留原版每格 10 个逻辑像素。
        sc.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } wheel
                || bar.MaxValue - bar.MinValue <= bar.Page) return;
            bar.Value += (wheel.ButtonIndex == MouseButton.WheelDown ? 10 : -10) * wheel.Factor;
            sc.AcceptEvent();
        };
        return sc.GetNode<VBoxContainer>("Rows");
    }

    public static ColorRect Divider(Node host, float x, float y, float width, float height)
        => Put(host, UiScenes.Create<ColorRect>("component/common/divider"), x, y, width, height);

    public static Control Row(Node host, float height)
    {
        var row = UiScenes.Create<Control>("component/common/row");
        row.CustomMinimumSize = new(0, height);
        host.AddChild(row);
        return row;
    }
    public static RichTextLabel Rich(Node host, string text, bool dark = false)
    {
        var label = UiScenes.Add<RichTextLabel>(host, "component/common/body");
        return BindBody(label, text, dark);
    }

    public static RichTextLabel BindBody(RichTextLabel label, string text, bool dark = false)
    {
        label.Text = SpdUiAtlas.FormatSpdMarkupToBbcode(text);
        StyleBody(label, dark);
        return label;
    }

    public static void StyleBody(RichTextLabel label, bool dark = false)
    {
        label.AddThemeFontOverride("normal_font", Font);
        if (!dark && label.ThemeTypeVariation == "SpdBody") return;
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeFontSizeOverride("normal_font_size", 6);
        label.AddThemeColorOverride("default_color", dark ? Colors.Black : Colors.White);
        label.AddThemeConstantOverride("outline_size", dark ? 0 : SpdTypography.Outline(6));
        label.AddThemeConstantOverride("line_separation", -2);
    }
}
