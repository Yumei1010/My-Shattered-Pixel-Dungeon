using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private Vector2I _previousSize;
    private Control _hud = null!, _entry = null!;
    private InventoryPaneView _inventory = null!;
    private Control? _entryStory, _itemHint;
    private Label _entryLoading = null!;
    private Tween? _entryFadeTween;
    private Button _restoreStory = null!;
    private Key? _entryKey;
    private int _bagId;
    private long? _seed;
    private int _deepest;
    private readonly List<CanvasItem> _toolIcons = [];
    private bool _dockDimmed;
    private TextureRect _busyIndicator = null!;
    private Polygon2D _turnCounter = null!;
    private float _dialAngle, _turnSweep;
    private bool _instantTurn;

    public override void _EnterTree()
    {
        if (!_uiBuilt)
            return;

        if (GetWindow() is { } window)
        {
            _previousSize = window.ContentScaleSize;
            if (!SpdUiAudio.IsHeadless)
                window.ContentScaleSize = Vector2I.Zero;
        }

        Resized += LayoutHud;
        LayoutHud();
        if (IsInstanceValid(_entry))
        {
            ResetEntry();
            _restoreStory.Hide();
            var overlay = _entry.GetNode<Control>("Overlay");
            overlay.Show();
            overlay.Modulate = Colors.White;
            _entry.Modulate = Colors.White;
            _entry.Show();
        }
        if (IsInstanceValid(_entryStory))
            _entryStory!.Hide();

        StartViewSessionAsync();
    }

    public override void _ExitTree()
    {
        ResetEntry();
        InvalidateViewSession();
        Resized -= LayoutHud;
        if (GetWindow() is { } window)
            window.ContentScaleSize = _previousSize;
    }

    internal void LayoutHud()
    {
        if (Size.X <= 0 || Size.Y <= 0) return;
        float zoom = MenuWidgets.Zoom(Size);
        _dungeonCanvas.SetDefaultZoom(MenuWidgets.MapZoom(Size));
        SpdTypography.SetTextZoom(zoom);
        CancelGestures();
        foreach (var layer in new[] { _hud, _entry.GetNode<Control>("Overlay") })
        {
            layer.SetAnchorsPreset(LayoutPreset.TopLeft);
            layer.Scale = Vector2.One * zoom;
            layer.Size = Size / zoom;
            // 4.8 调整尺寸会按双向生长保留中心，缩放层需要与视口左上角对齐。
            layer.Position = Vector2.Zero;
        }
        LayoutEntryArt();
        LayoutMapOverlay();
        LayoutBossBar();
    }

    private void LayoutMapOverlay()
    {
        // GameScene 在背包占据地图中心时上移视野，偏移按物理像素计算。
        var space = _hud.Size;
        // 教学期间隐藏的是整条 Dock，子节点仍保留玩家的背包开关。
        bool inventoryVisible = _dockHud.Visible && _inventory.Visible;
        var shift = inventoryVisible ? Mathf.Max(0, Mathf.Min(300 - space.Y, 460 - space.X)) : 0;
        _dungeonCanvas.SetCameraLift(shift);
        var right = inventoryVisible ? space.X - _inventory.Size.X - 10 : space.X;
        LayoutPrompt(_throwPrompt, "CancelThrow", right);
        LayoutPrompt(_examinePrompt, "CancelExamine", right);
        LayoutPromptLog();
    }

    private void LayoutPrompt(Control panel, string cancelName, float right)
    {
        var prompt = panel.GetNode<Label>("Prompt");
        var cancel = panel.GetNode<Button>(cancelName);
        // Toast 留两侧内边距及文字到关闭图标的间隙，按钮热区独立于图标宽度。
        const int inset = 6, gap = 2;
        float textWidth = SpdTypography.CaptionWidth(prompt);
        float width = textWidth + inset * 2 + gap + cancel.Icon.GetWidth();
        var left = Mathf.Max(0, Mathf.Min((_hud.Size.X - width) / 2, right - width));
        panel.Size = new(width, panel.Size.Y);
        var status = _hud.GetNode<Control>("StatusPane");
        var top = _hud.Size.Y - 60;
        if (left < status.Size.X)
            top = Mathf.Min(top, _hud.Size.Y - status.Size.Y - 2 - panel.Size.Y);
        // 奇数逻辑宽度在偶数倍率下可能居于半格。投掷提示按屏幕像素取整，图标与实际命中区一致。
        if (panel == _throwPrompt)
        {
            panel.Scale = _hud.Scale;
            panel.Position = (new Vector2(left, top) * _hud.Scale).Round();
        }
        else panel.Position = new(Mathf.Round(left), top);
        prompt.Position = new(inset, prompt.GetLineCount() == 1 ? 1 : 0);
        prompt.Size = new(textWidth, panel.Size.Y);
        if (panel == _throwPrompt)
        {
            cancel.Size = cancel.Icon.GetSize();
            cancel.Position = new(width - inset - cancel.Size.X, (panel.Size.Y - cancel.Size.Y) / 2);
            return;
        }
        cancel.Position = new(Mathf.Max(prompt.Position.X + prompt.Size.X,
            width - inset - (cancel.Size.X + cancel.Icon.GetWidth()) / 2), (panel.Size.Y - cancel.Size.Y) / 2);
    }

    private void LayoutPromptLog()
    {
        var prompt = _throwPrompt.Visible ? _throwPrompt : _examinePrompt;
        var log = _gameLogLabel.GetParent<Control>();
        // 小窗口并排空间不足时整块上移，避免将日志挤成单字列。
        var at = prompt.GlobalPosition / _hud.Scale;
        var lift = prompt.Visible && at.X < log.Size.X ? Mathf.Min(0, at.Y - 2 - log.Position.Y - log.Size.Y) : 0;
        _gameLogLabel.OffsetTop = lift + Math.Min(0, log.Size.Y - _gameLogLabel.GetContentHeight());
        _gameLogLabel.OffsetBottom = lift;
    }

    private void RefreshHudText()
    {
        _gameLogLabel.AddThemeFontOverride("normal_font", SpdTypography.Text);
        SpdTypography.StyleLabel(_throwPrompt.GetNode<Label>("Prompt"));
        SpdTypography.StyleLabel(_examinePrompt.GetNode<Label>("Prompt"));
        _inventory.RefreshTypography();
        RefreshEntryText();
        RefreshAimPrompt();
        _examinePrompt.GetNode<Label>("Prompt").Text = MenuWidgets.T("ui.toolbar.examine_prompt");
        string Hint(string action) => MenuWidgets.T(DesktopBindings.Prefix + action) + DesktopBindings.Hint(action);
        SetHudHint(_searchButton, Hint("examine") + MenuWidgets.Local(" · 再按或长按搜索", " · 再按或按住搜尋", " · Press again or hold to search"));
        SetHudHint(_hud.GetNode<Button>("Dock/DesktopToolbar/WaitToolButton"), Hint("wait_or_pickup") + " · " + Hint("rest"));
        SetHudHint(_backpackButton, Hint("inventory"));
        SetHudHint(_hud.GetNode<Button>("StatusPane/HeroStatusButton"), Hint("hero_info"));
        SetHudHint(_hud.GetNode<Button>("HeroBarsButton"), Hint("hero_info"));
        SetHudHint(_journalButton, Hint("journal"));
        SetHudHint(_hud.GetNode<Button>("MenuPane/PauseMenuButton"), MenuWidgets.T(DesktopBindings.Prefix + "menu") + DesktopBindings.Hint("back"));
        SetHudHint(_resumeTag, Hint("tag_resume"));
        SetHudHint(_dangerTag, MenuWidgets.T(DesktopBindings.Prefix + "tag_danger") + DesktopBindings.Hint("cycle"));
        if (_latestSnapshot != null)
        {
            RefreshQuickSlotsUi(_latestSnapshot.Hero);
            PopulateEffects(_buffBar, _latestSnapshot, true);
            SetAttackTarget(_attackTarget);
            RefreshLootTag(_latestSnapshot);
            RefreshLogDisplay();
        }
        LayoutHud();
    }

    private void RefreshEntryText()
    {
        var text = _entryStory!.GetNode<Label>("StoryText");
        SpdTypography.StyleLabel(text);
        SpdTypography.StyleLabel(_entryLoading);
        // 英文介绍有十行，按六像素行距排版。
        text.AddThemeConstantOverride("line_spacing", MenuWidgets.Language == "eng" ? -3 : -2);
        var actions = text.GetNode<Control>("Actions");
        var caption = actions.GetNode<Label>("Continue/Caption");
        SpdTypography.StyleLabel(caption, dialog: true);
        caption.Text = MenuWidgets.T("scenes.interlevelscene.continue");
        float width = Mathf.Max(48, caption.Position.X + caption.GetCombinedMinimumSize().X + 6);
        actions.OffsetLeft = -width / 2;
        actions.OffsetRight = width / 2;
        caption.OffsetRight = width - 4;
        actions.GetNode<Button>("Fold").Position = new(width + 2, 0);
    }

    private void BindHud()
    {
        _hud = GetNode<Control>("DungeonHud");
        _itemHint = _hud.GetNode<Control>("ItemHint");
        _entry = GetNode<Control>("Interlevel");
        MoveChild(_entry, -1);
        // 导出场景中也要覆盖整个视口，只有 Overlay 使用逻辑像素。
        _entry.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _entry.GetNode<ColorRect>("Black").SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _entryArt = _entry.GetNode<TextureRect>("Sewers");
        _entryArt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _entry.ZIndex = 100;
        _entry.Show();
        var story = _entry.GetNode<Control>("Overlay/Story");
        _entryStory = story;
        var shade = MenuLayer.AddWindowShadow(story.GetParent<Control>());
        void FitStoryShadow() => MenuLayer.FitShadow(shade, story);
        story.ItemRectChanged += FitStoryShadow;
        story.VisibilityChanged += FitStoryShadow;
        _entryLoading = _entry.GetNode<Label>("Overlay/Loading");
        story.Hide();
        FitStoryShadow();
        var text = story.GetNode<Label>("StoryText");
        var next = text.GetNode<Button>("Actions/Continue");
        ConfigureEntry(1, "descend");
        MenuWidgets.Skin(next, "grey_button_tr");
        next.Pressed += ContinueEntry;
        var fold = text.GetNode<Button>("Actions/Fold");
        fold.GetNode<TextureRect>("Glyph").FlipV = true;
        _restoreStory = _entry.GetNode<Button>("RestoreStory");
        fold.Pressed += () => SetStoryFolded(true);
        _restoreStory.Pressed += () => SetStoryFolded(false);
        var status = _hud.GetNode<Control>("StatusPane");
        _avatarRect = status.GetNode<TextureRect>("HeroAvatar");
        _levelBadge = status.GetNode<Label>("LevelLabel");
        _busyIndicator = status.GetNode<TextureRect>("TurnDial/BusyIndicator");
        _turnCounter = status.GetNode<Polygon2D>("TurnDial/Counter");
        _hpBar = status.GetNode<TextureRect>("HpBar");
        _hpLabel = status.GetNode<Label>("HpLabel");
        _expBar = status.GetNode<TextureRect>("ExpBar");
        _expLabel = status.GetNode<Label>("ExpLabel");
        _buffBar = status.GetNode<HBoxContainer>("BuffScroll/BuffBar");
        _statusHud = status;
        _barHud = _hud.GetNode<Control>("HeroBarsButton");
        _dockHud = _hud.GetNode<Control>("Dock");
        _gameLogLabel = _hud.GetNode<RichTextLabel>("GameLogPanel/GameLogLabel");
        _depthLabel = _hud.GetNode<Label>("MenuPane/DepthLabel");
        _inventory = _hud.GetNode<InventoryPaneView>("Dock/InventoryPane");
        BindInventoryPane();
        BindContextActions();
        BindThrowPrompt();
        _examinePrompt = _hud.GetNode<Control>("ExaminePrompt");
        _examinePrompt.GetNode<Button>("CancelExamine").Pressed += EndExamine;
        _searchButton = _hud.GetNode<Button>("Dock/DesktopToolbar/SearchToolButton");
        _pauseButton = _hud.GetNode<Button>("MenuPane/PauseMenuButton");
        _pauseButton.Pressed += OpenPauseMenu;
        var toolbar = _hud.GetNode<Control>("Dock/DesktopToolbar");
        _backpackButton = toolbar.GetNode<Button>("BackpackToolButton");
        BindHold(_backpackButton, ToggleInventory, OpenQuickBag);
        BindHold(_searchButton, ExamineOrSearch, SearchNow);
        var wait = toolbar.GetNode<Button>("WaitToolButton");
        BindHold(wait, WaitOnce, BeginRest);
        var template = ItemScene("res://scenes/ui/component/dungeon/item_slot.tscn");
        for (int i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            int index = i;
            bool last = i == HeroQuickSlotsState.SlotCount - 1;
            var button = template.Instantiate<ItemSlotView>();
            button.Name = $"QuickSlotButton_{i+1}";
            button.CustomMinimumSize = new(i == 0 ? 20 : last ? 19 : 18, 24);
            var frame = new StyleBoxTexture
            {
                Texture = SpdUiAtlas.ToolbarTexture,
                RegionRect = new Rect2(i == 0 ? 86 : last ? 106 : 88, 0, button.CustomMinimumSize.X, 24)
            };
            button.Flat = false;
            foreach (var state in new[] { "normal", "hover", "pressed" })
                button.AddThemeStyleboxOverride(state, frame);
            BindHold(button, () => ActivateQuickSlot(index), () => PickQuickSlotItem(index));
            button.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right or MouseButton.Middle } click)
                {
                    button.AcceptEvent();
                    CancelAutoWalk();
                    if (!CanAcceptMapInput()) return;
                    if (click.ButtonIndex == MouseButton.Middle) ActivateQuickSlot(index);
                    else PickQuickSlotItem(index);
                }
            };
            toolbar.GetNode("QuickSlots").AddChild(button);
            _quickSlotButtons[i] = button;
            button.ConfigureShortcut(i == 0, last);
        }
        _toolIcons.AddRange([_searchButton.GetNode<TextureRect>("Icon"), wait.GetNode<TextureRect>("Icon"),
            toolbar.GetNode<TextureRect>("BackpackToolButton/Icon"), toolbar.GetNode<TextureRect>("BackpackToolButton/Arrow")]);
        SpdTypography.ApplyHud(_hud);
        _hpLabel.Modulate = new Color(1, 1, 1, .6f);
        _expLabel.Modulate = new Color(1, 1, .667f, .6f);
        Resized += LayoutHud;
        RefreshHudText();
    }

    // SPD 4.0.3 StatusPane、BusyIndicator、CircleArc。转速用画面时间，扇形只看模拟时间。
    private void TickTurnDial(float delta)
    {
        _dialAngle = (_dialAngle + Mathf.Tau * 2 * delta) % Mathf.Tau;
        var view = _dungeonCanvas.CurrentSnapshot;
        _busyIndicator.Visible = view is { Hero.IsAlive: true, Hero.PendingResurrection: false, IsGameOver: false }
            && (_instantTurn || HasPendingIntentRequest || _presentation != null || _resting || HasAutoWalkTarget);
        _instantTurn = false;
        if (_busyIndicator.Visible) _busyIndicator.Rotation = _dialAngle;

        // 反击等动作结束前，保留出手时的扇形。半回合剩余时仍能看到左半圆。
        if (_presentation != null) return;
        float sweep = (1f - (view?.SimulationNow ?? 0f) % 1f) % 1f;
        if (_turnSweep == sweep) return;
        _turnSweep = sweep;
        _turnCounter.Visible = sweep > 0;
        if (!_turnCounter.Visible) return;
        const int segments = 18;
        var points = new Vector2[segments + 2];
        for (int i = 0; i <= segments; i++)
            points[i + 1] = Vector2.Up.Rotated(-Mathf.Tau * sweep * (segments - i) / segments) * 4.25f;
        _turnCounter.Polygon = points;
    }

    // ItemSlot.enable、Toolbar.Tool.enable 只淡化前景。保留格底、占位透明度和装备等级颜色。
    private void SetDockDimmed(bool dimmed)
    {
        if (_dockDimmed == dimmed) return;
        _dockDimmed = dimmed;
        _inventory.SetDimmed(dimmed);
        foreach (var slot in _quickSlotButtons) slot.SetDimmed(dimmed);
        foreach (var tool in _toolIcons)
            tool.SelfModulate = new Color(tool.SelfModulate, dimmed ? .4f : 1f);
    }

    private ShaderMaterial? _heldHighlight;

    // QuickSlotButton 和背包格的 lightness(0.7)，在实际抬手或取消时恢复装备光效。
    private ShaderMaterial HeldHighlight()
    {
        if (_heldHighlight != null) return _heldHighlight;
        _heldHighlight = new ShaderMaterial { Shader = GD.Load<Shader>("res://resource/shaders/noosa_color.gdshader") };
        _heldHighlight.SetShaderParameter("color_mul", new Vector4(.6f, .6f, .6f, 1));
        _heldHighlight.SetShaderParameter("color_add", new Vector4(.4f, .4f, .4f, 0));
        return _heldHighlight;
    }

    private void ToggleInventory()
    {
        HideItemHint();
        InterruptInput();
        CancelSelection();
        _inventory.Visible = !_inventory.Visible;
        LayoutMapOverlay();
        _hud.GetNode<TextureRect>("Dock/DesktopToolbar/BackpackToolButton/Arrow").FlipV = _inventory.Visible;
    }

    private void SelectBag(int id)
    {
        CancelAutoWalk();
        SpdUiAudio.PlayClick(this);
        CancelSelection();
        CancelPress();
        _bagId = id;
        if (!_inventory.Visible) ToggleInventory();
        if (_latestSnapshot != null) RefreshInventory(_latestSnapshot.Hero);
    }

    private void RefreshInventory(HeroSnapshot hero)
    {
        HideItemHint();
        _bagId = _inventory.Render(hero, _bagId, item => ItemTitle(item),
            _picker is { Window: null } ? _picker.Prompt : null, _picker?.Allow);
    }

    private readonly EquipmentGlow _equipmentGlow = new();

    private void SetSlot(ItemSlotView slot, ItemSnapshot? item, bool water = false, bool equipped = false)
    {
        var hero = _latestSnapshot?.Hero;
        slot.Render(item, hero, _equipmentGlow.For(item, hero), water: water, equipped: equipped,
            excluded: water && hero?.WaterskinLost == true);
    }
}
