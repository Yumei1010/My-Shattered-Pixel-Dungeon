using System.Collections.Immutable;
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
using MyShatteredPixelDungeon.scripts.presentation;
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
public partial class DungeonPage : Control
{
    private readonly string _slotId = SpdSessionNavigation.SlotId;
    private const int StatusBarFullWidth = 128;
    private const float AutoWalkStepInterval = 0.085f;

    private readonly SpdHeroDefinition _hero = SpdSessionNavigation.SelectedHero;
    private readonly List<AdventureLine> _localHints = [];
    private long _clearedThrough;
    private AdventureMessage? _resumeArrival;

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
    private PanelContainer _aimBannerPanel = null!;
    private Label _aimBannerLabel = null!;
    private string _currentMusicTrack = "sewers_1.ogg";

    private readonly DungeonViewSessionState _viewSession = new();
    private readonly List<IDisposable> _eventUnregisters = [];
    private readonly List<DungeonFeedbackEvent> _consumedFeedbackHistory = [];
    private HeroIntent? _pendingGesture;
    private Func<Task> _initializationTaskProvider = static () => GameEntryPoint.InitializationTask;
    private bool _uiBuilt;
    private int _snapshotApplyCount;
    private int _feedbackBatchCount;
    private int _feedbackItemConsumedCount;

    private DungeonViewSnapshot? _latestSnapshot => _viewSession.CurrentSnapshot;
    private RunId? _activeRunId => _viewSession.ActiveRunId;
    private bool _initialized => _viewSession.IsInitialized;
    private RequestId? _inFlightIntentRequestId => _viewSession.PendingIntentRequestId;
    private bool _gameOverDialogShown;
    private bool _enteredFromFreshRun;

