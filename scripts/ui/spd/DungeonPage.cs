using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.cqrs.run.events;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版桌面端 GameScene 局内 HUD 布局：
/// 左上角 StatusPane（large 9-patch + 头像/血条/经验条）、右上角 MenuPane（层数/金币/日志/菜单）、
/// 左下角战斗日志与底部居中宽栏 Toolbar（等待/搜索/6 快捷槽/切槽/背包）。
/// 严格通过 CQRS 命令与事件和 RunSessionSystem 交互，不直接读写权威 Model。
/// </summary>
[Log]
[ContextAware]
public partial class DungeonPage : Control
{
    private readonly SpdHeroDefinition _hero = SpdSessionNavigation.SelectedHero;
    private readonly List<string> _logEntries = [];

    private Label _sessionInfoLabel = null!;
    private RichTextLabel _gameLogLabel = null!;
    private TextureRect _heroPreviewSprite = null!;
    private AtlasTexture _heroIdleFrame0 = null!;
    private AtlasTexture _heroIdleFrame1 = null!;

    private float _idleAnimTimer;
    private bool _idleFrameToggle;

    private RunId? _activeRunId;
    private long _lastRevision;
    private RequestId? _snapshotRequestId;
    private RequestId? _endRunRequestId;
    private bool _initialized;

