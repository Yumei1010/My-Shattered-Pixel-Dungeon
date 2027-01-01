using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private Vector2I _previousSize;
    private DungeonHudView _hud = null!;
    private InterlevelView _entry = null!;
    private InventoryPaneView _inventory = null!;
    private Control? _entryStory;
    private ItemHintView _itemHint = null!;
    private Label _entryLoading = null!;
    private Tween? _entryFadeTween;
    private Button _restoreStory = null!;
    private Key? _entryKey;
    private int _bagId;
    private long? _seed;
    private int _deepest;
    private bool _dockDimmed;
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
        _hud.Layout(Size, zoom);
        var overlay = _entry.GetNode<Control>("Overlay");
        overlay.SetAnchorsPreset(LayoutPreset.TopLeft);
        overlay.Scale = Vector2.One * zoom;
        overlay.Size = Size / zoom;
        overlay.Position = Vector2.Zero;
        _entry.LayoutEntryArt();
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
        _throwPrompt.Layout(_hud, true, right);
        _examinePrompt.Layout(_hud, false, right);
        LayoutPromptLog();
    }

    private void LayoutPromptLog()
    {
        var prompt = _throwPrompt.Visible ? _throwPrompt : _examinePrompt;
        _hud.Log.Avoid(prompt, _hud.Scale);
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
        _hud = GetNode<DungeonHudView>("DungeonHud");
        _hud.Bind();
        _itemHint = _hud.GetNode<ItemHintView>("ItemHint");
        _entry = GetNode<InterlevelView>("Interlevel");
        MoveChild(_entry, -1);
        _entry.Bind();
        _entryArt = _entry.ArtNode;
        _entryStory = _entry.Story;
        _entryLoading = _entry.Loading;
        _restoreStory = _entry.Restore;
        _entry.ContinueRequested += ContinueEntry;
        _entry.FoldRequested += SetStoryFolded;
        ConfigureEntry(1, "descend");
        var status = _hud.GetNode<Control>("StatusPane");
        _avatarRect = status.GetNode<TextureRect>("HeroAvatar");
        _buffBar = status.GetNode<HBoxContainer>("BuffScroll/BuffBar");
        _statusHud = status;
        _barHud = _hud.GetNode<Control>("HeroBarsButton");
        _dockHud = _hud.GetNode<Control>("Dock");
        _gameLogLabel = _hud.Log.Label;
        _depthLabel = _hud.GetNode<Label>("MenuPane/DepthLabel");
        _inventory = _hud.GetNode<InventoryPaneView>("Dock/InventoryPane");
        BindInventoryPane();
        BindContextActions();
        BindThrowPrompt();
        _examinePrompt = _hud.GetNode<MapPromptView>("ExaminePrompt");
        _examinePrompt.Bind(false);
        _examinePrompt.CancelRequested += EndExamine;
        _searchButton = _hud.GetNode<Button>("Dock/DesktopToolbar/SearchToolButton");
        _pauseButton = _hud.GetNode<Button>("MenuPane/PauseMenuButton");
        _hud.Menu.PauseRequested += OpenPauseMenu;
        var toolbar = _hud.Toolbar;
        _backpackButton = toolbar.GetNode<Button>("BackpackToolButton");
        toolbar.Bind((button, click, hold) => BindHold(button, click, hold));
        toolbar.ToolRequested += (tool, held) =>
        {
            switch (tool)
            {
                case "Backpack": if (held) OpenQuickBag(); else ToggleInventory(); break;
                case "Search": if (held) SearchNow(); else ExamineOrSearch(); break;
                case "Wait": if (held) BeginRest(); else WaitOnce(); break;
            }
        };
        _quickSlotBar = toolbar.GetNode<QuickSlotBarView>("QuickSlots");
        _quickSlotBar.GestureStarted += slot => BeginSlotGesture(slot, null);
        _quickSlotBar.GestureEnded += EndSlotGesture;
        _quickSlotBar.ActivationRequested += index =>
        {
            if (!HasActiveViewSession) return;
            CancelAutoWalk();
            if (CanAcceptMapInput()) ActivateQuickSlot(index);
        };
        _quickSlotBar.BindingRequested += (index, held) =>
        {
            if (!HasActiveViewSession) return;
            CancelAutoWalk();
            if (!CanAcceptMapInput()) return;
            if (held) MenuDisplay.HeldFeedback();
            PickQuickSlotItem(index);
        };
        SpdTypography.ApplyHud(_hud);
        Resized += LayoutHud;
        RefreshHudText();
    }

    private void TickTurnDial(float delta)
    {
        var view = _dungeonCanvas.CurrentSnapshot;
        bool busy = view is { Hero.IsAlive: true, Hero.PendingResurrection: false, IsGameOver: false }
            && (_instantTurn || HasPendingIntentRequest || _presentation != null || _resting || HasAutoWalkTarget);
        _instantTurn = false;
        _hud.Status.TickTurnDial(delta, busy, _presentation != null, view?.SimulationNow ?? 0f);
    }

    // ItemSlot.enable、Toolbar.Tool.enable 只淡化前景。保留格底、占位透明度和装备等级颜色。
    private void SetDockDimmed(bool dimmed)
    {
        if (_dockDimmed == dimmed) return;
        _dockDimmed = dimmed;
        _inventory.SetDimmed(dimmed);
        _quickSlotBar.SetDimmed(dimmed);
        _hud.Toolbar.SetDimmed(dimmed);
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
