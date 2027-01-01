using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版 Chrome.WINDOW 的居中模态窗口，支持点击窗口外区域或按 Esc 关闭。
/// </summary>
public sealed partial class SpdChromeWindow : Control
{
    private VBoxContainer _bodyContainer = null!;
    private PanelContainer _panel = null!;
    private bool _pressedOutside;

    public VBoxContainer Body => _bodyContainer;
    public event Action? Closed;

    public static SpdChromeWindow Create(
        string title,
        SpdIconType? titleIcon = null,
        float width = 560f,
        float maxHeight = 460f)
    {
        var modal = UiScenes.Create<SpdChromeWindow>("panel/common/chrome_window");
        modal.Build(title, titleIcon, width, maxHeight);
        return modal;
    }

    private void Build(string title, SpdIconType? titleIcon, float width, float maxHeight)
    {
        var dimmer = GetNode<Control>("Dismiss");
        var center = GetNode<CenterContainer>("Center");
        _panel = center.GetNode<PanelContainer>("Window");
        var rootVBox = _panel.GetNode<VBoxContainer>("Content");
        var header = rootVBox.GetNode<HBoxContainer>("Header");
        var divider = rootVBox.GetNode<ColorRect>("Divider");
        var scroll = rootVBox.GetNode<ScrollContainer>("Scroll");
        _bodyContainer = scroll.GetNode<VBoxContainer>("Body");
        dimmer.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse) return;
            bool outside = !_panel.GetGlobalRect().HasPoint(mouse.GlobalPosition);
            if (!mouse.Pressed && !mouse.Canceled && _pressedOutside && outside && MenuLayer.IsTop(this))
                Close();
            _pressedOutside = mouse.Pressed && outside && !mouse.Canceled;
        };

        _panel.CustomMinimumSize = new Vector2(width, 0f);
        _panel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.Window, pixelScale: 3, contentMarginX: 18f, contentMarginY: 18f));
        var shadow = MenuLayer.AddWindowShadow(this);
        void UpdateShadow() => MenuLayer.FitShadow(shadow, _panel, center.Scale.X, 32);
        _panel.ItemRectChanged += UpdateShadow;

        var image = header.GetNode<TextureRect>("Icon");
        image.Visible = titleIcon.HasValue;
        if (titleIcon is { } icon)
        {
            var atlas = SpdUiAtlas.GetIcon(icon);
            image.Texture = atlas;
            image.CustomMinimumSize = atlas.Region.Size * 2;
        }
        var label = header.GetNode<Label>("Title");
        label.Text = title;
        label.AddThemeFontOverride("font", SpdTypography.Text);
        var closeBtn = header.GetNode<Button>("ModalCloseButton");
        closeBtn.TooltipText = MenuWidgets.Local("关闭 (Esc)", "關閉 (Esc)", "Close (Esc)");
        var closeIcon = SpdUiAtlas.GetIcon(SpdIconType.Close);
        closeBtn.GetNode<TextureRect>("Icon").Texture = closeIcon;
        closeBtn.CustomMinimumSize = closeIcon.Region.Size * 2 + Vector2.One * 12;
        SpdUiAtlas.StyleChromeButton(closeBtn, SpdChromeType.GreyButtonTr, 2, compact: true);
        closeBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            Close();
        };

        // 允许从选项或正文开始滑动。滚动容器接管手势后会取消按钮的按下状态。
        _bodyContainer.MouseFilter = MouseFilterEnum.Pass;
        _bodyContainer.ChildEnteredTree += child =>
        {
            if (child is BaseButton or RichTextLabel { ScrollActive: false, SelectionEnabled: false })
                ((Control)child).MouseFilter = MouseFilterEnum.Pass;
        };

        // 旧弹窗按 2 倍界面尺寸排版，只缩放居中层，窗口外区域与触控范围始终覆盖视口。
        void FitBody()
        {
            if (Size.X <= 0 || Size.Y <= 0) return;
            var frame = _panel.GetThemeStylebox("panel").GetMinimumSize();
            float fixedHeight = frame.Y + header.GetCombinedMinimumSize().Y +
                                divider.CustomMinimumSize.Y + 2 * rootVBox.GetThemeConstant("separation");
            // 在弹窗外保留可点按的窗口外区域，窄屏保留完整行宽，矮屏至少留出一行操作区。
            float heightLimit = Size.Y * .8f;
            float scale = MathF.Min(MenuWidgets.Zoom(Size) / 2f, MathF.Min(
                Size.X * .84f / _panel.GetCombinedMinimumSize().X,
                heightLimit / (fixedHeight + 60f)));
            center.Scale = Vector2.One * scale;
            center.Size = Size / scale;
            UpdateShadow();
            // 短文和少量选项只占实际内容高度，超出窗口上限时仅滚动正文。
            float available = MathF.Min(maxHeight, MathF.Floor(heightLimit / scale)) - fixedHeight;
            float content = MathF.Ceiling(_bodyContainer.GetCombinedMinimumSize().Y);
            scroll.CustomMinimumSize = new Vector2(width - frame.X, MathF.Min(content, MathF.Max(0, available)));
        }
        Resized += FitBody;
        _panel.MinimumSizeChanged += FitBody;
        header.MinimumSizeChanged += FitBody;
        _bodyContainer.MinimumSizeChanged += FitBody;
        FitBody();
    }

    public override void _Notification(int what)
    {
        if ((long)what is NotificationWMWindowFocusOut or NotificationApplicationFocusOut)
            _pressedOutside = false;
    }

    public override void _EnterTree() => GetViewport().GuiGetFocusOwner()?.ReleaseFocus();

    // 先于下层 MenuLayer 处理返回键，坏档提示只关闭自身。
    public override void _Input(InputEvent @event)
    {
        if (IsVisibleInTree() && MenuLayer.IsTop(this) &&
            @event is InputEventKey { Pressed: true, Echo: false } key && MenuLayer.WindowBack(key, GetViewport()))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    public void Close()
    {
        if (IsQueuedForDeletion()) return;
        SetProcessInput(false);
        Hide();
        QueueFree();
        Closed?.Invoke();
    }
}
