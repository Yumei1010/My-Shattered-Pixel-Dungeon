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
    private HeroControlsView _uiLayer = null!;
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
    private TextureRect _shade = null!;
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
        _uiLayer = GetNode<HeroControlsView>("HeroControls");
        var available = SpdHeroCatalog.All.Where(h => SpdSessionNavigation.Unlocked(h.Id)).ToArray();
        bool victory = SpdSessionNavigation.Progress.Has(cqrs.persistence.PlayerBadges.Victory);
        _uiLayer.Bind(SpdSessionNavigation.Tutorial, victory, available.Length > 1);
        _uiLayer.HeroRequested += id => OnHeroButtonPressed(SpdHeroCatalog.All.First(h => h.Id == id));
        _uiLayer.BackRequested += Back;
        _uiLayer.InfoRequested += OnInfoPressed;
        _uiLayer.StartRequested += OnStartPressed;
        _uiLayer.HideUiRequested += () => SetUiHidden(true);
        _uiLayer.SeedRequested += OnOptionsPressed;
        _uiLayer.LockedRequested += (title, icon, message) => MenuLayer.Open(this).Detail(title, icon, message);
        _uiLayer.RandomRequested += () =>
        {
            void Choose() => SelectHero(available[Random.Shared.Next(available.Length)], true);
            if (victory) ConfirmRandomHero(Choose);
            else Choose();
        };
        Resized += LayoutHero;
        RefreshSeedHint();
    }

    private void LayoutHero()
    {
        float z = Zoom(Size);
        SpdTypography.SetTextZoom(z);
        var s = Size / z;
        var last = _uiLayer.Arrange(s, z);
        // 立绘按画幅裁切，遮罩单独覆盖控件列。
        _splashLeft = Mathf.Max(0, Size.X * 2 / 3 - Size.Y * 8 / 9);
        _splashRect.Position = new(_uiHidden ? 0 : _splashLeft, 0);
        _splashRect.Size = new(_uiHidden ? Size.X : Math.Max(Size.X - _splashLeft, Size.Y * 16 / 9), Size.Y);
        // 渐变覆盖最后一列头像的宽度，超宽窗口仍从立绘的左边缘开始过渡。
        float edge = Math.Max(_splashLeft, last.Position.X * z);
        float width = Math.Min(Size.X, edge + last.Size.X * z);
        _shade.OffsetRight = width;
        ((GradientTexture2D)_shade.Texture).FillFrom = new(Math.Min(.98f, edge / width), 0);
    }

    private void OnHeroButtonPressed(SpdHeroDefinition hero)
    {
        if (!SpdSessionNavigation.Unlocked(hero.Id))
        {
            _uiLayer.CloseOptions();
            var key = "actors.hero.heroclass." + hero.Id;
            MenuLayer.Open(this).Message(T(key + "_desc_short") + "\n\n" + T(key + "_unlock"));
            return;
        }
        if (_hasSelection && hero.Id == _selectedHero.Id) OnInfoPressed();
        else SelectHero(hero, true);
    }

    private void SelectHero(SpdHeroDefinition hero, bool playFlash)
    {
        _uiLayer.CloseOptions();
        _hasSelection = true;
        _selectedHero = SpdSessionNavigation.SelectedHero = hero;
        _splashRect.Texture = GD.Load<Texture2D>(hero.SplashPath);
        _splashFlash = playFlash ? 1.38f : 1;
        _uiLayer.SelectHero(hero);
    }

    private void OnInfoPressed()
    {
        _uiLayer.CloseOptions();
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
        var modal = MenuLayer.Open(this);
        var box = (SeedView)modal.PanelView("hero/seed");
        modal.Mount(box);
        box.Bind(modal.Surface, SpdSessionNavigation.CustomSeedInput);
        box.Submitted += text =>
        {
            if (modal.IsQueuedForDeletion()) return;
            var parsed = DungeonSeed.Parse(text, out var formatted);
            bool duplicate = parsed is { } value && SpdSessionNavigation.ActiveNaturalSeeds.Contains(value);
            SpdSessionNavigation.CustomSeedInput = duplicate ? string.Empty : formatted;
            RefreshSeedHint();
            modal.Close();
            if (duplicate) MenuLayer.Open(this, "DuplicateSeed").Message(T("scenes.heroselectscene.custom_seed_duplicate"));
        };
    }

    private void ConfirmRandomHero(Action choose)
    {
        var modal = MenuLayer.Open(this, "RandomizeHero");
        var box = (RandomHeroView)modal.PanelView("hero/random");
        modal.Mount(box);
        box.Bind(modal.Surface);
        box.Confirmed += randomize =>
        {
            if (modal.IsQueuedForDeletion()) return;
            modal.Close();
            if (randomize) choose();
        };
        box.Cancelled += modal.Close;
    }

    private void OnStartPressed()
    {
        if (!_hasSelection || !_initialized || _pendingStartRequestId.HasValue || _uiHidden ||
            GetChildren().Any(c => c is MenuLayer or SpdChromeWindow))
            return;

        SpdUiAudio.PlayClick(this);
        _uiLayer.CloseOptions();
        _uiLayer.SetPending(true, Local("正在开始游戏…", "正在開始遊戲…", "Starting…"));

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

            _uiLayer.SetPending(false, Local("开局请求被拒绝：", "開局請求被拒絕：", "Cannot start: ") + message.ReasonCode);
        }).CallDeferred();
    }

    private void RefreshSeedHint() => _uiLayer.RefreshSeedHint(SpdSessionNavigation.CustomSeedInput);

    private void SetUiHidden(bool hidden)
    {
        _uiHidden = hidden;
        _uiLayer.CloseOptions();
        _fade?.Kill();
        _fade = CreateTween().SetParallel();
        _fade.TweenProperty(_uiLayer, "modulate:a", hidden ? 0f : 1f, .5);
        _fade.TweenProperty(_shade, "modulate:a", hidden ? 0f : 1f, .5);
        _fade.TweenProperty(_splashRect, "position:x", hidden ? 0f : _splashLeft, .5);
        _fade.TweenProperty(_splashRect, "size:x", hidden ? Size.X : Math.Max(Size.X - _splashLeft, Size.Y * 16 / 9), .5);
    }
}
