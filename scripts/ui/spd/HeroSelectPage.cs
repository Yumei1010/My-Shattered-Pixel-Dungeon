using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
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
            MenuDisplay.ApplyBrightness(this);
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TextureFilter = TextureFilterEnum.Nearest;
            _selectedHero = SpdSessionNavigation.SelectedHero;

            BuildVisualTree();
            if (SpdSessionNavigation.PreselectHero)
            {
                SpdSessionNavigation.PreselectHero = false;
                SelectHero(_selectedHero, false);
            }
            LayoutHero();

            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree())
                return;

            GameEntryPoint.Architecture.Events.Subscribe<RunRequestResultEvent>(OnRunRequestResult).DisposeWhenNodeExits(this);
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

    private Vector2I _savedViewport;
    private Control _selection = null!;
    private Panel _options = null!;
    private TextureRect _shade = null!;
    private Button _exit = null!;
    private Label _heading = null!;
    private Tween? _fade;
    private float _splashLeft;
    private bool _hasSelection;

    public override void _EnterTree()
    {
        _savedViewport = GetWindow().ContentScaleSize;
        if (!SpdUiAudio.IsHeadless) GetWindow().ContentScaleSize = Vector2I.Zero;
    }

    public override void _ExitTree()
    {
        Resized -= LayoutHero;
        _fade?.Kill();
        GetWindow().ContentScaleSize = _savedViewport;
    }

    public override void _Input(InputEvent e)
    {
        // 恢复时控件已经可命中，淡入完成前吞掉双击的第二次输入。
        if (_pendingStartRequestId.HasValue || (!_uiHidden && _fade?.IsRunning() == true))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_uiHidden) return;
        GetViewport().SetInputAsHandled();
        if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right }
            or InputEventScreenTouch { Pressed: false }
            or InputEventKey { Pressed: true, Echo: false }) SetUiHidden(false);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key ||
            GetChildren().Any(c => c is MenuLayer or SpdChromeWindow)) return;
        if (DesktopBindings.Resolve(key.Keycode) == Key.H && _hasSelection)
        {
            GetViewport().SetInputAsHandled();
            OnInfoPressed();
            return;
        }
        if (!MenuLayer.IsBack(key, GetViewport())) return;
        GetViewport().SetInputAsHandled();
        if (_options.Visible) _options.Hide();
        else Back();
    }

    private void Back()
    {
        if (!SpdSessionNavigation.Tutorial && !_pendingStartRequestId.HasValue) GetTree().ChangeSceneToFile(SpdSessionNavigation.TitlePagePath);
    }

    private void BuildVisualTree()
    {
        _splashRect = GetNode<TextureRect>("HeroSplash");
        _shade = GetNode<TextureRect>("HeroShade");
        _uiLayer = new Control { Name = "HeroControls" };
        AddChild(_uiLayer);
        _heading = Text(_uiLayer, T("scenes.heroselectscene.title"), 0, 0, 120, 15, 11, SpdUiAtlas.TitleGold);
        _exit = Btn(_uiLayer, "ExitButton", "", 0, 0, 20, 20, Back, "");
        _exit.Visible = !SpdSessionNavigation.Tutorial;
        Art(_exit, "exit", 2, 2, 16);
        foreach (var hero in SpdHeroCatalog.All)
        {
            var b = Btn(_uiLayer, "HeroBtn_" + hero.Id, "", 0, 0, 35, 30, () => OnHeroButtonPressed(hero));
            b.TooltipText = T("actors.hero.heroclass." + hero.Id);
            var portrait = Put(b, new TextureRect { Texture = SpdHeroCatalog.GetSelectPortrait(hero), MouseFilter = MouseFilterEnum.Ignore }, 12, 8, 12, 15);
            portrait.Modulate = PortraitColor(hero);
            _heroButtons.Add((hero, b, portrait));
        }
        _selection = Put(_uiLayer, new Control { Visible = false, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 120, 160);
        _heroNameLabel = Text(_selection, "", 19, 0, 60, 14, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Right);
        _heroNameLabel.Name = "HeroNameLabel";
        _infoButton = Btn(_selection, "HeroInfoButton", "", 81, 0, 14, 14, OnInfoPressed, "");
        Art(_infoButton, "info", 1, 1, 12);
        _heroDescLabel = Rich(_selection, "");
        _heroDescLabel.Position = new(5, 15);
        _heroDescLabel.Size = new(110, 30);
        _startButton = Btn(_selection, "StartButton", "", 36, 0, 48, 21, OnStartPressed);
        Art(_startButton, "enter", 5, 3, 15);
        Text(_startButton, T("scenes.heroselectscene.start"), 21, 0, 26, 21, 9, SpdUiAtlas.TitleGold);
        var hide = Btn(_selection, "HideHeroUi", "", 16, 0, 20, 21, () => SetUiHidden(true), "");
        var arrow = Art(hide, "chevron", 4, 4, 12);
        arrow.PivotOffset = new(6, 6);
        arrow.RotationDegrees = -90;
        _optionsButton = Btn(_selection, "OptionsButton", "", 84, 0, 20, 21, () => _options.Visible = !_options.Visible, "");
        _optionsButton.Visible = !SpdSessionNavigation.Tutorial;
        Art(_optionsButton, "prefs", 4, 4, 12);
        _seedHintLabel = Text(_selection, "", 0, 0, 120, 10, 6);
        _seedHintLabel.Name = "SeedHintLabel";
        _options = Box(_selection, "toast_tr_heavy", 116, 0, 78, 85);
        _options.Hide();
        void Option(int i, string name, string icon, string label, Action? action)
        {
            var b = Btn(_options, name, "", 4, 3 + i * 16, 70, 15, action, "");
            Art(b, icon, 2, 1, 13);
            Text(b, label, 17, 0, 53, 15, 6, null, HorizontalAlignment.Left);
            if (i > 0) Put(_options, new ColorRect { Color = Colors.Black }, 4, 2 + i * 16, 70, 1);
        }
        Option(0, "SeedOption", "seed", T("scenes.heroselectscene.custom_seed"), () => { _options.Hide(); OnOptionsPressed(); });
        Option(1, "DailyOption", "calendar", T("scenes.heroselectscene.daily"), null);
        Option(2, "ChallengeOption", "challenge_grey", T("windows.wndgame.challenges"), null);
        Option(3, "RandomOption", "shuffle", T("scenes.heroselectscene.randomize"), () =>
        {
            _options.Hide();
            var available = SpdHeroCatalog.All.Where(h => SpdSessionNavigation.Unlocked(h.Id)).ToArray();
            SelectHero(available[Random.Shared.Next(available.Length)], true);
        });
        Option(4, "RenameOption", "items/scroll_isaz", Local("重命名英雄", "重新命名英雄", "Rename Hero"), null);
        Resized += LayoutHero;
        RefreshSeedHint();
    }

    private void LayoutHero()
    {
        int z = Zoom(Size);
        SpdTypography.SetTextZoom(z);
        var s = Size / z;
        _uiLayer.Scale = Vector2.One * z;
        _uiLayer.Size = s;
        float cx = Math.Max(60, s.X / 6);
        float y = Math.Clamp(s.Y / 2 - 62, 18, Math.Max(18, s.Y - 157));
        _heading.Position = new(Math.Max(0, cx - 60), Math.Max(0, (s.Y - 305) / 2));
        _exit.Position = new(s.X - 20, 0);
        for (int i = 0; i < _heroButtons.Count; i++)
            _heroButtons[i].Button.Position = new(Mathf.Round(cx - 52 + i % 3 * 36), Mathf.Round(y + i / 3 * 31));
        _selection.Position = new(cx - 60, y + 63);
        float bottom = s.Y - Math.Clamp((s.Y - 305) / 2, 9, 60) - 22 - _selection.Position.Y;
        foreach (var b in new[] { _startButton, _optionsButton, _selection.GetNode<Button>("HideHeroUi") })
            b.Position = new(b.Position.X, bottom);
        _options.Position = new(116, bottom - 87);
        _seedHintLabel.Position = new(0, bottom - 11);
        // 立绘按画幅裁切，遮罩单独覆盖控件列。
        _splashLeft = Mathf.Max(0, Size.X * 2 / 3 - Size.Y * 8 / 9);
        _splashRect.Position = new(_uiHidden ? 0 : _splashLeft, 0);
        _splashRect.Size = new(_uiHidden ? Size.X : Math.Max(Size.X - _splashLeft, Size.Y * 16 / 9), Size.Y);
        float edge = Math.Max(_splashLeft, (_heroButtons.Max(h => h.Button.GetRect().End.X) + 3) * z);
        float width = Math.Min(Size.X, edge + Math.Clamp(Size.X / 24, 14 * z, 30 * z));
        _shade.OffsetRight = width;
        ((GradientTexture2D)_shade.Texture).FillFrom = new(Math.Min(.98f, edge / width), 0);
    }

    private Color PortraitColor(SpdHeroDefinition hero) => !SpdSessionNavigation.Unlocked(hero.Id)
        ? Colors.White.Darkened(.76f) : _hasSelection && _selectedHero != hero ? Colors.White.Darkened(.52f) : Colors.White;

    private void OnHeroButtonPressed(SpdHeroDefinition hero)
    {
        if (!SpdSessionNavigation.Unlocked(hero.Id))
        {
            _options.Hide();
            var key = "actors.hero.heroclass." + hero.Id;
            MenuLayer.Open(this).Message(T(key + "_desc_short") + "\n\n" + T(key + "_unlock"));
            return;
        }
        if (_hasSelection && hero.Id == _selectedHero.Id) OnInfoPressed();
        else SelectHero(hero, true);
    }

    private void SelectHero(SpdHeroDefinition hero, bool playFlash)
    {
        _options.Hide();
        _hasSelection = true;
        _selection.Show();
        _selectedHero = SpdSessionNavigation.SelectedHero = hero;
        _splashRect.Texture = GD.Load<Texture2D>(hero.SplashPath);
        _splashFlash = playFlash ? 1.38f : 1;
        var key = "actors.hero.heroclass." + hero.Id;
        _heroNameLabel.Text = T(key);
        var width = MathF.Ceiling(_heroNameLabel.GetThemeFont("font").GetStringSize(_heroNameLabel.Text, fontSize: 9).X) + 2;
        _heroNameLabel.Position = new(Mathf.Round((120 - width - _infoButton.Size.X) / 2), 0);
        _heroNameLabel.Size = new(width, 14);
        _heroNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _infoButton.Position = new(_heroNameLabel.GetRect().End.X, 0);
        _heroDescLabel.Text = "[center]" + SpdUiAtlas.FormatSpdMarkupToBbcode(T(key + "_desc_short")) + "[/center]";
        foreach (var (item, _, portrait) in _heroButtons) portrait.Modulate = PortraitColor(item);
    }

    private void OnInfoPressed()
    {
        _options.Hide();
        HeroPreview.Open(this, _selectedHero.Id);
    }

    private void OnOptionsPressed()
    {
        if (!SpdSessionNavigation.Progress.Has(cqrs.persistence.PlayerBadges.Victory))
        {
            MenuLayer.Open(this).Detail(T("scenes.heroselectscene.custom_seed"), "seed",
                T("scenes.heroselectscene.custom_seed_nowin"));
            return;
        }
        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create(T("scenes.heroselectscene.custom_seed_title"), SpdIconType.Seed, width: 520f, maxHeight: 330f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelRichText(
            Local("输入 64 位整数或文本作为种子，留空则自动生成。",
                "輸入 64 位元整數或文字作為種子，留空則自動產生。",
                "Enter a 64-bit integer or text. Leave this blank to generate a seed."),
            15,
            SpdUiAtlas.MutedGrey));

        var input = new LineEdit
        {
            Name = "CustomSeedEdit",
            MaxLength = DungeonSeed.MaxTextLength,
            Text = SpdSessionNavigation.CustomSeedInput,
            PlaceholderText = Local("例如：20250101 或 SPD-SEWER", "例如：20250101 或 SPD-SEWER", "Example: 20250101 or SPD-SEWER"),
            CustomMinimumSize = new Vector2(0f, 40f)
        };
        input.AddThemeFontOverride("font", SpdTypography.Text);
        input.AddThemeFontSizeOverride("font_size", 18);
        modal.Body.AddChild(input);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        modal.Body.AddChild(row);

        var applyBtn = SpdUiAtlas.CreateStyledButton(T("scenes.heroselectscene.custom_seed_set"), SpdIconType.Seed, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 18);
        applyBtn.Name = "ApplySeedButton";
        applyBtn.CustomMinimumSize = new Vector2(0f, 44f);
        applyBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        applyBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            var parsed = DungeonSeed.Parse(input.Text.Trim(), out var formatted);
            if (parsed is { } value && SpdSessionNavigation.ActiveNaturalSeeds.Contains(value))
            {
                MenuLayer.Open(this).Detail(T("scenes.heroselectscene.custom_seed_title"), "warning",
                    T("scenes.heroselectscene.custom_seed_duplicate"));
                return;
            }
            SpdSessionNavigation.CustomSeedInput = formatted;
            RefreshSeedHint();
            modal.Close();
        };
        row.AddChild(applyBtn);

        var clearBtn = SpdUiAtlas.CreateStyledButton(T("scenes.heroselectscene.custom_seed_clear"), SpdIconType.Close, SpdChromeType.GreyButtonTr, fontSize: 18);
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
        if (!_hasSelection || !_initialized || _pendingStartRequestId.HasValue || _uiHidden ||
            GetChildren().Any(c => c is MenuLayer or SpdChromeWindow))
            return;

        SpdUiAudio.PlayClick(this);
        _options.Hide();
        _startButton.Disabled = true;
        _seedHintLabel.Text = Local("正在开始游戏…", "正在開始遊戲…", "Starting…");

        var parsedSeed = DungeonSeed.Parse(SpdSessionNavigation.CustomSeedInput, out _);
        SpdSessionNavigation.LastStartedSeed = parsedSeed;

        var requestId = RequestId.NewId();
        _pendingStartRequestId = requestId;
        this.SendCommandDetached(new BeginRunInitializationCommand(requestId, rawRunSeed: parsedSeed));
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
                if (DesktopPreferences.RankingSeed.HasValue)
                {
                    DesktopPreferences.RankingSeed = null;
                    DesktopPreferences.Save();
                }
                GetTree().ChangeSceneToPacked(SpdSessionNavigation.DungeonScene);
                return;
            }

            _startButton.Disabled = false;
            _seedHintLabel.Text = Local("开局请求被拒绝：", "開局請求被拒絕：", "Cannot start: ") + message.ReasonCode;
        }).CallDeferred();
    }

    private void RefreshSeedHint()
    {
        if (string.IsNullOrWhiteSpace(SpdSessionNavigation.CustomSeedInput))
        {
            _seedHintLabel.Text = string.Empty;
            _optionsButton.Modulate = Colors.White;
        }
        else
        {
            _seedHintLabel.Text = T("scenes.heroselectscene.custom_seed") + " " + SpdSessionNavigation.CustomSeedInput;
            _optionsButton.Modulate = new Color(0.75f, 1.2f, 0.75f, 1f);
        }
    }

    private void SetUiHidden(bool hidden)
    {
        _uiHidden = hidden;
        _options.Hide();
        _fade?.Kill();
        _fade = CreateTween().SetParallel();
        _fade.TweenProperty(_uiLayer, "modulate:a", hidden ? 0f : 1f, .5);
        _fade.TweenProperty(_shade, "modulate:a", hidden ? 0f : 1f, .5);
        _fade.TweenProperty(_splashRect, "position:x", hidden ? 0f : _splashLeft, .5);
        _fade.TweenProperty(_splashRect, "size:x", hidden ? Size.X : Math.Max(Size.X - _splashLeft, Size.Y * 16 / 9), .5);
    }
}
