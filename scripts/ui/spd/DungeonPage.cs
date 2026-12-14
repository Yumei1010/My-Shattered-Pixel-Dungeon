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
    private const int StatusBarFullWidth = 128;
    private const float AutoWalkStepInterval = 0.085f;

    private readonly SpdHeroDefinition _hero = SpdSessionNavigation.SelectedHero;
    private readonly List<string> _localHints = [];

    private SpdDungeonCanvas _dungeonCanvas = null!;
    private AudioStreamPlayer _musicPlayer = null!;

    // 实时 HUD 控件引用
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
            _previousSize = GetWindow().ContentScaleSize;
            if (!SpdUiAudio.IsHeadless) GetWindow().ContentScaleSize = Vector2I.Zero;
            MenuDisplay.ApplyBrightness(this);
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;

            // 1. 底层实时地牢画布
            _dungeonCanvas = new SpdDungeonCanvas { Name = "DungeonCanvas" };
            _dungeonCanvas.CellClicked += OnCanvasCellClicked;
            _dungeonCanvas.AimCancelled += CancelAimingMode;
            AddChild(_dungeonCanvas);
            MoveChild(_dungeonCanvas, 0);

            // 2. 下水道背景音乐（无头模式自动静默）
            _musicPlayer = new AudioStreamPlayer
            {
                Name = "DungeonMusicPlayer",
                Stream = GD.Load<AudioStream>(SpdUiAtlas.MusicRoot + "sewers_1.ogg")
            };
            AddChild(_musicPlayer);
            SpdUiAudio.ApplyMusicState(_musicPlayer);

            // 3. 桌面端 HUD 浮层
            BuildBossHealthBar();
            BuildAimBanner();
            BuildContextualStairButton();
            BindHud();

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
        UpdateItemHint(delta);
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

        if (_entry.Visible)
        {
            if (!keyEvent.Echo && keyEvent.Keycode is Key.Enter or Key.Space &&
                _entry.GetNode<Control>("Overlay/Story").Visible)
                ContinueEntry();
            GetViewport().SetInputAsHandled();
            return;
        }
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
            case Key.Tab when !keyEvent.Echo:
                GetViewport().SetInputAsHandled();
                ToggleInventory();
                break;
            case Key.I when !keyEvent.Echo:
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

    private void BuildBossHealthBar()
    {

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
            Position = new Vector2((Size.X - 480) / 2, 46f),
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

        _stairActionButton.Size = new Vector2(216f, 44f);
        _stairActionButton.Visible = false;
        _stairActionButton.Pressed += () =>
        {
            CancelAutoWalk();
            SpdUiAudio.PlayClick(this);
            TriggerStairsOrWait();
        };
        AddChild(_stairActionButton);
        _stairActionButton.SetAnchorsPreset(LayoutPreset.CenterBottom);
        _stairActionButton.OffsetLeft = -108;
        _stairActionButton.OffsetRight = 108;
        _stairActionButton.OffsetTop = -52;
        _stairActionButton.OffsetBottom = -8;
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

    private bool HasModalOpen() => _entry.Visible || GetChildren().Any(c => c is SpdChromeWindow or MenuLayer);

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
        _hpBar.Size = new Vector2(StatusBarFullWidth * hpRatio, 9f);
        _hpLabel.Text = $"{hero.Hp}/{hero.MaxHp}";
        _expBar.Size = new Vector2(StatusBarFullWidth * expRatio, 7f);
        _expLabel.Text = $"{hero.Exp}/{hero.MaxExp}";
        _levelBadge.Text = $"lv. {hero.Level}";

        var heroDef = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == hero.HeroClassId) ?? _hero;
        _avatarRect.Texture = SpdHeroCatalog.GetHudAvatar(heroDef, hero.ArmorTier);

        // 同一快照刷新楼层与背包
        _depthLabel.Text = snap.Depth.ToString();
        _goldLabel.Text = hero.Gold.ToString();
        _deepest = Math.Max(_deepest, snap.Depth);
        RefreshInventory(hero);
        if (previous == null) PresentEntry();

        // 实时刷新顶部 Boss 血条与 Boss 音乐切换
        RefreshBossHudAndMusic(snap);

        // 实时刷新动态 7 格快捷栏（水袋 / 法杖 / 药水 / 卷轴 / 投掷武器 / 耗尽占位符 / 空槽）
        RefreshQuickSlotsUi(hero);

        // 实时刷新桌面状态栏 Buff 与饥饿图标
        RefreshHeroBuffBar(hero);

        if (_aimingItemId is { } activeAimId && OwnedItem(hero, activeAimId) == null)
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
            _aimBannerPanel.Position = new Vector2((Size.X - 480) / 2, 54f);
        }
        else
        {
            _bossBarPanel.Visible = false;
            _aimBannerPanel.Position = new Vector2((Size.X - 480) / 2, 46f);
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
        // 保留第七格远程绑定。第六格有绑定时展开全部七格。
        _quickSlotButtons[5].Visible = !slots.IsDefaultOrEmpty && slots.Length > 5 && slots[5].Kind != QuickSlotBindingKind.Empty;
        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var btn = _quickSlotButtons[i];
            var icon = _quickSlotIcons[i];
            var badge = _quickSlotBadges[i];

            if (slots.IsDefaultOrEmpty || i >= slots.Length || slots[i].Kind == QuickSlotBindingKind.Empty)
            {
                icon.Texture = null;
                icon.Visible = false;
                badge.Text = "";
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
                btn.TooltipText = $"快捷槽 {i + 1}（空槽位：点击或右键绑定物品）";
                continue;
            }

            var slot = slots[i];
            icon.Visible = true;
            icon.Texture = SpdUiAtlas.GetItemSprite(slot.SpriteRect);
            badge.Text = slot.Kind == QuickSlotBindingKind.Waterskin
                ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : slot.BadgeText;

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
                    : (slot.Available ? Colors.White : SpdUiAtlas.DimGrey);
                badge.AddThemeColorOverride("font_color", badgeColor);
                var actionHint = slot.IsWand
                    ? "施放"
                    : (slot.RequiresAim ? "投掷瞄准" : (slot.RequiresItemTarget ? "选择目标" : "使用"));
                btn.TooltipText = $"快捷槽 {i + 1}：{slot.DisplayNameZh}（快捷键 {i + 1} {actionHint} · 右键改绑）";
            }
        }
    }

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
            if (_runSnapshotRequestId != message.RequestId)
                return;

            _runSnapshotRequestId = null;

            if (!message.Result.HasRun || message.Result.Header is not { } header)
            {
                _activeRunId = null;
                _entry.Hide();
                AppendLocalHint("未检测到活动单局，请从标题页开始新冒险。");
                return;
            }

            _seed = header.RootSeed;
            _deepest = header.VisitedFloors.Select(f => f.Depth).DefaultIfEmpty(1).Max();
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
                _entry.Hide();
                AppendLocalHint($"单局状态：{header.Lifecycle}");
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

            if (_enterDungeonRequestId != message.RequestId && _dungeonSnapshotRequestId != message.RequestId) return;
            if (_enterDungeonRequestId == message.RequestId)
                _enterDungeonRequestId = null;
            if (_dungeonSnapshotRequestId == message.RequestId)
                _dungeonSnapshotRequestId = null;

            if (message.Snapshot is not { } snap)
            {
                _entry.Hide();
                AppendLocalHint("地牢载入失败，请返回标题重试。");
                return;
            }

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
                _entry.Hide();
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
