// SPD 4.0.3 (0fbf411d), Window, ShadowBox. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// Each layer owns one input boundary. Parent controls stay alive while a detail is open.
public partial class MenuLayer : Control
{
    public Control Surface => GetNode<Control>("Surface");
    public Action? Dismissed;
    public bool Busy { get; set; }
    internal bool RequireChoice { get; set; }
    internal bool DismissOnPointerExit { get; set; }
    internal Action<Key>? CaptureKey { get; set; }
    internal Func<Key, bool>? HandleKey { get; set; }
    internal bool KeepEnemyInView { get; set; }
    private Action? _cycle;
    private bool _cycleHeld;
    private bool _pressedOutside;
    private bool _pressedBackground;
    private Action? _layout;
    private Control? _frame;
    public static MenuLayer Open(Control host, string name = "SpdChromeWindow")
    {
        // 确认回调可能在旧窗口排队释放的同帧重开同名窗口。
        if (host.GetNodeOrNull(name) is MenuLayer { Visible: false } old)
            old.Name = $"Closing{old.GetInstanceId()}";
        var layer = UiScenes.Create<MenuLayer>("menu/menu_layer");
        layer.Name = name;
        host.GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        host.AddChild(layer);
        layer.Resized += layer.Reflow;
        layer.Reflow();
        return layer;
    }

    public void Reflow()
    {
        float zoom = Zoom(Size);
        Surface.Scale = Vector2.One * zoom;
        Surface.Size = Size / zoom;
        Surface.Position = Vector2.Zero;
        _layout?.Invoke();
    }

    // ShadowBox 用一像素边缘放大成 16 个界面像素，跟随窗口实际大小，不遮挡点击。
    internal static NinePatchRect AddWindowShadow(Control host)
        => UiScenes.Add<NinePatchRect>(host, "component/common/window_shadow");

    internal Panel PanelView(string path)
        => UiScenes.Add<Panel>(Surface, "panel/" + path);

    internal static void FitShadow(NinePatchRect shadow, Control frame, float scale = 1, float margin = 16)
    {
        shadow.Visible = frame.Visible && frame.Size.X > 0 && frame.Size.Y > 0;
        shadow.Position = (frame.Position - Vector2.One * margin) * scale;
        shadow.Scale = Vector2.One * (margin * scale);
        shadow.Size = frame.Size / margin + Vector2.One * 2;
    }

    public void Mount(Control frame, Action? cycle = null)
    {
        _cycle = cycle;
        if (frame.GetParent() != Surface) Surface.AddChild(frame);
        if (_frame == frame) return;
        _frame = frame;
        var shadow = AddWindowShadow(Surface);
        void UpdateShadow() => FitShadow(shadow, frame);
        frame.ItemRectChanged += UpdateShadow;
        frame.VisibilityChanged += UpdateShadow;
        frame.TreeExiting += () =>
        {
            frame.ItemRectChanged -= UpdateShadow;
            frame.VisibilityChanged -= UpdateShadow;
            if (IsInstanceValid(shadow)) shadow.QueueFree();
        };
        UpdateShadow();
    }

