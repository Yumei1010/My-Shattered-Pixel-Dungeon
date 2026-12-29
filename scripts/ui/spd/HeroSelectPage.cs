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
    private TextureRect _seedIcon = null!;
    private TextureRect _optionsIcon = null!;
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
        Back();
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
        _heading = Text(_uiLayer, T("scenes.heroselectscene.title"), 0, 0, 120, 15, 12, SpdUiAtlas.TitleGold,
            font: SpdTypography.DialogFont(12));
        _heading.Name = "HeroSelectTitle";
        _exit = Btn(_uiLayer, "ExitButton", "", 0, 0, 20, 20, Back, "");
        _exit.Visible = !SpdSessionNavigation.Tutorial;
        Art(_exit, "exit", 2, 2, 16);
        foreach (var hero in SpdHeroCatalog.All)
        {
            var b = Btn(_uiLayer, "HeroBtn_" + hero.Id, "", 0, 0, 35, 30, () => OnHeroButtonPressed(hero));
            b.TooltipText = TitleCase(T("actors.hero.heroclass." + hero.Id));
            var portrait = Put(b, new TextureRect { Texture = SpdHeroCatalog.GetSelectPortrait(hero), MouseFilter = MouseFilterEnum.Ignore }, 12, 8, 12, 15);
            portrait.Modulate = PortraitColor(hero);
            _heroButtons.Add((hero, b, portrait));
        }
        _selection = Put(_uiLayer, new Control { Visible = false, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 120, 160);
        var captionFont = SpdTypography.DialogFont(9);
        _heroNameLabel = Text(_selection, "", 19, 0, 60, 14, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Right, captionFont);
        _heroNameLabel.Name = "HeroNameLabel";
        _infoButton = Btn(_selection, "HeroInfoButton", "", 81, 0, 14, 14, OnInfoPressed, "");
        Art(_infoButton, "info", 0, 0, 14);
        _heroDescLabel = Rich(_selection, "");
        _heroDescLabel.Name = "HeroDescription";
        _heroDescLabel.FitContent = false;
        // 英文系统字体的空格比发行版窄，补足词距并让描边留在 80 宽的正文框里。
        if (Language == "eng" && MenuWidgets.SystemFont)
        {
            var text = (FontVariation)MenuWidgets.Font.Duplicate();
            text.SpacingSpace = 1;
            _heroDescLabel.AddThemeFontOverride("normal_font", text);
            _heroDescLabel.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = 1, ContentMarginRight = 1 });
        }
        else if (Language is "zhs" or "zht")
        {
            // 80 宽的简介每行容纳 12 个汉字，两侧预留描边和原版逐字排版的间距。
            _heroDescLabel.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginLeft = 2, ContentMarginRight = 2 });
        }
        _startButton = Btn(_selection, "StartButton", "", 36, 0, 48, 21, OnStartPressed);
        Art(_startButton, "enter", 5, 3, 15);
        Text(_startButton, T("scenes.heroselectscene.start"), 21, 0, 26, 21, 9, SpdUiAtlas.TitleGold, font: captionFont);
        var hide = Btn(_selection, "HideHeroUi", "", 16, 0, 20, 21, () => SetUiHidden(true), "");
        var arrow = Art(hide, "chevron", 4, 4, 12);
        arrow.PivotOffset = new(6, 6);
        arrow.RotationDegrees = -90;
        _optionsButton = Btn(_selection, "OptionsButton", "", 84, 0, 20, 21, () => _options.Visible = !_options.Visible, "");
        _optionsButton.Visible = !SpdSessionNavigation.Tutorial;
        _optionsIcon = Art(_optionsButton, "prefs", 2, 2, 16);
        _seedHintLabel = Text(_selection, "", 0, 0, 120, 10, 6);
        _seedHintLabel.Name = "SeedHintLabel";
        var available = SpdHeroCatalog.All.Where(h => SpdSessionNavigation.Unlocked(h.Id)).ToArray();
        bool victory = SpdSessionNavigation.Progress.Has(cqrs.persistence.PlayerBadges.Victory);
        _options = Box(_selection, "toast_tr_heavy", 106, 0, 58, available.Length > 1 ? 70 : 54);
        _options.Hide();
        TextureRect Option(int i, string name, string icon, string label, Action? action)
        {
            var b = Btn(_options, name, "", 3, 3 + i * 16, 52, 15, action, "");
            var image = Art(b, icon, 0, 1, 13);
            Text(b, label, 15, 0, 37, 15, 6, null, HorizontalAlignment.Left);
            if (i > 0) Put(_options, new ColorRect { Color = Colors.Black }, 3, 2 + i * 16, 52, 1);
            return image;
        }
        _seedIcon = Option(0, "SeedOption", "seed", T("scenes.heroselectscene.custom_seed"), OnOptionsPressed);
        string daily = T("scenes.heroselectscene.daily");
        string challenges = T("windows.wndchallenges.title");
        Option(1, "DailyOption", "calendar", daily, victory ? null :
            () => MenuLayer.Open(this).Detail(daily, "calendar", T("scenes.heroselectscene.daily_nowin")));
        Option(2, "ChallengeOption", "challenge_grey", challenges, victory ? null :
            () => MenuLayer.Open(this).Detail(challenges, "challenge_grey", T("scenes.heroselectscene.challenges_nowin")));
        if (available.Length > 1)
        {
            void Choose() => SelectHero(available[Random.Shared.Next(available.Length)], true);
            Option(3, "RandomOption", "shuffle", T("scenes.heroselectscene.randomize"), () =>
            {
                if (victory) ConfirmRandomHero(Choose);
                else Choose();
            });
        }
        Resized += LayoutHero;
        RefreshSeedHint();
    }

    private void LayoutHero()
    {
        float z = Zoom(Size);
        SpdTypography.SetTextZoom(z);
        var s = Size / z;
        _uiLayer.Scale = Vector2.One * z;
        _uiLayer.Size = s;
        _uiLayer.Position = Vector2.Zero;
        float cx = Math.Max(60, s.X / 6);
        float y = Math.Clamp(s.Y / 2 - 62, 18, Math.Max(18, s.Y - 157));
        float top = Math.Max(10, (s.Y - 300) / 2);
        _heading.Position = new(Math.Max(0, cx - 60), Mathf.Round(top - 3));
        _exit.Position = new(s.X - 20, 0);
        for (int i = 0; i < _heroButtons.Count; i++)
            _heroButtons[i].Button.Position = new(Mathf.Round(cx - 52 + i % 3 * 36), Mathf.Round(y + i / 3 * 31));
        _selection.Position = new(cx - 60, y + 63);
        float bottom = Mathf.Round(s.Y - top - _startButton.Size.Y - _selection.Position.Y);
        foreach (var b in new[] { _startButton, _optionsButton, _selection.GetNode<Button>("HideHeroUi") })
            b.Position = new(b.Position.X, bottom);
        _seedHintLabel.Position = new(0, bottom - 11);
        LayoutHeroDescription();
        // 立绘按画幅裁切，遮罩单独覆盖控件列。
        _splashLeft = Mathf.Max(0, Size.X * 2 / 3 - Size.Y * 8 / 9);
        _splashRect.Position = new(_uiHidden ? 0 : _splashLeft, 0);
        _splashRect.Size = new(_uiHidden ? Size.X : Math.Max(Size.X - _splashLeft, Size.Y * 16 / 9), Size.Y);
        // 渐变覆盖最后一列头像的宽度，超宽窗口仍从立绘的左边缘开始过渡。
        var last = _heroButtons[^1].Button.GetRect();
        float edge = Math.Max(_splashLeft, last.Position.X * z);
        float width = Math.Min(Size.X, edge + last.Size.X * z);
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
        _heroNameLabel.Text = TitleCase(T(key));
        var width = MathF.Ceiling(_heroNameLabel.GetThemeFont("font").GetStringSize(_heroNameLabel.Text, fontSize: 9).X) + 2;
        _heroNameLabel.Position = new(Mathf.Round((120 - width - _infoButton.Size.X) / 2), 0);
        _heroNameLabel.Size = new(width, 14);
        _heroNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _infoButton.Position = new(_heroNameLabel.GetRect().End.X, 0);
        _heroDescLabel.Text = "[center]" + SpdUiAtlas.FormatSpdMarkupToBbcode(T(key + "_desc_short")) + "[/center]";
        LayoutHeroDescription();
        foreach (var (item, _, portrait) in _heroButtons) portrait.Modulate = PortraitColor(item);
    }

    private void OnInfoPressed()
    {
        _options.Hide();
        HeroPreview.Open(this, _selectedHero.Id);
    }

    // 桌面原版的上限按 UTF-16 码元计，LineEdit 按码点计。粘贴时不能截断代理对。
    private static string SeedLine(string text)
    {
        string line = string.Concat(text.Where(c => !char.IsControl(c))).Trim();
        const int limit = DungeonSeed.MaxTextLength;
        if (line.Length <= limit) return line;
        return line[..(char.IsHighSurrogate(line[limit - 1]) ? limit - 1 : limit)];
    }

    private void OnOptionsPressed()
    {
        if (!SpdSessionNavigation.Progress.Has(cqrs.persistence.PlayerBadges.Victory))
        {
            MenuLayer.Open(this).Detail(T("scenes.heroselectscene.custom_seed"), "seed",
                T("scenes.heroselectscene.custom_seed_nowin"));
            return;
        }
        var modal = MenuLayer.Open(this);
        var box = Box(modal.Surface, "window", 0, 0, 228, 80);
        modal.Mount(box);
        const string key = "scenes.heroselectscene.custom_seed_";
        Text(box, T(key + "title"), 6, 5, 216, 12, 9, SpdUiAtlas.TitleGold);
        var description = Rich(box, T(key + "desc"));
        description.Position = new(6, 18);
        description.Size = new(216, 0);
        var row = Put(box, new Control(), 6, 36, 216, 34);
        var input = Put(row, new LineEdit
        {
            Name = "CustomSeedEdit",
            Alignment = HorizontalAlignment.Center,
            MaxLength = DungeonSeed.MaxTextLength,
            Text = SpdSessionNavigation.CustomSeedInput,
        }, 0, 0, 199, 16);
        var style = new StyleBoxFlat { BgColor = Colors.White, BorderColor = Colors.DimGray };
        style.SetBorderWidthAll(1);
        input.AddThemeStyleboxOverride("normal", style);
        input.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        input.AddThemeColorOverride("font_color", Colors.Black);
        input.AddThemeColorOverride("caret_color", Colors.Black);
        input.AddThemeFontOverride("font", SpdTypography.Text);
        input.AddThemeFontSizeOverride("font_size", 8);
        input.CaretColumn = input.Text.Length;

        void Apply(string text)
        {
            if (modal.IsQueuedForDeletion()) return;
            var parsed = DungeonSeed.Parse(SeedLine(text), out var formatted);
            bool duplicate = parsed is { } value && SpdSessionNavigation.ActiveNaturalSeeds.Contains(value);
            SpdSessionNavigation.CustomSeedInput = duplicate ? string.Empty : formatted;
            RefreshSeedHint();
            modal.Close();
            if (duplicate) MenuLayer.Open(this, "DuplicateSeed").Message(T(key + "duplicate"));
        }
        Btn(row, "ApplySeedButton", T(key + "set"), 0, 17, 99, 16, () => Apply(input.Text), "red_button");
        Btn(row, "ClearSeedButton", T(key + "clear"), 100, 17, 99, 16, () => Apply(""), "red_button");
        var copy = Btn(row, "CopySeedButton", "", 200, 0, 16, 16, () => DisplayServer.ClipboardSet(input.Text), "red_button");
        Art(copy, "copy", 2, 2, 12);
        var paste = Btn(row, "PasteSeedButton", "", 200, 17, 16, 16, () =>
        {
            input.GrabFocus();
            input.Text = SeedLine(DisplayServer.ClipboardGet());
            input.CaretColumn = input.Text.Length;
            RefreshCopy();
        }, "red_button");
        Art(paste, "paste", 2, 2, 12);
        void RefreshCopy()
        {
            copy.Disabled = input.Text.Length == 0;
            copy.Modulate = copy.Disabled ? Colors.Gray : Colors.White;
        }
        input.TextChanged += _ => RefreshCopy();
        input.TextSubmitted += Apply;
        RefreshCopy();
        void Fit()
        {
            float height = description.GetContentHeight();
            row.Position = new(6, 20 + height);
            box.Size = new(228, 59 + height);
            box.Position = ((modal.Surface.Size - box.Size) / 2).Round();
        }
        description.MinimumSizeChanged += Fit;
        modal.Surface.Resized += Fit;
        Fit();
        input.GrabFocus();
    }

    private void ConfirmRandomHero(Action choose)
    {
        var modal = MenuLayer.Open(this, "RandomizeHero");
        var box = Box(modal.Surface, "window", 0, 0, 132, 69);
        modal.Mount(box);
        void Center() => box.Position = ((modal.Surface.Size - box.Size) / 2).Round();
        modal.Surface.Resized += Center;
        Center();
        const string key = "scenes.heroselectscene.randomize_";
        bool randomize = true;
        var hero = Btn(box, "RandomizeClass", "", 6, 6, 120, 16, () => { }, "");
        Text(hero, T(key + "hero"), 2, 0, 99, 16, 8, null, HorizontalAlignment.Left);
        var check = Art(hero, "checked", 104, 1, 14);
        hero.Pressed += () =>
        {
            randomize = !randomize;
            check.Texture = GD.Load<Texture2D>("res://resource/art/icons/" + (randomize ? "checked" : "unchecked") + ".tres");
        };
        var challenges = Btn(box, "RandomizeChallenges", "", 6, 26, 120, 16, null, "");
        Text(challenges, T(key + "chals"), 2, 0, 99, 16, 8, null, HorizontalAlignment.Left);
        Art(challenges, "unchecked", 104, 1, 14);
        Btn(box, "RandomizeConfirm", T(key + "confirm"), 6, 47, 59, 16, () =>
        {
            if (modal.IsQueuedForDeletion()) return;
            modal.Close();
            if (randomize) choose();
        }, "red_button");
        Btn(box, "RandomizeCancel", T(key + "cancel"), 67, 47, 59, 16, modal.Close, "red_button");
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
            _optionsIcon.Modulate = _seedIcon.Modulate = Colors.White;
        }
        else
        {
            _seedHintLabel.Text = T("scenes.heroselectscene.custom_seed") + " " + SpdSessionNavigation.CustomSeedInput;
            _optionsIcon.Modulate = _seedIcon.Modulate = new Color(1, 1.5f, .67f);
        }
        LayoutHeroDescription();
    }

    // HeroSelectScene.setSelectedHero 从 80 起排。只有正文挤到按钮或种子提示才加宽。
    private void LayoutHeroDescription()
    {
        if (!_hasSelection) return;
        const int y = 13;
        float limit = (_seedHintLabel.Text.Length == 0 ? _startButton : (Control)_seedHintLabel).Position.Y - y;
        for (int width = 80; width <= 120; width += 10)
        {
            _heroDescLabel.Size = new(width, Math.Max(1, limit));
            int height = _heroDescLabel.GetContentHeight();
            if (height > limit && width < 120) continue;
            _heroDescLabel.Size = new(width, height);
            _heroDescLabel.Position = new((120 - width) / 2, y);
            break;
        }

        // HeroSelectScene 将面板锚在选项按钮的右沿。只在正文或种子实际占用这块区域时让位。
        float top = _optionsButton.Position.Y - 2 - _options.Size.Y;
        float left = _optionsButton.GetRect().End.X;
        var description = _heroDescLabel.GetRect();
        if (description.End.Y > top) left = Math.Max(left, description.End.X + 2);
        if (_seedHintLabel.Text.Length > 0)
        {
            float textWidth = _seedHintLabel.GetThemeFont("font").GetStringSize(_seedHintLabel.Text,
                fontSize: _seedHintLabel.GetThemeFontSize("font_size")).X;
            float right = _seedHintLabel.GetRect().GetCenter().X + Math.Min(textWidth, _seedHintLabel.Size.X) / 2;
            left = Math.Max(left, MathF.Ceiling(right) + 2);
        }
        _options.Position = new(left, top);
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
