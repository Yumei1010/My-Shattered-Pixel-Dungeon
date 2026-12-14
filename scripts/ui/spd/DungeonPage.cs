using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;

using MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版桌面端 GameScene 实景地牢主页面：
/// - 底层挂载 SpdDungeonCanvas（双层 tiles_sewers.png 地形/墙顶遮挡、动态积水、迷雾、英雄/怪物/地面物品与战斗飘字）；
/// - 顶层叠加桌面端大尺寸 StatusPane（左下）、GameLog（左下浮窗）、MenuPane（右上）与 Toolbar（右下，含水袋/药水/口粮快捷槽）；
/// - 严格通过 CQRS 命令与事件和 RunSessionSystem / DungeonGameplaySystem 交互，绝不直接读写权威 Model。
/// </summary>
[Log]
[ContextAware]
public partial class DungeonPage : Control
{
    private readonly string _slotId = SpdSessionNavigation.SlotId;
    private const int StatusScale = 2;
    private const float StatusBarFullWidth = 128f * StatusScale;
    private const float AutoWalkStepInterval = 0.085f;

    private readonly SpdHeroDefinition _hero = SpdSessionNavigation.SelectedHero;
    private readonly List<string> _localHints = [];

    private SpdDungeonCanvas _dungeonCanvas = null!;
    private AudioStreamPlayer _musicPlayer = null!;

    // 实时 HUD 控件引用
    private Label _sessionInfoLabel = null!;
    private TextureRect _hpBar = null!;
    private Label _hpLabel = null!;
    private TextureRect _expBar = null!;
    private Label _expLabel = null!;
    private TextureRect _avatarRect = null!;
    private Label _levelBadge = null!;
    private Label _depthLabel = null!;
    private Label _goldLabel = null!;
    private RichTextLabel _gameLogLabel = null!;
    private readonly Button[] _quickSlotButtons = new Button[HeroQuickSlotsState.SlotCount];
    private readonly TextureRect[] _quickSlotIcons = new TextureRect[HeroQuickSlotsState.SlotCount];
    private readonly Label[] _quickSlotBadges = new Label[HeroQuickSlotsState.SlotCount];
    private HBoxContainer _buffBar = null!;
    private PanelContainer _bossBarPanel = null!;
    private Label _bossTitleLabel = null!;
    private ColorRect _bossHpFill = null!;
    private Label _bossHpLabel = null!;
    private PanelContainer _aimBannerPanel = null!;
    private Label _aimBannerLabel = null!;
    private Button _stairActionButton = null!;
    private string _currentMusicTrack = "sewers_1.ogg";

    private DungeonViewSnapshot? _latestSnapshot;
    private RunId? _activeRunId;
    private long _lastRevision;
    private RequestId? _runSnapshotRequestId;
    private RequestId? _enterDungeonRequestId;
    private RequestId? _dungeonSnapshotRequestId;
    private RequestId? _inFlightIntentRequestId;
    private RequestId? _saveRequestId;
    private RequestId? _suspendAfterSaveRequestId;
    private RequestId? _suspendRunRequestId;
    private RequestId? _endRunRequestId;
    private string _postEndTargetScene = SpdSessionNavigation.TitlePagePath;
    private bool _initialized;
    private bool _gameOverDialogShown;
    private bool _enteredFromFreshRun;

    // 鼠标远点点击连续平滑自动寻路与远程瞄准状态
    private int? _autoWalkTargetCell;
    private float _autoWalkCooldown;
    private int _lastHeroHp = -1;
    private int? _aimingItemId;
    private bool _aimingIsWand;
    private BallisticaFlags _aimingCollisionFlags = BallisticaFlags.Projectile;

    // 仅供自动化冒烟测试读取当前视图快照呈现状态的只读查询（不访问任何业务 Model）。
    public bool HasLiveDungeonSnapshot => _latestSnapshot is not null;
    public int LiveDepth => _latestSnapshot?.Depth ?? 0;
    public int LiveTurnCount => _latestSnapshot?.TurnCount ?? 0;
    public int LiveHeroCell => _latestSnapshot?.Hero.Cell ?? -1;
    public int LiveVisibleTileCount => _latestSnapshot is { } s ? s.Visible.Count(v => v) : 0;
    public int LiveVisibleMobCount => _latestSnapshot?.VisibleMobs.Length ?? 0;
    public int LiveHeroHungerLevel => _latestSnapshot?.Hero.HungerLevel ?? 0;
    public int LiveHeroMissileCount => _latestSnapshot?.Hero.MissileCount ?? 0;
    public int LiveKnownTrapCount => _latestSnapshot?.KnownTraps.Length ?? 0;
    public bool LiveIsFloorLocked => _latestSnapshot?.IsFloorLocked ?? false;
    public bool LiveHasActiveBoss => _latestSnapshot?.ActiveBoss is not null;
    public bool LiveBossBarVisible => _bossBarPanel is { Visible: true };
    public bool IsAimingMode => _aimingItemId.HasValue;
    public int LiveQuickSlotCount => _latestSnapshot is { Hero.QuickSlots: { IsDefaultOrEmpty: false } qs } ? qs.Length : 0;
    public int LiveBoundQuickSlotCount => _latestSnapshot is { Hero.QuickSlots: { IsDefaultOrEmpty: false } qs } ? qs.Count(q => q.Kind != QuickSlotBindingKind.Empty) : 0;
    public int LiveIdentificationCatalogTotal => _latestSnapshot is { IdentificationCatalog: { IsDefaultOrEmpty: false } cat } ? cat.Length : 0;
    public int LiveIdentifiedCatalogCount => _latestSnapshot is { IdentificationCatalog: { IsDefaultOrEmpty: false } cat } ? cat.Count(e => e.IsKnown) : 0;

    public string LiveQuickSlotDefinitionAt(int slotIndex)
    {
        if (_latestSnapshot?.Hero.QuickSlots is not { IsDefaultOrEmpty: false } qs || slotIndex < 0 || slotIndex >= qs.Length)
            return string.Empty;
        return qs[slotIndex].DefinitionId;
    }

    public override async void _Ready()
    {
        try
        {
            MenuDisplay.ApplyBrightness(this);
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;

            // 1. 底层实时地牢画布
            _dungeonCanvas = new SpdDungeonCanvas { Name = "DungeonCanvas" };
            _dungeonCanvas.CellClicked += OnCanvasCellClicked;
            _dungeonCanvas.AimCancelled += CancelAimingMode;
            AddChild(_dungeonCanvas);

            // 2. 下水道背景音乐（无头模式自动静默）
            _musicPlayer = new AudioStreamPlayer
            {
                Name = "DungeonMusicPlayer",
                Stream = GD.Load<AudioStream>(SpdUiAtlas.MusicRoot + "sewers_1.ogg")
            };
            AddChild(_musicPlayer);
            SpdUiAudio.ApplyMusicState(_musicPlayer);

            // 3. 桌面端 HUD 浮层
            BuildTopLeftStatusStrip();
            BuildBossHealthBar();
            BuildAimBanner();
            BuildDesktopStatusPane();
            BuildDesktopBuffBar();
            BuildDesktopMenuPane();
            BuildGameLogPanel();
            BuildDesktopToolbar();
            BuildContextualStairButton();

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            // 订阅先于请求，退出自动退订。
            this.RegisterEvent<RunSnapshotReadyEvent>(OnRunSnapshotReady).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunStateChangedEvent>(OnRunStateChanged).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunRequestResultEvent>(OnRunRequestResult).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<DungeonSnapshotReadyEvent>(OnDungeonSnapshotReady).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<DungeonStateUpdatedEvent>(OnDungeonStateUpdated).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunSaveCompletedEvent>(OnRunSaveCompleted).UnRegisterWhenNodeExitTree(this);

            _initialized = true;
            _runSnapshotRequestId = RequestId.NewId();
            this.SendCommandDetached(new RequestRunSnapshotCommand(_runSnapshotRequestId.Value), _log);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize DungeonPage: {exception}");
        }
    }

