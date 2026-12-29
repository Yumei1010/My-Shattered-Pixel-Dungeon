using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版 Chrome.WINDOW 的居中模态窗口，支持点击窗口外区域或按 Esc 关闭。
/// </summary>
public sealed partial class SpdChromeWindow : Control
{
    private readonly VBoxContainer _bodyContainer = new();
    private readonly PanelContainer _panel = new();
    private bool _pressedOutside;

    public VBoxContainer Body => _bodyContainer;
    public event Action? Closed;

    public static SpdChromeWindow Create(
        string title,
        SpdIconType? titleIcon = null,
        float width = 560f,
        float maxHeight = 460f)
    {
        var modal = new SpdChromeWindow();
        modal.Build(title, titleIcon, width, maxHeight);
        return modal;
    }

    private void Build(string title, SpdIconType? titleIcon, float width, float maxHeight)
    {
        Name = "SpdChromeWindow";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var dimmer = new Control { MouseFilter = MouseFilterEnum.Stop };
        dimmer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        dimmer.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse) return;
            bool outside = !_panel.GetGlobalRect().HasPoint(mouse.GlobalPosition);
            if (!mouse.Pressed && !mouse.Canceled && _pressedOutside && outside && MenuLayer.IsTop(this))
                Close();
            _pressedOutside = mouse.Pressed && outside && !mouse.Canceled;
        };
        AddChild(dimmer);

        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(center);

        _panel.CustomMinimumSize = new Vector2(width, 0f);
        _panel.TextureFilter = TextureFilterEnum.Nearest;
        _panel.MouseFilter = MouseFilterEnum.Stop;
        _panel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.Window, pixelScale: 3, contentMarginX: 18f, contentMarginY: 18f));
        center.AddChild(_panel);
        var shadow = MenuLayer.AddWindowShadow(this);
        void UpdateShadow() => MenuLayer.FitShadow(shadow, _panel, center.Scale.X, 32);
        _panel.ItemRectChanged += UpdateShadow;

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(rootVBox);

        // 标题栏（左图标 + 金色标题 + 右关闭按钮）
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        rootVBox.AddChild(header);

        if (titleIcon is { } icon)
        {
            var atlas = SpdUiAtlas.GetIcon(icon);
            header.AddChild(new TextureRect
            {
                Texture = atlas,
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(atlas.Region.Size.X * 2, atlas.Region.Size.Y * 2),
                SizeFlagsVertical = SizeFlags.ShrinkCenter
            });
        }

        var titleLabel = SpdUiAtlas.CreatePixelLabel(title, 22, SpdUiAtlas.TitleGold);
        titleLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(titleLabel);

        var closeBtn = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Close, MenuWidgets.Local("关闭 (Esc)", "關閉 (Esc)", "Close (Esc)"), iconScale: 2, chrome: SpdChromeType.GreyButtonTr);
        closeBtn.Name = "ModalCloseButton";
        closeBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            Close();
        };
        header.AddChild(closeBtn);

        var divider = new ColorRect
        {
            Color = new Color(0.14f, 0.14f, 0.16f, 0.9f),
            CustomMinimumSize = new Vector2(0f, 3f)
        };
        rootVBox.AddChild(divider);

        var scroll = new ScrollContainer
        {
            FollowFocus = true,
            ScrollDeadzone = 2,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        // 允许从选项或正文开始滑动。滚动容器接管手势后会取消按钮的按下状态。
        _bodyContainer.MouseFilter = MouseFilterEnum.Pass;
        _bodyContainer.ChildEnteredTree += child =>
        {
            if (child is BaseButton or RichTextLabel { ScrollActive: false, SelectionEnabled: false })
                ((Control)child).MouseFilter = MouseFilterEnum.Pass;
        };
        _bodyContainer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bodyContainer.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_bodyContainer);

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
