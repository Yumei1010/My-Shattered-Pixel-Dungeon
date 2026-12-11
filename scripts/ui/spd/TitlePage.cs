/*
 * Title UI fade behavior follows Shattered Pixel Dungeon TitleScene.java,
 * fixed commit 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * Licensed under GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */

using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.command;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.framework.command;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版桌面端 TitleScene.java（960x600 3x 像素比例）：
/// 视差滚动画布、脉冲发光主横幅、双侧火把、2+3+3 Chrome 按钮网格、右下版本号、右上退出与底部居中的界面淡隐按钮，
/// 并支持通过 RunPersistenceSystem 查询本地存档摘要、继续冒险或诊断损坏存档。
/// </summary>
[Log]
[ContextAware]
public partial class TitlePage : Control
{
    private const double UiFadeDuration = 0.5;

    private enum TitleUiState { Visible, FadingOut, Hidden, FadingIn }

    private readonly CosmeticRandomProvider _torchNoise = new(9001);

    private Control _uiLayer = null!;
    private TextureRect _glowBanner = null!;
    private ColorRect _leftTorchOuter = null!;
    private ColorRect _leftTorchInner = null!;
    private ColorRect _rightTorchOuter = null!;
    private ColorRect _rightTorchInner = null!;
    private AudioStreamPlayer _musicPlayer = null!;

    private float _glowPhase;
    private float _torchTimer;
    private TitleUiState _uiState;
    private Tween? _uiFadeTween;

    private bool _initialized;
    private RequestId? _summaryRequestId;
    private RequestId? _loadRequestId;
    private SaveSlotSummary? _cachedSummary;
    private SaveErrorCode _cachedSaveError = SaveErrorCode.NotFound;
    private string _cachedSaveDiagnostic = string.Empty;

    public bool HasCachedSave => _cachedSummary is not null;
    public int CachedSaveDepth => _cachedSummary?.Depth ?? 0;

    public override async void _Ready()
    {
        try
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;

            // 1. 原版四层视差背景
            var bg = new SpdTitleBackground { Name = "TitleBackground" };
            AddChild(bg);

            // 2. 背景音乐播放器（无头模式下自动不播放）
            _musicPlayer = new AudioStreamPlayer
            {
                Name = "TitleMusicPlayer",
                Stream = GD.Load<AudioStream>(SpdUiAtlas.MusicRoot + "theme_1.ogg")
            };
            AddChild(_musicPlayer);
            SpdUiAudio.ApplyMusicState(_musicPlayer);

            // 3. 可淡隐的前景 UI 层
            _uiLayer = new Control { Name = "UiLayer" };
            _uiLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(_uiLayer);

            BuildBannerAndTorches(_uiLayer);
            BuildDesktopButtons(_uiLayer);
            BuildCornerControls(_uiLayer);

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            this.RegisterEvent<SaveSlotSummaryReadyEvent>(OnSaveSlotSummaryReady).UnRegisterWhenNodeExitTree(this);
            this.RegisterEvent<RunLoadCompletedEvent>(OnRunLoadCompleted).UnRegisterWhenNodeExitTree(this);

            _initialized = true;
            _summaryRequestId = RequestId.NewId();
            this.SendCommandDetached(new QuerySaveSlotSummaryCommand(_summaryRequestId.Value), _log);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize TitlePage: {exception}");
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;

        // 复刻 TitleScene.java signs 脉冲动画（0..1.5*PI 正弦脉冲，加法混合）
        _glowPhase += dt * 1.4f;
        if (_glowPhase >= 1.5f * MathF.PI)
            _glowPhase = 0f;
        var glowAlpha = MathF.Max(0f, MathF.Sin(_glowPhase));
        _glowBanner.Modulate = new Color(1f, 1f, 1f, glowAlpha * 0.92f);

        // 双火把轻微像素闪烁
        _torchTimer += dt;
        if (_torchTimer >= 0.08f)
        {
            _torchTimer = 0f;
            FlickerTorch(_leftTorchOuter, _leftTorchInner);
            FlickerTorch(_rightTorchOuter, _rightTorchInner);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_uiState == TitleUiState.Visible)
            return;

        // 在 GUI 分发前消费整个恢复手势；透明按钮不能接收这次点击。
        GetViewport().SetInputAsHandled();
        var restore = @event is InputEventMouseButton
            { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle }
            or InputEventScreenTouch { Pressed: false }
            or InputEventKey { Pressed: true, Echo: false };
        if (restore && _uiState is TitleUiState.Hidden or TitleUiState.FadingOut)
            SetUiHidden(false);
    }