    public void Close()
    {
        if (Busy || IsQueuedForDeletion()) return;
        SetProcessInput(false);
        Hide();
        Dismissed?.Invoke();
        QueueFree();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_frame == null || e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse) return;
        bool outside = !_frame.GetGlobalRect().HasPoint(mouse.GlobalPosition);
        if (mouse.Pressed) _pressedOutside = outside;
        else
        {
            if (_pressedOutside && outside && !mouse.Canceled && !RequireChoice) Close();
            _pressedOutside = false;
        }
        AcceptEvent();
    }

    internal static bool IsBack(InputEventKey key, Viewport viewport) =>
        viewport.GuiGetFocusOwner() is LineEdit or TextEdit ? key.Keycode == Key.Escape :
            DesktopBindings.Resolve(key.Keycode) == Key.Escape;

    // Window 允许独立 WAIT 快捷键返回，默认的“等待或拾取”仍由地图处理。
    internal static bool WindowBack(InputEventKey key, Viewport viewport) =>
        IsBack(key, viewport) || viewport.GuiGetFocusOwner() is not (LineEdit or TextEdit) &&
        DesktopBindings.Resolve(key.Keycode) == Key.F13;

    internal static bool IsTop(Control layer)
    {
        var parent = layer.GetParent();
        for (int i = parent.GetChildCount() - 1; i > layer.GetIndex(); i--)
            if (parent.GetChild(i) is (MenuLayer or SpdChromeWindow) and Control { Visible: true } sibling
                && !sibling.IsQueuedForDeletion()) return false;
        return true;
    }

    public override void _Notification(int what)
    {
        if ((long)what is NotificationWMWindowFocusOut or NotificationApplicationFocusOut)
            _pressedOutside = _pressedBackground = _cycleHeld = false;
    }

    // Window.blocker 在松开点判定返回。按钮、滚动区等自行接管按下事件。
    private bool OnBackground()
    {
        for (var node = GetViewport().GuiGetHoveredControl(); node != null; node = node.GetParentControl())
        {
            if (node is BaseButton or Godot.Range or LineEdit or TextEdit or ScrollContainer or RichTextLabel) return false;
            if (node == _frame) return true;
        }
        return false;
    }

    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || !IsTop(this)) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse && _frame != null)
        {
            bool inside = _frame.GetGlobalRect().HasPoint(mouse.Position);
            bool dismiss = !mouse.Pressed && !mouse.Canceled && _pressedBackground && !inside;
            _pressedBackground = mouse.Pressed && inside && !Busy && OnBackground();
            if (dismiss && !RequireChoice)
            {
                GetViewport().SetInputAsHandled();
                Close();
            }
            return;
        }
        if (DismissOnPointerExit && e is InputEventMouseMotion motion && !motion.Relative.IsZeroApprox() && _frame != null &&
            !_frame.GetGlobalRect().HasPoint(motion.Position))
        {
            Close();
            return;
        }
        if (e is not InputEventKey k) return;
        if (Busy) { GetViewport().SetInputAsHandled(); return; }
        if (CaptureKey != null)
        {
            GetViewport().SetInputAsHandled();
            if (k.Pressed && !k.Echo) CaptureKey(k.Keycode);
            return;
        }
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit && k.Keycode != Key.Escape) return;
        var action = DesktopBindings.Resolve(k.Keycode);
        if (action == Key.Tab)
        {
            // 仅原窗口收到完整的按下和松开时换页，不把松键交给刚打开的窗口。
            GetViewport().SetInputAsHandled();
            if (k.Echo) return;
            if (!k.Pressed && _cycleHeld) _cycle?.Invoke();
            _cycleHeld = k.Pressed;
            return;
        }
        if (!k.Pressed || k.Echo) return;
        if (HandleKey?.Invoke(action) == true) { GetViewport().SetInputAsHandled(); return; }
        if (!WindowBack(k, GetViewport())) return;
        if (!RequireChoice) Close();
        GetViewport().SetInputAsHandled();
    }

    public void Page(string title, string icon, Action<Vector2> layout)
    {
        var header = UiScenes.Add<Control>(Surface, "component/common/page_header");
        var heading = FitTitle(header.GetNode<Label>("Title"), title);
        float textWidth = heading.GetThemeFont("font").GetStringSize(title, fontSize: heading.GetThemeFontSize("font_size")).X;
        var image = header.GetNode<TextureRect>("Icon");
        image.Texture = ArtTexture(icon);
        var exit = BindButton(header.GetNode<Button>("BackButton"), Close);
        _layout = () =>
        {
            var size = Surface.Size;
            heading.Position = new(size.X / 2 - 42, 0);
            image.Position = new(Mathf.Round((size.X - textWidth) / 2) - 10, 2);
            exit.Position = new(size.X - 20, 0);
            layout(size);
        };
        Reflow();
    }

    public void Tabs(float width, float height, string[] icons, Action<Control, int> populate,
        int initial = 0, bool journal = false, bool right = false)
    {
        bool fullPage = journal && GetParent() is TitlePage;
        var panel = PanelView("common/tabs");
        panel.Size = new(width, height);
        if (fullPage) panel.ThemeTypeVariation = "toast_panel";
        if (!fullPage) Mount(panel);
        var tabs = new List<Button>();
        var body = panel.GetNode<Control>("TabBody");
        int active = initial;
        void Select(int index)
        {
            active = index;
            for (int i = 0; i < tabs.Count; i++)
            {
                var b = tabs[i];
                bool selected = i == index;
                Skin(b, selected ? "tab_selected" : "tab_unselected");
                b.Size = new(width / icons.Length, journal ? 25 : selected ? 26 : 23);
                var icon = b.GetChild<TextureRect>(0);
                if (journal)
                {
                    // 未选中的图标上沿收进框下，保留图集像素比例，不挤压成正方形。
                    icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
                    icon.ClipContents = true;
                    icon.Size = new(icon.Texture.GetWidth(), selected ? 16 : 13);
                    icon.Position = new(Mathf.Round((b.Size.X - icon.Size.X) / 2), selected ? 3 : 5);
                    icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.4f);
                    continue;
                }
                var skin = b.GetThemeStylebox("normal");
                var inset = skin.GetOffset();
                var area = b.Size - skin.GetMinimumSize();
                float side = Math.Min(16, Math.Min(area.X, area.Y));
                icon.Size = Vector2.One * side;
                icon.Position = (inset + (area - icon.Size) / 2).Round();
                icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.45f);
            }
            foreach (var item in body.GetChildren()) { body.RemoveChild(item); item.QueueFree(); }
            int margin = fullPage ? 4 : 6;
            body.Position = new(margin, margin);
            body.Size = new(width - 2 * margin, height - 2 * margin);
            populate(body, index);
        }
        for (int i = 0; i < icons.Length; i++)
        {
            int index = i;
            float w = width / icons.Length;
            var b = UiScenes.Add<Button>(panel, "component/common/tab");
            b.Name = $"Tab{i}";
            b.Position = new Vector2(i * w, height - 6).Round();
            BindButton(b, () => Select(index));
            b.GetNode<TextureRect>("Icon").Texture = ArtTexture(icons[i]);
            tabs.Add(b);
        }
        panel.MoveChild(body, -1);
        _cycle = fullPage ? null : () => Select((active + 1) % icons.Length);
        Select(initial);
        void PositionPanel(Vector2 s)
        {
            if (fullPage && height != s.Y - 42)
            {
                height = s.Y - 42;
                panel.Size = new(width, height);
                foreach (var tab in tabs) tab.Position = new(tab.Position.X, height - 6);
                Select(active);
            }
            panel.Position = new Vector2(Math.Clamp((s.X - width) / 2 + (right ? (int)(s.X / 6) : 0), 0, Math.Max(0, s.X - width)),
                fullPage ? 20 : (s.Y - height - 20) / 2).Round();
        }
        if (fullPage) Page(T("scenes.journalscene.title"), "journal", PositionPanel);
        else { _layout = () => PositionPanel(Surface.Size); Reflow(); }
    }

    public void Message(string message)
    {
        var panel = PanelView("common/message");
        Mount(panel);
        var scroll = panel.GetNode<ScrollContainer>("Scroll");
        var body = BindBody(scroll.GetNode<RichTextLabel>("Body"), message);
        _layout = () =>
        {
            float height = Math.Min(DetailHeight(Surface.Size) - 12, body.GetContentHeight() + 3);
            panel.Size = new(132, height + 12);
            panel.Position = ((Surface.Size - panel.Size) / 2).Round();
            scroll.Size = new(120, height);
        };
        body.Resized += _layout;
        Reflow();
    }

    public void Detail(string title, string icon, string description, bool story = false,
        Action<Control>? footer = null, float width = 132, Action<TextureRect>? configureIcon = null)
    {
        if (story) width = 188;
        var panel = PanelView("common/detail");
        panel.Size = new(width, 60);
        if (story) panel.ThemeTypeVariation = "scroll_panel";
        Mount(panel);
        var scroll = panel.GetNode<ScrollContainer>("Scroll");
        scroll.Position = new(6, story ? 12 : 6);
        scroll.Size = new(width - 12, 40);
        var rows = Rows(scroll);
        var heading = rows.GetNode<Control>("Heading");
        var image = heading.GetNode<TextureRect>("Icon");
        image.Texture = ArtTexture(icon);
        configureIcon?.Invoke(image);
        var caption = heading.GetNode<Label>("Title");
        caption.Size = new(width - 30, 20);
        if (story)
        {
            caption.Text = title;
            caption.AddThemeFontOverride("font", MenuWidgets.Font);
            caption.AddThemeColorOverride("font_color", Colors.Black);
            caption.AddThemeConstantOverride("outline_size", 0);
        }
        else FitTitle(caption, title);
        BindBody(rows.GetNode<RichTextLabel>("Description"), description, story);
        footer?.Invoke(rows);
        _layout = () =>
        {
            float margin = story ? 24 : 12;
            float h = Math.Min(DetailHeight(Surface.Size), rows.GetCombinedMinimumSize().Y + margin);
            panel.Size = new(width, h);
            panel.Position = ((Surface.Size - panel.Size) / 2).Round();
            scroll.Size = new(width - 12, h - margin);
        };
        rows.MinimumSizeChanged += () => _layout();
        Reflow();
    }
}
