// SPD 4.0.3 (0fbf411d), WndJournal.AlchemyTab, QuickRecipe. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static readonly string[] GuideIcons =
        ["seed", "stone", "food", "potion", "scroll", "bomb", "missile", "elixir", "spell"];

    private static bool CanSplitGuide(Vector2 size) => size is { X: >= 300, Y: >= 190 };

    private void ToggleGuide(Workbench bench)
    {
        if (!Current(bench)) return;
        if (CanSplitGuide(bench.Layer.Surface.Size))
        {
            _splitGuide = !_splitGuide;
            DrawWorkbench(bench);
        }
        else
        {
            ResetIngredients(bench);
            var layer = MenuLayer.Open(this, "AlchemyJournal");
            var size = layer.Surface.Size;
            int height = Math.Min(199, (int)size.Y - 10);
            layer.Mount(GuidePanel(bench, layer.Surface, (int)size.X / 2 - 67, ((int)size.Y - height) / 2, height, layer));
        }
    }

    private Panel GuidePanel(Workbench bench, Control root, int x, int y, int h, MenuLayer? window = null)
    {
        var panel = Box(root, "toast", x, y, 134, h);
        panel.Name = "AlchemyGuidePanel";
        var found = bench.Snapshot.Hero.Quests?.Pages ?? 0;
        bool Unlocked(int i) => (found & JournalPages.Unlock(AlchemyPage, i)) != 0;
        var content = Put(panel, new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled },
            5, 42, 124, h - 47);
        var rows = Rows(content);
        var tabs = new List<Button>();
        void ShowPage(int page)
        {
            _guidePage = page;
            foreach (var child in rows.GetChildren()) { rows.RemoveChild(child); child.QueueFree(); }
            for (int n = 0; n < tabs.Count; n++)
                tabs[n].Modulate = Unlocked(n) && page != n ? Colors.White : new Color(.72f, .72f, .72f);
            if (!Unlocked(page)) return;
            string key = JournalPages.Unlocked(JournalPages.Unlock(AlchemyPage, page)).Single().Key;
            var header = Put(rows, new Control { CustomMinimumSize = new(0, 18) }, 0, 0, 119, 18);
            Art(header, "items/alch_page", 0, 1, 16);
            Text(header, T(key + ".title"), 18, 0, 100, 18, 8, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
            var body = Rich(rows, T(key + ".body"));
            body.Name = "GuideText";
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            int index = 0;
            foreach (var recipe in GuideRecipes(bench.Snapshot, page))
                GuideRow(rows, bench, recipe, index++, window);
            content.ScrollVertical = 0;
        }
        for (int i = 0; i < GuideIcons.Length; i++)
        {
            int page = i;
            int column = i < 5 ? i : i - 5;
            float width = 126f / (i < 5 ? 5 : 4);
            var tab = Btn(panel, "AlchemyPage" + i, "", 4 + column * width, i < 5 ? 4 : 22, width, 18,
                Unlocked(page) ? () => ShowPage(page) : null, "red_button");
            Art(tab, "items/" + (Unlocked(page) ? GuideIcons[i] + "_holder" : "something"), width / 2 - 8, 1, 16);
            tabs.Add(tab);
        }
        ShowPage(_guidePage);
        return panel;
    }

    private sealed record GuideRecipe(string[] Inputs, string Product, int Quantity = 1, int Units = 1);

    // 类别占位图不绑定某个未鉴定的实例。只有能确定具体材料的配方才可一键加料。
    private static IEnumerable<GuideRecipe> GuideRecipes(DungeonViewSnapshot snap, int page)
    {
        switch (page)
        {
            case 0:
                yield return new(["seed_holder", "seed_holder", "seed_holder"], "potion_holder");
                break;
            case 1 or 3 or 4:
                var category = page == 3 ? ItemCategory.Potion : ItemCategory.Scroll;
                foreach (var item in snap.IdentificationCatalog.Where(e => e.Category == category))
                {
                    string? output = page switch
                    {
                        1 => AlchemyRecipes.StoneFor(item.DefinitionId),
                        3 => PotionRules.Counterpart(item.DefinitionId),
                        _ => ScrollRules.Counterpart(item.DefinitionId)
                    };
                    if (output == null) continue;
                    yield return new([item.IsKnown ? item.DefinitionId : page == 3 ? "potion_holder" : "scroll_holder"],
                        item.IsKnown ? output : GuideIcons[page] + "_holder", page == 1 ? 2 : 1);
                }
                break;
            case 2:
                for (int n = 1; n <= 3; n++) yield return new([.. Enumerable.Repeat(MysteryMeat, n)], StewedMeat, n);
                yield return new([Ration, Pasty, MysteryMeat], MeatPie);
                yield return new([Blandfruit, "seed_holder"], "food_holder");
                break;
            case 6:
                yield return new(["missile_holder"], LiquidMetal);
                yield return new(["wand_holder"], ArcaneResin);
                break;
            case 7: yield return new(["potion_holder", "seed_holder"], UnstableBrew); break;
            case 8:
                yield return new(["scroll_holder", "stone_holder"], UnstableSpell);
                yield return new(["seed_holder", "stone_holder"], Alchemize, 8);
                break;
        }
        foreach (var f in AlchemyRecipes.GuideFormulas(page))
            yield return new(f.Second == null ? [f.First] : [f.First, f.Second], f.Product, f.Count, f.Units);
    }

    private void GuideRow(Control host, Workbench bench, GuideRecipe entry, int index, MenuLayer? window)
    {
        var picked = new int[3];
        foreach (var (slot, id) in entry.Inputs.Index())
        {
            int used = entry.Inputs.Count(s => s == id) * entry.Units;
            var item = bench.Snapshot.Hero.Backpack.FirstOrDefault(i => i.DefinitionId == id && i.TypeIdentified &&
                i.CanBrew && i.Quantity >= used);
            if (item == null) break;
            picked[slot] = item.ItemId;
        }
        bool enabled = picked[entry.Inputs.Length - 1] != 0;
        void Fill()
        {
            if (!Current(bench)) return;
            window?.Close();
            picked.CopyTo(bench.Slots, 0);
            bench.Result = null;
            DrawWorkbench(bench);
        }
        var row = Btn(host, "GuideRecipe" + index, "", 0, 0, 118, 20, enabled ? Fill : null, "");
        row.CustomMinimumSize = new(0, 20);
        void Icon(string id, int x)
        {
            if (id.EndsWith("_holder", StringComparison.Ordinal)) Art(row, "items/" + id, x, 2, 16);
            else InventoryIcon(row, ItemCatalog.Get(id).SpriteRect, x, 2);
        }
        int x = 58 - entry.Inputs.Length * 18;
        foreach (string input in entry.Inputs) { Icon(input, x); x += 18; }
        if (entry.Units > 1) Text(row, entry.Units.ToString(), 38, 0, 12, 8, 6);
        Art(row, "arrow", 61, 2, 16);
        Icon(entry.Product, 82);
        if (entry.Quantity > 1) Text(row, entry.Quantity.ToString(), 95, 1, 16, 8, 6);
    }
}