    public override async void _Ready()
    {
        try
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;

            BuildBackdropAndCenterStage();
            BuildDesktopStatusPane();
            BuildDesktopMenuPane();
            BuildGameLogPanel();
            BuildDesktopToolbar();

            AppendLog("_欢迎来到破碎的像素地牢！_");
            AppendLog($"当前英雄：_{_hero.TitleZh}_（初始武器：{_hero.StartingWeaponZh}）");

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            this.RegisterEvent<RunSnapshotReadyEvent>(OnRunSnapshotReady).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunStateChangedEvent>(OnRunStateChanged).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunRequestResultEvent>(OnRunRequestResult).UnRegisterWhenNodeExitTree(this);

            _initialized = true;
            _snapshotRequestId = RequestId.NewId();
            this.SendCommandDetached(new RequestRunSnapshotCommand(_snapshotRequestId.Value), _log);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize DungeonPage: {exception}");
        }
    }

    public override void _Process(double delta)
    {
        _idleAnimTimer += (float)delta;
        if (_idleAnimTimer >= 0.55f)
        {
            _idleAnimTimer = 0f;
            _idleFrameToggle = !_idleFrameToggle;
            _heroPreviewSprite.Texture = _idleFrameToggle ? _heroIdleFrame1 : _heroIdleFrame0;
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } keyEvent)
            return;

        if (GetChildren().Any(c => c is SpdChromeWindow))
            return;

        switch (keyEvent.Keycode)
        {
            case Key.Escape:
                GetViewport().SetInputAsHandled();
                OpenPauseMenu();
                break;
            case Key.Space:
            case Key.E:
                GetViewport().SetInputAsHandled();
                OnToolbarAction("等待", "等待 1 回合指令已登记（M2 接入真实地牢回合循环后推进时间）。");
                break;
            case Key.S:
                GetViewport().SetInputAsHandled();
                OnToolbarAction("搜索", "搜索周围隐藏门与陷阱指令已登记（M2 接入真实楼层后触发）。");
                break;
            case Key.I:
            case Key.Tab:
                GetViewport().SetInputAsHandled();
                OpenBackpackModal();
                break;
            case >= Key.Key1 and <= Key.Key6:
                GetViewport().SetInputAsHandled();
                var slot = (int)(keyEvent.Keycode - Key.Key1) + 1;
                OnToolbarAction($"快捷槽 {slot}", $"快捷槽 [{slot}] 尚未绑定物品。");
                break;
        }
    }

    private void BuildBackdropAndCenterStage()
    {
        var darkFill = new ColorRect
        {
            Color = new Color(0.04f, 0.045f, 0.055f, 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        darkFill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(darkFill);

        var sewerSplash = new TextureRect
        {
            Name = "SewerBackdrop",
            Texture = GD.Load<Texture2D>(SpdUiAtlas.SplashesRoot + "sewers.jpg"),
            TextureFilter = TextureFilterEnum.Linear,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Modulate = new Color(0.28f, 0.30f, 0.34f, 0.85f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        sewerSplash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(sewerSplash);

        // 中央舞台卡片：清晰展示当前英雄动画与真实单局会话状态，诚实标注地牢地图将于 M2 接入。
        var stageCard = new PanelContainer
        {
            Name = "CenterStageCard",
            Position = new Vector2(220f, 98f),
            Size = new Vector2(520f, 256f),
            TextureFilter = TextureFilterEnum.Nearest
        };
        stageCard.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.ToastTrHeavy, pixelScale: 3, contentMarginX: 22f, contentMarginY: 16f));
        AddChild(stageCard);

        var stageVBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        stageVBox.AddThemeConstantOverride("separation", 10);
        stageCard.AddChild(stageVBox);

        stageVBox.AddChild(SpdUiAtlas.CreatePixelLabel("下水道 · 第 1 层（桌面端 HUD 壳）", 20, SpdUiAtlas.TitleGold, HorizontalAlignment.Center));

        // 初始英雄身着第 1 阶布甲（y = 15）
        var spriteSheet = GD.Load<Texture2D>(_hero.SpritesheetPath);
        _heroIdleFrame0 = SpdUiAtlas.CreateAtlas(spriteSheet, 0, 15, 12, 15);
        _heroIdleFrame1 = SpdUiAtlas.CreateAtlas(spriteSheet, 12, 15, 12, 15);

        var spriteCenter = new CenterContainer();
        stageVBox.AddChild(spriteCenter);

        var tileFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(88f, 88f),
            TextureFilter = TextureFilterEnum.Nearest
        };
        tileFrame.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.WindowSilver, pixelScale: 2, contentMarginX: 8f, contentMarginY: 8f));
        spriteCenter.AddChild(tileFrame);

        _heroPreviewSprite = new TextureRect
        {
            Name = "HeroIdlePreview",
            Texture = _heroIdleFrame0,
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(48f, 60f)
        };
        tileFrame.AddChild(_heroPreviewSprite);

        _sessionInfoLabel = SpdUiAtlas.CreatePixelLabel("正在同步单局会话快照...", 15, SpdUiAtlas.BodyWhite, HorizontalAlignment.Center);
        _sessionInfoLabel.Name = "SessionInfoLabel";
        stageVBox.AddChild(_sessionInfoLabel);

        var nextStepNote = SpdUiAtlas.CreatePixelLabel(
            "下一步接入 M1-06 下水道地图生成 + A-003 地形图块 + M2 实景探索战斗",
            14,
            SpdUiAtlas.MutedGrey,
            HorizontalAlignment.Center);
        stageVBox.AddChild(nextStepNote);
    }

    private void BuildDesktopStatusPane()
    {
        // 原版桌面端 StatusPane (large = true) 位于左下角，2x 像素缩放：160x39 * 2 = 320x78
        const int scale = 2;
        var pane = new Control
        {
            Name = "StatusPane",
            Position = new Vector2(0f, 600f - 39f * scale),
            Size = new Vector2(160f * scale, 39f * scale),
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
            Scale = new Vector2(scale, scale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(bg);

        // 严格对齐 StatusPane.java (large = true)：hp 位于 (30, 19)，size 128x9
        var hpBar = new TextureRect
        {
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.StatusPaneTexture, 0, 103, 128, 9),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(30f * scale, 19f * scale),
            Size = new Vector2(128f * scale, 9f * scale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(hpBar);

        var hpLabel = SpdUiAtlas.CreatePixelLabel($"{_hero.MaxHp}/{_hero.MaxHp}", 13, new Color(1f, 1f, 1f, 0.82f), HorizontalAlignment.Center);
        hpLabel.Position = new Vector2(30f * scale, 19f * scale + 1f);
        hpLabel.Size = new Vector2(128f * scale, 9f * scale);
        hpLabel.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(hpLabel);

        // 严格对齐 StatusPane.java (large = true)：exp 位于 (30, 30)，size 128x7
        var expBar = new TextureRect
        {
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.StatusPaneTexture, 0, 121, 128, 7),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(30f * scale, 30f * scale),
            Size = new Vector2(0f, 7f * scale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(expBar);

        var expLabel = SpdUiAtlas.CreatePixelLabel("0/10", 12, new Color(1f, 1f, 0.67f, 0.85f), HorizontalAlignment.Center);
        expLabel.Position = new Vector2(30f * scale, 29f * scale);
        expLabel.Size = new Vector2(128f * scale, 8f * scale);
        expLabel.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(expLabel);

        // 英雄头像（初始布甲 tier 1，对齐 avatar.x = 15 - 6 = 9, avatar.y = 16 - 7.5 = 8.5）
        var avatar = new TextureRect
        {
            Texture = SpdHeroCatalog.GetHudAvatar(_hero, armorTier: 1),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(9f * scale, 8f * scale + 1f),
            Size = new Vector2(12f * scale, 15f * scale),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pane.AddChild(avatar);

        // 严格对齐 StatusPane.java (large = true)：底部左侧框内居中显示 "lv. 1"
        var levelBadge = SpdUiAtlas.CreatePixelLabel("lv. 1", 12, new Color(1f, 1f, 0.67f, 1f), HorizontalAlignment.Center);
        levelBadge.Position = new Vector2(1f * scale, 30f * scale);
        levelBadge.Size = new Vector2(28f * scale, 8f * scale);
        levelBadge.MouseFilter = MouseFilterEnum.Ignore;
        pane.AddChild(levelBadge);

        // 点击头像或血条打开英雄信息窗口（对齐 StatusPane.heroInfo / heroInfoOnBar）
        var hitArea = new Button
        {
            Name = "HeroStatusButton",
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "查看英雄属性",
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
        // 原版右上角 MenuPane（menu_pane.png 31x21 + menu_button.png 日志/菜单红按钮），3x 整数缩放 = 93x63
        const int scale = 3;
        const float paneW = 31f * scale;   // 93
        const float paneH = 21f * scale;   // 63
        const float depthStripW = 42f;
        const float totalW = depthStripW + paneW;

        var menuRoot = new Control
        {
            Name = "MenuPane",
            Position = new Vector2(960f - totalW, 0f),
            Size = new Vector2(totalW, paneH),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(menuRoot);

        // 左侧楼层深度标记（对齐 MenuPane depthIcon + depthText）
        var depthIcon = new TextureRect
        {
            Texture = SpdUiAtlas.GetIcon(SpdIconType.Stairs),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(10f, 14f),
            Size = new Vector2(24f, 24f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        menuRoot.AddChild(depthIcon);

        var depthLbl = SpdUiAtlas.CreatePixelLabel("1", 15, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center);
        depthLbl.Position = new Vector2(6f, 40f);
        depthLbl.Size = new Vector2(32f, 20f);
        depthLbl.MouseFilter = MouseFilterEnum.Ignore;
        menuRoot.AddChild(depthLbl);

        // 右侧原版 menu_pane.png 面板底框 (1, 0, 31, 21)
        var bg = new TextureRect
        {
            Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.MenuPaneTexture, 1, 0, 31, 21),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(depthStripW, 0f),
            Size = new Vector2(paneW, paneH),
            MouseFilter = MouseFilterEnum.Ignore
        };
        menuRoot.AddChild(bg);

        // 顶部状态栏小版本号（对齐 MenuPane.version）
        var verLabel = SpdUiAtlas.CreatePixelLabel("v4.0.3", 12, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center);
        verLabel.Position = new Vector2(depthStripW + 4f, 3f);
        verLabel.Size = new Vector2(paneW - 8f, 16f);
        verLabel.MouseFilter = MouseFilterEnum.Ignore;
        menuRoot.AddChild(verLabel);

        // 日志红按钮：menu_button.png (2, 2, 13, 11) + 书本图标 (31, 0, 11, 6)
        var journalBtn = CreateMenuSpriteButton(
            "HudJournalButton",
            2, 2, 13, 11,
            new Vector2(depthStripW + 2f * scale, 8f * scale),
            scale,
            "冒险日志 (J)",
            iconRect: new Rect2I(31, 0, 11, 6));
        journalBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            var modal = SpdChromeWindow.Create("冒险日志", SpdIconType.Journal, width: 520f, maxHeight: 340f);
            modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
                "_下水道第 1 层_\n当前处于桌面端 HUD 对齐阶段，怪物与楼层探索记录将在 M2 接入后自动更新。",
                16));
            AddChild(modal);
        };
        menuRoot.AddChild(journalBtn);

        // 暂停菜单红按钮：menu_button.png (17, 2, 12, 11)
        var pauseBtn = CreateMenuSpriteButton(
            "PauseMenuButton",
            17, 2, 12, 11,
            new Vector2(depthStripW + 17f * scale, 8f * scale),
            scale,
            "游戏菜单 (Esc)");
        pauseBtn.Pressed += OpenPauseMenu;
        menuRoot.AddChild(pauseBtn);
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

        var normal = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.MenuButtonTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = Colors.White
        };
        var hover = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.MenuButtonTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = new Color(1.22f, 1.22f, 1.22f, 1f)
        };
        var pressed = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.MenuButtonTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = new Color(0.85f, 0.85f, 0.85f, 1f)
        };
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("focus", hover);

        if (iconRect is { } r)
        {
            var icon = new TextureRect
            {
                Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.MenuButtonTexture, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2((w - r.Size.X) * 0.5f * scale, (h - r.Size.Y) * 0.5f * scale),
                Size = new Vector2(r.Size.X * scale, r.Size.Y * scale),
                MouseFilter = MouseFilterEnum.Ignore
            };
            btn.AddChild(icon);
        }

        return btn;
    }

    private void BuildGameLogPanel()
    {
        // 对齐桌面端 GameLog：浮于左下角 StatusPane 正上方
        var logPanel = new PanelContainer
        {
            Name = "GameLogPanel",
            Position = new Vector2(8f, 398f),
            Size = new Vector2(420f, 114f),
            TextureFilter = TextureFilterEnum.Nearest
        };
        logPanel.AddThemeStyleboxOverride("panel", SpdUiAtlas.CreateChromeStyle(SpdChromeType.ToastTr, pixelScale: 2, modulate: new Color(0.88f, 0.88f, 0.92f, 0.86f), contentMarginX: 12f, contentMarginY: 8f));
        AddChild(logPanel);

        _gameLogLabel = SpdUiAtlas.CreatePixelRichText(string.Empty, 14, SpdUiAtlas.BodyWhite);
        _gameLogLabel.Name = "GameLogLabel";
        _gameLogLabel.ScrollActive = true;
        _gameLogLabel.ScrollFollowing = true;
        logPanel.AddChild(_gameLogLabel);
    }

    private void BuildDesktopToolbar()
    {
        // 原版桌面端右下角 Toolbar（2x 缩放，严格挂载 toolbar.png 内置时钟/放大镜/背包图标）
        const int scale = 2;
        var bar = new HBoxContainer
        {
            Name = "DesktopToolbar",
            Alignment = BoxContainer.AlignmentMode.End,
            Position = new Vector2(490f, 600f - 26f * scale),
            Size = new Vector2(466f, 26f * scale),
            TextureFilter = TextureFilterEnum.Nearest
        };
        bar.AddThemeConstantOverride("separation", 2);
        AddChild(bar);

        var btnWait = CreateToolbarTileButton("WaitToolButton", 24, 0, 20, 26, scale, "等待 (Space)", iconRect: new Rect2I(176, 0, 16, 16));
        btnWait.Pressed += () => OnToolbarAction("等待", "等待 1 回合指令已登记（M2 接入后消耗 1 回合）。");
        bar.AddChild(btnWait);

        var btnSearch = CreateToolbarTileButton("SearchToolButton", 44, 0, 20, 26, scale, "搜索 (S)", iconRect: new Rect2I(192, 0, 16, 16));
        btnSearch.Pressed += () => OnToolbarAction("搜索", "搜索周围隐藏门与陷阱指令已登记（M2 接入后生效）。");
        bar.AddChild(btnSearch);

        for (var i = 0; i < 6; i++)
        {
            var slotNumber = i + 1;
            var slotBtn = CreateToolbarTileButton($"QuickSlotButton_{slotNumber}", 64, 0, 22, 24, scale, $"快捷槽 {slotNumber} (快捷键 {slotNumber})");
            var keyTag = SpdUiAtlas.CreatePixelLabel(slotNumber.ToString(), 12, SpdUiAtlas.MutedGrey);
            keyTag.Position = new Vector2(6f, 4f);
            keyTag.MouseFilter = MouseFilterEnum.Ignore;
            slotBtn.AddChild(keyTag);
            slotBtn.Pressed += () => OnToolbarAction($"快捷槽 {slotNumber}", $"快捷槽 [{slotNumber}] 尚未分配物品。");
            bar.AddChild(slotBtn);
        }

        var btnSwap = CreateToolbarTileButton("SwapToolButton", 128, 0, 21, 23, scale, "切换快捷栏");
        btnSwap.Pressed += () => OnToolbarAction("切换快捷栏", "快捷栏页切换（M2 背包系统接入后支持双页快捷栏）。");
        bar.AddChild(btnSwap);

        var btnBag = CreateToolbarTileButton("BackpackToolButton", 0, 0, 24, 26, scale, "背包 (I)", iconRect: new Rect2I(160, 0, 16, 16));
        btnBag.Pressed += OpenBackpackModal;
        bar.AddChild(btnBag);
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

        var normal = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.ToolbarTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = Colors.White
        };
        var hover = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.ToolbarTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = new Color(1.18f, 1.18f, 1.18f, 1f)
        };
        var pressed = new StyleBoxTexture
        {
            Texture = SpdUiAtlas.ToolbarTexture,
            RegionRect = new Rect2(x, y, w, h),
            ModulateColor = new Color(0.84f, 0.84f, 0.84f, 1f)
        };

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("focus", hover);

        if (iconRect is { } r)
        {
            var icon = new TextureRect
            {
                Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.ToolbarTexture, r.Position.X, r.Position.Y, r.Size.X, r.Size.Y),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = new Vector2((w - r.Size.X) * 0.5f * scale, (h - r.Size.Y) * 0.5f * scale),
                Size = new Vector2(r.Size.X * scale, r.Size.Y * scale),
                MouseFilter = MouseFilterEnum.Ignore
            };
            btn.AddChild(icon);
        }

        return btn;
    }

    private void OnToolbarAction(string label, string message)
    {
        SpdUiAudio.PlayClick(this);
        AppendLog($"[{label}] {message}");
    }

    private void OpenHeroStatusModal()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create($"{_hero.TitleZh} · 角色信息", SpdIconType.Info, width: 520f, maxHeight: 380f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(
            $"生命：{_hero.MaxHp}/{_hero.MaxHp}   力量：{_hero.Strength}   等级：1   经验：0/10",
            17,
            SpdUiAtlas.TitleGold));
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(_hero.FullDescMarkup, 15));
        AddChild(modal);
    }

    private void OpenBackpackModal()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("背包", SpdIconType.BackpackLarge, width: 520f, maxHeight: 360f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            $"_初始装备（展示）_：{_hero.StartingWeaponZh}、布甲、水袋、绒布包。\n\n" +
            "完整背包容器、堆叠、穿戴与快捷槽绑定将在 _M2-04 背包与 HUD 包_ 接入。",
            16));
        AddChild(modal);
    }

    private void OpenPauseMenu()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("游戏菜单", SpdIconType.Prefs, width: 420f, maxHeight: 360f);

        var resumeBtn = SpdUiAtlas.CreateStyledButton("继续游戏", SpdIconType.Enter, SpdChromeType.GreyButtonTr, fontSize: 18);
        resumeBtn.Name = "ResumeGameButton";
        resumeBtn.CustomMinimumSize = new Vector2(0f, 46f);
        resumeBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
        };
        modal.Body.AddChild(resumeBtn);

        var settingsBtn = SpdUiAtlas.CreateStyledButton("设置", SpdIconType.Prefs, SpdChromeType.GreyButtonTr, fontSize: 18);
        settingsBtn.CustomMinimumSize = new Vector2(0f, 46f);
        settingsBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            SpdSettingsDialogBuilder.Open(this);
        };
        modal.Body.AddChild(settingsBtn);

        var endRunBtn = SpdUiAtlas.CreateStyledButton("结束本局并返回标题", SpdIconType.Exit, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 18);
        endRunBtn.Name = "EndRunReturnButton";
        endRunBtn.CustomMinimumSize = new Vector2(0f, 46f);
        endRunBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            EndCurrentRunAndReturnToTitle();
        };
        modal.Body.AddChild(endRunBtn);

        var quitBtn = SpdUiAtlas.CreateStyledButton("退出游戏", SpdIconType.Close, SpdChromeType.GreyButtonTr, fontSize: 18);
        quitBtn.CustomMinimumSize = new Vector2(0f, 46f);
        quitBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().Quit();
        };
        modal.Body.AddChild(quitBtn);

        AddChild(modal);
    }

    private void EndCurrentRunAndReturnToTitle()
    {
        if (!_initialized || _activeRunId is not { } runId)
        {
            GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
            return;
        }

        if (_endRunRequestId.HasValue)
            return;

        var requestId = RequestId.NewId();
        _endRunRequestId = requestId;
        AppendLog("正在通过 RunSessionSystem 安全结束当前单局...");
        this.SendCommandDetached(new EndRunCommand(RunRequestContext.Create(runId, requestId), "abandoned_from_menu"), _log);
    }

    private void OnRunSnapshotReady(RunSnapshotReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_snapshotRequestId is { } expected && message.RequestId != expected)
                return;

            if (message.Result.HasRun && message.Result.Header is { } header)
            {
                _activeRunId = header.RunId;
                _lastRevision = header.StateRevision;
                var shortRun = header.RunId.Value.ToString("N")[..8].ToUpperInvariant();
                var seedText = SpdSessionNavigation.LastStartedSeed is { } seed
                    ? seed.ToString()
                    : (string.IsNullOrEmpty(SpdSessionNavigation.CustomSeedInput) ? "Auto" : SpdSessionNavigation.CustomSeedInput);
                _sessionInfoLabel.Text = $"Run #{shortRun} · 阶段 {header.Lifecycle} · Rev {header.StateRevision} · 种子 {seedText}";
                AppendLog($"单局会话已同步：_Run #{shortRun}_（{header.Lifecycle} / Rev {header.StateRevision}）");
            }
            else
            {
                _activeRunId = null;
                _sessionInfoLabel.Text = "当前无活动单局（可从标题页重新开局）";
            }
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
            var shortRun = message.RunId.Value.ToString("N")[..8].ToUpperInvariant();
            _sessionInfoLabel.Text = $"Run #{shortRun} · 阶段 {message.Snapshot.Lifecycle} · Rev {message.StateRevision}";
        }).CallDeferred();
    }

    private void OnRunRequestResult(RunRequestResultEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_endRunRequestId is not { } expected || message.RequestId != expected)
                return;

            _endRunRequestId = null;
            if (message.Status == RunRequestStatus.Accepted)
            {
                GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
                return;
            }

            AppendLog($"结束单局未通过：{message.ReasonCode}");
        }).CallDeferred();
    }

    private void AppendLog(string spdMarkupLine)
    {
        _logEntries.Add(SpdUiAtlas.FormatSpdMarkupToBbcode(spdMarkupLine));
        if (_logEntries.Count > 24)
            _logEntries.RemoveAt(0);
        _gameLogLabel.Text = string.Join("\n", _logEntries);
    }
}
