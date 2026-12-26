using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版 Chrome.WINDOW 的桌面端居中模态窗口，支持点击暗幕或按 Esc 关闭。
/// </summary>
public sealed partial class SpdChromeWindow : Control
{
    private readonly VBoxContainer _bodyContainer = new();
    private readonly PanelContainer _panel = new();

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

        var dimmer = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.58f),
            MouseFilter = MouseFilterEnum.Stop
        };
        dimmer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bool pressedOutside = false;
        dimmer.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse) return;
            if (!mouse.Pressed && pressedOutside && !_panel.GetGlobalRect().HasPoint(mouse.GlobalPosition))
            {
                SpdUiAudio.PlayClick(this);
                Close();
            }
            pressedOutside = mouse.Pressed;
        };
        AddChild(dimmer);

        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        _panel.CustomMinimumSize = new Vector2(width, 0f);
        _panel.TextureFilter = TextureFilterEnum.Nearest;
        _panel.MouseFilter = MouseFilterEnum.Stop;
        _panel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.Window, pixelScale: 3, contentMarginX: 24f, contentMarginY: 20f));
        center.AddChild(_panel);

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 12);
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
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _bodyContainer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bodyContainer.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_bodyContainer);

        // 保持标题、关闭按钮与边框可见。正文独立滚动，窗口放大后恢复原始高度。
        void FitBody()
        {
            var frame = _panel.GetThemeStylebox("panel").GetMinimumSize();
            float fixedHeight = frame.Y + header.GetCombinedMinimumSize().Y +
                                divider.CustomMinimumSize.Y + 2 * rootVBox.GetThemeConstant("separation");
            float preferred = MathF.Min(maxHeight - 96f, 340f);
            scroll.CustomMinimumSize = new Vector2(width - frame.X, Math.Clamp(Size.Y - fixedHeight - 12f, 0, preferred));
        }
        Resized += FitBody;
        header.MinimumSizeChanged += FitBody;
        FitBody();
    }

    public override void _EnterTree() => GetViewport().GuiGetFocusOwner()?.ReleaseFocus();

    // 先于下层 MenuLayer 处理返回键，坏档提示只关闭自身。
    public override void _Input(InputEvent @event)
    {
        if (IsVisibleInTree() && MenuLayer.IsTop(this) &&
            @event is InputEventKey { Pressed: true, Echo: false } key && MenuLayer.IsBack(key, GetViewport()))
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
