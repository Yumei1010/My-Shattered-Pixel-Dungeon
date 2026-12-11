/*
 * Layout and fireball animation follow Shattered Pixel Dungeon at
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6 (TitleScene / Fireball / StyledButton).
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private Window _titleWindow = null!;
    private Vector2I _previousContentSize;
    private TextureRect _titleBanner = null!;
    private AnimatedSprite2D _leftTorch = null!;
    private AnimatedSprite2D _rightTorch = null!;
    private Button _exitButton = null!;
    private Button _fadeButton = null!;
    private Label _versionLabel = null!;
    private Font _titleFont = null!;
    private readonly List<Button> _titleButtons = [];

    public override void _EnterTree()
    {
        // 标题使用物理像素中的整数缩放；离开时恢复其他页面已有的视口约定。
        _titleWindow = GetWindow();
        _previousContentSize = _titleWindow.ContentScaleSize;
        if (!SpdUiAudio.IsHeadless)
            _titleWindow.ContentScaleSize = Vector2I.Zero;
    }

    private void RestoreTitleViewport()
    {
        Resized -= LayoutTitleUi;
        if (IsInstanceValid(_titleWindow))
            _titleWindow.ContentScaleSize = _previousContentSize;
    }

    private void BuildTitleUi()
    {
        var font = GD.Load<FontFile>("res://assets/fonts/droid_sans_fallback.ttf");
        font.Oversampling = 2;
        _titleFont = font;
        _titleBanner = CreateTitleImage("TitleBanner", SpdUiAtlas.GetBannerTitleLand());
        _glowBanner = CreateTitleImage("TitleGlowBanner", SpdUiAtlas.GetBannerTitleGlowLand());
        _glowBanner.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        var fireTexture = GD.Load<Texture2D>("res://assets/upstream/shattered_pixel_dungeon/effects/fireball-tall.png");
        var frames = new SpriteFrames();
        frames.AddAnimation("burn");
        frames.SetAnimationSpeed("burn", 24);
        frames.SetAnimationLoopMode("burn", SpriteFrames.LoopMode.Linear);
        for (var i = 0; i < 24; i++)
            frames.AddFrame("burn", SpdUiAtlas.CreateAtlas(fireTexture, (i % 4) * 61, (i / 4) * 61, 61, 61));
        _leftTorch = CreateTitleTorch("LeftTorch", frames, false);
        _rightTorch = CreateTitleTorch("RightTorch", frames, true);

        AddTitleButton("PlayButton", "进入地牢", SpdIconType.Enter, OnPlayPressed);
        AddTitleButton("RankingsButton", "排行榜", SpdIconType.Rankings, OnRankingsPressed);
        AddTitleButton("JournalButton", "日志", SpdIconType.Journal, OnJournalPressed);
        AddTitleButton("NewsButton", "游戏新闻", SpdIconType.News, OnNewsPressed);
        AddTitleButton("SettingsButton", "设置", SpdIconType.Prefs, OnSettingsPressed);
        AddTitleButton("ChangesButton", "改动", SpdIconType.Changes, OnChangesPressed);
        AddTitleButton("AboutButton", "关于", SpdIconType.Shpx, OnAboutPressed);

        _exitButton = CreateTitleIcon("ExitButton", SpdIconType.Exit, "退出游戏", 20);
        _exitButton.Pressed += () => { SpdUiAudio.PlayClick(this); GetTree().Quit(); };
        _fadeButton = CreateTitleIcon("FadeButton", SpdIconType.Chevron, "隐藏界面欣赏背景（点击任意位置恢复）", 16);
        foreach (var icon in _fadeButton.GetChildren().OfType<TextureRect>())
            icon.FlipV = true;
        _fadeButton.Pressed += () =>
        {
            if (_uiState != TitleUiState.Visible)
                return;
            SpdUiAudio.PlayClick(this);
            SetUiHidden(true);
        };

        _versionLabel = new Label
        {
            Name = "VersionLabel", Text = "v4.0.3", MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest
        };
        var pixelFont = GD.Load<FontFile>("res://assets/upstream/shattered_pixel_dungeon/fonts/pixel_font.ttf");
        pixelFont.Oversampling = 2;
        _versionLabel.AddThemeFontOverride("font", pixelFont);
        _versionLabel.AddThemeFontSizeOverride("font_size", 6);
        _versionLabel.AddThemeColorOverride("font_color", new Color(0.533f, 0.533f, 0.533f));
        _uiLayer.AddChild(_versionLabel);
    }

    private TextureRect CreateTitleImage(string name, Texture2D texture)
    {
        var image = new TextureRect
        {
            Name = name, Texture = texture, Size = new Vector2(240, 57),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore
        };
        _uiLayer.AddChild(image);
        return image;
    }

    private AnimatedSprite2D CreateTitleTorch(string name, SpriteFrames frames, bool second)
    {
        var sprite = new AnimatedSprite2D
        {
            Name = name, SpriteFrames = frames, FlipH = second,
            TextureFilter = TextureFilterEnum.Nearest
        };
        _uiLayer.AddChild(sprite);
        sprite.Play("burn");
        if (second)
            sprite.Frame = 12;
        return sprite;
    }

    private void AddTitleButton(string name, string text, SpdIconType icon, Action pressed)
    {
        var button = new Button
        {
            Name = name, FocusMode = FocusModeEnum.None,
            TextureFilter = TextureFilterEnum.Nearest, MouseDefaultCursorShape = CursorShape.PointingHand
        };
        button.AddThemeFontOverride("font", _titleFont);
        button.AddThemeFontSizeOverride("font_size", 9);
        button.AddThemeStyleboxOverride("normal", SpdUiAtlas.CreateChromeStyle(SpdChromeType.GreyButtonTr, 1, Colors.White, 0, 0));
        button.AddThemeStyleboxOverride("hover", SpdUiAtlas.CreateChromeStyle(SpdChromeType.GreyButtonTr, 1, new Color(1.2f, 1.2f, 1.2f), 0, 0));
        button.AddThemeStyleboxOverride("pressed", SpdUiAtlas.CreateChromeStyle(SpdChromeType.GreyButtonTr, 1, Colors.White, 0, 0));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.AddThemeConstantOverride("separation", 2);
        var atlas = SpdUiAtlas.GetIcon(icon);
        row.AddChild(new TextureRect
        {
            Texture = atlas, CustomMinimumSize = atlas.Region.Size,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
        });
        var label = new Label { Text = text, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", _titleFont);
        label.AddThemeFontSizeOverride("font_size", 9);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_shadow_color", Colors.Black);
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        row.AddChild(label);
        button.AddChild(row);
        button.Pressed += pressed;
        _uiLayer.AddChild(button);
        _titleButtons.Add(button);
    }

    private Button CreateTitleIcon(string name, SpdIconType icon, string tooltip, int size)
    {
        var button = SpdUiAtlas.CreateIconOnlyButton(icon, tooltip, 1);
        button.Name = name;
        button.CustomMinimumSize = new Vector2(size, size);
        button.Size = new Vector2(size, size);
        foreach (var image in button.GetChildren().OfType<TextureRect>())
            image.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        _uiLayer.AddChild(button);
        return button;
    }

    private void LayoutTitleUi()
    {
        if (_titleButtons.Count != 7 || Size.X <= 0 || Size.Y <= 0)
            return;
        var zoom = Size.X >= 480 && Size.Y >= 320 ? 2f : 1f;
        _uiLayer.Scale = Vector2.One * zoom;
        _uiLayer.Size = Size / zoom;
        var w = _uiLayer.Size.X;
        var h = _uiLayer.Size.Y;
        Vector2 Align(float x, float y) => new(MathF.Round(x * zoom) / zoom, MathF.Round(y * zoom) / zoom);
        var topRegion = MathF.Max(51, h * 0.45f);
        _titleBanner.Position = Align((w - 240) / 2, 2 + (topRegion - 57) / 2);
        _glowBanner.Position = _titleBanner.Position;
        _leftTorch.Position = _titleBanner.Position + new Vector2(30, 35 - 30.5f);
        _rightTorch.Position = _titleBanner.Position + new Vector2(210, 35 - 30.5f);

        const float areaWidth = 234;
        var left = (w - areaWidth) / 2;
        var gap = Math.Max(2, (int)(h - topRegion - 60) / 9);
        _titleButtons[0].Position = Align(left, topRegion + gap);
        _titleButtons[0].Size = new Vector2(areaWidth, 20);
        for (var i = 1; i < _titleButtons.Count; i++)
        {
            _titleButtons[i].Position = Align(left + ((i - 1) % 3) * 79, topRegion + gap + (1 + (i - 1) / 3) * (20 + gap));
            _titleButtons[i].Size = new Vector2(77, 20);
        }
        _exitButton.Position = Align(w - 20, 0);
        _fadeButton.Position = Align((w - 16) / 2, h - 16);
        _versionLabel.Size = _versionLabel.GetCombinedMinimumSize();
        _versionLabel.Position = Align(w - _versionLabel.Size.X - 4, h - _versionLabel.Size.Y - 2);
    }
}
