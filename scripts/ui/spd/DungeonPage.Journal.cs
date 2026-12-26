// SPD 4.0.3 (0fbf411d), WndJournal, MenuPane, GameScene.endIntro. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private int _journalTab, _chapter, _catalogSection, _flashingPage = -1;
    private float _journalTime, _hudReveal = 2;
    private bool _tutorialHint, _overallBadges;
    private TextureRect _journalGlyph = null!;
    private Control _statusHud = null!, _barHud = null!, _dockHud = null!;

    private void RefreshJournal(DungeonViewSnapshot? previous, DungeonViewSnapshot current)
    {
        var hero = current.Hero;
        ulong pages = hero.Quests?.Pages ?? 0;
        bool first = previous == null || current.RunId != previous.RunId;
        if (first || previous!.FloorId != current.FloorId)
        {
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
        _journalGlyph.Modulate = new Color(Colors.White, _flashingPage < 0 ? 1 : Mathf.Abs(Mathf.Cos(4 * _journalTime)));
        if (_hudReveal >= 2 || _latestSnapshot?.Hero.Tutorial != false || _entry.Visible) return;
        _hudReveal = Math.Min(2, _hudReveal + delta);
        ApplyHudReveal();
    }

    private void ApplyHudReveal()
    {
        _statusHud.Visible = _barHud.Visible = _hudReveal > 0;
        _statusHud.Modulate = new Color(Colors.White, Math.Min(1, _hudReveal));
        _dockHud.Visible = _hudReveal > 1;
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

    private void OpenJournalModal()
    {
        if (_latestSnapshot is not { } snap) return;
        SpdUiAudio.PlayClick(this);
        var page = _flashingPage;
        if (page >= 0)
        {
            _flashingPage = -1;
            _journalTab = page < 14 ? 1 : page < 23 ? 2 : 3;
            if (_journalTab == 2) _chapter = page - 14;
            else
            {
                if (_journalTab == 3) _catalogSection = 3;
                MenuLibrary.ShowStory(this, page, ReadJournalPage);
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
                section => { if (tab == 2) _chapter = section; if (tab == 3) _catalogSection = section; });
        }, _journalTab);
    }

    private void JournalNotes(MenuLayer window, Control rows, DungeonViewSnapshot snap)
    {
        const string prefix = "windows.wndjournal$notestab.";
        Text(Row(rows, 16), T(prefix + "title"), 0, 0, 212, 16, 9, SpdUiAtlas.TitleGold);
        if (!snap.Hero.ItemNotes.IsDefaultOrEmpty)
        {
            Text(Row(rows, 12), T(prefix + "custom_notes"), 0, 0, 212, 12, 8, SpdUiAtlas.TitleGold);
            for (int i = 0; i < snap.Hero.ItemNotes.Length; i++)
            {
                var note = snap.Hero.ItemNotes[i];
                Btn(Row(rows, 17), "JournalItemNote" + i, note.Title, 0, 0, 212, 17, () =>
                {
                    if (_latestSnapshot is not { } live || live.RunId != snap.RunId || !live.Hero.ItemNotes.Contains(note)) return;
                    window.Close();
                    OpenNote(live, note);
                });
            }
        }
        else Rich(rows, T(prefix + "desc"));
        if (snap.Hero.Quests?.Subclass is { } subclass)
        {
            var path = QuestProgress.Choices.Single(c => c.Id == subclass);
            var talents = path.Talents.Select(id => T($"actors.hero.talent.{id}.title"));
            Rich(rows, path.NameZh + " · " + string.Join(" / ", talents));
        }
        var seen = (int)MathF.Round(snap.Visited.Count(v => v) * 100f / Math.Max(1, snap.Visited.Length));
        string depth = T(prefix + "floor_header").Replace("%d", snap.Depth.ToString());
        Rich(rows, $"_{depth}_ · " + MenuWidgets.Local($"回合 {snap.TurnCount} · 已探索 {seen}% · 陷阱 {snap.KnownTraps.Length}",
            $"回合 {snap.TurnCount} · 已探索 {seen}% · 陷阱 {snap.KnownTraps.Length}",
            $"Turn {snap.TurnCount} · {seen}% explored · Traps {snap.KnownTraps.Length}"));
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
                Put(row, new TextureRect { Texture = SpdUiAtlas.GetItemSprite(entry.SpriteRect) }, 0, 0, 16, 16);
                string text = entry.IsKnown ? entry.KnownNameZh : $"??? ({entry.UnidentifiedNameZh})";
                Text(row, text, 18, 0, 194, 16, 7, entry.IsKnown ? Colors.White : SpdUiAtlas.MutedGrey, HorizontalAlignment.Left);
            }
        }
    }
}
