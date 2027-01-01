// SPD 4.0.3 (0fbf411d), Document.pageSprite, WndJournal.GuideTab and ScrollingListPane.ListItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 标题与局内日志共用图鉴、指南和徽章，当前页与交互状态各自保留。
internal static partial class MenuLibrary
{
    internal static readonly IReadOnlyDictionary<string, PlayerBadges> BadgeIds = new Dictionary<string, PlayerBadges>
    {
        ["unlock_mage"] = PlayerBadges.Mage,
        ["unlock_rogue"] = PlayerBadges.Rogue,
        ["unlock_huntress"] = PlayerBadges.Huntress,
        ["unlock_duelist"] = PlayerBadges.Duelist,
        ["unlock_cleric"] = PlayerBadges.Cleric,
        ["level_reached_1"] = PlayerBadges.Level6,
        ["level_reached_2"] = PlayerBadges.Level12,
        ["level_reached_3"] = PlayerBadges.Level18,
        ["level_reached_4"] = PlayerBadges.Level24,
        ["level_reached_5"] = PlayerBadges.Level30,
        ["boss_slain_1"] = PlayerBadges.Goo,
        ["boss_challenge_1"] = PlayerBadges.GooChallenge,
        ["boss_slain_2"] = PlayerBadges.SecondBoss,
        ["death_from_hunger"] = PlayerBadges.Starved,
        ["death_from_sacrifice"] = PlayerBadges.Sacrificed,
        ["boss_slain_4"] = PlayerBadges.FourthBoss,
        ["victory"] = PlayerBadges.Victory,
    };

    private static int _last;
    public static void Open(Control host, Control foreground, bool journal)
    {
        SpdUiAudio.PlayClick(host);
        var page = MenuLayer.Open(host, journal ? "JournalPage" : "RankingsPage");
        foreground.Hide();
        page.Dismissed = foreground.Show;
        if (!journal)
        {
            RankingsView.Populate((TitlePage)host, page);
            return;
        }
        page.Tabs(224, page.Surface.Size.Y - 42, ["badges", "catalog", "items/mastery", "alchemy"], (body, index) =>
        {
            _last = index;
            if (index == 0)
            {
                Badges(host, body);
                return;
            }
            int[] order = [4, 3, 1, 2];
            Populate(host, body, order[index], SpdSessionNavigation.Progress.Pages,
                n => ((TitlePage)host).ReadLibraryPage(n));
        }, _last, journal: true);
    }

    internal static void Populate(Control host, Control body, int tab, ulong pages, Action<int> read,
        int initial = 0, Action<Control>? notes = null, Action<int>? selected = null, string? identifyRune = null)
    {
        var scroll = tab is 1 or 2
            ? Put(body, UiScenes.Create<GuideView>("panel/journal/guide"), 0, 0, body.Size.X, body.Size.Y)
            : ListView(body, 0, 0, body.Size.X, body.Size.Y);
        var rows = Rows(scroll);
        void Section(int section)
        {
            foreach (var c in rows.GetChildren()) { rows.RemoveChild(c); c.QueueFree(); }
            scroll.ScrollVertical = 0;
            selected?.Invoke(section);
            switch (tab)
            {
                case 0: notes?.Invoke(rows); break;
                case 1:
                    var guide = (GuideView)scroll;
                    guide.PageRequested += index => ShowStory(host, index, read, identifyRune);
                    guide.Bind(host is TitlePage, pages, PageIcons.Length, i => StoryIcon(i, identifyRune));
                    break;
                case 2:
                    if ((pages & (1UL << (14 + section))) != 0)
                    {
                        ((GuideView)scroll).BindAlchemy(section);
                        read(14 + section);
                    }
                    break;
                case 3:
                    var catalog = UiScenes.Add<CatalogView>(rows, "panel/journal/catalog");
                    Catalog(host, catalog, section, pages, read);
                    break;
            }
        }
        if (tab is 2 or 3)
        {
            scroll.Position = new(0, 19);
            scroll.Size -= new Vector2(0, 19);
            var tabs = UiScenes.Add<JournalTabsView>(body, "panel/journal/journal_tabs");
            tabs.Size = new(body.Size.X, 18);
            tabs.SectionRequested += Section;
            initial = tabs.Bind(tab, pages, initial);
        }
        Section(initial);
    }

    private static readonly string[] PageIcons =
    [
        "items/mastery", "magnify", "snake", "items/scroll_kaunan", "items/pasty", "items/trinket_cata", "items/tomb",
        "magnify", "items/greataxe", "items/ring_emerald", "items/crystal_key", "talent", "items/spirit_bow", "items/wand_firebolt"
    ];

    private static string StoryIcon(int index, string? identifyRune)
    {
        if (index == 3 && !string.IsNullOrEmpty(identifyRune)) return "items/scroll_" + identifyRune.ToLowerInvariant();
        if (index < PageIcons.Length) return PageIcons[index];
        return index < 23 ? "items/alch_page" : LoreIcons[1 + (index - 23) / 6];
    }

    internal static void ShowStory(Control host, int index, Action<int> read, string? identifyRune = null)
    {
        var key = JournalPages.Unlocked(1UL << index).Single().Key;
        var story = MenuLayer.Open(host, "Story");
        story.Detail(T(key + ".title"), StoryIcon(index, identifyRune), T(key + ".body"), true,
            configureIcon: image => image.StretchMode = TextureRect.StretchModeEnum.KeepCentered);
        story.Dismissed = () => read(index);
        if (host is DungeonPage) story.HandleKey = k =>
        {
            if (k != Key.J) return false;
            story.Close();
            return true;
        };
    }

}
