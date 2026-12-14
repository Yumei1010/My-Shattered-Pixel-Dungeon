using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// Cross-run progress is unavailable. The library presents reference text only.
internal static class MenuLibrary
{
    private static int _last;
    public static void Open(Control host, Control foreground, bool journal)
    {
        SpdUiAudio.PlayClick(host);
        var page = MenuLayer.Open(host, journal ? "JournalPage" : "RankingsPage");
        foreground.Hide();
        page.Dismissed = foreground.Show;
        if (!journal)
        {
            var empty = Text(page.Surface, T("scenes.rankingsscene.no_games"), 0, 0, 280, 16, 8, SpdUiAtlas.MutedGrey);
            page.Page(T("scenes.rankingsscene.title"), "rankings", s => empty.Position = ((s - empty.Size) / 2).Round());
            return;
        }
        page.Tabs(224, page.Surface.Size.Y - 42, ["badges", "catalog", "journal", "alchemy"], (body, index) =>
        {
            _last = index;
            var scroll = Put(body, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 0, 0, 216, body.Size.Y);
            var rows = Rows(scroll);
            void Section(int section)
            {
                foreach (var c in rows.GetChildren()) { rows.RemoveChild(c); c.QueueFree(); }
                scroll.ScrollVertical = 0;
                switch (index)
                {
                    case 0: Badges(host, rows); break;
                    case 1: Catalog(host, rows, section); break;
                    case 2: Guide(host, rows, "adventurers_guide"); break;
                    case 3: Alchemy(rows, section); break;
                }
            }
            if (index is 1 or 3)
            {
                scroll.Position = new(0, 19);
                scroll.Size -= new Vector2(0, 19);
                string[] icons = index == 1 ? ["weapon_holder", "potion_holder", "mob_holder", "document_holder"] :
                    ["seed_holder", "stone_holder", "food_holder", "potion_holder", "scroll_holder", "bomb_holder", "missile_holder", "elixir_holder", "spell_holder"];
                float w = 216f / icons.Length;
                var buttons = new List<TextureRect>();
                for (int i = 0; i < icons.Length; i++)
                {
                    int n = i;
                    var b = Btn(body, $"Section{i}", "", i * w, 0, w, 18, () =>
                    {
                        foreach (var img in buttons) img.Modulate = Colors.Black;
                        buttons[n].Modulate = SpdUiAtlas.TitleGold;
                        Section(n);
                    }, "red_button");
                    var image = Art(b, "items/" + icons[i], (w - 16) / 2, 1, 16);
                    image.Modulate = i == 0 ? SpdUiAtlas.TitleGold : Colors.Black;
                    buttons.Add(image);
                }
            }
            Section(0);
        }, _last, journal: true);
    }

    private static void Heading(Control rows, string title) =>
        Text(Row(rows, 16), title, 0, 0, 212, 16, 9, SpdUiAtlas.TitleGold);

    private static void Badges(Control host, Control rows)
    {
        Heading(rows, T("windows.wndjournal$badgestab.title_main_menu"));
        var table = Table("misc");
        var keys = table.Keys.Where(k => k.StartsWith("badges$badge.") && k.EndsWith(".title"))
            .Select(k => k["badges$badge.".Length..^6]).Where(id => ResourceLoader.Exists($"res://resource/art/badges/{id}.tres"));
        int i = 0;
        Control line = null!;
        foreach (var id in keys)
        {
            if (i % 7 == 0) line = Row(rows, 29);
            var key = "badges$badge." + id;
            var icon = "badges/" + id;
            var b = Btn(line, id, "", i % 7 * 30, 0, 30, 29, () => MenuLayer.Open(host, "BadgeDetail")
                .Detail(table[key + ".title"], icon, table.GetValueOrDefault(key + ".desc", "")), "");
            Art(b, icon, 7, 6, 16).Modulate = Colors.White.Darkened(.5f);
            i++;
        }
    }

