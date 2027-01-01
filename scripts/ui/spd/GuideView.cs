// SPD 4.0.3 (0fbf411d), Document.pageSprite, WndJournal.GuideTab and ScrollingListPane.ListItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class GuideView : ScrollContainer
{
    [Signal] public delegate void PageRequestedEventHandler(int index);

    internal void Bind(bool titlePage, ulong pages, int count, Func<int, string> iconFor)
    {
        var rows = GetNode<VBoxContainer>("Rows");
        Text(Row(rows, 17), T("journal.document.adventurers_guide.title"), 0, 0, 212, 17, 9,
            SpdUiAtlas.TitleGold, font: SpdTypography.DialogFont(9));
        // 以存档位号而非各语言 JSON 的枚举顺序确定页名和读页命令。
        for (int i = 0; i < count; i++)
        {
            int index = i;
            ulong bit = 1UL << index;
            string key = JournalPages.Unlocked(bit).Single().Key;
            bool owned = (pages & bit) != 0;
            string title = owned ? T(key + ".title") : TitleCase(T("windows.wndjournal$guidetab.missing"));
            string icon = owned ? iconFor(index) : "items/guide_page";
            var row = Row(rows, 17);
            Divider(row, 0, 0, 212, 1);
            string name = titlePage ? "Read" : "Page" + key.Replace(".", "_");
            var b = Btn(row, name, "", 0, 1, 212, 16,
                owned ? () => { if (IsVisibleInTree() && !IsQueuedForDeletion()) EmitSignal(SignalName.PageRequested, index); } : null, "", highlightOnHover: false);
            if (!owned) b.Modulate = new Color("999999");
            Art(b, icon, 0, 0, 16).StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            Text(b, title, 17, 0, 193, 16, 7, null, HorizontalAlignment.Left);
        }
    }

    internal void BindAlchemy(int section)
    {
        var rows = GetNode<VBoxContainer>("Rows");
        string[] chapters = ["potions", "stones", "energy_food", "exotic_potions", "exotic_scrolls", "bombs", "weapons", "brews_elixirs", "spells"];
        string key = "journal.document.alchemy_guide." + chapters[section];
        var header = Row(rows, 16);
        Art(header, "items/alch_page", 0, 0, 16);
        DialogTitle(header, T(key + ".title"), 18, 0, 194, 16, HorizontalAlignment.Left);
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
            ItemDigits(line, section == 0 ? "3" : "2", section == 0 ? x : x + 32, 0);
        }
    }
}
