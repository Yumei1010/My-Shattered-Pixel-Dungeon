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
        var scroll = Put(body, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            0, 0, body.Size.X, body.Size.Y);
        var rows = Rows(scroll);
        if (tab == 3)
        {
            var bar = scroll.GetVScrollBar();
            bar.CustomMinimumSize = new(2, 0);
            bar.ZIndex = 1;
        }
        void Section(int section)
        {
            foreach (var c in rows.GetChildren()) { rows.RemoveChild(c); c.QueueFree(); }
            scroll.ScrollVertical = 0;
            selected?.Invoke(section);
            switch (tab)
            {
                case 0: notes?.Invoke(rows); break;
                case 1: Guide(host, rows, pages, read, identifyRune); break;
                case 2:
                    if ((pages & (1UL << (14 + section))) != 0)
                    {
                        Alchemy(rows, section);
                        read(14 + section);
                    }
                    break;
                case 3: Catalog(host, rows, section, pages, read); break;
            }
        }
        if (tab is 2 or 3)
        {
            scroll.Position = new(0, 19);
            scroll.Size -= new Vector2(0, 19);
            string[] icons = tab == 3 ? ["weapon_holder", "potion_holder", "mob_holder", "document_holder"] :
                ["seed_holder", "stone_holder", "food_holder", "potion_holder", "scroll_holder", "bomb_holder", "missile_holder", "elixir_holder", "spell_holder"];
            float w = body.Size.X / icons.Length;
            bool Available(int n) => tab == 3 || (pages & (1UL << (14 + n))) != 0;
            if (!Available(initial)) initial = Math.Max(0, Array.FindIndex(Enumerable.Range(0, icons.Length).ToArray(), Available));
            var buttons = new List<TextureRect>();
            var highlight = SelectedIcon();
            void FocusSection(int index)
            {
                for (int n = 0; n < buttons.Count; n++)
                {
                    bool active = index == n && Available(n);
                    buttons[n].Material = active ? highlight : null;
                    buttons[n].Modulate = active ? Colors.White : Colors.Black;
                }
            }
            for (int i = 0; i < icons.Length; i++)
            {
                int n = i;
                var b = Btn(body, $"Section{i}", "", i * w, 0, w, 18, !Available(n) ? null : () =>
                {
                    FocusSection(n);
                    Section(n);
                }, "red_button");
                if (b.Disabled) b.Modulate = Colors.White;
                var image = Art(b, "items/" + (Available(i) ? icons[i] : "something"), (w - 16) / 2, 1, 16);
                if (tab == 3) image.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
                buttons.Add(image);
            }
            FocusSection(initial);
        }
        Section(initial);
    }

    private static void Heading(Control rows, string title) =>
        Text(Row(rows, 17), title, 0, 0, 212, 17, 9, SpdUiAtlas.TitleGold);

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

    private static void Guide(Control host, Control rows, ulong pages, Action<int> read, string? identifyRune)
    {
        Heading(rows, T("journal.document.adventurers_guide.title"));
        // 以存档位号而非各语言 JSON 的枚举顺序确定页名和读页命令。
        for (int i = 0; i < PageIcons.Length; i++)
        {
            int index = i;
            ulong bit = 1UL << index;
            string key = JournalPages.Unlocked(bit).Single().Key;
            bool owned = (pages & bit) != 0;
            string title = owned ? T(key + ".title") : TitleCase(T("windows.wndjournal$guidetab.missing"));
            string icon = owned ? StoryIcon(index, identifyRune) : "items/guide_page";
            var row = Row(rows, 17);
            Put(row, new ColorRect { Color = new Color("222222"), MouseFilter = Control.MouseFilterEnum.Ignore }, 0, 0, 212, 1);
            string name = host is TitlePage ? "Read" : "Page" + key.Replace(".", "_");
            var b = Btn(row, name, "", 0, 1, 212, 16,
                owned ? () => ShowStory(host, index, read, identifyRune) : null, "", highlightOnHover: false);
            if (!owned) b.Modulate = new Color("999999");
            Art(b, icon, 0, 0, 16).StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            Text(b, title, 17, 0, 193, 16, 7, null, HorizontalAlignment.Left);
        }
    }

    private static void Alchemy(Control rows, int section)
    {
        string[] chapters = ["potions", "stones", "energy_food", "exotic_potions", "exotic_scrolls", "bombs", "weapons", "brews_elixirs", "spells"];
        string key = "journal.document.alchemy_guide." + chapters[section];
        var header = Row(rows, 14);
        Art(header, "items/alch_page", 1, 1, 12);
        Text(header, T(key + ".title"), 17, 0, 195, 14, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
        Rich(rows, T(key + ".body"));
        if (section > 1) return;
        string[] scrolls = ["upgrade", "identify", "remcurse", "magicmap", "teleport", "recharge", "mirrorimg", "terror", "lullaby", "rage", "retrib", "transmute"];
        string[] stones = ["enchant", "intuition", "detect", "clairvoyance", "blink", "shock", "flock", "fear", "sleep", "aggression", "blast", "augmentation"];
        Control line = null!;
        for (int i = 0; i < (section == 0 ? 1 : 12); i++)
        {
            if (i % 3 == 0) line = Row(rows, 16);
            int x = section == 0 ? 83 : 15 + 70 * (i % 3);
            Art(line, section == 0 ? "items/seed_holder" : "items/scroll_holder", x, 0, 16);
            if (section == 1) Art(line, "item_icons/scroll_" + scrolls[i], x + 9, 0, 7);
            Art(line, "arrow", x + 18, 2, 12);
            Art(line, section == 0 ? "items/potion_holder" : "items/stone_" + stones[i], x + 32, 0, 16);
            Text(line, section == 0 ? "3" : "2", section == 0 ? x : x + 31, 0, 6, 7, 6);
        }
    }
}