    // 鼠标远点点击连续平滑自动寻路与远程瞄准状态
    private int? _autoWalkTargetCell;
    private float _autoWalkCooldown;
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
    public int LiveBossPump => _latestSnapshot?.ActiveBoss?.PumpedUp ?? 0;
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
    public int LastProjectileCell
    {
        get
        {
            int i = _consumedFeedbackHistory.FindLastIndex(f => f.Kind == DungeonFeedbackKind.ProjectileThrown);
            return i < 0 ? -1 : _consumedFeedbackHistory[i].TargetCell;
        }
    }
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
    public string LastLocalHint => _localHints.Count > 0 ? _localHints[^1].Text : string.Empty;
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
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, directional: true);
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
            SpdUiAudio.PrepareSfx("miss.mp3", "hit.mp3", "hit_strong.mp3", "hit_slash.mp3", "hit_stab.mp3",
                "hit_crush.mp3", "hit_arrow.mp3", "hit_magic.mp3", "step.mp3", "water.mp3");

            // 3. 桌面端 HUD 浮层
            BuildBossHealthBar();
            BuildAimBanner();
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

            this.SendCommandDetached(new RequestRunSnapshotCommand(runSnapshotRequestId));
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
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<RunSnapshotReadyEvent>(msg => OnRunSnapshotReady(sessionToken, msg)));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<RunStateChangedEvent>(msg => OnRunStateChanged(sessionToken, msg)));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<RunRequestResultEvent>(msg => OnRunRequestResult(sessionToken, msg)));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<DungeonSnapshotReadyEvent>(msg => OnDungeonSnapshotReady(sessionToken, msg)));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<DungeonStateUpdatedEvent>(msg => OnDungeonStateUpdated(sessionToken, msg)));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<PlayerProgressReadyEvent>(msg =>
            Callable.From(() =>
            {
                if (!IsSessionCallbackValid(sessionToken) || msg.RunId != _activeRunId ||
                    (msg.RequestId != _inFlightIntentRequestId && msg.RequestId != _viewSession.PendingEnterDungeonRequestId)) return;
                SpdSessionNavigation.Progress = msg.Progress;
                if (msg.Diagnostic != null) GD.PushWarning(msg.Diagnostic);
            }).CallDeferred()));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<SaveSlotSummaryReadyEvent>(
            msg => Callable.From(() => ReceiveDeathDeletion(sessionToken, msg)).CallDeferred()));
        _eventUnregisters.Add(GameEntryPoint.Architecture.Events.Subscribe<RunSaveCompletedEvent>(msg => OnRunSaveCompleted(sessionToken, msg)));
    }

    private void UnregisterSessionEvents()
    {
        for (var i = 0; i < _eventUnregisters.Count; i++)
            _eventUnregisters[i].Dispose();
        _eventUnregisters.Clear();
    }

    private void InvalidateViewSession()
    {
        StopPresentation();
        _viewSession.InvalidateSession();
        UnregisterSessionEvents();
        InterruptInput();
        ResetContextActions();
        _bench = null;
        _upgradeReturn = null;
        _noteReturn = null;
        _flashingPage = -1;
        _journalTab = _chapter = _catalogSection = _lastHeroPage = 0;
        _windowBag = 0;
        _bagId = 0;
        CancelAimingMode();
        HideItemHint();
        _localHints.Clear();
        _enteredFromFreshRun = false;
        ClearEnding();
        ClearRewards();
        _talentBlink = 0;
        _deepest = 0;
        _seed = null;
        _picker = null;
        _snapshotApplyCount = 0;
        _feedbackBatchCount = 0;
        _feedbackItemConsumedCount = 0;
        _consumedFeedbackHistory.Clear();
    }

    public override void _Process(double delta)
    {
        if (_uiBuilt)
        {
            if (_entry.Visible) AnimateEntry((float)delta);
            AnimateTalentHint((float)delta);
            AnimateJournal((float)delta);
            AnimateEnding((float)delta);
            AnimateRewards((float)delta);
        }
        if (_uiBuilt && _dungeonCanvas.FollowingEnemy && HasModalOpen(ignoreItemDetails: true))
            _dungeonCanvas.RecenterOnHero();
        if (_uiBuilt)
        {
            _dungeonCanvas.ContinueStride = ContinuingJourney;
            TickPresentation((float)delta);
            TickTurnDial((float)delta);
            TickAttackTag((float)delta);
        }
        if (IsPresenting) { TickDirections(delta); return; }
        UpdateItemHint(delta);
        UpdateToolbarInput(delta);
        if (_picker != null) return;
        if (_randomChoice != null && !HasPendingIntentRequest && _latestSnapshot is { } updated &&
            !HasModalOpen() && TryShowRandomChoice(updated)) return;
        if (_upgradeReturn != null && !HasPendingIntentRequest && _latestSnapshot is { } current &&
            !HasModalOpen() && TryResumeUpgrade(current)) return;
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
            OpenResurrection(pending);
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
            _latestSnapshot is { IsGameOver: false } brewing && (_bench?.Pending != null || !HasModalOpen()) && TryResumeAlchemy(brewing))
            return;
        TickDirections(delta);
        ContinueWalk(delta);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent || keyEvent.Echo || !_initialized || _latestSnapshot == null)
            return;
        HandleDungeonKey(keyEvent);
    }

    private void HandleDungeonKey(InputEventKey keyEvent)
    {
        if (_latestSnapshot == null) return;
        if (HasModalOpen())
        {
            CancelPress();
            return;
        }
        var key = DesktopBindings.Resolve(keyEvent.Keycode);
        if (key == Key.None) return;
        if (!keyEvent.Pressed)
        {
            ReleaseToolbarKey(key);
            return;
        }
        if (_latestSnapshot.IsGameOver)
        {
            if (key == Key.Escape)
            {
                GetViewport().SetInputAsHandled();
                OpenPauseMenu();
            }
            return;
        }
        bool interrupted = _resting || HasAutoWalkTarget || _directions.Count > 0;
        StopDirections();
        CancelAutoWalk();
        CancelPress();
        _dungeonCanvas.CancelGesture();
        if (key == Key.Escape && (interrupted || IsExamining))
        {
            EndExamine();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key == Key.Escape && _inFlightIntentRequestId.HasValue)
        {
            OpenPauseMenu();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!CanAcceptMapInput()) return;
        if (Direction(key) != Vector2I.Zero)
        {
            PressDirection(key);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_latestSnapshot.Hero.Tutorial && key is not (Key.J or Key.Escape or Key.C or Key.Enter or Key.KpEnter))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key is >= Key.F1 and <= Key.F5)
        {
            GetViewport().SetInputAsHandled();
            SwitchBag(key);
            return;
        }
        if (key is >= Key.Key1 and <= Key.Key6)
        {
            GetViewport().SetInputAsHandled();
            ActivateQuickSlot((int)key - (int)Key.Key1);
            return;
        }
        if (BeginToolbarKey(key)) return;

        switch (key)
        {
            case Key.Escape:
                GetViewport().SetInputAsHandled();
                if (_aimingItemId.HasValue)
                    CancelAimingMode();
                else
                    OpenPauseMenu();
                break;

            case Key.X:
                GetViewport().SetInputAsHandled();
                TryQuickAction();
                break;
            case Key.R:
                GetViewport().SetInputAsHandled();
                ResumeTravel();
                break;
            case Key.F13:
                GetViewport().SetInputAsHandled();
                WaitOnce();
                break;
            case Key.F14:
                GetViewport().SetInputAsHandled();
                OpenPauseMenu();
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

            case Key.C or Key.Enter or Key.KpEnter:
                GetViewport().SetInputAsHandled();
                TryContextAction(false);
                break;
            case Key.T:
                GetViewport().SetInputAsHandled();
                TogglePrimaryRangedAim();
                break;

            case Key.Tab or Key.F15:
                GetViewport().SetInputAsHandled();
                CycleVisibleEnemy();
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
        if (IsPresenting || _latestSnapshot is not { } snap || snap.IsGameOver)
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

    private void BuildAimBanner()
    {
        _aimBannerPanel = new PanelContainer
        {
            Name = "AimBannerPanel",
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
        _aimBannerLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _aimBannerLabel.MouseFilter = MouseFilterEnum.Ignore;
        _aimBannerPanel.AddChild(_aimBannerLabel);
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
            if (artifact == ArtifactAction.Chains && !snap.Visited[targetCell])
            {
                CancelAimingMode();
                return;
            }
            if (targetCell == snap.Hero.Cell && artifact is not (ArtifactAction.Root or ArtifactAction.Direct or ArtifactAction.Insert or ArtifactAction.Steal))
            {
                CancelAimingMode();
                if (action == HeroIntentKind.RapierLunge) AppendLocalHint(WeaponRefusal.NoTarget);
                if (artifact == ArtifactAction.Chains) AppendLocalHint("items.artifacts.etherealchains.does_nothing");
                if (artifact == ArtifactAction.GuidingLight) AppendLocalHint(MenuWidgets.T("items.wands.wand.self_target"));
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
                HeroIntentKind.RapierLunge => HeroIntent.RapierLunge(aimingItemId, targetCell),
                HeroIntentKind.Shoot => HeroIntent.Shoot(aimingItemId, targetCell),
                HeroIntentKind.ZapWand => HeroIntent.Zap(aimingItemId, targetCell),
                HeroIntentKind.LightThrow => HeroIntent.LightThrow(aimingItemId, targetCell),
                HeroIntentKind.ThrowItem => HeroIntent.Throw(aimingItemId, targetCell),
                _ => throw new InvalidOperationException("Invalid aiming action.")
            });
            return;
        }

        if (!snap.Visible[targetCell] && !snap.Visited[targetCell])
        {
            // 未揭示的格子只能选为移动终点，不能预选地面物品、交互对象或楼梯。
            if (!TouchesKnownMap(snap, targetCell)) return;
            ClearResume();
            _autoWalkTargetCell = targetCell;
            DispatchHeroIntent(HeroIntent.WalkTo(targetCell), keepAutoWalk: true);
            return;
        }

        if (targetCell == snap.Hero.Cell)
        {
            if (!TryContextAction(false) && !TryTrample(snap) && Underfoot.StairAction(snap, targetCell) is { } stairs)
                DispatchHeroIntent(stairs);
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

    private void DispatchHeroIntent(HeroIntent intent, bool keepAutoWalk = false)
    {
        if (IsPresenting || _activeRunId is not { } runId || HasPendingSuspendAfterSaveRequest || HasPendingSuspendRunRequest)
            return;

        var requestId = RequestId.NewId();
        if (!_viewSession.TryBeginIntentRequest(requestId))
            return;

        // 连续休息也使用 RestStep，只有单次等待显示省略号。
        _pendingGesture = _resting && intent.Kind == HeroIntentKind.RestStep ? null : intent;
        // 只有当前请求的拒绝回执可以打开坠落确认，不能把此前的移动意图重放到新会话。
        _jumpCandidate = null;
        if (intent.Kind is HeroIntentKind.StepOrAttack or HeroIntentKind.MoveToCell or HeroIntentKind.WalkToCell &&
            _latestSnapshot is { } snap)
        {
            int cell = intent.Kind == HeroIntentKind.StepOrAttack
                ? snap.Hero.Cell + intent.DeltaX + intent.DeltaY * snap.Size.Width : intent.TargetCell;
            _jumpCandidate = (requestId, snap, cell);
        }
        if (!keepAutoWalk)
            CancelAutoWalk();
        // 第二指可能已提交行动，第一指的背包按压随旧手势一起作废。
        ClearPressedState(_backpackButton);
        CancelPress();
        if (IsAimingMode) CancelAimingMode();
        EndExamine();
        _dungeonCanvas.CancelGesture();

        this.SendCommandDetached(new SubmitHeroIntentCommand(RunRequestContext.Create(runId, requestId), intent));
    }

    private void CancelAutoWalk()
    {
        _resumingTravel = false;
        _resting = false;
        _walkStairs = false;
        _walkHeap = null;
        _walkPickupId = null;
        _walkEnemy = null;
        _autoWalkTargetCell = null;
        _autoWalkCooldown = 0f;
    }

    private void EnterThrowAimingMode(ItemSnapshot item) => CheckPotionThrow(item, () => EnterAimingMode(item, HeroIntentKind.ThrowItem));
    private void EnterWandAimingMode(ItemSnapshot item) => EnterAimingMode(item, HeroIntentKind.ZapWand);
    private void EnterBowAimingMode(ItemSnapshot item) => EnterAimingMode(item, HeroIntentKind.Shoot);

    private void BeginLunge(HeroSnapshot hero, ItemSnapshot item)
    {
        if (hero.EquippedWeapon?.ItemId != item.ItemId) AppendLocalHint(WeaponRefusal.NeedEquip);
        else if (hero.WeaponStrReq > hero.EffectiveStrength) AppendLocalHint(WeaponRefusal.LowStrength);
        else if (hero.WeaponCharges < 1) AppendLocalHint(WeaponRefusal.NoCharge);
        else EnterAimingMode(item, HeroIntentKind.RapierLunge);
    }

    private void EnterAimingMode(ItemSnapshot? item, HeroIntentKind action)
    {
        CancelAutoWalk();
        EndExamine();
        CancelAimingMode();
        _aimingItemId = item?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
        _aimingAction = action;
        if (item == null)
        {
            _aimingCollisionFlags = BallisticaFlags.Projectile;
            _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, directional: true);
            RefreshAimPrompt();
            _throwPrompt.Show();
            LayoutMapOverlay();
            return;
        }
        bool wand = action == HeroIntentKind.ZapWand;
        _aimingCollisionFlags = wand ? item.AimCollisionFlags : BallisticaFlags.Projectile;
        if (action == HeroIntentKind.UseItem)
        {
            _aimBannerLabel.Text = $"{item.DisplayNameZh} · 点击目标格施放（右键 / Esc 取消）";
            _aimBannerPanel.Visible = true;
        }
        _dungeonCanvas.SetAimingMode(true, _aimingCollisionFlags, isWand: wand,
            projectingRange: AimRange(item),
            wandAim: wand ? item.Aim : default, directional: true);
        if (action is HeroIntentKind.ThrowItem or HeroIntentKind.Shoot or HeroIntentKind.ZapWand or HeroIntentKind.LightThrow
            or HeroIntentKind.RapierLunge)
            ShowAimTarget(item);
    }

    private Control _throwPrompt = null!;
    private TextureRect? _sourceMarker;
    private MobSnapshot? _aimEnemy;
    private int? _aimSlot;

    private void BindThrowPrompt()
    {
        _throwPrompt = _hud.GetNode<Control>("ThrowPrompt");
        // Toast 只有关闭图标消费点击。文字下的地图仍是合法的投掷方向。
        _throwPrompt.TopLevel = true;
        _throwPrompt.SetAnchorsPreset(LayoutPreset.TopLeft);
        _throwPrompt.MouseFilter = MouseFilterEnum.Ignore;
        var cancel = _throwPrompt.GetNode<Button>("CancelThrow");
        MenuWidgets.Skin(cancel, "");
        cancel.Pressed += CancelAimingMode;
    }

    private void RefreshAimPrompt()
    {
        var key = _aimingAction switch
        {
            HeroIntentKind.ZapWand => "items.wands.wand.prompt",
            HeroIntentKind.UseArtifact when _artifactAim == ArtifactAction.GuidingLight => "actors.hero.spells.clericspell.prompt",
            HeroIntentKind.RapierLunge => "items.weapon.melee.meleeweapon.prompt",
            HeroIntentKind.Shoot => "items.weapon.spiritbow.prompt",
            HeroIntentKind.ThrowItem or HeroIntentKind.LightThrow => "items.item.prompt",
            _ => null
        };
        if (key != null) _throwPrompt.GetNode<Label>("Prompt").Text = MenuWidgets.T(key);
    }

    private void ShowAimTarget(ItemSnapshot item)
    {
        RefreshAimPrompt();
        _throwPrompt.Show();
        LayoutMapOverlay();
        // Potion.defaultAction 可以是扔出，但不会开启来源格二次确认。
        if (_aimingAction == HeroIntentKind.ThrowItem && item.Category != ItemCategory.MissileWeapon) return;
        if (_latestSnapshot is not { } snap) return;
        // 快照变化可以刷新血条，但不能让已打开的瞄准器改投新目标。
        _aimEnemy = snap.VisibleMobs.FirstOrDefault(m => m.ActorId == _dungeonCanvas.HealthTarget &&
            IsContextEnemy(m) && snap.Visible[m.Cell]);
        if (_aimEnemy == null) return;
        int target = _aimEnemy.Cell;
        // 锁链、袖章和近战武技直接选敌人所在格，不可修正为延长线上的投掷点。
        if (_aimingAction == HeroIntentKind.RapierLunge || _artifactAim is ArtifactAction.Chains or ArtifactAction.Steal)
        {
            _dungeonCanvas.MarkAimTarget(target, target);
            return;
        }
        var aim = new ProjectileAim(snap, _aimingCollisionFlags, AimRange(item), _aimingAction == HeroIntentKind.ZapWand);
        _dungeonCanvas.MarkAimTarget(target, aim.Find(target) ?? target);
    }

    private int AimRange(ItemSnapshot item) =>
        _aimingAction == HeroIntentKind.Shoot ||
        _aimingAction == HeroIntentKind.ThrowItem && item.Category == ItemCategory.MissileWeapon
            ? item.ProjectingRange : 0;

    private static MobSnapshot? FindProjectileTarget(DungeonViewSnapshot snap)
    {
        var aim = new ProjectileAim(snap);
        return snap.VisibleMobs.Where(m => IsContextEnemy(m) && snap.Visible[m.Cell])
            .OrderBy(m => snap.Size.ChebyshevDistance(snap.Hero.Cell, m.Cell))
            .FirstOrDefault(m => aim.Find(m.Cell).HasValue);
    }

    private void ConfirmAim()
    {
        if (_aimEnemy != null && _latestSnapshot is { } snap && snap.Visible[_aimEnemy.Cell] &&
            snap.VisibleMobs.Any(m => ReferenceEquals(m, _aimEnemy) && IsContextEnemy(m)))
            OnCanvasCellClicked(_dungeonCanvas.AimRequestCell);
        else CancelAimingMode();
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
        if (IsInstanceValid(_throwPrompt) && _throwPrompt.Visible)
        {
            _throwPrompt.Hide();
            _throwPrompt.GetNode<Label>("Prompt").Text = MenuWidgets.T("items.item.prompt");
            LayoutMapOverlay();
        }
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
        if (hero.QuickSlots.IsDefaultOrEmpty || slotIndex < 0 || slotIndex >= hero.QuickSlots.Length)
            return;

        var slot = hero.QuickSlots[slotIndex];
        // 只有原快捷槽能确认黄框。其余选格中的首次操作只取消，不能同时消耗新物品。
        if (_aimSlot == slotIndex && _aimEnemy == null && _artifactAim is ArtifactAction.Chains or ArtifactAction.Steal)
            return;
        if (_aimSlot == slotIndex && _aimEnemy != null && _aimingItemId is int selected &&
            (selected == slot.ItemId || slot.ItemId > 0 && OwnedItem(hero, selected)?.ContainerId == slot.ItemId))
        {
            ConfirmAim();
            return;
        }
        if (CancelSelection()) return;
        switch (slot.Kind)
        {
            case QuickSlotBindingKind.Empty:
            case QuickSlotBindingKind.Placeholder:
                // 占位槽可重新选物，取消时保留原绑定以便拾取回填。
                PickQuickSlotItem(slotIndex);
                return;
            case QuickSlotBindingKind.Waterskin:
                if (hero.WaterskinLost) break;
                DispatchHeroIntent(HeroIntent.Use(QuickItemKind.Waterskin));
                return;
            case QuickSlotBindingKind.Item:
                var item = OwnedItem(hero, slot.ItemId);
                if (item is null)
                {
                    AppendLocalHint("已不再持有该快捷槽物品。");
                    return;
                }
                if (item.Category == ItemCategory.Bag)
                    OpenQuickBag(item);
                else if (item.Category == ItemCategory.Artifact)
                    ActivateArtifactShortcut(hero, item);
                else if (slot.IsWand)
                    EnterWandAimingMode(item);
                else if (item.CanShoot)
                    EnterBowAimingMode(item);
                else if (item.Category == ItemCategory.Bomb)
                    EnterAimingMode(item, HeroIntentKind.LightThrow);
                else if (item.DefinitionId == ItemDefinitionId.Stylus)
                    OpenStylus(item);
                else if (item.DefinitionId == ItemDefinitionId.LiquidMetal)
                    OpenConversion(item);
                else if (hero.HeroClassId == "duelist" && item.DefinitionId == ItemDefinitionId.Rapier)
                    BeginLunge(hero, item);
                else if (item.Category == ItemCategory.Weapon || PotionHasChoice(item))
                    ShowItemActions(_latestSnapshot!, item);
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

    private bool HasModalOpen(bool ignoreItemDetails = false) => _entry.Visible || GetChildren().Any(c =>
        c is (SpdChromeWindow or MenuLayer) and Control { Visible: true } && !c.IsQueuedForDeletion() &&
        !(ignoreItemDetails && c is MenuLayer { KeepEnemyInView: true }));

    private void ApplyLiveSnapshot(
        DungeonViewSnapshot? previous,
        DungeonViewSnapshot snap,
        bool isInitial,
        ImmutableArray<DungeonFeedbackEvent> unconsumedFeedback,
        HeroIntent? intent = null)
    {
        var isFirstProjection = previous is null;
        if (isFirstProjection || previous!.RunId != snap.RunId)
        {
            _clearedThrough = 0;
            _resumeArrival = _enteredFromFreshRun || snap.Hero.Tutorial || snap.IsGameOver ? null
                : new(AdventureAction.Return, Amount: snap.Depth, Extra: (int)snap.Feeling);
        }
        var floorChanged = previous is not null && (previous.FloorId != snap.FloorId || previous.RunId != snap.RunId);
        _snapshotApplyCount++;
        if (_picker != null) FinishPicker(false);

        var feedback = isInitial ? ImmutableArray<DungeonFeedbackEvent>.Empty : unconsumedFeedback;
        if (!feedback.IsDefaultOrEmpty) RecordConsumedFeedback(feedback);
        if (IsAimingMode) CancelAimingMode();
        if (floorChanged || snap.IsGameOver) InterruptInput();
        if (floorChanged) ClearRewards();
        else if (_resting || HasAutoWalkTarget || _directions.Count > 0)
            CheckWalkProgress(previous, snap, TravelInterruption.FromDamage(feedback, _resumingTravel,
                previous != null && snap.Hero.Hp < previous.Hero.Hp));

        // 保存和死亡清档只服从已接收的业务状态，跳过演出不影响它们。
        if (snap.IsGameOver && !_gameOverDialogShown && _initialized) DeleteFinishedSlot();
        // 已付款选择不能用返回菜单存档。只在进入、固定候选或结清时保存，恢复时不重复提交。
        if (!isInitial && !floorChanged && !snap.IsGameOver && previous != null &&
            (previous.Hero.PendingScroll != snap.Hero.PendingScroll ||
             previous.Hero.Alchemy.Choice != snap.Hero.Alchemy.Choice ||
             previous.Hero.ReadPages != snap.Hero.ReadPages || previous.Hero.Quests?.Pages != snap.Hero.Quests?.Pages))
            TriggerSaveProgress(suspendToTitleAfterSave: false, silent: true);
        if (IsPresenting || floorChanged || isInitial) StopPresentation();
        if (isInitial || isFirstProjection || floorChanged)
        {
            // 落点是深渊时仍在原楼层播放锁链，存档和清档不等动画完成。
            bool pulling = floorChanged && feedback is [{ Kind: DungeonFeedbackKind.ChainCast, PullLanding: not null }, ..];
            if (!pulling) ProjectArrival(previous, snap, feedback, floorChanged && !isInitial, intent);
            if (!snap.IsGameOver && ((isInitial && _enteredFromFreshRun) || (!isInitial && floorChanged)))
            {
                _enteredFromFreshRun = false;
                TriggerSaveProgress(suspendToTitleAfterSave: false, silent: true);
            }
            if (pulling) BeginPresentation(previous!, snap, feedback);
            else ShowResultIfNeeded(snap);
            return;
        }

        if (intent is { Kind: HeroIntentKind.UseArtifact, Action: ArtifactAction.Stasis or ArtifactAction.Freeze } &&
            OwnedItem(previous!.Hero, intent.ItemId) is { DefinitionId: ItemDefinitionId.TimekeepersHourglass, Artifact.Active: false })
        {
            ShowScreenFlash(new Color(1, 1, 1, 128 / 255f));
            SpdUiAudio.PlaySfx(this, "teleport.mp3");
        }
        _dungeonCanvas.StartInteraction(previous!, snap, feedback, intent);
        BeginPresentation(previous!, snap, feedback);
    }

    private void ProjectArrival(DungeonViewSnapshot? previous, DungeonViewSnapshot snap,
        ImmutableArray<DungeonFeedbackEvent> feedback, bool travel, HeroIntent? intent)
    {
        bool newDepth = snap.Depth > _deepest;
        ShowProjection(previous, snap, feedback, true);
        if (travel && previous != null && !snap.IsGameOver && !snap.Hero.PendingResurrection)
            PresentTravel(previous, snap, intent, feedback, newDepth);
        for (var i = 0; i < feedback.Length; i++)
            PlayCue(snap, feedback[i], i, null);
    }

    private void ShowProjection(DungeonViewSnapshot? previous, DungeonViewSnapshot snap,
        ImmutableArray<DungeonFeedbackEvent> effectiveFeedback, bool snapCamera)
    {
        _dungeonCanvas.ApplySnapshot(snap, snapCamera);

        // 实时刷新底部 StatusPane
        var hero = snap.Hero;
        if (!IsPresenting || previous == null || !effectiveFeedback.Any(c => c.Kind == DungeonFeedbackKind.ExperienceGained))
            RefreshExperience(hero);

        var heroDef = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == hero.HeroClassId) ?? _hero;
        _avatarRect.Texture = SpdHeroCatalog.GetHudAvatar(heroDef, hero.ArmorTier);
        _avatarRect.SelfModulate = Colors.White;
        UpdateTalentHint(previous, snap, previous == null || previous.FloorId != snap.FloorId);

        // 同一快照刷新楼层与背包
        _depthLabel.Text = snap.Depth.ToString();
        _goldLabel.Text = hero.Gold.ToString();
        _deepest = Math.Max(_deepest, snap.Depth);
        RefreshInventory(hero);
        RefreshAimTarget(previous, snap, effectiveFeedback);
        if (!IsPresenting) RefreshContextActions(snap);
        if (previous == null) PresentEntry(snap.Depth);

        // 实时刷新顶部 Boss 血条与 Boss 音乐切换
        RefreshBossHudAndMusic(snap);

        // 实时刷新快捷栏（水袋 / 法杖 / 药水 / 卷轴 / 投掷武器 / 耗尽占位符 / 空槽）
        RefreshQuickSlotsUi(hero);

        // 实时刷新桌面状态栏 Buff 与饥饿图标
        PopulateEffects(_buffBar, snap, true);
        RefreshOpenTalents(snap);

        if (IsAimingMode)
            CancelAimingMode();

        RefreshJournal(previous, snap);
        // 刷新战斗与探索日志（清掉过期本地提示）
        if (snap.RecentLogs.Length > 0)
            _localHints.Clear();
        if (!IsPresenting) RefreshLogDisplay();
    }

    private void ShowResultIfNeeded(DungeonViewSnapshot snap)
    {
        if (!snap.IsGameOver || _gameOverDialogShown) return;
        _gameOverDialogShown = true;
        ShowEnding(snap);
    }

    private void RecordConsumedFeedback(ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        _feedbackBatchCount++;
        _feedbackItemConsumedCount += feedback.Length;
        for (var i = 0; i < feedback.Length; i++)
            _consumedFeedbackHistory.Add(feedback[i]);
    }

    private void RefreshBossHudAndMusic(DungeonViewSnapshot snap)
    {
        RefreshBossBar(snap);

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

    private void ClearHudMessages()
    {
        _clearedThrough = _latestSnapshot?.LogSequence ?? 0;
        _resumeArrival = null;
        _localHints.Clear();
        RefreshHudText();
    }

    // 左下角只显示进场以来的消息。人物页仍可查阅随槽保存的完整历史。
    private IEnumerable<AdventureLine> HudMessages()
    {
        if (_latestSnapshot is not { } snap) yield break;
        long added = snap.LogSequence - _clearedThrough;
        if (_resumeArrival != null && added <= snap.RecentLogs.Length)
            foreach (var line in AdventureText.Arrival(_resumeArrival)) yield return line;
        int start = snap.RecentLogs.Length - (int)Math.Clamp(added, 0, snap.RecentLogs.Length);
        foreach (var line in AdventureText.Read(snap, start, hud: true)) yield return line;
    }

    private void RefreshLogDisplay()
    {
        if (_latestSnapshot is not { } snap || !TutorialLog(snap))
        {
            var messages = HudMessages().Concat(_localHints);
            using var paragraph = new TextParagraph();
            paragraph.Width = _gameLogLabel.Size.X;
            paragraph.BreakFlags = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound |
                TextServer.LineBreakFlag.Adaptive;
            var font = _gameLogLabel.GetThemeFont("normal_font");
            int size = _gameLogLabel.GetThemeFontSize("normal_font_size");
            int Measure(string line)
            {
                paragraph.Clear();
                paragraph.AddString(line.Replace("_", ""), font, size);
                return Math.Max(1, paragraph.GetLineCount());
            }

            var groups = AdventureLog.Compose(messages, Measure);
            _gameLogLabel.Text = string.Join("\n", groups.Select(FormatLogGroup));
        }
        LayoutPromptLog();
    }

    private static string FormatLogGroup(AdventureLine line)
    {
        string text = SpdUiAtlas.FormatSpdMarkupToBbcode(line.Text);
        string? color = line.Tone switch
        {
            MessageTone.Positive => "00ff00",
            MessageTone.Negative => "ff0000",
            MessageTone.Warning => "ff8800",
            MessageTone.Highlight => "ffff00",
            _ => null
        };
        return color == null ? text : $"[color=#{color}]{text}[/color]";
    }

    private void AppendLocalHint(string spdMarkupLine, MessageTone tone = MessageTone.Normal)
    {
        if (string.IsNullOrWhiteSpace(spdMarkupLine))
            return;

        var key = spdMarkupLine switch
        {
            ConsumableRefusal.EmptyWaterskin => "items.waterskin.empty",
            DoorRefusal.NoKey => "actors.hero.hero.locked_door",
            WeaponRefusal.NoTarget => "items.weapon.melee.meleeweapon.ability_no_target",
            WeaponRefusal.Range => "items.weapon.melee.meleeweapon.ability_target_range",
            WeaponRefusal.NeedEquip => "items.weapon.melee.meleeweapon.ability_need_equip",
            WeaponRefusal.LowStrength => "items.weapon.melee.meleeweapon.ability_low_str",
            WeaponRefusal.NoCharge => "items.weapon.melee.meleeweapon.ability_no_charge",
            WandRefusal.Self => "items.wands.wand.self_target",
            WandRefusal.Empty => "items.wands.wand.fizzles",
            WandRefusal.NoMagic => "items.wands.wand.no_magic",
            WandRefusal.WardLimit => "items.wands.wandofwarding.no_more_wards",
            _ => null
        };
        if (spdMarkupLine.StartsWith("items.artifacts.", StringComparison.Ordinal))
        {
            tone = spdMarkupLine switch
            {
                "items.artifacts.etherealchains.cant_pull" or "items.artifacts.etherealchains.cant_reach" or
                "items.artifacts.etherealchains.rooted" or "items.artifacts.etherealchains.no_charge" or
                "items.artifacts.masterthievesarmband.no_target" or "items.artifacts.masterthievesarmband.steal_shopkeeper" or
                "items.artifacts.sandalsofnature.out_of_range" or "items.artifacts.skeletonkey.wont_open" or
                "items.artifacts.skeletonkey.lock_no_space" or "items.artifacts.skeletonkey.invalid_target" => MessageTone.Warning,
                _ => tone
            };
            spdMarkupLine = MenuWidgets.T(spdMarkupLine);
        }
        _localHints.Add(key == null ? new(spdMarkupLine, tone, NewLine: true)
            : new(MenuWidgets.T(key), MessageTone.Warning, NewLine: true));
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
            string action = $"quickslot_{i + 1}";

            if (slots.IsDefaultOrEmpty || i >= slots.Length || slots[i].Kind == QuickSlotBindingKind.Empty)
            {
                icon.Material = null;
                icon.Texture = null;
                ItemIconEmitter.Bind(icon, null);
                icon.Visible = false;
                SetSlotBadges(btn, badge, null, "");
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
                string caption = DesktopBindings.Actions.First(b => b.Id == action).Caption;
                SetHudHint(btn, MenuWidgets.TitleCase(caption) + DesktopBindings.Hint(action));
                continue;
            }

            var slot = slots[i];
            var bound = slot.Kind == QuickSlotBindingKind.Item ? OwnedItem(hero, slot.ItemId) : null;
            var name = bound == null ? ItemName(slot.DefinitionId, slot.DisplayNameZh) : ItemTitle(bound, includeLevel: false);
            SetHudHint(btn, MenuWidgets.TitleCase(name) + DesktopBindings.Hint(action));
            icon.Visible = true;
            icon.Material = _equipmentGlow.For(bound, hero);
            icon.Texture = SpdUiAtlas.GetItemSprite(slot.SpriteRect);
            ItemIconEmitter.Bind(icon, bound);
            SetSlotBadges(btn, badge, bound, bound != null ? SlotBadgeText(bound) : slot.Kind == QuickSlotBindingKind.Waterskin
                ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : slot.BadgeText);

            if (slot.Kind == QuickSlotBindingKind.Placeholder)
            {
                icon.Modulate = new Color(0.42f, 0.42f, 0.46f, 0.58f);
                badge.AddThemeColorOverride("font_color", SpdUiAtlas.DimGrey);
            }
            else
            {
                // QuickSlotButton.enableSlot 看持有状态，空水袋或充能耗尽的装备仍然亮起。
                bool owned = slot.Kind == QuickSlotBindingKind.Waterskin ? !hero.WaterskinLost : bound is { Quantity: > 0 };
                icon.Modulate = owned ? Colors.White : new Color(0.45f, 0.45f, 0.45f, 0.72f);
                badge.AddThemeColorOverride("font_color", owned ? Colors.White : SpdUiAtlas.DimGrey);
            }
        }
    }

    private void OpenPauseMenu()
    {
        StopDirections();
        CancelAutoWalk();
        CancelPress();
        // 鼠标与键盘都等待本次请求返回，避免保存旧快照或盖住死亡结算。
        if (_inFlightIntentRequestId is { } request)
        {
            _pauseOnIntent = request;
            return;
        }
        SpdUiAudio.PlayClick(this);
        bool dead = _latestSnapshot is { IsGameOver: true };
        if (HasModalOpen()) return;
        CancelSelection();
        int height = dead ? 98 : 54;
        var menu = MenuLayer.Open(this, "GameMenu");
        var panel = MenuWidgets.Box(menu.Surface, "window", 0, 0, 132, height);
        void Center() => panel.Position = ((menu.Surface.Size - panel.Size) / 2).Round();
        menu.Resized += Center;
        Center();
        menu.Mount(panel);

        void AddAction(int y, string name, string key, string icon, Action action, Color? color = null, bool enabled = true)
        {
            var caption = MenuWidgets.T("windows.wndgame." + key);
            var button = MenuWidgets.Btn(panel, name, "", 6, y, 120, 20, () =>
            {
                if (menu.IsQueuedForDeletion()) return;
                menu.Close();
                action();
            }, "red_button");
            var font = SpdTypography.DialogFont(9);
            float width = Math.Min(100, Mathf.Ceil(font.GetStringSize(caption, fontSize: 9).X) + 2);
            float left = (120 - 18 - width) / 2;
            var image = MenuWidgets.Art(button, icon, left, 2, 16);
            var label = MenuWidgets.Text(button, caption, left + 18, 0, width, 20, color: color, font: font);
            if (!enabled)
            {
                // 原版 StyledButton.enable 只淡化图标和文字，红色底板保持不变。
                button.Disabled = true;
                image.Modulate = label.Modulate = new Color(1, 1, 1, .3f);
            }
        }
        AddAction(6, "DungeonSettingsButton", "settings", "prefs",
            () => SettingsMenu.Open(this, _musicPlayer, RefreshHudText, ClearHudMessages));
        if (dead)
        {
            AddAction(28, "RestartMenuButton", "start", "enter",
                () => LeaveFinishedRun(SpdSessionNavigation.Destination.Restart), SpdUiAtlas.TitleGold);
            AddAction(50, "GameRankingsButton", "rankings", "rankings",
                () => LeaveFinishedRun(SpdSessionNavigation.Destination.Rankings));
            AddAction(72, "GameOverTitleButton", "menu", "display_land",
                () => LeaveFinishedRun(SpdSessionNavigation.Destination.Title));
        }
        else
        {
            AddAction(28, "SaveAndReturnButton", "menu", "display_land",
                () => TriggerSaveProgress(suspendToTitleAfterSave: true, silent: false),
                enabled: _latestSnapshot?.Hero.Tutorial != true);
        }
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

        this.SendCommandDetached(new SaveActiveRunCommand(RunRequestContext.Create(runId, reqId), _slotId));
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
                    ConfigureEntry(1, "descend");
                    this.SendCommandDetached(
                        new EnterDungeonCommand(RunRequestContext.Create(decision.Header.RunId, decision.FollowUpRequestId!.Value),
                            _hero.Id, customSeed: SpdSessionNavigation.CustomSeedInput is { Length: > 0 } seed ? seed : null,
                            tutorial: SpdSessionNavigation.Tutorial));
                    return;

                case RunSnapshotReceptionKind.RequestDungeonSnapshot:
                    if (decision.SwitchedRun)
                        ResetLocalRunPresentationState();
                    _seed = decision.Header!.RootSeed;
                    _deepest = decision.Header.VisitedFloors.Select(f => f.Depth).DefaultIfEmpty(1).Max();
                    if (!_viewSession.HasProjectedContent)
                        ConfigureEntry(decision.Header.CurrentFloorId?.Depth ?? 1, "continue");
                    this.SendCommandDetached(new RequestDungeonSnapshotCommand(decision.FollowUpRequestId!.Value));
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
        StopPresentation();
        _pendingGesture = null;
        InterruptInput();
        ResetContextActions();
        _bench = null;
        _upgradeReturn = null;
        _noteReturn = null;
        _flashingPage = -1;
        _journalTab = _chapter = _catalogSection = _lastHeroPage = 0;
        _windowBag = 0;
        _bagId = 0;
        CancelAimingMode();
        HideItemHint();
        _localHints.Clear();
        _enteredFromFreshRun = false;
        ClearEnding();
        ClearRewards();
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
            var pause = decision.ClearedInFlightIntent && _pauseOnIntent == message.RequestId;
            var intent = decision.ClearedInFlightIntent ? _pendingGesture : null;
            if (decision.ClearedInFlightIntent)
            {
                _pendingGesture = null;
                _pauseOnIntent = null;
                _jumpCandidate = null;
            }
            switch (decision.Kind)
            {
                case DungeonStateUpdateReceptionKind.Ignored:
                case DungeonStateUpdateReceptionKind.CompletedOrNoOp:
                    break;

                case DungeonStateUpdateReceptionKind.ApplyProjection:
                    _cueRequest = message.RequestId;
                    _cueRevision = message.StateRevision;
                    ApplyLiveSnapshot(
                        decision.PreviousSnapshot,
                        decision.Snapshot!,
                        isInitial: false,
                        decision.UnconsumedFeedback, intent);
                    ResumeNote(decision.Snapshot!);
                    if (!pause && intent is { Kind: HeroIntentKind.UseArtifact, Action: ArtifactAction.Outfit } &&
                        decision.Snapshot is { IsGameOver: false, Hero.IsAlive: true } updated && !HasModalOpen() &&
                        OwnedItem(updated.Hero, intent.ItemId) is { DefinitionId: ItemDefinitionId.DriedRose } rose)
                        OpenGhostOutfit(updated, rose);
                    break;

                case DungeonStateUpdateReceptionKind.ConsumeFeedbackOnly:
                    PlayLateFeedback(message, decision.UnconsumedFeedback);
                    break;
            }
            if (pause && _latestSnapshot is { IsGameOver: false } && !HasModalOpen())
                OpenPauseMenu();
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

            string SaveError() => $"{MenuWidgets.Local("保存失败", "儲存失敗", "Save failed")} ({message.ErrorCode}) {message.DiagnosticMessage}";
            var decision = _viewSession.ProcessRunSaveCompleted(sessionToken, message);
            switch (decision.Kind)
            {
                case RunSaveReceptionKind.Ignored:
                    return;

                case RunSaveReceptionKind.SuspendAfterSaveSucceeded:
                    this.SendCommandDetached(
                        new SuspendRunCommand(RunRequestContext.Create(decision.RunId!.Value, decision.SuspendRequestId!.Value)));
                    return;

                case RunSaveReceptionKind.SuspendAfterSaveFailed:
                    AppendLocalHint(SaveError());
                    return;

                case RunSaveReceptionKind.ManualSaveCompleted:
                    AppendLocalHint(message.Success
                        ? MenuWidgets.Local("_进度已安全保存至本地存档。_", "_進度已儲存在本機。_", "_Game saved locally._")
                        : SaveError());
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
                    SpdSessionNavigation.AfterRun = _endingRoute ?? SpdSessionNavigation.Destination.Title;
                    GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
                    return;

                case RunRequestResultReceptionKind.EndRunRejected:
                    _endingRoute = null;
                    AppendLocalHint($"结束单局未通过：{decision.ReasonCode}");
                    return;

                case RunRequestResultReceptionKind.IntentRejected:
                    _pendingGesture = null;
                    CancelAutoWalk();
                    var jump = _jumpCandidate;
                    _jumpCandidate = null;
                    if (decision.ReasonCode == RunReasonCodes.JumpConfirmationRequired &&
                        jump is { } attempt && attempt.Request == message.RequestId &&
                        _pauseOnIntent == null && ReferenceEquals(attempt.State, _latestSnapshot) && CanAcceptMapInput())
                    {
                        ConfirmJump(attempt.State, attempt.Cell);
                        return;
                    }
                    if (decision.DiagnosticMessage == "items.artifacts.etherealchains.rooted")
                        _dungeonCanvas.ShakeRootedHero();
                    if (!string.IsNullOrWhiteSpace(decision.DiagnosticMessage)
                        && !decision.DiagnosticMessage.StartsWith("Hero intent", StringComparison.Ordinal))
                        AppendLocalHint(decision.DiagnosticMessage);
                    if (_pauseOnIntent == message.RequestId)
                    {
                        _pauseOnIntent = null;
                        OpenPauseMenu();
                    }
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
}