    private static void Guide(Control host, Control rows, string document)
    {
        string prefix = "journal.document." + document + ".";
        Heading(rows, T(prefix + "title"));
        string[] icons = ["journal","magnify","snake","items/scroll_isaz","items/ration","items/energy","skull","magnify",
            "items/pickaxe","items/scroll_kaunan","items/iron_key","talent","items/spirit_bow","items/wand_firebolt"];
        int i = 0;
        foreach (var key in Table("journal").Keys.Where(k => k.StartsWith(prefix) && k.EndsWith(".body")))
        {
            var title = T(key[..^4] + "title");
            var icon = document == "adventurers_guide" ? icons[i++] : "journal";
            var row = Row(rows, 17);
            Put(row, new ColorRect { Color = new Color("222222") }, 0, 0, 212, 1);
            var b = Btn(row, "Read", "", 0, 1, 212, 16, () => MenuLayer.Open(host, "Story").Detail(title, icon, T(key), true), "");
            Art(b, icon, 1, 0, 16);
            Text(b, title, 18, 0, 192, 16, 7, null, HorizontalAlignment.Left);
        }
    }

    private static void Catalog(Control host, Control rows, int group)
    {
        string[] categories = ["equipment", "consumables", "bestiary", "lore"];
        Heading(rows, T("windows.wndjournal$catalogtab.title_" + categories[group]));
        if (group == 3) { Guide(host, rows, "intros"); return; }
        if (group == 2)
        {
            foreach (var mob in new[] { "rat", "snake", "gnoll", "crab", "swarm", "goo" })
            {
                var key = "actors.mobs." + mob;
                if (Table("actors").TryGetValue(key + ".name", out var name))
                    Btn(Row(rows, 18), mob, name, 0, 0, 210, 18, () => MenuLayer.Open(host, "MobInfo").Detail(name, "skull", T(key + ".desc")));
            }
            return;
        }
        var groups = group == 0 ? new Dictionary<string, string>
        {
            ["melee_weapons"] = "worn_shortsword mages_staff dagger gloves rapier cudgel shortsword hand_axe spear quarterstaff dirk sickle sword mace scimitar round_shield sai whip runic_blade longsword battle_axe flail katana assassins_blade crossbow greatsword war_hammer glaive greataxe greatshield gauntlets war_scythe",
            ["armor"] = "armor_cloth armor_leather armor_mail armor_scale armor_plate armor_warrior armor_mage armor_rogue armor_huntress armor_duelist armor_cleric",
            ["thrown_weapons"] = "throwing_stone throwing_knife throwing_club throwing_spike fishing_spear shuriken bolas kunai javelin tomahawk boomerang throwing_spear throwing_hammer trident force_cube dart",
            ["wands"] = "wand_",
            ["rings"] = "ring_",
            ["artifacts"] = "artifact_"
        } : new Dictionary<string, string>
        {
            ["potions"] = "potion_",
            ["scrolls"] = "scroll_",
            ["seeds"] = "seed_",
            ["stones"] = "stone_",
            ["food"] = "ration pasty meat steak carpaccio blandfruit meat_pie berry",
            ["bombs"] = "bomb fire_bomb frost_bomb flashbang regrowth_bomb shrapnel_bomb arcane_bomb holy_bomb"
        };
        var files = ResourceLoader.ListDirectory("res://resource/art/items/").Where(f => f.EndsWith(".tres")).Select(f => f[..^5]).Order().ToArray();
        foreach (var (groupId, list) in groups)
        {
            Text(Row(rows, 9), T("journal.catalog." + groupId + ".title"), 0, 0, 210, 9, 7, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
            var ids = list.EndsWith('_') ? files.Where(f => f.StartsWith(list) && !f.EndsWith("holder")) : list.Split(' ');
            int i = 0;
            Control line = null!;
            foreach (var id in ids)
            {
                if (i % 12 == 0) line = Row(rows, 17);
                var cell = Put(line, new ColorRect { Color = new Color("4b4c43") }, i % 12 * 17.5f, 0, 17, 17);
                Art(cell, "items/" + id, 0, 0, 16);
                i++;
            }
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
