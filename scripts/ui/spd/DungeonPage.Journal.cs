// SPD 4.0.3 (0fbf411d), WndJournal, MenuPane, GameScene.endIntro. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.presentation;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private int _journalTab, _chapter, _catalogSection, _flashingPage = -1;
    private float _journalTime, _hudReveal = 2;
    private bool _tutorialHint, _overallBadges;
    private TextureRect _journalBackground = null!;
    private Button _depthButton = null!, _journalButton = null!;
    private Control _journalGlyph = null!, _keyDisplay = null!;
    private readonly TextureRect[] _keySprites = new TextureRect[HudKeyDisplay.Capacity];
    private float _journalBrightness = 1;
    private Control _statusHud = null!, _barHud = null!, _dockHud = null!;

    private void BindJournalHud()
    {
        _depthButton = _hud.GetNode<Button>("MenuPane/DepthButton");
        _depthButton.Pressed += () =>
        {
            if (_latestSnapshot is not { } snap || HasModalOpen() || HasPendingIntentRequest) return;
            if (snap.Feeling == SewerFeeling.Normal)
            {
                OpenHudJournal();
                return;
            }
            CancelAutoWalk();
            SpdUiAudio.PlayClick(this);
            ShowFloorFeeling(snap.Feeling);
        };
        _journalButton = _hud.GetNode<Button>("MenuPane/HudJournalButton");
        _journalButton.Pressed += OpenHudJournal;
        _journalGlyph = _journalButton.GetNode<Control>("Journal");
        _journalBackground = _journalButton.GetNode<TextureRect>("Glyph");
        _keyDisplay = new Control { Name = "Keys", MouseFilter = MouseFilterEnum.Ignore };
        _journalButton.AddChild(_keyDisplay);
        var atlas = ((AtlasTexture)_journalBackground.Texture).Atlas;
        for (int i = 0; i < _keySprites.Length; i++)
        {
            var sprite = new TextureRect
            {
                Name = $"Key{i}", MouseFilter = MouseFilterEnum.Ignore, Visible = false,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                Texture = new AtlasTexture { Atlas = atlas, FilterClip = true }
            };
            _keyDisplay.AddChild(sprite);
            _keySprites[i] = sprite;
        }
    }

    private static string FloorTitle(SewerFeeling feeling) =>
        TitleCase(T($"levels.level$feeling.{feeling.ToString().ToLowerInvariant()}_title"));

    private static string FloorIcon(SewerFeeling feeling) => "stairs_" + feeling.ToString().ToLowerInvariant();

    private void ShowFloorFeeling(SewerFeeling feeling) =>
        MenuLayer.Open(this, "FloorFeeling").Detail(FloorTitle(feeling), FloorIcon(feeling), AdventureText.FeelingDescription(feeling));

    private void RefreshDepthIcon(DungeonViewSnapshot snap)
    {
        var feeling = snap.Feeling;
        string prefix = feeling == SewerFeeling.Normal ? "depth" : $"depth_{feeling.ToString().ToLowerInvariant()}";
        string mode = string.IsNullOrEmpty(snap.Hero.CustomSeed) ? "normal" : "seeded";
        _hud.GetNode<TextureRect>("MenuPane/Depth").Texture = ArtTexture($"{prefix}_{mode}");
        SetHudHint(_depthButton, feeling == SewerFeeling.Normal ? "" : AdventureText.FeelingDescription(feeling));
    }

    private void RefreshKeyDisplay(DungeonViewSnapshot snap)
    {
        Span<int> slots = stackalloc int[HudKeyDisplay.Capacity];
        int count = HudKeyDisplay.Fill(snap.FloorId, snap.Hero.JournalKeys.AsSpan(), slots);
        _journalGlyph.Visible = count == 0;
        _keyDisplay.Visible = count > 0;
        _journalBrightness = count == 0 ? 1 : .8f - count / 20f;
        bool small = count > 3;
        for (int i = 0; i < _keySprites.Length; i++)
        {
            var sprite = _keySprites[i];
            sprite.Visible = i < count;
            if (!sprite.Visible) continue;
            var region = new Rect2(43 + slots[i] * 3, small ? 8 : 0, 3, small ? 4 : 7);
            ((AtlasTexture)sprite.Texture).Region = region;
            sprite.Size = region.Size;
            sprite.Position = small ? new(1 + 4 * (i % 3), 1 + 5 * (i / 3)) : new(7 - 2 * count + 4 * i, 2);
        }
    }

    private void RefreshJournal(DungeonViewSnapshot? previous, DungeonViewSnapshot current)
    {
        var hero = current.Hero;
        ulong pages = hero.Quests?.Pages ?? 0;
        bool first = previous == null || current.RunId != previous.RunId;
        bool changed = first || previous!.FloorId != current.FloorId;
        if (changed || !previous!.Hero.JournalKeys.AsSpan().SequenceEqual(hero.JournalKeys.AsSpan()))
            RefreshKeyDisplay(current);
        if (changed)
        {
            RefreshDepthIcon(current);
            _flashingPage = -1;
            _tutorialHint = false;
            _hudReveal = hero.Tutorial ? 0 : 2;
            ApplyHudReveal();
        }
        if (!first && previous!.Hero.Tutorial && !hero.Tutorial)
        {
            _tutorialHint = true;
            _hudReveal = 0;
            DesktopPreferences.Acknowledge(false);
        }
        if (current.IsGameOver) _flashingPage = -1;
        else if (hero.Tutorial && (pages & 1) != 0)
            _flashingPage = 0;
        else if (!first && (pages & ~(previous!.Hero.Quests?.Pages ?? 0)) is var added && added != 0)
        {
            _flashingPage = System.Numerics.BitOperations.TrailingZeroCount(added);
            _journalTime = 0;
        }
        if (_flashingPage != -1 && (hero.ReadPages & (1UL << _flashingPage)) != 0)
            _flashingPage = -1;
        if (previous != null && previous.TurnCount != current.TurnCount) _tutorialHint = false;
    }

    private void AnimateJournal(float delta)
    {
        _journalTime += delta;
        float alpha = _flashingPage < 0 ? 1 : Mathf.Abs(Mathf.Cos(4 * _journalTime));
        _journalGlyph.Modulate = _keyDisplay.Modulate = new Color(Colors.White, alpha);
        float brightness = _journalButton.ButtonPressed ? 1.5f : _flashingPage < 0 ? _journalBrightness : .5f + alpha;
        _journalBackground.SelfModulate = new Color(brightness, brightness, brightness);
        if (_hudReveal >= 2 || _latestSnapshot?.Hero.Tutorial != false || _entry.Visible) return;
        _hudReveal = Math.Min(2, _hudReveal + delta);
        ApplyHudReveal();
    }

    private void ApplyHudReveal()
    {
        _statusHud.Visible = _barHud.Visible = _hudReveal > 0;
        _statusHud.Modulate = new Color(Colors.White, Math.Min(1, _hudReveal));
        if (_dockHud.Visible != (_hudReveal > 1))
        {
            _dockHud.Visible = _hudReveal > 1;
            LayoutMapOverlay();
        }
        _dockHud.Modulate = new Color(Colors.White, Math.Max(0, _hudReveal - 1));
    }

    private bool TutorialLog(DungeonViewSnapshot snapshot)
    {
        if (!snapshot.Hero.Tutorial && !_tutorialHint) return false;
        string text = "";
        string key = "tutorial_ui";
        if (snapshot.Hero.Tutorial)
        {
            key = "tutorial_move";
            if (((snapshot.Hero.Quests?.Pages ?? 0) & 1) != 0)
            {
                text = AdventureText.PickedUp(T("items.journal.guidebook.name")) + "\n";
                key = "tutorial_guidebook";
            }
        }
        string hint = T("scenes.gamescene." + key + (OS.HasFeature("android") ? "_mobile" : "_desktop"))
            .Replace("%s", DesktopBindings.First("journal")).Replace("%1$s", DesktopBindings.First("hero_info"))
            .Replace("%2$s", DesktopBindings.First("inventory"));
        _gameLogLabel.Text = text + "[color=#00ff00]" + hint + "[/color]";
        return true;
    }

    private void ReadJournalPage(int index)
    {
        if (_latestSnapshot is not { IsGameOver: false } snap || _activeRunId != snap.RunId ||
            (snap.Hero.ReadPages & (1UL << index)) != 0 || HasPendingIntentRequest) return;
        DispatchHeroIntent(HeroIntent.ReadJournalPage(index));
    }

    private void OpenJournalModal() => OpenJournalModal(-1);

    private void OpenJournalModal(int notePosition)
    {
        if (_latestSnapshot is not { } snap) return;
        SpdUiAudio.PlayClick(this);
        // 标题页使用默认图标。局内只使用玩家已鉴定的符文。
        var identifyRune = snap.IdentificationCatalog.IsDefaultOrEmpty ? null : snap.IdentificationCatalog
            .FirstOrDefault(item => item.DefinitionId == ItemDefinitionId.ScrollIdentify && item.IsKnown)?.LabelId;
        var page = _flashingPage;
        if (page >= 0)
        {
            _flashingPage = -1;
            _journalTab = page < 14 ? 1 : page < 23 ? 2 : 3;
            if (_journalTab == 2) _chapter = page - 14;
            else
            {
                if (_journalTab == 3) _catalogSection = 3;
                MenuLibrary.ShowStory(this, page, ReadJournalPage, identifyRune);
                return;
            }
        }
        var window = MenuLayer.Open(this, "DungeonJournal");
        window.HandleKey = key =>
        {
            if (key != Key.J) return false;
            window.Close();
            return true;
        };
        window.Tabs(228, 142, ["journal", "items/mastery", "alchemy", "catalog", "badges"], (body, tab) =>
        {
            _journalTab = tab;
            if (tab == 4)
            {
                MenuLibrary.Badges(this, body, snap.Hero.RunBadges, _overallBadges, overall => _overallBadges = overall);
                return;
            }
            MenuLibrary.Populate(this, body, tab, snap.Hero.Quests?.Pages ?? 0, ReadJournalPage,
                tab == 2 ? _chapter : tab == 3 ? _catalogSection : 0,
                (rows, section) =>
                {
                    if (tab == 0) JournalNotes(window, rows, snap);
                    if (tab == 3 && section < 2) IdentificationRows(rows, snap, section);
                },
                section => { if (tab == 2) _chapter = section; if (tab == 3) _catalogSection = section; }, identifyRune);
        }, _journalTab);
        if (_journalTab == 0 && notePosition >= 0 && notePosition < snap.Hero.NoteCount)
            ShowJournalRecord(window, snap, notePosition);
    }

    private static void IdentificationRows(Control rows, DungeonViewSnapshot snap, int section)
    {
        if (snap.IdentificationCatalog.IsDefaultOrEmpty) return;
        foreach (var category in new[] { ItemCategory.Potion, ItemCategory.Scroll, ItemCategory.Ring })
        {
            if ((category == ItemCategory.Ring) != (section == 0)) continue;
            var entries = snap.IdentificationCatalog.Where(i => i.Category == category).ToArray();
            var title = category switch
            {
                ItemCategory.Potion => MenuWidgets.Local("药剂", "藥劑", "Potions"),
                ItemCategory.Scroll => MenuWidgets.Local("卷轴", "卷軸", "Scrolls"),
                _ => MenuWidgets.Local("戒指", "戒指", "Rings")
            };
            Text(Row(rows, 15), $"{title} · {entries.Count(e => e.IsKnown)}/{entries.Length}", 0, 0, 210, 15, 8, SpdUiAtlas.TitleGold);
            foreach (var entry in entries)
            {
                var row = Row(rows, 16);
                Put(row, new TextureRect
                {
                    Texture = SpdUiAtlas.GetItemSprite(entry.SpriteRect), MouseFilter = MouseFilterEnum.Ignore
                }, 0, 0, 16, 16);
                string text = entry.IsKnown ? AdventureText.Item(entry.KnownNameZh) : $"??? ({AdventureText.Item(entry.UnidentifiedNameZh)})";
                Text(row, text, 18, 0, 194, 16, 7, entry.IsKnown ? Colors.White : SpdUiAtlas.MutedGrey, HorizontalAlignment.Left);
            }
        }
    }
}
