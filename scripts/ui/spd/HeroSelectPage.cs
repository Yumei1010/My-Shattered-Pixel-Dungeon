using System.Globalization;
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

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 复刻原版桌面端 HeroSelectScene.java 横屏布局：
/// 左侧 1/3 为六职业 3×2 像素立绘按钮、名称/详情按钮、高亮短简介与开始/种子选项；
/// 右侧 2/3 为全幅职业原画与平滑左渐变；点击“开始”走真实 BeginRunInitializationCommand。
/// </summary>
[Log]
[ContextAware]
public partial class HeroSelectPage : Control
{
    private TextureRect _splashRect = null!;
    private Control _uiLayer = null!;
    private Label _heroNameLabel = null!;
    private RichTextLabel _heroDescLabel = null!;
    private Label _seedHintLabel = null!;
    private Button _startButton = null!;
    private Button _infoButton = null!;
    private Button _optionsButton = null!;

    private readonly List<(SpdHeroDefinition Hero, Button Button, TextureRect Portrait)> _heroButtons = [];
    private SpdHeroDefinition _selectedHero = SpdHeroCatalog.Default;
    private float _splashFlash = 1.0f;
    private bool _uiHidden;
    private bool _initialized;
    private RequestId? _pendingStartRequestId;

    public override async void _Ready()
    {
        try
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;
            _selectedHero = SpdSessionNavigation.SelectedHero;

            BuildVisualTree();
            SelectHero(_selectedHero, playFlash: false);

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            this.RegisterEvent<RunRequestResultEvent>(OnRunRequestResult).UnRegisterWhenNodeExitTree(this);
            _initialized = true;
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize HeroSelectPage: {exception}");
        }
    }

    public override void _Process(double delta)
    {
        if (_splashFlash > 1.0f)
        {
            _splashFlash = MathF.Max(1.0f, _splashFlash - (float)delta * 1.4f);
            _splashRect.Modulate = new Color(_splashFlash, _splashFlash, _splashFlash, 1f);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_uiHidden && @event is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true })
        {
            SetUiHidden(false);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            // 若当前存在模态弹窗，交由模态窗自身处理 Esc。
            if (GetChildren().Any(c => c is SpdChromeWindow))
                return;

            GetViewport().SetInputAsHandled();
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
        }
    }

    private void BuildVisualTree()
    {
        var baseDark = new ColorRect
        {
            Color = new Color(0.08f, 0.085f, 0.10f, 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        baseDark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(baseDark);

        // 右侧全高职业原画（原图 800x450 等比缩放到 1067x600 并右移留出左侧 1/3 空间）
        _splashRect = new TextureRect
        {
            Name = "HeroSplash",
            TextureFilter = TextureFilterEnum.Linear,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Position = new Vector2(180f, 0f),
            Size = new Vector2(780f, 600f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_splashRect);

        // 左侧平滑黑色渐变遮罩（复刻 HeroSelectScene.fadeLeft）
        var gradient = new Gradient();
        gradient.SetOffset(0, 0.0f);
        gradient.SetColor(0, new Color(0.03f, 0.035f, 0.045f, 1.0f));
        gradient.SetOffset(1, 1.0f);
        gradient.SetColor(1, new Color(0.03f, 0.035f, 0.045f, 0.0f));
        gradient.AddPoint(0.56f, new Color(0.03f, 0.035f, 0.045f, 0.96f));
        gradient.AddPoint(0.76f, new Color(0.03f, 0.035f, 0.045f, 0.55f));

        var fadeTex = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 540,
            Height = 4,
            FillFrom = new Vector2(0f, 0.5f),
            FillTo = new Vector2(1f, 0.5f)
        };
        var fadeLeft = new TextureRect
        {
            Name = "FadeLeft",
            Texture = fadeTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(0f, 0f),
            Size = new Vector2(540f, 600f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(fadeLeft);

        _uiLayer = new Control { Name = "UiLayer" };
        _uiLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_uiLayer);

        const float leftAreaW = 340f;

        // 顶部金色标题
        var title = SpdUiAtlas.CreatePixelLabel("选择一位英雄", 26, SpdUiAtlas.TitleGold, HorizontalAlignment.Center);
        title.Name = "TitleLabel";
        title.Position = new Vector2(0f, 28f);
        title.Size = new Vector2(leftAreaW, 34f);
        _uiLayer.AddChild(title);

        // 3×2 六职业按钮网格
        const float cellW = 92f;
        const float cellH = 74f;
        const float cellGap = 8f;
        const float gridW = cellW * 3f + cellGap * 2f;
        const float gridLeft = (leftAreaW - gridW) * 0.5f;
        const float gridTop = 78f;

        for (var i = 0; i < SpdHeroCatalog.All.Count; i++)
        {
            var hero = SpdHeroCatalog.All[i];
            var col = i % 3;
            var row = i / 3;

            var btn = new Button
            {
                Name = $"HeroBtn_{hero.Id}",
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                TextureFilter = TextureFilterEnum.Nearest,
                TooltipText = hero.TitleZh,
                Position = new Vector2(gridLeft + col * (cellW + cellGap), gridTop + row * (cellH + cellGap)),
                Size = new Vector2(cellW, cellH)
            };

            var portrait = new TextureRect
            {
                Texture = SpdHeroCatalog.GetSelectPortrait(hero),
                TextureFilter = TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = new Vector2(36f, 45f),
                Position = new Vector2((cellW - 36f) * 0.5f, (cellH - 45f) * 0.5f),
                MouseFilter = MouseFilterEnum.Ignore
            };
            btn.AddChild(portrait);

            var captured = hero;
            btn.Pressed += () => OnHeroButtonPressed(captured);
            _uiLayer.AddChild(btn);
            _heroButtons.Add((hero, btn, portrait));
        }

        // 英雄名称 + 详情图标按钮
        var nameRow = new HBoxContainer
        {
            Name = "HeroNameRow",
            Alignment = BoxContainer.AlignmentMode.Center,
            Position = new Vector2(18f, 248f),
            Size = new Vector2(leftAreaW - 36f, 40f)
        };
        nameRow.AddThemeConstantOverride("separation", 8);
        _uiLayer.AddChild(nameRow);

        _heroNameLabel = SpdUiAtlas.CreatePixelLabel("战士", 24, SpdUiAtlas.TitleGold, HorizontalAlignment.Center);
        _heroNameLabel.Name = "HeroNameLabel";
        _heroNameLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        nameRow.AddChild(_heroNameLabel);

        _infoButton = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Info, "英雄详情与初始装备", iconScale: 2, chrome: SpdChromeType.GreyButtonTr);
        _infoButton.Name = "HeroInfoButton";
        _infoButton.Pressed += OnInfoPressed;
        nameRow.AddChild(_infoButton);

        // 高亮短简介
        _heroDescLabel = SpdUiAtlas.CreatePixelRichText(string.Empty, 16, SpdUiAtlas.BodyWhite);
        _heroDescLabel.Name = "HeroDescLabel";
        _heroDescLabel.Position = new Vector2(28f, 300f);
        _heroDescLabel.Size = new Vector2(leftAreaW - 56f, 180f);
        _heroDescLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _uiLayer.AddChild(_heroDescLabel);

        // 底部动作条：[隐藏UI] [开始] [选项/种子]
        var actionRow = new HBoxContainer
        {
            Name = "ActionRow",
            Alignment = BoxContainer.AlignmentMode.Center,
            Position = new Vector2(16f, 496f),
            Size = new Vector2(leftAreaW - 32f, 56f)
        };
        actionRow.AddThemeConstantOverride("separation", 8);
        _uiLayer.AddChild(actionRow);

        var btnFade = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Chevron, "隐藏界面欣赏立绘（任意点击恢复）", iconScale: 2, chrome: SpdChromeType.GreyButtonTr);
        btnFade.Name = "FadeButton";
        btnFade.CustomMinimumSize = new Vector2(48f, 54f);
        btnFade.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            SetUiHidden(true);
        };
        actionRow.AddChild(btnFade);

        _startButton = SpdUiAtlas.CreateStyledButton("开始", SpdIconType.Enter, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 22, iconScale: 2, chromeScale: 3);
        _startButton.Name = "StartButton";
        _startButton.CustomMinimumSize = new Vector2(166f, 54f);
        _startButton.Pressed += OnStartPressed;
        actionRow.AddChild(_startButton);

        _optionsButton = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Prefs, "游戏选项（自定义种子）", iconScale: 2, chrome: SpdChromeType.GreyButtonTr);
        _optionsButton.Name = "OptionsButton";
        _optionsButton.CustomMinimumSize = new Vector2(48f, 54f);
        _optionsButton.Pressed += OnOptionsPressed;
        actionRow.AddChild(_optionsButton);

        // 自定义种子/状态提示
        _seedHintLabel = SpdUiAtlas.CreatePixelLabel(string.Empty, 14, SpdUiAtlas.MutedGrey, HorizontalAlignment.Center);
        _seedHintLabel.Name = "SeedHintLabel";
        _seedHintLabel.Position = new Vector2(16f, 562f);
        _seedHintLabel.Size = new Vector2(leftAreaW - 32f, 24f);
        _uiLayer.AddChild(_seedHintLabel);
        RefreshSeedHint();

        // 右上角返回标题页按钮
        var btnExit = SpdUiAtlas.CreateIconOnlyButton(SpdIconType.Exit, "返回标题页 (Esc)", iconScale: 3);
        btnExit.Name = "BackButton";
        btnExit.Position = new Vector2(960f - btnExit.CustomMinimumSize.X - 8f, 8f);
        btnExit.Size = btnExit.CustomMinimumSize;
        btnExit.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
        };
        _uiLayer.AddChild(btnExit);
    }

    private void OnHeroButtonPressed(SpdHeroDefinition hero)
    {
        SpdUiAudio.PlayClick(this);
        if (hero.Id == _selectedHero.Id)
        {
            OnInfoPressed();
            return;
        }

        SelectHero(hero, playFlash: true);
    }

    private void SelectHero(SpdHeroDefinition hero, bool playFlash)
    {
        _selectedHero = hero;
        SpdSessionNavigation.SelectedHero = hero;

        var splash = GD.Load<Texture2D>(hero.SplashPath);
        _splashRect.Texture = splash;
        _splashFlash = playFlash ? 1.38f : 1.0f;
        _splashRect.Modulate = new Color(_splashFlash, _splashFlash, _splashFlash, 1f);

        _heroNameLabel.Text = hero.TitleZh;
        _heroDescLabel.Text = $"[center]{SpdUiAtlas.FormatSpdMarkupToBbcode(hero.ShortDescMarkup)}[/center]";

        foreach (var (item, btn, portrait) in _heroButtons)
        {
            var selected = item.Id == hero.Id;
            var normal = SpdUiAtlas.CreateChromeStyle(
                selected ? SpdChromeType.WindowSilver : SpdChromeType.GreyButtonTr,
                pixelScale: 2,
                modulate: selected ? new Color(1.15f, 1.12f, 0.92f, 1f) : new Color(0.88f, 0.88f, 0.88f, 0.92f),
                contentMarginX: 4f,
                contentMarginY: 4f);
            var hover = SpdUiAtlas.CreateChromeStyle(
                selected ? SpdChromeType.WindowSilver : SpdChromeType.GreyButtonTr,
                pixelScale: 2,
                modulate: new Color(1.2f, 1.2f, 1.05f, 1f),
                contentMarginX: 4f,
                contentMarginY: 4f);
            btn.AddThemeStyleboxOverride("normal", normal);
            btn.AddThemeStyleboxOverride("hover", hover);
            btn.AddThemeStyleboxOverride("pressed", hover);
            portrait.Modulate = selected ? Colors.White : new Color(0.58f, 0.58f, 0.60f, 1f);
        }
    }

    private void OnInfoPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create($"{_selectedHero.TitleZh} · 职业详情", SpdIconType.Info, width: 560f, maxHeight: 430f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(_selectedHero.FullDescMarkup, 16));
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel(
            $"初始属性：生命 {_selectedHero.MaxHp}/{_selectedHero.MaxHp}  ·  力量 {_selectedHero.Strength}  ·  武器 {_selectedHero.StartingWeaponZh}",
            15,
            SpdUiAtlas.TitleGold));
        AddChild(modal);
    }

    private void OnOptionsPressed()
    {
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create("游戏选项 · 自定义种子", SpdIconType.Seed, width: 520f, maxHeight: 330f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            "输入自定义种子（支持任意 64 位整数或文本代码）；留空则按单局 _RunId_ 自动派生确定种子。",
            15,
            SpdUiAtlas.MutedGrey));

        var input = new LineEdit
        {
            Name = "CustomSeedEdit",
            Text = SpdSessionNavigation.CustomSeedInput,
            PlaceholderText = "例如：20250101 或 SPD-SEWER",
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        input.AddThemeFontOverride("font", SpdUiAtlas.PixelFont);
        input.AddThemeFontSizeOverride("font_size", 18);
        modal.Body.AddChild(input);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        modal.Body.AddChild(row);

        var applyBtn = SpdUiAtlas.CreateStyledButton("设置", SpdIconType.Seed, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 18);
        applyBtn.Name = "ApplySeedButton";
        applyBtn.CustomMinimumSize = new Vector2(0f, 44f);
        applyBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        applyBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            SpdSessionNavigation.CustomSeedInput = input.Text.Trim();
            RefreshSeedHint();
            modal.Close();
        };
        row.AddChild(applyBtn);

        var clearBtn = SpdUiAtlas.CreateStyledButton("清除", SpdIconType.Close, SpdChromeType.GreyButtonTr, fontSize: 18);
        clearBtn.Name = "ClearSeedButton";
        clearBtn.CustomMinimumSize = new Vector2(0f, 44f);
        clearBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        clearBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            SpdSessionNavigation.CustomSeedInput = string.Empty;
            RefreshSeedHint();
            modal.Close();
        };
        row.AddChild(clearBtn);

        AddChild(modal);
    }

    private void OnStartPressed()
    {
        if (!_initialized || _pendingStartRequestId.HasValue)
            return;

        SpdUiAudio.PlayClick(this);
        _startButton.Disabled = true;
        _seedHintLabel.Text = "正在初始化单局会话...";

        var parsedSeed = ParseOptionalSeed(SpdSessionNavigation.CustomSeedInput);
        SpdSessionNavigation.LastStartedSeed = parsedSeed;

        var requestId = RequestId.NewId();
        _pendingStartRequestId = requestId;
        this.SendCommandDetached(new BeginRunInitializationCommand(requestId, rawRunSeed: parsedSeed), _log);
    }

    private void OnRunRequestResult(RunRequestResultEvent message)
    {
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;
            if (_pendingStartRequestId is not { } expected || message.RequestId != expected)
                return;

            _pendingStartRequestId = null;
            if (message.Status == RunRequestStatus.Accepted)
            {
                GetTree().ChangeSceneToFile(SpdSessionNavigation.DungeonPagePath);
                return;
            }

            _startButton.Disabled = false;
            _seedHintLabel.Text = $"开局请求被拒绝：{message.ReasonCode}";
        }).CallDeferred();
    }

    private void RefreshSeedHint()
    {
        if (string.IsNullOrWhiteSpace(SpdSessionNavigation.CustomSeedInput))
        {
            _seedHintLabel.Text = "随机种子：默认（单局自动生成）";
            _optionsButton.Modulate = Colors.White;
        }
        else
        {
            _seedHintLabel.Text = $"自定义种子：{SpdSessionNavigation.CustomSeedInput}";
            _optionsButton.Modulate = new Color(0.75f, 1.2f, 0.75f, 1f);
        }
    }

    private void SetUiHidden(bool hidden)
    {
        _uiHidden = hidden;
        _uiLayer.Visible = !hidden;
    }

    private static long? ParseOptionalSeed(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric))
            return numeric;

        // 确定性 FNV-1a 64-bit 文本种子哈希（避免 .NET String.GetHashCode 跨进程随机化）。
        unchecked
        {
            var hash = 14695981039346656037UL;
            foreach (var ch in raw)
            {
                hash ^= ch;
                hash *= 1099511628211UL;
            }
            return (long)hash;
        }
    }
}
