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
        var tabs = new List<TextureRect>();
        void ShowPage(int page)
        {
            _guidePage = page;
            foreach (var child in rows.GetChildren()) { rows.RemoveChild(child); child.QueueFree(); }
            for (int n = 0; n < tabs.Count; n++)
                tabs[n].Material = Unlocked(n) && page == n ? bench.ArrowTint : null;
            if (!Unlocked(page)) return;
            string key = JournalPages.Unlocked(JournalPages.Unlock(AlchemyPage, page)).Single().Key;
            var header = Row(rows, 16);
            Art(header, "items/alch_page", 0, 1, 16);
            Text(header, T(key + ".title"), 18, 0, 104, 16, 9, SpdUiAtlas.TitleGold, HorizontalAlignment.Left);
            var body = Rich(rows, T(key + ".body"));
            body.Name = "GuideText";
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            body.AddThemeConstantOverride("line_separation", -3);
            GuideRows(rows, bench, GuideRecipes(bench.Snapshot, page).ToArray(), window);
            content.ScrollVertical = 0;
        }
        for (int i = 0; i < GuideIcons.Length; i++)
        {
            int page = i;
            int column = i < 5 ? i : i - 5;
            float width = 126f / (i < 5 ? 5 : 4);
            var tab = Btn(panel, "AlchemyPage" + i, "", 4 + column * width, i < 5 ? 4 : 22, width, 18,
                Unlocked(page) ? () => ShowPage(page) : null, "red_button");
            tabs.Add(Art(tab, "items/" + (Unlocked(page) ? GuideIcons[i] + "_holder" : "something"), width / 2 - 8, 1, 16));
        }
        ShowPage(_guidePage);
        return panel;
    }

    private sealed record GuideRecipe(string[] Inputs, string Product, int Energy, int Quantity = 1, int Units = 1)
    {
        public int Width => Inputs.Distinct().Count() == 3 ? 78 : 62;
    }

    // 类别配方接受任意同类材料，指定卷轴或药剂的配方仍需先鉴定。
    private static IEnumerable<GuideRecipe> GuideRecipes(DungeonViewSnapshot snap, int page)
    {
        switch (page)
        {
            case 0:
                yield return new(["seed_holder", "seed_holder", "seed_holder"], "potion_holder", 0);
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
                    yield return new([item.DefinitionId], item.IsKnown ? output : GuideIcons[page] + "_holder",
                        page switch { 1 => 0, 3 => 4, _ => 6 }, page == 1 ? 2 : 1);
                }
                break;
            case 2:
                for (int n = 1; n <= 3; n++)
                    yield return new([.. Enumerable.Repeat(MysteryMeat, n)], StewedMeat, Math.Min(n, 2), n);
                yield return new([Pasty, Ration, "meat_holder"], MeatPie, 6);
                yield return new([Blandfruit, "seed_holder"], "food_holder", 2);
                break;
            case 6:
                yield return new(["missile_holder"], LiquidMetal, 3);
                yield return new(["wand_holder"], ArcaneResin, 5);
                break;
            case 7: yield return new(["potion_holder", "seed_holder"], UnstableBrew, 1); break;
            case 8:
                yield return new(["scroll_holder", "stone_holder"], UnstableSpell, 1);
                yield return new(["seed_holder", "stone_holder"], Alchemize, 2, 8);
                break;
        }
        foreach (var f in AlchemyRecipes.GuideFormulas(page))
            yield return new(f.Second == null ? [f.First] : [f.First, f.Second], f.Product, f.Cost, f.Count, f.Units);
    }

    private static bool MatchesGuide(ItemSnapshot item, string id) => item.CanBrew && (id switch
    {
        "seed_holder" => item.Category == ItemCategory.Seed,
        "stone_holder" => item.Category == ItemCategory.Runestone,
        "scroll_holder" => item.Category == ItemCategory.Scroll,
        "potion_holder" => item.Category == ItemCategory.Potion,
        "missile_holder" => item.Category == ItemCategory.MissileWeapon && !DartRules.IsDart(item.DefinitionId),
        "wand_holder" => item.Category == ItemCategory.Wand,
        "meat_holder" => item.DefinitionId is MysteryMeat or StewedMeat or ChargrilledMeat or FrozenCarpaccio,
        Pasty => item.DefinitionId is Pasty or PhantomMeat || item.DefinitionId.StartsWith("pasty__", StringComparison.Ordinal),
        _ => item.TypeIdentified && item.DefinitionId == id
    });

    private void GuideRows(Control host, Workbench bench, GuideRecipe[] recipes, MenuLayer? window)
    {
        const int width = 124;
        for (int i = 0; i < recipes.Length;)
        {
            var row = Row(host, 16);
            int start = i, used = 0;
            do { used += recipes[i++].Width; }
            while (i < recipes.Length && used + recipes[i].Width <= width);
            int gap = (width - used) / (i - start + 1), x = gap;
            for (int j = start; j < i; j++)
            {
                if (j > start) Divider(x - gap / 2, 0, 1, 16);
                GuideTile(row, bench, recipes[j], j, x, window);
                x += recipes[j].Width + gap;
            }
            if (i < recipes.Length) Divider(0, 16, width, 1);

            void Divider(int left, int y, int w, int h) => Put(row, new ColorRect
            {
                Color = new Color("222222"), MouseFilter = MouseFilterEnum.Ignore
            }, left, y, w, h);
        }
    }

    private void GuideTile(Control row, Workbench bench, GuideRecipe recipe, int index, int x, MenuLayer? window)
    {
        var picked = new int[3];
        var snap = bench.Snapshot;
        var groups = recipe.Inputs.GroupBy(id => id).ToArray();
        if (groups.Length == 1) x += 8;
        int slot = 0;
        foreach (var (number, group) in groups.Index())
        {
            bool found = true;
            foreach (string id in group)
            {
                // 台面占用的份数不再计入手册。当前配方的重复材料也要逐份预留。
                var item = snap.Hero.Backpack.FirstOrDefault(i => MatchesGuide(i, id)
                    && bench.Available(i) >= recipe.Units + picked.Count(p => p == i.ItemId));
                if (item == null) found = false;
                else picked[slot] = item.ItemId;
                slot++;
            }
            GuideIcon(row, snap, group.Key, x, group.Count() * recipe.Units, found, $"GuideInput{index}_{number}");
            x += 16;
        }
        bool enabled = picked.Take(slot).All(id => id != 0);
        void Fill()
        {
            if (!Current(bench) || !ReferenceEquals(snap, bench.Snapshot)) return;
            window?.Close();
            picked.CopyTo(bench.Slots, 0);
            bench.Result = null;
            DrawWorkbench(bench);
        }
        var arrow = Btn(row, "GuideRecipe" + index, "", x, 0, 14, 16, enabled ? Fill : null, "");
        var glyph = Art(arrow, "arrow", 1, 2, 12);
        if (enabled) glyph.Material = bench.ArrowTint;
        else glyph.Modulate = Colors.Black;
        if (recipe.Energy > 0)
            Text(row, recipe.Energy.ToString(), x, -1, 14, 8, 6, EnergyBlue, HorizontalAlignment.Left).Name = "GuideCost" + index;
        GuideIcon(row, snap, recipe.Product, x + 14, recipe.Quantity, enabled, "GuideProduct" + index);
    }

    private void GuideIcon(Control row, DungeonViewSnapshot snap, string id, int x, int quantity, bool present, string name)
    {
        if (id == "meat_holder") id = MysteryMeat;
        // 未鉴定时不通过图标、说明或提示暴露当前局的颜色、符文映射。
        string key = PotionRules.KnowledgeKey(ScrollRules.KnowledgeKey(id));
        var entry = snap.IdentificationCatalog.FirstOrDefault(e => e.DefinitionId == key);
        if (entry is { IsKnown: false }) id = entry.Category == ItemCategory.Potion ? "potion_holder" : "scroll_holder";
        var def = id.EndsWith("_holder", StringComparison.Ordinal) ? null : ItemCatalog.Get(id);
        var button = Btn(row, name, "", x, 0, 16, 16, def == null ? null : () => ShowProduct(def.NameZh, def, null), "");
        button.Modulate = Colors.White;
        if (def != null) button.TooltipText = def.NameZh;
        var icon = def == null ? Art(button, "items/" + id, 0, 0, 16)
            : InventoryIcon(button, entry?.SpriteRect ?? def.SpriteRect, 0, 0);
        if (!present) icon.Modulate = new Color(1, 1, 1, .3f);
        if (quantity > 1) Text(button, quantity.ToString(), 0, -1, 16, 8, 6, align: HorizontalAlignment.Left);
    }
}
