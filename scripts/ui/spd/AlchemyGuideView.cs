// SPD 4.0.3 (0fbf411d), WndJournal.AlchemyTab, QuickRecipe. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class AlchemyGuideView : Panel
{
    [Signal] public delegate void PageSelectedEventHandler(int page);

    internal void Bind(int initial, string[] icons, Func<int, bool> Unlocked, Material tint, Action<Control, int> render)
    {
        var panel = this;
        float h = Size.Y;
        var content = panel.GetNode<ScrollContainer>("Recipes");
        content.Size = new(124, h - 47);
        var rows = Rows(content);
        var tabs = new List<TextureRect>();
        void ShowPage(int page)
        {
            EmitSignal(SignalName.PageSelected, page);
            foreach (var child in rows.GetChildren()) { rows.RemoveChild(child); child.QueueFree(); }
            for (int n = 0; n < tabs.Count; n++)
                tabs[n].Material = Unlocked(n) && page == n ? tint : null;
            if (!Unlocked(page)) return;
            string key = JournalPages.Unlocked(JournalPages.Unlock(AlchemyPage, page)).Single().Key;
            var header = Row(rows, 16);
            Art(header, "items/alch_page", 0, 1, 16);
            DialogTitle(header, T(key + ".title"), 18, 0, 104, 16, HorizontalAlignment.Left);
            var body = Rich(rows, T(key + ".body"));
            body.Name = "GuideText";
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            body.AddThemeConstantOverride("line_separation", -3);
            render(rows, page);
            content.ScrollVertical = 0;
        }
        for (int i = 0; i < icons.Length; i++)
        {
            int page = i;
            int column = i < 5 ? i : i - 5;
            float width = 126f / (i < 5 ? 5 : 4);
            var tab = Btn(panel, "AlchemyPage" + i, "", 4 + column * width, i < 5 ? 4 : 22, width, 18,
                Unlocked(page) ? () => ShowPage(page) : null, "red_button");
            tabs.Add(Art(tab, "items/" + (Unlocked(page) ? icons[i] + "_holder" : "something"), width / 2 - 8, 1, 16));
        }
        ShowPage(initial);
    }
}