    public override void _Process(double delta)
    {
        if (_autoWalkTargetCell is not { } target)
            return;

        if (!_initialized || _inFlightIntentRequestId.HasValue || _latestSnapshot is not { } snap || snap.IsGameOver)
            return;

        if (HasModalOpen())
        {
            CancelAutoWalk();
            return;
        }

        _autoWalkCooldown -= (float)delta;
        if (_autoWalkCooldown > 0f)
            return;

        if (snap.Hero.Cell == target)
        {
            CancelAutoWalk();
            return;
        }

        DispatchHeroIntent(HeroIntent.MoveTo(target), keepAutoWalk: true);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } keyEvent)
            return;

        if (HasModalOpen())
            return;

        // 任何键盘操作立刻中断鼠标自动寻路。
        CancelAutoWalk();

        switch (keyEvent.Keycode)
        {
            case Key.Escape when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                if (_aimingItemId.HasValue)
                    CancelAimingMode();
                else
                    OpenPauseMenu();
                break;

            // 八方向移动/攻击（WASD / 方向键 / 小键盘 1-9）
            case Key.W or Key.Up or Key.Kp8:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(0, -1));
                break;
            case Key.S or Key.Down or Key.Kp2:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(0, 1));
                break;
            case Key.A or Key.Left or Key.Kp4:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(-1, 0));
                break;
            case Key.D or Key.Right or Key.Kp6:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(1, 0));
                break;
            case Key.Kp7:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(-1, -1));
                break;
            case Key.Kp9:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(1, -1));
                break;
            case Key.Kp1:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(-1, 1));
                break;
            case Key.Kp3:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Step(1, 1));
                break;

            // 等待 / 拾取
            case Key.Space or Key.Kp5:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Wait());
                break;

            // 搜索暗门
            case Key.F when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Search());
                break;

            // 上下楼梯（站立于楼梯格时）或原地等待拾取
            case Key.E or Key.Enter or Key.KpEnter when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                TriggerStairsOrWait();
                break;

            // 自定义快捷槽 1–7（由权威 QuickSlots 快照驱动，左键施放/使用，右键绑定/清空）
            case Key.Key1 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(0);
                break;
            case Key.Key2 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(1);
                break;
            case Key.Key3 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(2);
                break;
            case Key.Key4 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(3);
                break;
            case Key.Key5 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(4);
                break;
            case Key.Key6 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(5);
                break;
            case Key.Key7 when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(6);
                break;
            case Key.T when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                TogglePrimaryRangedAim();
                break;

            // 背包 / 镜头复位 / 缩放
            case Key.I or Key.Tab when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                OpenBackpackModal();
                break;
            case Key.C when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                _dungeonCanvas.RecenterOnHero();
                break;
            case Key.Equal or Key.KpAdd when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                _dungeonCanvas.AdjustZoom(+1);
                break;
            case Key.Minus or Key.KpSubtract when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                _dungeonCanvas.AdjustZoom(-1);
                break;
        }
    }

    /// <summary>
    /// 供自动化测试模拟玩家点击一个可见相邻通行格（严格经同一套 HeroIntent CQRS 链路执行）。
    /// </summary>
    public bool TryStepTowardFirstOpenNeighbor()
    {
        if (_latestSnapshot is not { } snap || snap.IsGameOver)
            return false;

        var pt = snap.Size.CellToPoint(snap.Hero.Cell);
        ReadOnlySpan<(int Dx, int Dy)> dirs = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)];
        foreach (var (dx, dy) in dirs)
        {
            var nx = pt.X + dx;
            var ny = pt.Y + dy;
            if (!snap.Size.ContainsPoint(nx, ny))
                continue;
            var cell = snap.Size.PointToCell(nx, ny);
            if ((TerrainRules.GetBaseFlags(snap.Terrain[cell]) & TerrainFlags.Passable) != 0)
            {
                DispatchHeroIntent(HeroIntent.Step(dx, dy));
                return true;
            }
        }
        return false;
    }

    private void BuildTopLeftStatusStrip()
    {
        var strip = new PanelContainer
        {
            Name = "HudStatusStrip",
            Position = new Vector2(8f, 6f),
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        strip.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(
            SpdChromeType.ToastTr,
            pixelScale: 2,
            modulate: new Color(0.82f, 0.84f, 0.88f, 0.72f),
            contentMarginX: 10f,
            contentMarginY: 4f));
        AddChild(strip);

        _sessionInfoLabel = SpdUiAtlas.CreatePixelLabel("正在生成下水道第 1 层...", 13, SpdUiAtlas.MutedGrey);
        _sessionInfoLabel.Name = "SessionInfoLabel";
        _sessionInfoLabel.MouseFilter = MouseFilterEnum.Ignore;
        strip.AddChild(_sessionInfoLabel);
    }

    private void BuildBossHealthBar()
    {
        // 位于左上状态条（x<=330）与右上 MenuPane（x>=781）之间的顶部中区，与 AimBanner（y>=52）不重叠。
        _bossBarPanel = new PanelContainer
        {
            Name = "BossHealthBarPanel",
            Position = new Vector2(364f, 6f),
            Size = new Vector2(396f, 44f),
            Visible = false,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _bossBarPanel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(
            SpdChromeType.ToastTrHeavy,
            pixelScale: 2,
            modulate: new Color(0.92f, 0.36f, 0.42f, 0.94f),
            contentMarginX: 10f,
            contentMarginY: 4f));
        AddChild(_bossBarPanel);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 3);
        _bossBarPanel.AddChild(vbox);

        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        vbox.AddChild(header);

        _bossTitleLabel = SpdUiAtlas.CreatePixelLabel("粘咕 · 下水道之王", 13, SpdUiAtlas.TitleGold);
        _bossTitleLabel.Name = "BossTitleLabel";
        _bossTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bossTitleLabel.MouseFilter = MouseFilterEnum.Ignore;
        header.AddChild(_bossTitleLabel);

        _bossHpLabel = SpdUiAtlas.CreatePixelLabel("100/100", 12, Colors.White, HorizontalAlignment.Right);
        _bossHpLabel.Name = "BossHpLabel";
        _bossHpLabel.MouseFilter = MouseFilterEnum.Ignore;
        header.AddChild(_bossHpLabel);

        var barTrack = new ColorRect
        {
            CustomMinimumSize = new Vector2(372f, 10f),
            Color = new Color(0.12f, 0.05f, 0.07f, 0.95f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        vbox.AddChild(barTrack);

        _bossHpFill = new ColorRect
        {
            Name = "BossHpFill",
            Position = new Vector2(1f, 1f),
            Size = new Vector2(370f, 8f),
            Color = new Color(0.86f, 0.14f, 0.22f, 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        barTrack.AddChild(_bossHpFill);
    }

    private void BuildAimBanner()
    {
        _aimBannerPanel = new PanelContainer
        {
            Name = "AimBannerPanel",
            Position = new Vector2(240f, 46f),
            Size = new Vector2(480f, 34f),
            Visible = false,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _aimBannerPanel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(
            SpdChromeType.ToastTrHeavy,
            pixelScale: 2,
            modulate: new Color(0.95f, 0.78f, 0.42f, 0.92f),
            contentMarginX: 12f,
            contentMarginY: 4f));
        AddChild(_aimBannerPanel);

        _aimBannerLabel = SpdUiAtlas.CreatePixelLabel("瞄准中", 14, SpdUiAtlas.TitleGold, HorizontalAlignment.Center);
        _aimBannerLabel.MouseFilter = MouseFilterEnum.Ignore;
        _aimBannerPanel.AddChild(_aimBannerLabel);
    }

    private void BuildDesktopBuffBar()
    {
        // 对齐原版桌面 StatusPane 右上方的状态图标栏（位于 HP 血条正上方、GameLogPanel 正下方，互不重叠）
        _buffBar = new HBoxContainer
        {
            Name = "HeroBuffBar",
            Position = new Vector2(64f, 526f),
            Size = new Vector2(252f, 28f),
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Pass
        };
        _buffBar.AddThemeConstantOverride("separation", 4);
        AddChild(_buffBar);
    }

    private void BuildDesktopStatusPane()
    {
        // 原版桌面端 StatusPane (large = true) 位于左下角，2x 像素缩放：160x39 * 2 = 320x78
        var pane = new Control
        {
            Name = "StatusPane",
            Position = new Vector2(0f, 600f - 39f * StatusScale),
            Size = new Vector2(160f * StatusScale, 39f * StatusScale),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(pane);

        var bg = new NinePatchRect
        {
            Texture = SpdUiAtlas.StatusPaneTexture,
            RegionRect = new Rect2(0, 64, 41, 39),
            PatchMarginLeft = 33,
            PatchMarginTop = 0,
            PatchMarginRight = 4,
            PatchMarginBottom = 0,
            TextureFilter = TextureFilterEnum.Nearest,
            Size = new Vector2(160f, 39f),
            Scale = new Vector2(StatusScale, StatusScale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(bg);

        _hpBar = new TextureRect
        {
            Name = "HpBar",
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.StatusPaneTexture, 0, 103, 128, 9),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(30f * StatusScale, 19f * StatusScale),
            Size = new Vector2(StatusBarFullWidth, 9f * StatusScale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(_hpBar);

        _hpLabel = SpdUiAtlas.CreatePixelLabel($"{_hero.MaxHp}/{_hero.MaxHp}", 13, new Color(1f, 1f, 1f, 0.88f), HorizontalAlignment.Center);
        _hpLabel.Name = "HpLabel";
        _hpLabel.Position = new Vector2(30f * StatusScale, 19f * StatusScale + 1f);
        _hpLabel.Size = new Vector2(StatusBarFullWidth, 9f * StatusScale);
        _hpLabel.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(_hpLabel);

        _expBar = new TextureRect
        {
            Name = "ExpBar",
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.StatusPaneTexture, 0, 121, 128, 7),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(30f * StatusScale, 30f * StatusScale),
            Size = new Vector2(0f, 7f * StatusScale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(_expBar);

        _expLabel = SpdUiAtlas.CreatePixelLabel("0/10", 12, new Color(1f, 1f, 0.67f, 0.88f), HorizontalAlignment.Center);
        _expLabel.Name = "ExpLabel";
        _expLabel.Position = new Vector2(30f * StatusScale, 29f * StatusScale);
        _expLabel.Size = new Vector2(StatusBarFullWidth, 8f * StatusScale);
        _expLabel.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(_expLabel);

        _avatarRect = new TextureRect
        {
            Name = "HeroAvatar",
            Texture = SpdHeroCatalog.GetHudAvatar(_hero, armorTier: 1),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(9f * StatusScale, 8f * StatusScale + 1f),
            Size = new Vector2(12f * StatusScale, 15f * StatusScale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(_avatarRect);

        _levelBadge = SpdUiAtlas.CreatePixelLabel("lv. 1", 12, new Color(1f, 1f, 0.67f, 1f), HorizontalAlignment.Center);
        _levelBadge.Name = "LevelLabel";
        _levelBadge.Position = new Vector2(1f * StatusScale, 30f * StatusScale);
        _levelBadge.Size = new Vector2(28f * StatusScale, 8f * StatusScale);
        _levelBadge.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(_levelBadge);

        var hitArea = new Button
        {
            Name = "HeroStatusButton",
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "查看英雄属性与装备",
            Position = Vector2.Zero,
            Size = pane.Size
        };
        hitArea.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hitArea.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        hitArea.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        hitArea.Pressed += OpenHeroStatusModal;
        pane.AddChild(hitArea);
    }

    private void BuildDesktopMenuPane()
    {
        // 原版右上角 MenuPane（menu_pane.png 31x21 + menu_button.png 红按钮，3x 缩放 = 93x63），左侧附楼层与金币指示
        const int scale = 3;
        const float paneW = 31f * scale;   // 93
        const float paneH = 21f * scale;   // 63
        const float infoStripW = 86f;
        const float totalW = infoStripW + paneW;

        var menuRoot = new Control
        {
            Name = "MenuPane",
            Position = new Vector2(960f - totalW, 0f),
            Size = new Vector2(totalW, paneH),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(menuRoot);

        // 金币小标签
        var coinIcon = new TextureRect
        {
            Texture = SpdUiAtlas.GetIcon(SpdIconType.CoinSmall),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(2f, 12f),
            Size = new Vector2(14f, 14f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        menuRoot.AddChild(coinIcon);

        _goldLabel = SpdUiAtlas.CreatePixelLabel("0", 14, SpdUiAtlas.TitleGold);
        _goldLabel.Name = "GoldLabel";
        _goldLabel.Position = new Vector2(19f, 10f);
        _goldLabel.Size = new Vector2(36f, 20f);
        _goldLabel.MouseFilter = MouseFilterEnum.Ignore;
        menuRoot.AddChild(_goldLabel);

        // 楼层深度图标与层数
        var depthIcon = new TextureRect
        {
            Texture = SpdUiAtlas.GetIcon(SpdIconType.Stairs),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(54f, 12f),
            Size = new Vector2(24f, 24f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        menuRoot.AddChild(depthIcon);

        _depthLabel = SpdUiAtlas.CreatePixelLabel("1", 15, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center);
        _depthLabel.Name = "DepthLabel";
        _depthLabel.Position = new Vector2(50f, 38f);
        _depthLabel.Size = new Vector2(32f, 20f);
        _depthLabel.MouseFilter = MouseFilterEnum.Ignore;
        menuRoot.AddChild(_depthLabel);

        // 右侧原版 menu_pane.png 面板底框 (1, 0, 31, 21)
        var bg = new TextureRect
        {
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.MenuPaneTexture, 1, 0, 31, 21),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(infoStripW, 0f),
            Size = new Vector2(paneW, paneH),
            MouseFilter = MouseFilterEnum.Ignore
        };
        menuRoot.AddChild(bg);

        var verLabel = SpdUiAtlas.CreatePixelLabel("v4.0.3", 12, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center);
        verLabel.Position = new Vector2(infoStripW + 4f, 3f);
        verLabel.Size = new Vector2(paneW - 8f, 16f);
        verLabel.MouseFilter = MouseFilterEnum.Ignore;
        menuRoot.AddChild(verLabel);

        var journalBtn = CreateMenuSpriteButton(
            "HudJournalButton",
            2, 2, 13, 11,
            new Vector2(infoStripW + 2f * scale, 8f * scale),
            scale,
            "冒险日志与楼层统计",
            iconRect: new Rect2I(31, 0, 11, 6));
        journalBtn.Pressed += OpenJournalModal;
        menuRoot.AddChild(journalBtn);

        var pauseBtn = CreateMenuSpriteButton(
            "PauseMenuButton",
            17, 2, 12, 11,
            new Vector2(infoStripW + 17f * scale, 8f * scale),
            scale,
            "游戏菜单 (Esc)");
        pauseBtn.Pressed += OpenPauseMenu;
        menuRoot.AddChild(pauseBtn);
    }

    private void BuildGameLogPanel()
    {
        var logPanel = new PanelContainer
        {
            Name = "GameLogPanel",
            Position = new Vector2(8f, 398f),
            Size = new Vector2(420f, 114f),
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        logPanel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(
            SpdChromeType.ToastTr,
            pixelScale: 2,
            modulate: new Color(0.84f, 0.85f, 0.90f, 0.78f),
            contentMarginX: 12f,
            contentMarginY: 8f));
        AddChild(logPanel);

        _gameLogLabel = SpdUiAtlas.CreatePixelRichText(string.Empty, 14, SpdUiAtlas.BodyWhite);
        _gameLogLabel.Name = "GameLogLabel";
        _gameLogLabel.ScrollActive = true;
        _gameLogLabel.ScrollFollowing = true;
        _gameLogLabel.MouseFilter = MouseFilterEnum.Ignore;
        logPanel.AddChild(_gameLogLabel);
    }

    private void BuildDesktopToolbar()
    {
        const int scale = 2;
        var bar = new HBoxContainer
        {
            Name = "DesktopToolbar",
            Alignment = BoxContainer.AlignmentMode.End,
            Position = new Vector2(442f, 600f - 26f * scale),
            Size = new Vector2(514f, 26f * scale),
            TextureFilter = TextureFilterEnum.Nearest
        };
        bar.AddThemeConstantOverride("separation", 2);
        AddChild(bar);

        var btnWait = CreateToolbarTileButton("WaitToolButton", 24, 0, 20, 26, scale, "等待 / 拾取 (Space)", iconRect: new Rect2I(176, 0, 16, 16));
        btnWait.Pressed += () =>
        {
            CancelAutoWalk();
            SpdUiAudio.PlayClick(this);
            DispatchHeroIntent(HeroIntent.Wait());
        };
        bar.AddChild(btnWait);

        var btnSearch = CreateToolbarTileButton("SearchToolButton", 44, 0, 20, 26, scale, "搜索周围 5×5 隐藏暗门与陷阱 (F)", iconRect: new Rect2I(192, 0, 16, 16));
        btnSearch.Pressed += () =>
        {
            CancelAutoWalk();
            SpdUiAudio.PlayClick(this);
            DispatchHeroIntent(HeroIntent.Search());
        };
        bar.AddChild(btnSearch);

        // 7 个动态可绑定快捷槽（1–7：左键激活，空槽或右键打开快捷槽绑定器）
        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var slotIdx = i;
            var slotBtn = CreateQuickItemSlot(
                slotIdx + 1,
                $"快捷槽 {slotIdx + 1}（左键使用/施放，右键绑定或清空）",
                null,
                out var iconRect,
                out var badgeLabel);
            slotBtn.Pressed += () =>
            {
                CancelAutoWalk();
                SpdUiAudio.PlayClick(this);
                ActivateQuickSlot(slotIdx);
            };
            slotBtn.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                {
                    slotBtn.AcceptEvent();
                    OpenQuickSlotBinderModal(slotIdx);
                }
            };
            _quickSlotButtons[slotIdx] = slotBtn;
            _quickSlotIcons[slotIdx] = iconRect;
            _quickSlotBadges[slotIdx] = badgeLabel;
            bar.AddChild(slotBtn);
        }

        var btnSwap = CreateToolbarTileButton("SwapToolButton", 128, 0, 21, 23, scale, "镜头居中至英雄 (C)");
        btnSwap.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            _dungeonCanvas.RecenterOnHero();
        };
        bar.AddChild(btnSwap);

        var btnBag = CreateToolbarTileButton("BackpackToolButton", 0, 0, 24, 26, scale, "背包 (I / Tab)", iconRect: new Rect2I(160, 0, 16, 16));
        btnBag.Pressed += OpenBackpackModal;
        bar.AddChild(btnBag);
    }

    private Button CreateQuickItemSlot(
        int slotNumber,
        string tooltip,
        AtlasTexture? itemTexture,
        out TextureRect iconRect,
        out Label countLabel)
    {
        const int scale = 2;
        var btn = CreateToolbarTileButton($"QuickSlotButton_{slotNumber}", 64, 0, 22, 24, scale, tooltip);

        var keyTag = SpdUiAtlas.CreatePixelLabel(slotNumber.ToString(), 11, SpdUiAtlas.MutedGrey);
        keyTag.Position = new Vector2(4f, 2f);
        keyTag.MouseFilter = MouseFilterEnum.Ignore;
        btn.AddChild(keyTag);

        iconRect = new TextureRect
        {
            Texture = itemTexture,
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(9f, 9f),
            Size = new Vector2(26f, 26f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        btn.AddChild(iconRect);

        countLabel = SpdUiAtlas.CreatePixelLabel(string.Empty, 11, SpdUiAtlas.TitleGold, HorizontalAlignment.Right);
        countLabel.Position = new Vector2(2f, 30f);
        countLabel.Size = new Vector2(39f, 16f);
        countLabel.MouseFilter = MouseFilterEnum.Ignore;
        btn.AddChild(countLabel);

        return btn;
    }

    private void BuildContextualStairButton()
    {
        _stairActionButton = SpdUiAtlas.CreateStyledButton(
            "下楼至第 2 层 (E)",
            SpdIconType.Stairs,
            SpdChromeType.GreyButtonTr,
            SpdUiAtlas.TitleGold,
            fontSize: 16,
            iconScale: 2,
            chromeScale: 2);
        _stairActionButton.Name = "StairActionButton";
        _stairActionButton.Position = new Vector2(736f, 496f);
        _stairActionButton.Size = new Vector2(216f, 44f);
        _stairActionButton.Visible = false;
        _stairActionButton.Pressed += () =>
        {
            CancelAutoWalk();
            SpdUiAudio.PlayClick(this);
            TriggerStairsOrWait();
        };
        AddChild(_stairActionButton);
    }

    private Button CreateMenuSpriteButton(
        string name,
        int x,
        int y,
        int w,
        int h,
        Vector2 pos,
        int scale,
        string tooltip,
        Rect2I? iconRect = null)
    {
        var btn = new Button
        {
            Name = name,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TextureFilter = TextureFilterEnum.Nearest,
            TooltipText = tooltip,
            Position = pos,
            Size = new Vector2(w * scale, h * scale)
        };

        var normal = new StyleBoxTexture { Texture = SpdUiAtlas.MenuButtonTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = Colors.White };
        var hover = new StyleBoxTexture { Texture = SpdUiAtlas.MenuButtonTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = new Color(1.22f, 1.22f, 1.22f, 1f) };
        var pressed = new StyleBoxTexture { Texture = SpdUiAtlas.MenuButtonTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = new Color(0.85f, 0.85f, 0.85f, 1f) };
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("focus", hover);

        if (iconRect is { } r)
        {
            btn.AddChild(new TextureRect
            {
                Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.MenuButtonTexture, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2((w - r.Size.X) * 0.5f * scale, (h - r.Size.Y) * 0.5f * scale),
                Size = new Vector2(r.Size.X * scale, r.Size.Y * scale),
                MouseFilter = MouseFilterEnum.Ignore
            });
        }

        return btn;
    }

    private Button CreateToolbarTileButton(string name, int x, int y, int w, int h, int scale, string tooltip, Rect2I? iconRect = null)
    {
        var btn = new Button
        {
            Name = name,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TextureFilter = TextureFilterEnum.Nearest,
            TooltipText = tooltip,
            CustomMinimumSize = new Vector2(w * scale, h * scale),
            SizeFlagsVertical = SizeFlags.ShrinkEnd
        };

        var normal = new StyleBoxTexture { Texture = SpdUiAtlas.ToolbarTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = Colors.White };
        var hover = new StyleBoxTexture { Texture = SpdUiAtlas.ToolbarTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = new Color(1.18f, 1.18f, 1.18f, 1f) };
        var pressed = new StyleBoxTexture { Texture = SpdUiAtlas.ToolbarTexture, RegionRect = new Rect2(x, y, w, h), ModulateColor = new Color(0.84f, 0.84f, 0.84f, 1f) };
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("focus", hover);

        if (iconRect is { } r)
        {
            btn.AddChild(new TextureRect
            {
                Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.ToolbarTexture, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2((w - r.Size.X) * 0.5f * scale, (h - r.Size.Y) * 0.5f * scale),
                Size = new Vector2(r.Size.X * scale, r.Size.Y * scale),
                MouseFilter = MouseFilterEnum.Ignore
            });
        }

        return btn;
    }

    private void OnCanvasCellClicked(int targetCell)
    {
        if (!_initialized || _latestSnapshot is not { } snap || snap.IsGameOver || HasModalOpen())
            return;

        if (_aimingItemId is { } aimingItemId)
        {
            var isWand = _aimingIsWand;
            if (targetCell == snap.Hero.Cell)
            {
                CancelAimingMode();
                return;
            }

            CancelAimingMode();
            DispatchHeroIntent(isWand
                ? HeroIntent.Zap(aimingItemId, targetCell)
                : HeroIntent.Throw(aimingItemId, targetCell));
            return;
        }

        if (targetCell == snap.Hero.Cell)
        {
            CancelAutoWalk();
            TriggerStairsOrWait();
            return;
        }

        var hp = snap.Size.CellToPoint(snap.Hero.Cell);
        var tp = snap.Size.CellToPoint(targetCell);
        var chebyshev = Math.Max(Math.Abs(hp.X - tp.X), Math.Abs(hp.Y - tp.Y));
        var isAdjacent = chebyshev <= 1;
        var isMobInReach = chebyshev <= snap.Hero.WeaponReach
                           && snap.VisibleMobs.Any(m => m.Cell == targetCell);

        if (isAdjacent || isMobInReach)
        {
            CancelAutoWalk();
            DispatchHeroIntent(HeroIntent.MoveTo(targetCell));
        }
        else
        {
            _autoWalkTargetCell = targetCell;
            _autoWalkCooldown = 0f;
            DispatchHeroIntent(HeroIntent.MoveTo(targetCell), keepAutoWalk: true);
        }
    }

    private void TriggerStairsOrWait()
    {
        if (_latestSnapshot is not { } snap)
            return;

        if (snap.Hero.Cell == snap.ExitCell)
        {
            DispatchHeroIntent(HeroIntent.Descend());
            return;
        }

        if (snap.Hero.Cell == snap.EntranceCell && snap.Depth > 1)
        {
            DispatchHeroIntent(HeroIntent.Ascend());
            return;
        }

        DispatchHeroIntent(HeroIntent.Wait());
    }

    private void DispatchHeroIntent(HeroIntent intent, bool keepAutoWalk = false)
    {
        if (!_initialized || _activeRunId is not { } runId || _inFlightIntentRequestId.HasValue || _endRunRequestId.HasValue)
            return;
        if (_latestSnapshot is { IsGameOver: true })
            return;

        if (!keepAutoWalk)
            CancelAutoWalk();

        var requestId = RequestId.NewId();
        _inFlightIntentRequestId = requestId;
        this.SendCommandDetached(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, requestId), intent), _log);
    }

    private void CancelAutoWalk()
    {
        _autoWalkTargetCell = null;
        _autoWalkCooldown = 0f;
    }

    private void EnterThrowAimingMode(ItemSnapshot item)
    {
        CancelAutoWalk();
        _aimingItemId = item.ItemId;
        _aimingIsWand = false;
        _aimingCollisionFlags = BallisticaFlags.Projectile;
        _aimBannerLabel.Text = $"投掷瞄准：{item.DisplayNameZh} — 点击目标格投掷（右键 / Esc 取消）";
        _aimBannerPanel.Visible = true;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: false);
    }

    private void EnterWandAimingMode(ItemSnapshot wand)
    {
        CancelAutoWalk();
        _aimingItemId = wand.ItemId;
        _aimingIsWand = true;
        _aimingCollisionFlags = wand.AimCollisionFlags;
        _aimBannerLabel.Text = $"法杖施放：{wand.DisplayNameZh} — 点击目标格施放魔弹（右键 / Esc 取消）";
        _aimBannerPanel.Visible = true;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: true);
    }

    private void CancelAimingMode()
    {
        _aimingItemId = null;
        _aimingIsWand = false;
        _aimingCollisionFlags = BallisticaFlags.Projectile;
        if (_aimBannerPanel is not null)
            _aimBannerPanel.Visible = false;
        _dungeonCanvas?.SetAimingMode(false);
    }

    private void TogglePrimaryRangedAim()
    {
        if (_aimingItemId.HasValue)
        {
            CancelAimingMode();
            return;
        }

        if (_latestSnapshot?.Hero is not { } hero)
            return;

        if (hero.Backpack.FirstOrDefault(i => i.IsWand) is { } wand)
        {
            EnterWandAimingMode(wand);
            return;
        }

        var missile = hero.Backpack.FirstOrDefault(i => i.DefaultThrowAction);
        if (missile is null)
        {
            AppendLocalHint("背包里没有可用的法杖或投掷武器。");
            return;
        }

        EnterThrowAimingMode(missile);
    }

    private void ActivateQuickSlot(int slotIndex)
    {
        if (_latestSnapshot?.Hero is not { } hero)
            return;
        if (hero.QuickSlots.IsDefaultOrEmpty || slotIndex < 0 || slotIndex >= hero.QuickSlots.Length)
            return;

        var slot = hero.QuickSlots[slotIndex];
        switch (slot.Kind)
        {
            case QuickSlotBindingKind.Empty:
                OpenQuickSlotBinderModal(slotIndex);
                return;
            case QuickSlotBindingKind.Placeholder:
                AppendLocalHint($"{slot.DisplayNameZh} 已耗尽（拾取同类物品将自动回填，右键可改绑）。");
                return;
            case QuickSlotBindingKind.Waterskin:
                DispatchHeroIntent(HeroIntent.Use(QuickItemKind.Waterskin));
                return;
            case QuickSlotBindingKind.Item:
                if (_aimingItemId is { } activeAim && activeAim == slot.ItemId)
                {
                    CancelAimingMode();
                    return;
                }
                var item = hero.Backpack.FirstOrDefault(i => i.ItemId == slot.ItemId);
                if (item is null)
                {
                    AppendLocalHint("该快捷槽物品已不在背包中。");
                    return;
                }
                if (slot.IsWand)
                    EnterWandAimingMode(item);
                else if (slot.RequiresAim)
                    EnterThrowAimingMode(item);
                else if (slot.RequiresItemTarget)
                    OpenScrollTargetPicker(item);
                else
                    DispatchHeroIntent(HeroIntent.UseItem(item.ItemId));
                return;
        }
    }

    private bool HasModalOpen() => GetChildren().Any(c => c is SpdChromeWindow or MenuLayer);

    private void ApplyLiveSnapshot(DungeonViewSnapshot snap, bool isInitial)
    {
        var previous = _latestSnapshot;
        var floorChanged = previous is null || previous.Depth != snap.Depth || previous.RunId != snap.RunId;
        var tookDamage = _lastHeroHp >= 0 && snap.Hero.Hp < _lastHeroHp;
        _lastHeroHp = snap.Hero.Hp;
        _latestSnapshot = snap;

        _dungeonCanvas.ApplySnapshot(snap, snapCamera: isInitial || floorChanged);

        // 实时刷新底部 StatusPane
        var hero = snap.Hero;
        var hpRatio = Math.Clamp(hero.Hp / (float)Math.Max(1, hero.MaxHp), 0f, 1f);
        var expRatio = Math.Clamp(hero.Exp / (float)Math.Max(1, hero.MaxExp), 0f, 1f);
        _hpBar.Size = new Vector2(StatusBarFullWidth * hpRatio, 9f * StatusScale);
        _hpLabel.Text = $"{hero.Hp}/{hero.MaxHp}";
        _expBar.Size = new Vector2(StatusBarFullWidth * expRatio, 7f * StatusScale);
        _expLabel.Text = $"{hero.Exp}/{hero.MaxExp}";
        _levelBadge.Text = $"lv. {hero.Level}";

        var heroDef = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == hero.HeroClassId) ?? _hero;
        _avatarRect.Texture = SpdHeroCatalog.GetHudAvatar(heroDef, hero.ArmorTier);

        // 实时刷新右上 MenuPane 与左上轻量状态条
        _depthLabel.Text = snap.Depth.ToString();
        _goldLabel.Text = hero.Gold.ToString();
        var shortRun = snap.RunId.Value.ToString("N")[..8].ToUpperInvariant();
        _sessionInfoLabel.Text = $"下水道 第 {snap.Depth} 层 · 回合 {snap.TurnCount} · #{shortRun}";

        // 实时刷新顶部 Boss 血条与 Boss 音乐切换
        RefreshBossHudAndMusic(snap);

        // 实时刷新动态 7 格快捷栏（水袋 / 法杖 / 药水 / 卷轴 / 投掷武器 / 耗尽占位符 / 空槽）
        RefreshQuickSlotsUi(hero);

        // 实时刷新桌面状态栏 Buff 与饥饿图标
        RefreshHeroBuffBar(hero);

        if (_aimingItemId is { } activeAimId && !hero.Backpack.Any(i => i.ItemId == activeAimId))
            CancelAimingMode();

        // 上下楼梯情境操作按钮
        if (!snap.IsGameOver && hero.Cell == snap.ExitCell)
        {
            _stairActionButton.Visible = true;
            var exitText = snap.IsFloorLocked
                ? "出口已封锁 (击败粘咕)"
                : (snap.Depth == 5 && snap.BossDefeated ? "下水道已征服 (E)" : $"下楼至第 {snap.Depth + 1} 层 (E)");
            UpdateStyledButtonLabel(_stairActionButton, exitText);
        }
        else if (!snap.IsGameOver && hero.Cell == snap.EntranceCell && snap.Depth > 1)
        {
            _stairActionButton.Visible = true;
            var entText = snap.IsFloorLocked ? "入口已封锁 (击败粘咕)" : $"返回第 {snap.Depth - 1} 层 (E)";
            UpdateStyledButtonLabel(_stairActionButton, entText);
        }
        else
        {
            _stairActionButton.Visible = false;
        }

        // 刷新战斗与探索日志（清掉过期本地提示）
        if (snap.RecentLogs.Length > 0)
            _localHints.Clear();
        RefreshLogDisplay();

        // 播放对应的原版音效
        if (!isInitial)
            PlayFeedbackSounds(snap);

        // 自动寻路中断检查（遇敌、受伤、换层、到站或站上楼梯立即停步）
        if (_autoWalkTargetCell is { } walkTarget)
        {
            if (floorChanged
                || tookDamage
                || snap.IsGameOver
                || snap.VisibleMobs.Length > 0
                || hero.Cell == walkTarget
                || hero.Cell == snap.ExitCell)
            {
                CancelAutoWalk();
            }
            else
            {
                _autoWalkCooldown = AutoWalkStepInterval;
            }
        }

        // 英雄阵亡时清除进行中存档（Roguelike 永久死亡）并弹出原版 GAME OVER 结算弹窗
        if (snap.IsGameOver && !_gameOverDialogShown)
        {
            _gameOverDialogShown = true;
            CancelAutoWalk();
            if (_initialized)
                this.SendCommandDetached(new DeleteSaveSlotCommand(RequestId.NewId(), _slotId), _log);
            OpenGameOverModal(snap);
            return;
        }

        // 在稳定边界自动写盘（首次入层或换层后），避免意外退出丢失当前楼层进度。
        if (!snap.IsGameOver && ((isInitial && _enteredFromFreshRun) || (!isInitial && floorChanged)))
        {
            _enteredFromFreshRun = false;
            TriggerSaveProgress(suspendToTitleAfterSave: false, silent: true);
        }
    }

    private void PlayFeedbackSounds(DungeonViewSnapshot snap)
    {
        if (snap.Feedback.Length == 0)
            return;

        var playedMove = false;
        foreach (var fb in snap.Feedback)
        {
            switch (fb.Kind)
            {
                case DungeonFeedbackKind.HeroDied:
                    SpdUiAudio.PlaySfx(this, "death.mp3");
                    return;
                case DungeonFeedbackKind.LevelUp:
                    SpdUiAudio.PlaySfx(this, "levelup.mp3");
                    break;
                case DungeonFeedbackKind.FloorChanged:
                    SpdUiAudio.PlaySfx(this, "descend.mp3");
                    return;
                case DungeonFeedbackKind.HeroSurpriseHit:
                    SpdUiAudio.PlaySfx(this, "hit_strong.mp3");
                    break;
                case DungeonFeedbackKind.HeroAttackHit:
                case DungeonFeedbackKind.MobAttackHit:
                    SpdUiAudio.PlaySfx(this, "hit.mp3");
                    break;
                case DungeonFeedbackKind.HeroAttackMiss:
                case DungeonFeedbackKind.MobAttackMiss:
                    SpdUiAudio.PlaySfx(this, "miss.mp3", 0.85f);
                    break;
                case DungeonFeedbackKind.DoorOpened:
                    SpdUiAudio.PlaySfx(this, "door_open.mp3", 0.9f);
                    break;
                case DungeonFeedbackKind.GrassTrampled:
                    SpdUiAudio.PlaySfx(this, "trample.mp3", 0.8f);
                    break;
                case DungeonFeedbackKind.SecretFound:
                    SpdUiAudio.PlaySfx(this, "secret.mp3");
                    break;
                case DungeonFeedbackKind.ItemUpgraded:
                case DungeonFeedbackKind.ItemIdentified:
                    SpdUiAudio.PlaySfx(this, "read.mp3");
                    break;
                case DungeonFeedbackKind.ProjectileThrown:
                    SpdUiAudio.PlaySfx(this, "hit_arrow.mp3", 0.85f);
                    break;
                case DungeonFeedbackKind.WandZapped:
                    var wandSfx = fb.Label switch
                    {
                        ItemDefinitionId.WandLightning => "lightning.mp3",
                        ItemDefinitionId.WandDisintegration => "ray.mp3",
                        ItemDefinitionId.WandBlastWave => "blast.mp3",
                        ItemDefinitionId.WandFireblast => "burning.mp3",
                        "cursed_wand" => "cursed.mp3",
                        _ => "zap.mp3"
                    };
                    SpdUiAudio.PlaySfx(this, wandSfx, 0.9f);
                    break;
                case DungeonFeedbackKind.PotionShattered:
                    SpdUiAudio.PlaySfx(this, "shatter.mp3", 0.9f);
                    break;
                case DungeonFeedbackKind.HeroTeleported:
                    SpdUiAudio.PlaySfx(this, "teleport.mp3", 0.9f);
                    break;
                case DungeonFeedbackKind.RingIdentified:
                    SpdUiAudio.PlaySfx(this, "badge.mp3", 0.9f);
                    break;
                case DungeonFeedbackKind.QuickSlotChanged:
                    SpdUiAudio.PlaySfx(this, "click.mp3", 0.7f);
                    break;
                case DungeonFeedbackKind.BuffDamage:
                    SpdUiAudio.PlaySfx(this, fb.Label.Contains("燃烧") ? "burning.mp3" : "debuff.mp3", 0.75f);
                    break;
                case DungeonFeedbackKind.BuffCleared:
                    SpdUiAudio.PlaySfx(this, fb.Label.Contains("饱食") ? "eat.mp3" : "water.mp3", 0.85f);
                    break;
                case DungeonFeedbackKind.TrapTriggered:
                    var trapSfx = fb.Label.Contains("警报")
                        ? "alert.mp3"
                        : (fb.Label.Contains("火焰") ? "burning.mp3" : "trap.mp3");
                    SpdUiAudio.PlaySfx(this, trapSfx, 0.9f);
                    break;
                case DungeonFeedbackKind.BossPumpUp:
                    SpdUiAudio.PlaySfx(this, fb.Amount == 0 ? "boss.mp3" : "chargeup.mp3", 0.95f);
                    break;
                case DungeonFeedbackKind.BossSlain:
                    SpdUiAudio.PlaySfx(this, "badge.mp3", 1.0f);
                    break;
                case DungeonFeedbackKind.MobSplit:
                    SpdUiAudio.PlaySfx(this, "bee.mp3", 0.85f);
                    break;
                case DungeonFeedbackKind.MobHealed:
                    SpdUiAudio.PlaySfx(this, "water.mp3", 0.65f);
                    break;
                case DungeonFeedbackKind.StrengthIncreased:
                    SpdUiAudio.PlaySfx(this, "badge.mp3");
                    break;
                case DungeonFeedbackKind.EquipmentChanged:
                    SpdUiAudio.PlaySfx(this, "item.mp3", 0.85f);
                    break;
                case DungeonFeedbackKind.HeroHealed:
                    SpdUiAudio.PlaySfx(this, "drink.mp3", 0.9f);
                    break;
                case DungeonFeedbackKind.ItemPickedUp:
                    SpdUiAudio.PlaySfx(this, fb.Label.EndsWith('G') ? "gold.mp3" : (fb.Label == "露珠" ? "dewdrop.mp3" : "item.mp3"), 0.85f);
                    break;
                case DungeonFeedbackKind.HeroMoved when !playedMove:
                    playedMove = true;
                    var onWater = snap.Size.ContainsCell(fb.TargetCell) && snap.Terrain[fb.TargetCell] == TerrainType.Water;
                    SpdUiAudio.PlaySfx(this, onWater ? "water.mp3" : "step.mp3", 0.55f);
                    break;
            }
        }
    }

    private void RefreshBossHudAndMusic(DungeonViewSnapshot snap)
    {
        if (snap.ActiveBoss is { } boss)
        {
            _bossBarPanel.Visible = true;
            var statusSuffix = boss.PumpedUp > 0
                ? $" · 蓄力 {boss.PumpedUp}/2!"
                : (boss.IsEnraged ? " · 狂暴!" : (snap.IsFloorLocked ? " · 楼层封锁" : string.Empty));
            _bossTitleLabel.Text = $"{boss.NameZh}{statusSuffix}";
            _bossTitleLabel.AddThemeColorOverride("font_color",
                boss.PumpedUp > 0 ? new Color(1.0f, 0.34f, 0.38f, 1f) : SpdUiAtlas.TitleGold);
            _bossHpLabel.Text = $"{boss.Hp}/{boss.MaxHp}";
            var ratio = Math.Clamp(boss.Hp / (float)Math.Max(1, boss.MaxHp), 0f, 1f);
            _bossHpFill.Size = new Vector2(370f * ratio, 8f);
            _bossHpFill.Color = boss.PumpedUp > 0
                ? new Color(1.0f, 0.22f, 0.28f, 1f)
                : (boss.IsEnraged ? new Color(0.95f, 0.16f, 0.34f, 1f) : new Color(0.82f, 0.14f, 0.20f, 1f));
            _aimBannerPanel.Position = new Vector2(240f, 54f);
        }
        else
        {
            _bossBarPanel.Visible = false;
            _aimBannerPanel.Position = new Vector2(240f, 46f);
        }

        var desiredTrack = (snap.IsFloorLocked || (snap.Depth == 5 && snap.ActiveBoss is not null))
            ? "sewers_boss.ogg"
            : "sewers_1.ogg";
        if (!string.Equals(_currentMusicTrack, desiredTrack, StringComparison.Ordinal))
        {
            _currentMusicTrack = desiredTrack;
            _musicPlayer.Stream = GD.Load<AudioStream>(SpdUiAtlas.MusicRoot + desiredTrack);
            SpdUiAudio.ApplyMusicState(_musicPlayer);
        }
    }

    private void RefreshLogDisplay()
    {
        var lines = new List<string>(24);
        if (_latestSnapshot is { } snap)
        {
            foreach (var entry in snap.RecentLogs)
                lines.Add(SpdUiAtlas.FormatSpdMarkupToBbcode(entry));
        }

        foreach (var hint in _localHints)
            lines.Add(SpdUiAtlas.FormatSpdMarkupToBbcode(hint));

        _gameLogLabel.Text = string.Join("\n", lines);
    }

    private void AppendLocalHint(string spdMarkupLine)
    {
        if (string.IsNullOrWhiteSpace(spdMarkupLine))
            return;

        _localHints.Add(spdMarkupLine);
        if (_localHints.Count > 6)
            _localHints.RemoveAt(0);
        RefreshLogDisplay();
    }

    private void RefreshQuickSlotsUi(HeroSnapshot hero)
    {
        var slots = hero.QuickSlots;
        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var btn = _quickSlotButtons[i];
            var icon = _quickSlotIcons[i];
            var badge = _quickSlotBadges[i];

            if (slots.IsDefaultOrEmpty || i >= slots.Length || slots[i].Kind == QuickSlotBindingKind.Empty)
            {
                icon.Texture = null;
                icon.Visible = false;
                badge.Text = "+";
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
                btn.TooltipText = $"快捷槽 {i + 1}（空槽位：点击或右键绑定物品）";
                continue;
            }

            var slot = slots[i];
            icon.Visible = true;
            icon.Texture = SpdUiAtlas.GetItemSprite(slot.SpriteRect);
            badge.Text = slot.BadgeText;

            if (slot.Kind == QuickSlotBindingKind.Placeholder)
            {
                icon.Modulate = new Color(0.42f, 0.42f, 0.46f, 0.58f);
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
                btn.TooltipText = $"快捷槽 {i + 1}：{slot.DisplayNameZh}（已耗尽，拾取同类自动回填 · 右键改绑）";
            }
            else
            {
                icon.Modulate = slot.Available ? Colors.White : new Color(0.45f, 0.45f, 0.45f, 0.72f);
                var badgeColor = slot.IsWand
                    ? new Color(0.60f, 0.90f, 1.0f, 1f)
                    : (slot.Available ? SpdUiAtlas.TitleGold : SpdUiAtlas.DimGrey);
                badge.AddThemeColorOverride("font_color", badgeColor);
                var actionHint = slot.IsWand
                    ? "施放"
                    : (slot.RequiresAim ? "投掷瞄准" : (slot.RequiresItemTarget ? "选择目标" : "使用"));
                btn.TooltipText = $"快捷槽 {i + 1}：{slot.DisplayNameZh}（快捷键 {i + 1} {actionHint} · 右键改绑）";
            }
        }
    }

    private void RefreshHeroBuffBar(HeroSnapshot hero)
    {
        foreach (var child in _buffBar.GetChildren())
            child.QueueFree();

        if (hero.HungerStatus != HungerStatus.Satisfied)
        {
            var hungerTip = hero.HungerStatus == HungerStatus.Starving
                ? $"饿晕（{hero.HungerLevel}/{hero.HungerStarvingThreshold}）：停止自然回血并持续扣血，请立刻食用口粮！"
                : $"饥饿（{hero.HungerLevel}/{hero.HungerStarvingThreshold}）：记得尽快进食口粮。";
            _buffBar.AddChild(CreateBuffBadge(SpdUiAtlas.GetHungerBuffIcon(hero.HungerStatus), Colors.White, hungerTip));
        }

        foreach (var buff in hero.Buffs)
        {
            _buffBar.AddChild(CreateBuffBadge(
                SpdUiAtlas.GetBuffIcon(buff.Kind),
                SpdUiAtlas.GetBuffTint(buff.Kind),
                $"{buff.NameZh}：{buff.DescriptionZh}"));
        }
    }

    private static TextureRect CreateBuffBadge(AtlasTexture texture, Color tint, string tooltip) => new()
    {
        Texture = texture,
        Modulate = tint,
        TextureFilter = TextureFilterEnum.Nearest,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(24f, 24f),
        TooltipText = tooltip,
        MouseFilter = MouseFilterEnum.Stop
    };

    private void OpenPauseMenu()
    {
        SpdUiAudio.PlayClick(this);
        CancelAutoWalk();
        var modal = SpdChromeWindow.Create("游戏菜单", SpdIconType.Prefs, width: 440f, maxHeight: 430f);

        var resumeBtn = SpdUiAtlas.CreateStyledButton("继续冒险", SpdIconType.Enter, SpdChromeType.GreyButtonTr, fontSize: 18);
        resumeBtn.Name = "ResumeGameButton";
        resumeBtn.CustomMinimumSize = new Vector2(0f, 44f);
        resumeBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
        };
        modal.Body.AddChild(resumeBtn);

        var saveBtn = SpdUiAtlas.CreateStyledButton("保存进度", SpdIconType.Data, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 18);
        saveBtn.Name = "SaveProgressButton";
        saveBtn.CustomMinimumSize = new Vector2(0f, 44f);
        saveBtn.Disabled = _latestSnapshot is null or { IsGameOver: true };
        saveBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            TriggerSaveProgress(suspendToTitleAfterSave: false, silent: false);
        };
        modal.Body.AddChild(saveBtn);

        var saveReturnBtn = SpdUiAtlas.CreateStyledButton("保存并返回标题", SpdIconType.Exit, SpdChromeType.GreyButtonTr, fontSize: 18);
        saveReturnBtn.Name = "SaveAndReturnButton";
        saveReturnBtn.CustomMinimumSize = new Vector2(0f, 44f);
        saveReturnBtn.Disabled = _latestSnapshot is null or { IsGameOver: true };
        saveReturnBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            TriggerSaveProgress(suspendToTitleAfterSave: true, silent: false);
        };
        modal.Body.AddChild(saveReturnBtn);

        var settingsBtn = SpdUiAtlas.CreateStyledButton("设置", SpdIconType.Prefs, SpdChromeType.GreyButtonTr, fontSize: 18);
        settingsBtn.Name = "DungeonSettingsButton";
        settingsBtn.CustomMinimumSize = new Vector2(0f, 44f);
        settingsBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            SettingsMenu.Open(this, _musicPlayer);
        };
        modal.Body.AddChild(settingsBtn);

        var endRunBtn = SpdUiAtlas.CreateStyledButton("放弃本局并返回标题", SpdIconType.Close, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 18);
        endRunBtn.Name = "EndRunReturnButton";
        endRunBtn.CustomMinimumSize = new Vector2(0f, 44f);
        endRunBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            EndCurrentRunAndNavigate(SpdSessionNavigation.TitlePagePath, "abandoned_from_menu");
        };
        modal.Body.AddChild(endRunBtn);

        var quitBtn = SpdUiAtlas.CreateStyledButton("退出游戏", SpdIconType.Close, SpdChromeType.GreyButtonTr, fontSize: 18);
        quitBtn.CustomMinimumSize = new Vector2(0f, 44f);
        quitBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().Quit();
        };
        modal.Body.AddChild(quitBtn);

        AddChild(modal);
    }

    private void TriggerSaveProgress(bool suspendToTitleAfterSave, bool silent)
    {
        if (!_initialized || _activeRunId is not { } runId || _latestSnapshot is null or { IsGameOver: true })
            return;

        if (suspendToTitleAfterSave)
            CancelAutoWalk();

        var reqId = RequestId.NewId();
        if (suspendToTitleAfterSave)
            _suspendAfterSaveRequestId = reqId;
        else if (!silent)
            _saveRequestId = reqId;

        this.SendCommandDetached(new SaveActiveRunCommand(RunRequestContext.Create(runId, reqId), _slotId), _log);
    }

    private void OpenGameOverModal(DungeonViewSnapshot snap)
    {
        var modal = SpdChromeWindow.Create("冒险终结", SpdIconType.Badges, width: 480f, maxHeight: 400f);

        var bannerCenter = new CenterContainer();
        bannerCenter.AddChild(new TextureRect
        {
            Texture = SpdUiAtlas.GetBannerGameOver(),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(256f, 70f)
        });
        modal.Body.AddChild(bannerCenter);

        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            $"_{snap.DeathCauseZh ?? "你倒在了地牢深处。" }_\n\n" +
            $"英雄：{snap.Hero.NameZh}（Lv.{snap.Hero.Level}） · 深度：第 {snap.Depth} 层 · 回合：{snap.TurnCount} · 金币：{snap.Hero.Gold}",
            15));

        var restartBtn = SpdUiAtlas.CreateStyledButton("重新选择英雄", SpdIconType.Enter, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 18);
        restartBtn.Name = "RestartRunButton";
        restartBtn.CustomMinimumSize = new Vector2(0f, 46f);
        restartBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            EndCurrentRunAndNavigate(SpdSessionNavigation.HeroSelectPagePath, "hero_died");
        };
        modal.Body.AddChild(restartBtn);

        var titleBtn = SpdUiAtlas.CreateStyledButton("返回标题页", SpdIconType.Exit, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 18);
        titleBtn.Name = "GameOverTitleButton";
        titleBtn.CustomMinimumSize = new Vector2(0f, 46f);
        titleBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            EndCurrentRunAndNavigate(SpdSessionNavigation.TitlePagePath, "hero_died");
        };
        modal.Body.AddChild(titleBtn);

        AddChild(modal);
    }

    private void EndCurrentRunAndNavigate(string targetScenePath, string endReason)
    {
        CancelAutoWalk();
        _postEndTargetScene = targetScenePath;

        if (!_initialized || _activeRunId is not { } runId)
        {
            GetTree().ChangeSceneToFile(targetScenePath);
            return;
        }

        if (_endRunRequestId.HasValue)
            return;

        var requestId = RequestId.NewId();
        _endRunRequestId = requestId;
        AppendLocalHint("正在安全结束当前单局...");
        this.SendCommandDetached(new DeleteSaveSlotCommand(RequestId.NewId(), _slotId), _log);
        this.SendCommandDetached(new EndRunCommand(RunRequestContext.Create(runId, requestId), endReason), _log);
    }

    private void OnRunSnapshotReady(RunSnapshotReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_runSnapshotRequestId is { } expected && message.RequestId != expected)
                return;

            _runSnapshotRequestId = null;

            if (!message.Result.HasRun || message.Result.Header is not { } header)
            {
                _activeRunId = null;
                _sessionInfoLabel.Text = "当前无活动单局（按 Esc 返回标题页）";
                AppendLocalHint("未检测到活动单局，请从标题页开始新冒险。");
                return;
            }

            _activeRunId = header.RunId;
            _lastRevision = header.StateRevision;

            if (header.Lifecycle == RunLifecycle.Starting)
            {
                _enteredFromFreshRun = true;
                var reqId = RequestId.NewId();
                _enterDungeonRequestId = reqId;
                this.SendCommandDetached(new EnterDungeonCommand(RunRequestContext.Create(header.RunId, reqId), _hero.Id), _log);
            }
            else if (header.Lifecycle == RunLifecycle.Active)
            {
                var reqId = RequestId.NewId();
                _dungeonSnapshotRequestId = reqId;
                this.SendCommandDetached(new RequestDungeonSnapshotCommand(reqId), _log);
            }
            else
            {
                _sessionInfoLabel.Text = $"单局状态：{header.Lifecycle}";
            }
        }).CallDeferred();
    }

    private void OnDungeonSnapshotReady(DungeonSnapshotReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_activeRunId is { } runId && message.RunId is { } eventRunId && eventRunId != runId)
                return;

            if (_enterDungeonRequestId == message.RequestId)
                _enterDungeonRequestId = null;
            if (_dungeonSnapshotRequestId == message.RequestId)
                _dungeonSnapshotRequestId = null;

            if (message.Snapshot is not { } snap)
                return;

            _lastRevision = Math.Max(_lastRevision, message.StateRevision);
            ApplyLiveSnapshot(snap, isInitial: true);
        }).CallDeferred();
    }

    private void OnDungeonStateUpdated(DungeonStateUpdatedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_activeRunId is { } runId && message.RunId != runId)
                return;

            if (_inFlightIntentRequestId == message.RequestId)
                _inFlightIntentRequestId = null;

            _lastRevision = Math.Max(_lastRevision, message.StateRevision);
            ApplyLiveSnapshot(message.Snapshot, isInitial: false);
        }).CallDeferred();
    }

    private void OnRunStateChanged(RunStateChangedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_activeRunId is { } current && message.RunId != current)
                return;
            if (message.StateRevision <= _lastRevision)
                return;

            _lastRevision = message.StateRevision;
        }).CallDeferred();
    }

    private void OnRunSaveCompleted(RunSaveCompletedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            if (_suspendAfterSaveRequestId is { } suspendSaveReq && message.RequestId == suspendSaveReq)
            {
                _suspendAfterSaveRequestId = null;
                if (message.Success && _activeRunId is { } runId)
                {
                    var suspendReq = RequestId.NewId();
                    _suspendRunRequestId = suspendReq;
                    this.SendCommandDetached(new SuspendRunCommand(RunRequestContext.Create(runId, suspendReq)), _log);
                    return;
                }

                AppendLocalHint($"保存失败（{message.ErrorCode}）：{message.DiagnosticMessage}");
                return;
            }

            if (_saveRequestId is { } manualSaveReq && message.RequestId == manualSaveReq)
            {
                _saveRequestId = null;
                AppendLocalHint(message.Success
                    ? "_进度已安全保存至本地存档。_"
                    : $"保存失败（{message.ErrorCode}）：{message.DiagnosticMessage}");
            }
        }).CallDeferred();
    }

    private void OnRunRequestResult(RunRequestResultEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            if (_suspendRunRequestId is { } suspendReq && message.RequestId == suspendReq)
            {
                _suspendRunRequestId = null;
                if (message.Status == RunRequestStatus.Accepted)
                {
                    GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
                    return;
                }

                AppendLocalHint($"挂起单局未通过：{message.ReasonCode}");
                return;
            }

            if (_endRunRequestId is { } endReq && message.RequestId == endReq)
            {
                _endRunRequestId = null;
                if (message.Status == RunRequestStatus.Accepted)
                {
                    GetTree().ChangeSceneToFile(_postEndTargetScene);
                    return;
                }

                AppendLocalHint($"结束单局未通过：{message.ReasonCode}");
                return;
            }

            if (_inFlightIntentRequestId is { } intentReq && message.RequestId == intentReq)
            {
                if (message.Status != RunRequestStatus.Accepted)
                {
                    _inFlightIntentRequestId = null;
                    CancelAutoWalk();
                    if (!string.IsNullOrWhiteSpace(message.DiagnosticMessage) && !message.DiagnosticMessage.StartsWith("Hero intent", StringComparison.Ordinal))
                        AppendLocalHint(message.DiagnosticMessage);
                }
                return;
            }

            if (_enterDungeonRequestId is { } enterReq && message.RequestId == enterReq && message.Status != RunRequestStatus.Accepted)
            {
                _enterDungeonRequestId = null;
                AppendLocalHint($"进入地牢失败：{message.ReasonCode}");
            }
        }).CallDeferred();
    }

    private static void UpdateStyledButtonLabel(Button button, string text)
    {
        foreach (var child in button.GetChildren())
        {
            if (child is HBoxContainer hbox)
            {
                foreach (var inner in hbox.GetChildren())
                {
                    if (inner is Label label)
                    {
                        label.Text = text;
                        return;
                    }
                }
            }
        }
    }
}
