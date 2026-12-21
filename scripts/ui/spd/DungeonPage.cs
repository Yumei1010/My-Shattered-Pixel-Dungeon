using System.Collections.Immutable;
using GFramework.Core.Abstractions.Events;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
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
using MyShatteredPixelDungeon.scripts.world.generation;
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
    private DesktopExit _exit = null!;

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

    private readonly DungeonViewSessionState _viewSession = new();
    private readonly List<IUnRegister> _eventUnregisters = [];
    private readonly List<DungeonFeedbackEvent> _consumedFeedbackHistory = [];
    private Func<Task> _initializationTaskProvider = static () => GameEntryPoint.InitializationTask;
    private bool _uiBuilt;
    private int _snapshotApplyCount;
    private int _feedbackBatchCount;
    private int _feedbackItemConsumedCount;

    private DungeonViewSnapshot? _latestSnapshot => _viewSession.CurrentSnapshot;
    private RunId? _activeRunId => _viewSession.ActiveRunId;
    private bool _initialized => _viewSession.IsInitialized;
    private RequestId? _inFlightIntentRequestId => _viewSession.PendingIntentRequestId;
    private string _postEndTargetScene = SpdSessionNavigation.TitlePagePath;
    private bool _gameOverDialogShown;
    private bool _enteredFromFreshRun;

    // 鼠标远点点击连续平滑自动寻路与远程瞄准状态
    private int? _autoWalkTargetCell;
    private float _autoWalkCooldown;
    private int _lastHeroHp = -1;
    private int? _aimingItemId;
    private HeroIntentKind _aimingAction = HeroIntentKind.ThrowItem;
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

    // 仅供视图一致性验证读取页面会话与投影接收状态（纯视图侧，绝不读取业务 Model）。
    public long ViewSessionToken => _viewSession.SessionToken;
    public bool HasActiveViewSession => _viewSession.IsSessionActive;
    public bool IsViewInitialized => _viewSession.IsInitialized;
    public string ActiveRunIdText => _viewSession.ActiveRunId?.Value.ToString("D") ?? string.Empty;
    public long LiveHeaderRevision => _viewSession.LastHeaderRevision ?? -1;
    public long LiveContentRevision => _viewSession.LastProjectedContentRevision ?? -1;
    public int SnapshotApplyCount => _snapshotApplyCount;
    public int FeedbackBatchCount => _feedbackBatchCount;
    public int FeedbackItemConsumedCount => _feedbackItemConsumedCount;
    public int ConsumedFeedbackKeyCount => _viewSession.ConsumedFeedbackKeyCount;
    public int RegisteredEventHandlerCount => _eventUnregisters.Count;
    public bool HasPendingRunSnapshotRequest => _viewSession.PendingRunSnapshotRequestId.HasValue;
    public bool HasPendingEnterDungeonRequest => _viewSession.PendingEnterDungeonRequestId.HasValue;
    public bool HasPendingDungeonSnapshotRequest => _viewSession.PendingDungeonSnapshotRequestId.HasValue;
    public bool HasPendingIntentRequest => _viewSession.PendingIntentRequestId.HasValue;
    public bool HasPendingSaveRequest => _viewSession.PendingSaveRequestId.HasValue;
    public bool HasPendingSuspendAfterSaveRequest => _viewSession.PendingSuspendAfterSaveRequestId.HasValue;
    public bool HasPendingSuspendRunRequest => _viewSession.PendingSuspendRunRequestId.HasValue;
    public bool HasPendingEndRunRequest => _viewSession.PendingEndRunRequestId.HasValue;
    public bool HasAutoWalkTarget => _autoWalkTargetCell.HasValue;
    public int LocalHintCount => _localHints.Count;
    public string LastLocalHint => _localHints.Count > 0 ? _localHints[^1] : string.Empty;
    public int CanvasSnapshotTurnCount => _dungeonCanvas?.CurrentSnapshot?.TurnCount ?? -1;
    public int CanvasSnapshotHeroCell => _dungeonCanvas?.CurrentSnapshot?.Hero.Cell ?? -1;

    internal RequestId? PendingRunSnapshotRequestIdForVerification => _viewSession.PendingRunSnapshotRequestId;
    internal RequestId? PendingEnterDungeonRequestIdForVerification => _viewSession.PendingEnterDungeonRequestId;
    internal RequestId? PendingDungeonSnapshotRequestIdForVerification => _viewSession.PendingDungeonSnapshotRequestId;
    internal RequestId? PendingIntentRequestIdForVerification => _viewSession.PendingIntentRequestId;
    internal RunId? ActiveRunIdForVerification => _viewSession.ActiveRunId;
    internal IReadOnlyList<DungeonFeedbackEvent> ConsumedFeedbackHistoryForVerification => _consumedFeedbackHistory;

    internal void SetInitializationTaskProviderForVerification(Func<Task>? provider)
        => _initializationTaskProvider = provider ?? (static () => GameEntryPoint.InitializationTask);

    internal RequestId? BeginRunSnapshotRequestForVerification()
    {
        var req = RequestId.NewId();
        return _viewSession.TryBeginRunSnapshotRequest(req) ? req : null;
    }

    internal RequestId? BeginDungeonSnapshotRequestForVerification()
    {
        var req = RequestId.NewId();
        return _viewSession.TryBeginDungeonSnapshotRequest(req) ? req : null;
    }

    internal RequestId? BeginIntentRequestForVerification()
    {
        var req = RequestId.NewId();
        return _viewSession.TryBeginIntentRequest(req) ? req : null;
    }

    internal void SetAutoWalkTargetForVerification(int targetCell)
    {
        _autoWalkTargetCell = targetCell;
        _autoWalkCooldown = AutoWalkStepInterval;
    }

    internal void SetAimingForVerification(int itemId)
    {
        _aimingItemId = itemId;
        _aimingAction = HeroIntentKind.ThrowItem;
        if (IsInstanceValid(_aimBannerPanel))
            _aimBannerPanel.Visible = true;
        if (IsInstanceValid(_dungeonCanvas))
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: false);
    }

    public string LiveQuickSlotDefinitionAt(int slotIndex)
    {
        if (_latestSnapshot?.Hero.QuickSlots is not { IsDefaultOrEmpty: false } qs || slotIndex < 0 || slotIndex >= qs.Length)
            return string.Empty;
        return qs[slotIndex].DefinitionId;
    }

    public override void _Ready()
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
            _dungeonCanvas.CanInteract = CanAcceptMapInput;
            _dungeonCanvas.CellClicked += OnCanvasCellClicked;
            _dungeonCanvas.CellRightClicked += OnCellMenu;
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
            _exit = new DesktopExit(this);
            SpdUiAudio.ApplyMusicState(_musicPlayer);

            // 3. 桌面端 HUD 浮层
            BuildBossHealthBar();
            BuildAimBanner();
            BuildContextualStairButton();
            BindHud();

            _uiBuilt = true;
            StartViewSessionAsync();
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize DungeonPage: {exception}");
        }
    }

    private async void StartViewSessionAsync()
    {
        var sessionToken = _viewSession.BeginSession();
        try
        {
            var initTask = _initializationTaskProvider();
            await initTask;
            if (!IsSessionCallbackValid(sessionToken))
                return;

            // 订阅先于请求，退出时显式退订并失效当前会话令牌。
            RegisterSessionEvents(sessionToken);

            var runSnapshotRequestId = RequestId.NewId();
            if (!_viewSession.TryCompleteInitialization(sessionToken, runSnapshotRequestId))
            {
                UnregisterSessionEvents();
                return;
            }

            this.SendCommandDetached(new RequestRunSnapshotCommand(runSnapshotRequestId), _log);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize DungeonPage: {exception}");
        }
    }

    private bool IsSessionCallbackValid(long sessionToken)
        => IsInstanceValid(this) && IsInsideTree() && _viewSession.IsCurrentActiveSession(sessionToken);

    private void RegisterSessionEvents(long sessionToken)
    {
        UnregisterSessionEvents();
        _eventUnregisters.Add(this.RegisterEvent<RunSnapshotReadyEvent>(msg => OnRunSnapshotReady(sessionToken, msg)));
        _eventUnregisters.Add(this.RegisterEvent<RunStateChangedEvent>(msg => OnRunStateChanged(sessionToken, msg)));
        _eventUnregisters.Add(this.RegisterEvent<RunRequestResultEvent>(msg => OnRunRequestResult(sessionToken, msg)));
        _eventUnregisters.Add(this.RegisterEvent<DungeonSnapshotReadyEvent>(msg => OnDungeonSnapshotReady(sessionToken, msg)));
        _eventUnregisters.Add(this.RegisterEvent<DungeonStateUpdatedEvent>(msg => OnDungeonStateUpdated(sessionToken, msg)));
        _eventUnregisters.Add(this.RegisterEvent<RunSaveCompletedEvent>(msg => OnRunSaveCompleted(sessionToken, msg)));
    }

    private void UnregisterSessionEvents()
    {
        for (var i = 0; i < _eventUnregisters.Count; i++)
            _eventUnregisters[i].UnRegister();
        _eventUnregisters.Clear();
    }

    private void InvalidateViewSession()
    {
        _viewSession.InvalidateSession();
        UnregisterSessionEvents();
        InterruptInput();
        ResetContextActions();
        _alchemyReturn = null;
        _bagId = 0;
        CancelAimingMode();
        HideItemHint();
        _localHints.Clear();
        _enteredFromFreshRun = false;
        _gameOverDialogShown = false;
        _lastHeroHp = -1;
        _deepest = 0;
        _seed = null;
        _snapshotApplyCount = 0;
        _feedbackBatchCount = 0;
        _feedbackItemConsumedCount = 0;
        _consumedFeedbackHistory.Clear();
    }

    public override void _Process(double delta)
    {
        UpdateItemHint(delta);
        UpdateToolbarInput(delta);
        if (IsAimingMode && HasModalOpen()) CancelAimingMode();
        if (_initialized && !_inFlightIntentRequestId.HasValue && !HasModalOpen() &&
            _latestSnapshot is { IsGameOver: false, Hero.Quests.Amulet: AmuletStage.Choosing } choosing &&
            choosing.Hero.Backpack.FirstOrDefault(i => i.DefinitionId == ItemDefinitionId.Amulet) is { } amulet)
        {
            OpenQuestChoice(amulet);
            return;
        }
        if (_initialized && !_inFlightIntentRequestId.HasValue &&
            _latestSnapshot is { IsGameOver: false, Hero.PendingResurrection: true } pending && !HasModalOpen())
        {
            CancelAutoWalk();
            CancelAimingMode();
            OpenResurrection(pending.Hero);
            return;
        }
        if (_initialized && !_inFlightIntentRequestId.HasValue && !IsAimingMode &&
            _latestSnapshot is { IsGameOver: false, Hero.PendingScroll: { } reading } && !HasModalOpen())
        {
            OpenScrollChoice(reading.ItemId, reading.DefinitionId, reading);
            return;
        }
        if (_initialized && !_inFlightIntentRequestId.HasValue && !IsAimingMode &&
            _latestSnapshot is { IsGameOver: false, Hero.PendingPotion: { } choice } && !HasModalOpen())
        {
            OpenPotionChoice(choice.ItemId, choice.DefinitionId, pending: true);
            return;
        }
        if (_initialized && !_inFlightIntentRequestId.HasValue &&
            _latestSnapshot is { IsGameOver: false } brewing && !HasModalOpen() && TryResumeAlchemy(brewing))
            return;
        ContinueWalk(delta);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } keyEvent)
            return;

        if (_entry.Visible)
        {
            if (!keyEvent.Echo && keyEvent.Keycode is Key.Enter or Key.Space &&
                IsInstanceValid(_entryStory) && _entryStory!.Visible)
                ContinueEntry();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HasModalOpen())
            return;

        if (keyEvent.Echo || !_initialized || _latestSnapshot == null) return;
        if (_latestSnapshot.IsGameOver)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                GetViewport().SetInputAsHandled();
                OpenPauseMenu();
            }
            return;
        }
        bool interrupted = _resting || HasAutoWalkTarget;
        CancelAutoWalk();
        CancelPress();
        _dungeonCanvas.CancelGesture();
        if (keyEvent.Keycode == Key.Escape && (interrupted || IsExamining))
        {
            EndExamine();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!CanAcceptMapInput()) return;
        if (TryMoveWithKey(keyEvent.Keycode))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (keyEvent.Keycode is not (Key.E or Key.Space or Key.Kp5 or Key.Z)) EndExamine();

        switch (keyEvent.Keycode)
        {
            case Key.Escape:
                GetViewport().SetInputAsHandled();
                if (_aimingItemId.HasValue)
                    CancelAimingMode();
                else
                    OpenPauseMenu();
                break;

            // 等待 / 拾取
            case Key.Space or Key.Kp5:
                GetViewport().SetInputAsHandled();
                if (!TryContextAction(false)) WaitOnce();
                break;
            case Key.Z:
                GetViewport().SetInputAsHandled();
                BeginRest();
                break;
            case Key.Q:
                GetViewport().SetInputAsHandled();
                TryContextAction(true);
                break;
            case Key.H:
                GetViewport().SetInputAsHandled();
                OpenHudHero();
                break;
            case Key.J:
                GetViewport().SetInputAsHandled();
                OpenHudJournal();
                break;

            // 搜索暗门
            case Key.F:
                GetViewport().SetInputAsHandled();
                DispatchHeroIntent(HeroIntent.Search());
                break;

            // 保留旧路线的 E 上下楼，在其他格按原版 E 查看。
            case Key.E:
                GetViewport().SetInputAsHandled();
                if (_stairActionButton.Visible && !IsExamining) TriggerStairsOrWait();
                else ExamineOrSearch();
                break;
            case Key.Enter or Key.KpEnter:
                GetViewport().SetInputAsHandled();
                if (!TryContextAction(false) && _stairActionButton.Visible) TriggerStairsOrWait();
                break;

            // 自定义快捷槽 1–7（由权威 QuickSlots 快照驱动，左键施放/使用，右键绑定/清空）
            case Key.Key1:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(0);
                break;
            case Key.Key2:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(1);
                break;
            case Key.Key3:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(2);
                break;
            case Key.Key4:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(3);
                break;
            case Key.Key5:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(4);
                break;
            case Key.Key6:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(5);
                break;
            case Key.Key7:
                GetViewport().SetInputAsHandled();
                ActivateQuickSlot(6);
                break;
            case Key.T:
                GetViewport().SetInputAsHandled();
                TogglePrimaryRangedAim();
                break;

            // 背包 / 镜头复位 / 缩放
            case Key.Tab:
                GetViewport().SetInputAsHandled();
                if (!CycleVisibleEnemy()) ToggleInventory();
                break;
            case Key.I:
                GetViewport().SetInputAsHandled();
                OpenBackpackModal();
                break;
            case Key.C:
                GetViewport().SetInputAsHandled();
                if (!TryContextAction(false)) _dungeonCanvas.RecenterOnHero();
                break;
            case Key.Equal or Key.KpAdd:
                GetViewport().SetInputAsHandled();
                _dungeonCanvas.AdjustZoom(+1);
                break;
            case Key.Minus or Key.KpSubtract:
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
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap || !snap.Size.ContainsCell(targetCell)) return;
        CancelAutoWalk();
        if (IsExamining)
        {
            EndExamine();
            ShowCellInfo(snap, targetCell);
            return;
        }
        if (_aimingItemId is { } aimingItemId)
        {
            var action = _aimingAction;
            var artifact = _artifactAim;
            if (targetCell == snap.Hero.Cell && artifact is not (ArtifactAction.Root or ArtifactAction.Direct))
            {
                CancelAimingMode();
                return;
            }

            CancelAimingMode();
            DispatchHeroIntent(action switch
            {
                HeroIntentKind.UseArtifact => HeroIntent.Artifact(aimingItemId, artifact, cell: targetCell),
                HeroIntentKind.ResolveScroll => HeroIntent.ReadScroll(aimingItemId, cell: targetCell,
                    pending: snap.Hero.PendingScroll != null),
                HeroIntentKind.UseItem => HeroIntent.CastAt(aimingItemId, targetCell),
                HeroIntentKind.ResolvePotion => HeroIntent.ResolvePotion(aimingItemId, cell: targetCell),
                HeroIntentKind.Shoot => HeroIntent.Shoot(aimingItemId, targetCell),
                HeroIntentKind.ZapWand => HeroIntent.Zap(aimingItemId, targetCell),
                HeroIntentKind.LightThrow => HeroIntent.LightThrow(aimingItemId, targetCell),
                HeroIntentKind.ThrowItem => HeroIntent.Throw(aimingItemId, targetCell),
                _ => throw new InvalidOperationException("Invalid aiming action.")
            });
            return;
        }

        if (targetCell == snap.Hero.Cell)
        {
            CancelAutoWalk();
            if (TryContextAction(false)) return;
            if (!snap.KnownPlants.IsDefaultOrEmpty && snap.KnownPlants.Any(p => p.Cell == targetCell))
                DispatchHeroIntent(HeroIntent.MoveTo(targetCell));
            else
                TriggerStairsOrWait();
            return;
        }

        if (snap.VisibleMobs.FirstOrDefault(m => m.Cell == targetCell && m.Kind == MobKind.Ward) is { } ward)
        {
            CancelAutoWalk();
            if (!_inFlightIntentRequestId.HasValue) OpenWardDismissal(snap, ward);
            return;
        }

        if (TryOpenAlchemyPot(snap, targetCell) || TryClaimGhostReward(snap, targetCell)) return;
        BeginWalk(snap, targetCell);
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

        if (snap.Hero.Cell == snap.EntranceCell && (snap.Depth > 1 || snap.Hero.Backpack.Any(i => i.DefinitionId == ItemDefinitionId.Amulet)))
        {
            DispatchHeroIntent(HeroIntent.Ascend());
            return;
        }

        DispatchHeroIntent(HeroIntent.Wait());
    }

    private void DispatchHeroIntent(HeroIntent intent, bool keepAutoWalk = false)
    {
        if (_activeRunId is not { } runId || HasPendingSuspendAfterSaveRequest || HasPendingSuspendRunRequest)
            return;

        var requestId = RequestId.NewId();
        if (!_viewSession.TryBeginIntentRequest(requestId))
            return;

        if (!keepAutoWalk)
            CancelAutoWalk();
        CancelPress();
        if (IsAimingMode) CancelAimingMode();
        EndExamine();
        _dungeonCanvas.CancelGesture();

        this.SendCommandDetached(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, requestId), intent), _log);
    }

    private void CancelAutoWalk()
    {
        _resting = false;
        _walkPickupId = null;
        _walkEnemy = null;
        _autoWalkTargetCell = null;
        _autoWalkCooldown = 0f;
    }

    private void EnterThrowAimingMode(ItemSnapshot item) => EnterAimingMode(item, HeroIntentKind.ThrowItem);
    private void EnterWandAimingMode(ItemSnapshot item) => EnterAimingMode(item, HeroIntentKind.ZapWand);
    private void EnterBowAimingMode(ItemSnapshot item) => EnterAimingMode(item, HeroIntentKind.Shoot);

    private void EnterAimingMode(ItemSnapshot item, HeroIntentKind action)
    {
        CancelAutoWalk();
        EndExamine();
        CancelAimingMode();
        _aimingItemId = item.ItemId;
        _aimingAction = action;
        bool wand = action == HeroIntentKind.ZapWand;
        _aimingCollisionFlags = wand ? item.AimCollisionFlags : BallisticaFlags.Projectile;
        var verb = action switch
        {
            HeroIntentKind.UseItem => "施放",
            HeroIntentKind.LightThrow => "点燃投掷",
            HeroIntentKind.Shoot => "射击",
            HeroIntentKind.ZapWand => "施放",
            _ => "投掷"
        };
        _aimBannerLabel.Text = $"{item.DisplayNameZh} · 点击目标格{verb}（右键 / Esc 取消）";
        _aimBannerPanel.Visible = true;
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: wand,
            projectingRange: action == HeroIntentKind.Shoot ? item.ProjectingRange : 0,
            wandAim: wand ? item.Aim : default);
        if (action is HeroIntentKind.ThrowItem or HeroIntentKind.Shoot or HeroIntentKind.ZapWand or HeroIntentKind.LightThrow)
            ShowAimTarget(item);
    }

    private Control _throwPrompt = null!;
    private TextureRect? _sourceMarker;
    private MobSnapshot? _aimEnemy;
    private int? _aimSlot;

    private void BindThrowPrompt()
    {
        _throwPrompt = _hud.GetNode<Control>("ThrowPrompt");
        _throwPrompt.GetNode<Label>("Prompt").Text = MenuWidgets.T("items.item.prompt");
        _throwPrompt.GetNode<Button>("CancelThrow").Pressed += CancelAimingMode;
    }

    private void ShowAimTarget(ItemSnapshot item)
    {
        if (_aimingAction == HeroIntentKind.ThrowItem)
        {
            _aimBannerPanel.Hide();
            _throwPrompt.Show();
        }
        if (_latestSnapshot is not { } snap) return;
        var occupied = new bool[snap.Size.Length];
        foreach (var mob in snap.VisibleMobs) occupied[mob.Cell] = true;
        // 只在进入瞄准时选定目标。快照一旦变化，确认键不能转投另一只敌人。
        foreach (var mob in snap.VisibleMobs.Where(m => IsContextEnemy(m) && snap.Visible[m.Cell])
                     .OrderByDescending(m => m.ActorId == _attackTarget?.ActorId)
                     .ThenBy(m => snap.Size.ChebyshevDistance(snap.Hero.Cell, m.Cell)))
        {
            var flags = _aimingAction == HeroIntentKind.Shoot && item.ProjectingRange > 0
                ? WeaponModifierRules.ProjectileFlags(item.ProjectingRange, snap.Size.ChebyshevDistance(snap.Hero.Cell, mob.Cell),
                    true, TerrainRules.GetCellFlags(snap.Size, snap.Terrain[mob.Cell], mob.Cell))
                : _aimingCollisionFlags;
            var trace = Ballistica.Cast(snap.Size, snap.Terrain.AsSpan(), occupied, snap.Hero.Cell, mob.Cell, flags);
            if (trace.CollisionPos != mob.Cell) continue;
            _aimEnemy = mob;
            _dungeonCanvas.MarkAimTarget(mob.Cell);
            break;
        }
    }

    private void MarkAimSource(Button? source, int? slot = null)
    {
        _aimSlot = slot;
        if (source == null || _aimEnemy == null) return;
        _sourceMarker = source.GetNode<TextureRect>("AimSource");
        _sourceMarker.Show();
    }

    private void ClearAimTarget()
    {
        if (IsInstanceValid(_throwPrompt)) _throwPrompt.Hide();
        if (IsInstanceValid(_sourceMarker)) _sourceMarker!.Hide();
        _sourceMarker = null;
        _aimEnemy = null;
        _aimSlot = null;
    }

    private void CancelAimingMode()
    {
        _artifactAim = ArtifactAction.None;
        ClearAimTarget();
        _aimingItemId = null;
        _aimingAction = HeroIntentKind.ThrowItem;
        _aimingCollisionFlags = BallisticaFlags.Projectile;
        if (IsInstanceValid(_aimBannerPanel))
            _aimBannerPanel.Visible = false;
        if (IsInstanceValid(_dungeonCanvas))
            _dungeonCanvas.SetAimingMode(false);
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

        var wand = hero.EquippedWeapon is { IsWand: true, CurCharges: > 0 } staff
            ? staff : hero.Backpack.FirstOrDefault(i => i.IsWand && (!i.CurChargeKnown || i.CurCharges > 0));
        if (wand != null)
        {
            EnterWandAimingMode(wand);
            return;
        }

        if (hero.Backpack.FirstOrDefault(i => i.CanShoot) is { } bow)
        {
            EnterBowAimingMode(bow);
            return;
        }

        var missile = hero.Backpack.FirstOrDefault(i => i.DefaultThrowAction);
        if (missile is null)
        {
            AppendLocalHint("背包里没有可用的法杖或投掷武器。");
            return;
        }

        EnterAimingMode(missile, missile.Category == ItemCategory.Bomb ? HeroIntentKind.LightThrow : HeroIntentKind.ThrowItem);
    }

    private void ActivateQuickSlot(int slotIndex)
    {
        if (!CanAcceptMapInput() || _latestSnapshot?.Hero is not { } hero) return;
        EndExamine();
        if (hero.QuickSlots.IsDefaultOrEmpty || slotIndex < 0 || slotIndex >= hero.QuickSlots.Length)
            return;

        var slot = hero.QuickSlots[slotIndex];
        if (IsAimingMode)
        {
            if (_aimingItemId == slot.ItemId)
            {
                if (_aimSlot == slotIndex && _aimEnemy is { } target)
                    OnCanvasCellClicked(target.Cell);
                else CancelAimingMode();
                return;
            }
            CancelAimingMode();
        }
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
                var item = OwnedItem(hero, slot.ItemId);
                if (item is null)
                {
                    AppendLocalHint("已不再持有该快捷槽物品。");
                    return;
                }
                if (item.Category == ItemCategory.Artifact)
                    ActivateArtifactShortcut(hero, item);
                else if (slot.IsWand && !slot.Available)
                    AppendLocalHint("充能不足。");
                else if (slot.IsWand)
                    EnterWandAimingMode(item);
                else if (item.CanShoot)
                    EnterBowAimingMode(item);
                else if (item.Category == ItemCategory.Bomb)
                    EnterAimingMode(item, HeroIntentKind.LightThrow);
                else if (item.DefinitionId == ItemDefinitionId.Stylus)
                    OpenStylus(item);
                else if (slot.RequiresAim)
                    EnterThrowAimingMode(item);
                else if (RunestoneRules.Inventory(item.DefinitionId))
                    OpenStonePicker(item);
                else if (slot.RequiresItemTarget)
                    OpenScrollTargetPicker(item);
                else
                    UseOrChoose(item);
                if (IsAimingMode) MarkAimSource(_quickSlotButtons[slotIndex], slotIndex);
                return;
        }
    }

    private bool HasModalOpen() => _entry.Visible || GetChildren().Any(c => c is (SpdChromeWindow or MenuLayer) && !c.IsQueuedForDeletion());

    private void ApplyLiveSnapshot(
        DungeonViewSnapshot? previous,
        DungeonViewSnapshot snap,
        bool isInitial,
        ImmutableArray<DungeonFeedbackEvent> unconsumedFeedback)
    {
        var isFirstProjection = previous is null;
        var floorChanged = previous is not null && (previous.Depth != snap.Depth || previous.RunId != snap.RunId);
        var tookDamage = _lastHeroHp >= 0 && snap.Hero.Hp < _lastHeroHp;
        _lastHeroHp = snap.Hero.Hp;
        _snapshotApplyCount++;

        // 首次查询快照不补播历史动作；增量更新只将本次未消费的 feedback 传入画布与音效。
        var effectiveFeedback = isInitial || unconsumedFeedback.IsDefaultOrEmpty
            ? ImmutableArray<DungeonFeedbackEvent>.Empty
            : unconsumedFeedback;
        _dungeonCanvas.ApplySnapshot(snap with { Feedback = effectiveFeedback }, snapCamera: isInitial || isFirstProjection || floorChanged);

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
        RefreshContextActions(snap);
        if (previous == null) PresentEntry();

        // 实时刷新顶部 Boss 血条与 Boss 音乐切换
        RefreshBossHudAndMusic(snap);

        // 实时刷新快捷栏（水袋 / 法杖 / 药水 / 卷轴 / 投掷武器 / 耗尽占位符 / 空槽）
        RefreshQuickSlotsUi(hero);

        // 实时刷新桌面状态栏 Buff 与饥饿图标
        RefreshHeroBuffBar(hero);
        RefreshOpenTalents(snap);

        if (IsAimingMode)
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
        else if (!snap.IsGameOver && hero.Cell == snap.EntranceCell && (snap.Depth > 1 || snap.Hero.Backpack.Any(i => i.DefinitionId == ItemDefinitionId.Amulet)))
        {
            _stairActionButton.Visible = true;
            var entText = snap.Depth == 1 ? "离开地牢 (E)" : snap.IsFloorLocked ? "入口已封锁 (击败粘咕)" : $"返回第 {snap.Depth - 1} 层 (E)";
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

        // 播放对应的原版音效（仅消费本次未消费的 feedback）
        if (!effectiveFeedback.IsDefaultOrEmpty)
        {
            RecordConsumedFeedback(effectiveFeedback);
            PlayFeedbackSounds(snap, effectiveFeedback);
        }

        if (floorChanged || snap.IsGameOver) InterruptInput();
        else if (_resting || HasAutoWalkTarget) CheckWalkProgress(previous, snap, tookDamage);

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

    private void ApplyUnconsumedFeedbackOnly(
        DungeonViewSnapshot sourceSnapshot,
        ImmutableArray<DungeonFeedbackEvent> unconsumedFeedback)
    {
        if (unconsumedFeedback.IsDefaultOrEmpty)
            return;

        RecordConsumedFeedback(unconsumedFeedback);
        PlayFeedbackSounds(sourceSnapshot, unconsumedFeedback);

        // 在保持当前最新画布快照不倒退的前提下，为同楼层未消费的旧内容反馈补播飘字与特效。
        if (_latestSnapshot is { } current
            && current.FloorId == sourceSnapshot.FloorId
            && current.Size == sourceSnapshot.Size
            && IsInstanceValid(_dungeonCanvas))
        {
            _dungeonCanvas.ApplySnapshot(current with { Feedback = unconsumedFeedback }, snapCamera: false);
        }
    }

    private void RecordConsumedFeedback(ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        _feedbackBatchCount++;
        _feedbackItemConsumedCount += feedback.Length;
        for (var i = 0; i < feedback.Length; i++)
            _consumedFeedbackHistory.Add(feedback[i]);
    }

    private void PlayFeedbackSounds(DungeonViewSnapshot snap, ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        if (feedback.IsDefaultOrEmpty)
            return;

        var playedMove = false;
        foreach (var fb in feedback)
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
        // 默认六格与键位一一对应，兼容原有第七格绑定及耗尽占位。
        _quickSlotButtons[6].Visible = !slots.IsDefaultOrEmpty && slots.Length > 6 && slots[6].Kind != QuickSlotBindingKind.Empty;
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
            var artifact = slot.Kind == QuickSlotBindingKind.Item && OwnedItem(hero, slot.ItemId) is { Category: ItemCategory.Artifact } item
                ? item : null;
            var shortcut = artifact == null ? null : ArtifactActions(hero, artifact).FirstOrDefault(a => a.Primary);
            icon.Visible = true;
            icon.Texture = SpdUiAtlas.GetItemSprite(slot.SpriteRect);
            badge.Text = artifact != null ? ArtifactBadge(artifact) : slot.Kind == QuickSlotBindingKind.Waterskin
                ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : slot.BadgeText;

            if (slot.Kind == QuickSlotBindingKind.Placeholder)
            {
                icon.Modulate = new Color(0.42f, 0.42f, 0.46f, 0.58f);
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
                btn.TooltipText = $"快捷槽 {i + 1}：{slot.DisplayNameZh}（已耗尽，拾取同类自动回填 · 右键改绑）";
            }
            else
            {
                bool available = artifact == null ? slot.Available : shortcut is { Enabled: true };
                icon.Modulate = available ? Colors.White : new Color(0.45f, 0.45f, 0.45f, 0.72f);
                var badgeColor = slot.IsWand
                    ? new Color(0.60f, 0.90f, 1.0f, 1f)
                    : (available ? Colors.White : SpdUiAtlas.DimGrey);
                badge.AddThemeColorOverride("font_color", badgeColor);
                var actionHint = artifact != null
                    ? shortcut is { Enabled: true } ? shortcut.Caption : "查看神器"
                    : slot.DefinitionId == ItemDefinitionId.SpiritBow ? "射击瞄准" : slot.IsWand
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
        if (_latestSnapshot is { IsGameOver: true } finished)
        {
            OpenGameOverModal(finished);
            return;
        }
        var modal = SpdChromeWindow.Create("游戏菜单", SpdIconType.Prefs, width: 440f, maxHeight: 430f);

        modal.Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        modal.Body.Alignment = BoxContainer.AlignmentMode.Center;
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
        quitBtn.Name = "QuitDungeonButton";
        quitBtn.Pressed += _exit.Request;
        modal.Body.AddChild(quitBtn);

        AddChild(modal);
    }

    private void TriggerSaveProgress(bool suspendToTitleAfterSave, bool silent)
    {
        if (_activeRunId is not { } runId)
            return;

        var reqId = RequestId.NewId();
        if (!_viewSession.TryBeginSaveRequest(reqId, suspendToTitleAfterSave, silent))
            return;

        if (suspendToTitleAfterSave)
            CancelAutoWalk();

        this.SendCommandDetached(new SaveActiveRunCommand(RunRequestContext.Create(runId, reqId), _slotId), _log);
    }

    private void OpenGameOverModal(DungeonViewSnapshot snap)
    {
        bool won = snap.Hero.Quests?.Amulet == AmuletStage.Won;
        var modal = SpdChromeWindow.Create(won ? "冒险胜利" : "冒险终结", SpdIconType.Badges, width: 480f, maxHeight: 400f);

        var bannerCenter = new CenterContainer();
        bannerCenter.AddChild(new TextureRect
        {
            Texture = SpdUiAtlas.GetBannerGameOver(),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(256f, 70f)
        });
        if (won) bannerCenter.Free();
        else modal.Body.AddChild(bannerCenter);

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

        var requestId = RequestId.NewId();
        if (!_viewSession.TryBeginEndRunRequest(requestId))
            return;

        AppendLocalHint("正在安全结束当前单局...");
        this.SendCommandDetached(new DeleteSaveSlotCommand(RequestId.NewId(), _slotId), _log);
        this.SendCommandDetached(new EndRunCommand(RunRequestContext.Create(runId, requestId), endReason), _log);
    }

    private void OnRunSnapshotReady(long sessionToken, RunSnapshotReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            var decision = _viewSession.ProcessRunSnapshotReady(sessionToken, message);
            switch (decision.Kind)
            {
                case RunSnapshotReceptionKind.Ignored:
                    return;

                case RunSnapshotReceptionKind.NoRun:
                    CancelAutoWalk();
                    CancelAimingMode();
                    if (IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint("未检测到活动单局，请从标题页开始新冒险。");
                    return;

                case RunSnapshotReceptionKind.StartEnterDungeon:
                    if (decision.SwitchedRun)
                        ResetLocalRunPresentationState();
                    _seed = decision.Header!.RootSeed;
                    _deepest = decision.Header.VisitedFloors.Select(f => f.Depth).DefaultIfEmpty(1).Max();
                    _enteredFromFreshRun = true;
                    this.SendCommandDetached(
                        new EnterDungeonCommand(RunRequestContext.Create(decision.Header.RunId, decision.FollowUpRequestId!.Value), _hero.Id),
                        _log);
                    return;

                case RunSnapshotReceptionKind.RequestDungeonSnapshot:
                    if (decision.SwitchedRun)
                        ResetLocalRunPresentationState();
                    _seed = decision.Header!.RootSeed;
                    _deepest = decision.Header.VisitedFloors.Select(f => f.Depth).DefaultIfEmpty(1).Max();
                    this.SendCommandDetached(new RequestDungeonSnapshotCommand(decision.FollowUpRequestId!.Value), _log);
                    return;

                case RunSnapshotReceptionKind.NonPlayableLifecycle:
                    if (decision.SwitchedRun)
                        ResetLocalRunPresentationState();
                    _seed = decision.Header!.RootSeed;
                    _deepest = decision.Header.VisitedFloors.Select(f => f.Depth).DefaultIfEmpty(1).Max();
                    if (IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint($"单局状态：{decision.Header.Lifecycle}");
                    return;
            }
        }).CallDeferred();
    }

    private void ResetLocalRunPresentationState()
    {
        InterruptInput();
        ResetContextActions();
        _alchemyReturn = null;
        _bagId = 0;
        CancelAimingMode();
        HideItemHint();
        _localHints.Clear();
        _enteredFromFreshRun = false;
        _gameOverDialogShown = false;
        _lastHeroHp = -1;
    }

    private void OnDungeonSnapshotReady(long sessionToken, DungeonSnapshotReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            var decision = _viewSession.ProcessDungeonSnapshotReady(sessionToken, message);
            switch (decision.Kind)
            {
                case DungeonSnapshotReceptionKind.Ignored:
                case DungeonSnapshotReceptionKind.CompletedStaleContent:
                    return;

                case DungeonSnapshotReceptionKind.MissingSnapshotDiagnostic:
                    if (!_viewSession.HasProjectedContent && IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint("地牢载入失败，请返回标题重试。");
                    return;

                case DungeonSnapshotReceptionKind.ApplyProjection:
                    // 首次查询快照不补播历史动作。
                    ApplyLiveSnapshot(
                        decision.PreviousSnapshot,
                        decision.Snapshot!,
                        isInitial: true,
                        ImmutableArray<DungeonFeedbackEvent>.Empty);
                    return;
            }
        }).CallDeferred();
    }

    private void OnDungeonStateUpdated(long sessionToken, DungeonStateUpdatedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            var decision = _viewSession.ProcessDungeonStateUpdated(sessionToken, message);
            switch (decision.Kind)
            {
                case DungeonStateUpdateReceptionKind.Ignored:
                case DungeonStateUpdateReceptionKind.CompletedOrNoOp:
                    return;

                case DungeonStateUpdateReceptionKind.ApplyProjection:
                    ApplyLiveSnapshot(
                        decision.PreviousSnapshot,
                        decision.Snapshot!,
                        isInitial: false,
                        decision.UnconsumedFeedback);
                    return;

                case DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly:
                    ApplyUnconsumedFeedbackOnly(decision.Snapshot!, decision.UnconsumedFeedback);
                    return;
            }
        }).CallDeferred();
    }

    private void OnRunStateChanged(long sessionToken, RunStateChangedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            _viewSession.ProcessRunStateChanged(sessionToken, message);
        }).CallDeferred();
    }

    private void OnRunSaveCompleted(long sessionToken, RunSaveCompletedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            var decision = _viewSession.ProcessRunSaveCompleted(sessionToken, message);
            switch (decision.Kind)
            {
                case RunSaveReceptionKind.Ignored:
                    return;

                case RunSaveReceptionKind.SuspendAfterSaveSucceeded:
                    this.SendCommandDetached(
                        new SuspendRunCommand(RunRequestContext.Create(decision.RunId!.Value, decision.SuspendRequestId!.Value)),
                        _log);
                    return;

                case RunSaveReceptionKind.SuspendAfterSaveFailed:
                    AppendLocalHint($"保存失败（{message.ErrorCode}）：{message.DiagnosticMessage}");
                    return;

                case RunSaveReceptionKind.ManualSaveCompleted:
                    AppendLocalHint(message.Success
                        ? "_进度已安全保存至本地存档。_"
                        : $"保存失败（{message.ErrorCode}）：{message.DiagnosticMessage}");
                    return;
            }
        }).CallDeferred();
    }

    private void OnRunRequestResult(long sessionToken, RunRequestResultEvent message)
    {
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(sessionToken))
                return;

            var decision = _viewSession.ProcessRunRequestResult(sessionToken, message);
            switch (decision.Kind)
            {
                case RunRequestResultReceptionKind.Ignored:
                    return;

                case RunRequestResultReceptionKind.RunSnapshotFailed:
                    if (!_viewSession.HasProjectedContent && IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint($"获取单局状态失败：{decision.ReasonCode}");
                    return;

                case RunRequestResultReceptionKind.SuspendAccepted:
                    GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
                    return;

                case RunRequestResultReceptionKind.SuspendRejected:
                    AppendLocalHint($"挂起单局未通过：{decision.ReasonCode}");
                    return;

                case RunRequestResultReceptionKind.EndRunAccepted:
                    GetTree().ChangeSceneToFile(_postEndTargetScene);
                    return;

                case RunRequestResultReceptionKind.EndRunRejected:
                    AppendLocalHint($"结束单局未通过：{decision.ReasonCode}");
                    return;

                case RunRequestResultReceptionKind.IntentRejected:
                    CancelAutoWalk();
                    if (!string.IsNullOrWhiteSpace(decision.DiagnosticMessage)
                        && !decision.DiagnosticMessage.StartsWith("Hero intent", StringComparison.Ordinal))
                        AppendLocalHint(decision.DiagnosticMessage);
                    return;

                case RunRequestResultReceptionKind.EnterDungeonFailed:
                    if (!_viewSession.HasProjectedContent && IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint($"进入地牢失败：{decision.ReasonCode}");
                    return;

                case RunRequestResultReceptionKind.DungeonSnapshotFailed:
                    if (!_viewSession.HasProjectedContent && IsInstanceValid(_entry))
                        _entry.Hide();
                    AppendLocalHint($"地牢载入失败：{decision.ReasonCode}");
                    return;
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