    public override void _ExitTree()
    {
        _uiFadeTween?.Kill();
        _uiFadeTween = null;
    }

    private void BuildBannerAndTorches(Control parent)
    {
        // TITLE_LAND: 240x57 * 3 = 720x171，居中于顶部区域（960 宽下 left = 120）
        const float bannerW = 240f * 3f;
        const float bannerH = 57f * 3f;
        const float bannerX = (960f - bannerW) * 0.5f;
        const float bannerY = 44f;

        var banner = new TextureRect
        {
            Name = "TitleBanner",
            Texture = SpdUiAtlas.GetBannerTitleLand(),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(bannerX, bannerY),
            Size = new Vector2(bannerW, bannerH),
            MouseFilter = MouseFilterEnum.Ignore
        };
        parent.AddChild(banner);

        var additiveMaterial = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _glowBanner = new TextureRect
        {
            Name = "TitleGlowBanner",
            Texture = SpdUiAtlas.GetBannerTitleGlowLand(),
            TextureFilter = TextureFilterEnum.Nearest,
            Material = additiveMaterial,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(bannerX, bannerY),
            Size = new Vector2(bannerW, bannerH),
            Modulate = new Color(1f, 1f, 1f, 0.7f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        parent.AddChild(_glowBanner);

        // 原版横屏火把偏移：title.x + 30, title.y + 35 与 title.x + width - 30, title.y + 35（3x 缩放）
        (_leftTorchOuter, _leftTorchInner) = CreateTorch(parent, bannerX + 30f * 3f, bannerY + 35f * 3f);
        (_rightTorchOuter, _rightTorchInner) = CreateTorch(parent, bannerX + bannerW - 30f * 3f, bannerY + 35f * 3f);
    }

    private static (ColorRect Outer, ColorRect Inner) CreateTorch(Control parent, float cx, float cy)
    {
        var additive = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        var outer = new ColorRect
        {
            Material = additive,
            Color = new Color(1.0f, 0.45f, 0.08f, 0.72f),
            Size = new Vector2(18f, 24f),
            Position = new Vector2(cx - 9f, cy - 18f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var inner = new ColorRect
        {
            Material = additive,
            Color = new Color(1.0f, 0.92f, 0.45f, 0.95f),
            Size = new Vector2(10f, 14f),
            Position = new Vector2(cx - 5f, cy - 11f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        parent.AddChild(outer);
        parent.AddChild(inner);
        return (outer, inner);
    }

    private void FlickerTorch(ColorRect outer, ColorRect inner)
    {
        var jitter = _torchNoise.NextRange(0.75f, 1.0f);
        outer.Modulate = new Color(1f, 0.85f + jitter * 0.15f, 0.6f, jitter * 0.85f);
        inner.Modulate = new Color(1f, 1f, 0.85f, 0.85f + jitter * 0.15f);
    }

    private void BuildDesktopButtons(Control parent)
    {
        // 原版桌面横屏布局：2 + 3 + 3，总宽 708px（left = 126），高 60px，行距 14px
        const float areaLeft = 126f;
        const float areaWidth = 708f;
        const float topY = 278f;
        const float btnH = 60f;
        const float gapX = 12f;
        const float gapY = 14f;

        const float wideW = (areaWidth - gapX) / 2f;         // 348
        const float thirdW = (areaWidth - gapX * 2f) / 3f;   // 228

        // 第一行：进入地牢 | 支持游戏开发
        var btnPlay = AddDesktopButton(parent, "PlayButton", "进入地牢", SpdIconType.Enter, areaLeft, topY, wideW, btnH);
        btnPlay.Pressed += OnPlayPressed;

        var btnSupport = AddDesktopButton(parent, "SupportButton", "支持游戏开发", SpdIconType.Gold, areaLeft + wideW + gapX, topY, wideW, btnH, SpdUiAtlas.TitleGold);
        btnSupport.Pressed += OnSupportPressed;

        // 第二行：排行榜 | 日志 | 游戏新闻
        var row2Y = topY + btnH + gapY;
        var btnRankings = AddDesktopButton(parent, "RankingsButton", "排行榜", SpdIconType.Rankings, areaLeft, row2Y, thirdW, btnH);
        btnRankings.Pressed += OnRankingsPressed;

        var btnJournal = AddDesktopButton(parent, "JournalButton", "日志", SpdIconType.Journal, areaLeft + thirdW + gapX, row2Y, thirdW, btnH);
        btnJournal.Pressed += OnJournalPressed;

        var btnNews = AddDesktopButton(parent, "NewsButton", "游戏新闻", SpdIconType.News, areaLeft + (thirdW + gapX) * 2f, row2Y, thirdW, btnH);
        btnNews.Pressed += OnNewsPressed;

        // 第三行：设置 | 改动 | 关于
        var row3Y = row2Y + btnH + gapY;
        var btnSettings = AddDesktopButton(parent, "SettingsButton", "设置", SpdIconType.Prefs, areaLeft, row3Y, thirdW, btnH);
        btnSettings.Pressed += OnSettingsPressed;

        var btnChanges = AddDesktopButton(parent, "ChangesButton", "改动", SpdIconType.Changes, areaLeft + thirdW + gapX, row3Y, thirdW, btnH);
        btnChanges.Pressed += OnChangesPressed;

        var btnAbout = AddDesktopButton(parent, "AboutButton", "关于", SpdIconType.Shpx, areaLeft + (thirdW + gapX) * 2f, row3Y, thirdW, btnH);
        btnAbout.Pressed += OnAboutPressed;
    }

    private Button AddDesktopButton(
        Control parent,
        string name,
        string text,
        SpdIconType icon,
        float x,
        float y,
        float width,
        float height,
        Color? textColor = null)
    {
        var btn = SpdUiAtlas.CreateStyledButton(text, icon, SpdChromeType.GreyButtonTr, textColor, fontSize: 20, iconScale: 2, chromeScale: 3);
        btn.Name = name;
        btn.Position = new Vector2(x, y);
        btn.Size = new Vector2(width, height);
        parent.AddChild(btn);
        return btn;
    }

    private void BuildCornerControls(Control parent)
    {
        // 右上角原版退出图标按钮
        var btnExit = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Exit, "退出游戏", iconScale: 3);
        btnExit.Name = "ExitButton";
        btnExit.Position = new Vector2(960f - btnExit.CustomMinimumSize.X - 8f, 8f);
        btnExit.Size = btnExit.CustomMinimumSize;
        btnExit.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().Quit();
        };
        parent.AddChild(btnExit);

        // TitleScene.btnFade：16×16 命中区域，底部居中，无边框向下三角。
        var btnFade = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Chevron, "隐藏界面欣赏背景（点击任意位置恢复）", iconScale: 1);
        btnFade.Name = "FadeButton";
        btnFade.CustomMinimumSize = new Vector2(16f, 16f);
        btnFade.AnchorLeft = btnFade.AnchorRight = 0.5f;
        btnFade.AnchorTop = btnFade.AnchorBottom = 1f;
        btnFade.OffsetLeft = -8f;
        btnFade.OffsetRight = 8f;
        btnFade.OffsetTop = -16f;
        btnFade.OffsetBottom = 0f;
        foreach (var icon in btnFade.GetChildren().OfType<TextureRect>())
        {
            icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            icon.FlipV = true;
        }
        btnFade.Pressed += () =>
        {
            if (_uiState != TitleUiState.Visible)
                return;
            SpdUiAudio.PlayClick(this);
            SetUiHidden(true);
        };
        parent.AddChild(btnFade);

        // 右下角版本号
        var versionLabel = SpdUiAtlas.CreatePixelLabel("v4.0.3-remake · M1 Core", 16, SpdUiAtlas.DimGrey, HorizontalAlignment.Right);
        versionLabel.Name = "VersionLabel";
        versionLabel.Position = new Vector2(680f, 570f);
        versionLabel.Size = new Vector2(268f, 24f);
        parent.AddChild(versionLabel);
    }

    private void SetUiHidden(bool hidden)
    {
        _uiFadeTween?.Kill();
        _uiState = hidden ? TitleUiState.FadingOut : TitleUiState.FadingIn;
        _uiLayer.Visible = true;
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();

        // 只淡出前景层；视差背景与音乐继续运行。反向过渡从当前 alpha 接续。
        _uiFadeTween = CreateTween();
        _uiFadeTween.SetTrans(Tween.TransitionType.Linear);
        _uiFadeTween.TweenProperty(_uiLayer, "modulate:a", hidden ? 0f : 1f, UiFadeDuration);
        _uiFadeTween.Finished += () =>
        {
            _uiLayer.Visible = !hidden;
            _uiState = hidden ? TitleUiState.Hidden : TitleUiState.Visible;
            _uiFadeTween = null;
        };
    }

    private void OnPlayPressed()
    {
        SpdUiAudio.PlayClick(this);

        if (_cachedSummary is { } summary)
        {
            OpenSaveSlotChooserModal(summary);
            return;
        }

        if (_cachedSaveError is not (SaveErrorCode.None or SaveErrorCode.NotFound))
        {
            OpenCorruptSaveModal(_cachedSaveError, _cachedSaveDiagnostic);
            return;
        }

        GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
    }

    private void OpenSaveSlotChooserModal(SaveSlotSummary summary)
    {
        var modal = SpdChromeWindow.Create("开始冒险 · 存档槽位", SpdIconType.Enter, width: 540f, maxHeight: 360f);

        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            $"检测到进行中的冒险存档：_{summary.HeroNameZh}_（Lv.{summary.HeroLevel}） · 下水道第 _{summary.Depth}_ 层 · 回合 _{summary.TurnCount}_\n" +
            $"生命 {summary.Hp}/{summary.MaxHp} · 金币 {summary.Gold} · 状态版本 Rev {summary.StateRevision}",
            15));

        var continueBtn = SpdUiAtlas.CreateStyledButton(
            $"继续冒险（{summary.HeroNameZh} · 第 {summary.Depth} 层）",
            SpdIconType.Enter,
            SpdChromeType.GreyButtonTr,
            SpdUiAtlas.TitleGold,
            fontSize: 18);
        continueBtn.Name = "ContinueSavedRunButton";
        continueBtn.CustomMinimumSize = new Vector2(0f, 52f);
        continueBtn.Pressed += () =>
        {
            if (!_initialized || _loadRequestId.HasValue)
                return;

            SpdUiAudio.PlayClick(this);
            continueBtn.Disabled = true;
            var reqId = RequestId.NewId();
            _loadRequestId = reqId;
            this.SendCommandDetached(new LoadSavedRunCommand(reqId), _log);
        };
        modal.Body.AddChild(continueBtn);

        var newRunBtn = SpdUiAtlas.CreateStyledButton("开启新冒险（将覆盖当前槽位）", SpdIconType.Prefs, SpdChromeType.GreyButtonTr, fontSize: 17);
        newRunBtn.Name = "NewAdventureButton";
        newRunBtn.CustomMinimumSize = new Vector2(0f, 46f);
        newRunBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            modal.Close();
            GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
        };
        modal.Body.AddChild(newRunBtn);

        AddChild(modal);
    }

