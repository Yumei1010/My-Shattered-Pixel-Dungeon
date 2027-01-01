using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class HeroControlsView : Control
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void InfoRequestedEventHandler();
    [Signal] public delegate void StartRequestedEventHandler();
    [Signal] public delegate void HideUiRequestedEventHandler();
    [Signal] public delegate void SeedRequestedEventHandler();
    [Signal] public delegate void RandomRequestedEventHandler();
    [Signal] public delegate void HeroRequestedEventHandler(string id);
    [Signal] public delegate void LockedRequestedEventHandler(string title, string icon, string message);

    private Label _heroNameLabel = null!;
    private RichTextLabel _heroDescLabel = null!;
    private Label _seedHintLabel = null!;
    private Button _startButton = null!;
    private Button _infoButton = null!;
    private Button _optionsButton = null!;

    private readonly List<(SpdHeroDefinition Hero, Button Button, TextureRect Portrait)> _heroButtons = [];
    private Control _selection = null!;
    private Panel _options = null!;
    private TextureRect _seedIcon = null!;
    private TextureRect _optionsIcon = null!;
    private Button _exit = null!;
    private Label _heading = null!;
    private SpdHeroDefinition? _selected;

    internal void Bind(bool tutorial, bool victory, bool canRandomize)
    {
        _heading = Caption(this, "HeroSelectTitle", T("scenes.heroselectscene.title"), dialog: true);
        _exit = BindButton(GetNode<Button>("ExitButton"), () => EmitSignal(SignalName.BackRequested));
        _exit.Visible = !tutorial;
        foreach (var hero in SpdHeroCatalog.All)
        {
            var b = UiScenes.Add<Button>(this, "component/hero/portrait");
            b.Name = "HeroBtn_" + hero.Id;
            BindButton(b, () => EmitSignal(SignalName.HeroRequested, hero.Id));
            b.TooltipText = TitleCase(T("actors.hero.heroclass." + hero.Id));
            var portrait = b.GetNode<TextureRect>("Portrait");
            portrait.Texture = SpdHeroCatalog.GetSelectPortrait(hero);
            portrait.Modulate = PortraitColor(hero);
            _heroButtons.Add((hero, b, portrait));
        }
        _selection = GetNode<Control>("Selection");
        MoveChild(_selection, -1);
        _selection.Hide();
        _heroNameLabel = Caption(_selection, "HeroNameLabel", "", dialog: true);
        _infoButton = BindButton(_selection.GetNode<Button>("HeroInfoButton"), () => EmitSignal(SignalName.InfoRequested));
        _heroDescLabel = _selection.GetNode<RichTextLabel>("HeroDescription");
        StyleBody(_heroDescLabel);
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
        _startButton = BindButton(_selection.GetNode<Button>("StartButton"), () => EmitSignal(SignalName.StartRequested));
        Caption(_startButton, "Caption", T("scenes.heroselectscene.start"), dialog: true);
        BindButton(_selection.GetNode<Button>("HideHeroUi"), () => EmitSignal(SignalName.HideUiRequested));
        _optionsButton = BindButton(_selection.GetNode<Button>("OptionsButton"), () => _options.Visible = !_options.Visible);
        _optionsButton.Visible = !tutorial;
        _optionsIcon = _optionsButton.GetNode<TextureRect>("Icon");
        _seedHintLabel = Caption(_selection, "SeedHintLabel", "");
        _options = _selection.GetNode<Panel>("Options");
        _options.Size = new(58, canRandomize ? 70 : 54);
        _options.Hide();
        TextureRect Option(int i, string name, string icon, string label, Action? action)
        {
            var b = Btn(_options, name, "", 3, 3 + i * 16, 52, 15, action, "");
            var image = Art(b, icon, 0, 1, 13);
            Text(b, label, 15, 0, 37, 15, 6, null, HorizontalAlignment.Left);
            if (i > 0) Divider(_options, 3, 2 + i * 16, 52, 1).Color = Colors.Black;
            return image;
        }
        _seedIcon = Option(0, "SeedOption", "seed", T("scenes.heroselectscene.custom_seed"), () => EmitSignal(SignalName.SeedRequested));
        string daily = T("scenes.heroselectscene.daily");
        string challenges = T("windows.wndchallenges.title");
        Option(1, "DailyOption", "calendar", daily, victory ? null :
            () => EmitSignal(SignalName.LockedRequested, daily, "calendar", T("scenes.heroselectscene.daily_nowin")));
        Option(2, "ChallengeOption", "challenge_grey", challenges, victory ? null :
            () => EmitSignal(SignalName.LockedRequested, challenges, "challenge_grey", T("scenes.heroselectscene.challenges_nowin")));
        if (canRandomize)
            Option(3, "RandomOption", "shuffle", T("scenes.heroselectscene.randomize"),
                () => EmitSignal(SignalName.RandomRequested));
    }

    internal void CloseOptions() => _options.Hide();

    internal void SetPending(bool pending, string hint)
    {
        _startButton.Disabled = pending;
        _seedHintLabel.Text = hint;
    }

    internal Rect2 Arrange(Vector2 s, float z)
    {
        Scale = Vector2.One * z;
        Size = s;
        Position = Vector2.Zero;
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
        return _heroButtons[^1].Button.GetRect();
    }

    private Color PortraitColor(SpdHeroDefinition hero) => !SpdSessionNavigation.Unlocked(hero.Id)
        ? Colors.White.Darkened(.76f) : _selected != null && _selected != hero ? Colors.White.Darkened(.52f) : Colors.White;

    internal void SelectHero(SpdHeroDefinition hero)
    {
        _selected = hero;
        _selection.Show();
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

    internal void RefreshSeedHint(string seed)
    {
        if (string.IsNullOrWhiteSpace(seed))
        {
            _seedHintLabel.Text = string.Empty;
            _optionsIcon.Modulate = _seedIcon.Modulate = Colors.White;
        }
        else
        {
            _seedHintLabel.Text = T("scenes.heroselectscene.custom_seed") + " " + seed;
            _optionsIcon.Modulate = _seedIcon.Modulate = new Color(1, 1.5f, .67f);
        }
        LayoutHeroDescription();
    }

    // HeroSelectScene.setSelectedHero 从 80 起排。只有正文挤到按钮或种子提示才加宽。
    private void LayoutHeroDescription()
    {
        if (_selected == null) return;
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
}