    private void OpenCorruptSaveModal(SaveErrorCode errorCode, string diagnostic)
    {
        var modal = SpdChromeWindow.Create("存档读取异常", SpdIconType.Info, width: 560f, maxHeight: 360f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            $"本地存档无法安全加载（错误码：_{errorCode}_），未静默覆盖现有文件。\n\n" +
            $"诊断信息：{diagnostic}",
            15));

        var clearBtn = SpdUiAtlas.CreateStyledButton("清除异常存档并开启新冒险", SpdIconType.Exit, SpdChromeType.RedButton, SpdUiAtlas.BodyWhite, fontSize: 17);
        clearBtn.Name = "DeleteCorruptSaveButton";
        clearBtn.CustomMinimumSize = new Vector2(0f, 46f);
        clearBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            if (_initialized)
                this.SendCommandDetached(new DeleteSaveSlotCommand(RequestId.NewId()), _log);
            _cachedSummary = null;
            _cachedSaveError = SaveErrorCode.NotFound;
            _cachedSaveDiagnostic = string.Empty;
            modal.Close();
            GetTree().ChangeSceneToFile(SpdSessionNavigation.HeroSelectPagePath);
        };
        modal.Body.AddChild(clearBtn);

        AddChild(modal);
    }

    private void OnSaveSlotSummaryReady(SaveSlotSummaryReadyEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_summaryRequestId is { } expected && message.RequestId != expected)
                return;

            _summaryRequestId = null;
            _cachedSummary = message.HasSave ? message.Summary : null;
            _cachedSaveError = message.ErrorCode;
            _cachedSaveDiagnostic = message.DiagnosticMessage;
        }).CallDeferred();
    }

    private void OnRunLoadCompleted(RunLoadCompletedEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_loadRequestId is not { } expected || message.RequestId != expected)
                return;

            _loadRequestId = null;
            if (message.Success && message.Snapshot is { } snap)
            {
                var matchedHero = SpdHeroCatalog.All.FirstOrDefault(h => h.Id == snap.Hero.HeroClassId);
                if (matchedHero is not null)
                    SpdSessionNavigation.SelectedHero = matchedHero;
                GetTree().ChangeSceneToFile(SpdSessionNavigation.DungeonPagePath);
                return;
            }

            foreach (var child in GetChildren())
            {
                if (child is SpdChromeWindow win)
                    win.Close();
            }

            OpenCorruptSaveModal(message.ErrorCode, message.DiagnosticMessage);
        }).CallDeferred();
    }

    private void OnSettingsPressed()
    {
        SpdUiAudio.PlayClick(this);
        SpdSettingsDialogBuilder.Open(this, _musicPlayer);
    }

    private void OnSupportPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("支持游戏开发", SpdIconType.Gold, width: 560f, maxHeight: 400f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "《破碎像素地牢》原版由 _Evan Debenham_ 开源维护，采用 GPL-3.0-or-later 许可。\n\n" +
            "本项目为使用 Godot 4.7.2 .NET 与 GFramework 实现的桌面端复刻工程，完整保留原作者版权与资源出处。欢迎向原版作者致敬与支持！",
            16));
        AddChild(modal);
    }

    private void OnRankingsPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("排行榜", SpdIconType.Rankings, width: 520f, maxHeight: 340f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("目前为止还没有已经结束的游戏。", 18, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center));
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "排行榜数据将在 _M2 完整可玩闭环与持久化存档_ 接入后自动记录每局英雄、深度与胜负。",
            15,
            SpdUiAtlas.DimGrey));
        AddChild(modal);
    }

    private void OnJournalPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("日志", SpdIconType.Journal, width: 560f, maxHeight: 380f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_冒险指南_：探索下水道、寻找楼梯、合理利用门后伏击与视野遮挡。\n\n" +
            "_图鉴与徽章_：将在 M3 物品识别与 M4–M5 内容族落地后逐步解锁。",
            16));
        AddChild(modal);
    }

    private void OnNewsPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("开发动态与内置工具", SpdIconType.News, width: 580f, maxHeight: 430f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_M1 核心内核 + M2 首个可玩下水道闭环已上线_\n" +
            "- 纯规则内核：Java48+MX3 兼容随机、反向 BFS 寻路、八象限阴影投射 FOV、Actor 时间线调度、单局串行会话与确定性下水道 1–5 层生成。\n" +
            "- 桌面端实景玩法：双层 `tiles_sewers.png` 地形/墙顶遮挡与动态积水、战争迷雾、鼠/蛇/豺狼 AI 与突袭战斗、露珠水袋/治疗药水/口粮拾取与使用、上下楼往返与阵亡重开。",
            15));

        var toolsRow = new HBoxContainer();
        toolsRow.AddThemeConstantOverride("separation", 10);
        modal.Body.AddChild(toolsRow);

        var previewBtn = SpdUiAtlas.CreateStyledButton("打开 A-002 素材验收台", SpdIconType.Magnify, SpdChromeType.GreyButtonTr, fontSize: 16);
        previewBtn.CustomMinimumSize = new Vector2(0f, 44f);
        previewBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        previewBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.AssetPreviewPagePath);
        };
        toolsRow.AddChild(previewBtn);

        var m0Btn = SpdUiAtlas.CreateStyledButton("打开 M0 工程状态页", SpdIconType.Data, SpdChromeType.GreyButtonTr, fontSize: 16);
        m0Btn.CustomMinimumSize = new Vector2(0f, 44f);
        m0Btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        m0Btn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.ProjectPagePath);
        };
        toolsRow.AddChild(m0Btn);

        AddChild(modal);
    }

    private void OnChangesPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("更新记录", SpdIconType.Changes, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_M2 下水道可玩闭环 + A-003 / M1-06（当前）_\n" +
            "- 接入 A-003 下水道双层图集规则、M1-06 确定性下水道生成（1–5 层、房间环路、暗门、积水、高草、楼梯与怪物/道具投放）。\n" +
            "- 接入 `DungeonGameplaySystem` 与 `SpdDungeonCanvas` 实景探索、自动寻路、突袭近战、鼠/蛇/豺狼 AI、消耗品快捷栏与原版音效。\n\n" +
            "_桌面端 UI 与 M1 核心底座（已验证 66/66 托管测试）_\n" +
            "- 原版桌面端 TitlePage / HeroSelectPage / DungeonPage HUD 与九宫格\n" +
            "- M1-01..05 会话契约、兼容随机、网格寻路、Actor 时间线与八象限 FOV\n\n" +
            "_参考基线_：Shattered Pixel Dungeon v4.0.3 (commit 0fbf411d)。",
            15));
        AddChild(modal);
    }

    private void OnAboutPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("关于", SpdIconType.Shpx, width: 580f, maxHeight: 420f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "_My Shattered Pixel Dungeon_（Godot 4.7.2 .NET + GFramework 复刻）\n\n" +
            "_原版版权与许可_\n" +
            "- Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya\n" +
            "- Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham\n" +
            "- 上游算法与素材依据 GNU GPL v3.0 or later 保留署名与许可。\n\n" +
            "_字体_\n" +
            "- Ark Pixel Font 12px（TakWolf，SIL Open Font License 1.1）。",
            15));
        AddChild(modal);
    }
}
