// SPD 4.0.3 (0fbf411d), AlchemyScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static readonly Color EnergyBlue = new("44ccff");

    private static ShaderMaterial ReadyArrow()
    {
        // 原版 tint 替换图标颜色，直接乘黄色会保留蓝灰底色的低亮度。
        var tint = new ShaderMaterial { Shader = GD.Load<Shader>("res://resource/shaders/noosa_color.gdshader") };
        tint.SetShaderParameter("color_mul", new Vector4(0, 0, 0, 1));
        tint.SetShaderParameter("color_add", new Vector4(1, 1, 0, 0));
        return tint;
    }

    private void DrawWorkbench(Workbench bench)
    {
        if (bench.Content is { } old)
        {
            bench.Frame.RemoveChild(old);
            old.QueueFree();
        }
        bench.Craft = null;
        var size = bench.Layer.Surface.Size;
        var root = bench.Content = Put(bench.Frame, new Control(), 0, 0, size.X, size.Y);
        int cx = (int)size.X / 2, cy = (int)size.Y / 2;
        bool split = _splitGuide && CanSplitGuide(size);
        bool paid = bench.Snapshot.Hero.Alchemy.Choice != null;
        int center = cx - (split ? 75 : 0);
        var exit = Btn(root, "CloseToolkit", "", size.X - 20, 0, 20, 20, bench.Layer.Close, "");
        Art(exit, "exit", 2, 2, 16);
        string heading = T(AlchKey + "title");
        int textWidth = (int)MenuWidgets.Font.GetStringSize(heading, fontSize: 9).X;
        Art(root, "alchemy", cx - textWidth / 2 - 10, 2, 16);
        Text(root, heading, cx - 51, 0, 120, 20, 9, SpdUiAtlas.TitleGold);
        Text(root, T(AlchKey + "text"), center - 75, cy - 62, 150, 10, 6);
        Box(root, "toast", center - 69, cy - 50, 36, 96);

        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            var item = bench.At(i);
            bool whole = item != null && (item.Category == ItemCategory.MissileWeapon || item.DefinitionId == ItemDefinitionId.LiquidMetal);
            if (!whole && item != null) item = item with { Quantity = 1 };
            var input = Put(root, new Button { Name = "Ingredient" + i, FocusMode = FocusModeEnum.None },
                center - 65, cy - 46 + i * 30, 28, 28);
            Skin(input, "red_button");
            if (paid) input.Disabled = true;
            else BindHold(input, () => SelectMaterial(bench, slot),
                () => ShowItemActions(bench.Snapshot, item, infoOnly: true), () => item != null, bench.Layer);
            if (item == null) Art(input, "items/something", 6, 6, 16);
            else InventoryIcon(input, item.SpriteRect, 6, 6);
            input.TooltipText = item != null ? ItemTitle(item) : T(AlchKey + "select");
            if (item is { Quantity: > 1 })
                Text(input, item.Quantity.ToString(), 1, 0, 26, 9, 7, align: HorizontalAlignment.Left);
        }
        var clear = Btn(root, "ClearIngredients", "", center - 67, cy + 47, 16, 16,
            bench.Slots.Any(id => id != 0) ? () => ResetIngredients(bench) : null, "");
        Art(clear, "close", 2, 2, 12);
        clear.TooltipText = T(AlchKey + "cancel");
        var repeat = Btn(root, "RepeatIngredients", "", center - 51, cy + 47, 16, 16,
            RepeatIds(bench) != null ? () => RepeatRecipe(bench) : null, "");
        Art(repeat, "repeat", 2, 2, 12);
        repeat.TooltipText = T(AlchKey + "repeat");

        int bottom = (int)size.Y;
        int footer = bottom >= 224 ? cx : center + 32;
        var guide = Btn(root, "AlchemyGuide", "", footer - 19, bottom - 40, 38, 18, () => ToggleGuide(bench), "toast_tr");
        Art(guide, "items/alch_page", 2, 2, 13);
        Text(guide, T(AlchKey + "guide"), 14, 0, 22, 18, 7);
        string count = T(AlchKey + "energy") + bench.Snapshot.Hero.AlchemyEnergy;
        if (bench.Kit != null) count += "+" + bench.Kit.CurCharges;
        int w = (int)MenuWidgets.Font.GetStringSize(count, fontSize: 8).X + 2;
        int left = footer - w / 2;
        Art(root, "items/energy", left - 16, bottom - 19, 16);
        Text(root, count, left, bottom - 19, w, 16, 8, EnergyBlue).Name = "AlchemyEnergy";
        var energy = Btn(root, "EnergizeItem", "", left + w, bottom - 19, 16, 16, () => OpenEnergyPicker(bench), "");
        Art(energy, "plus", 1, 1, 14);
        energy.TooltipText = T(AlchKey + "energize");

        if (split) GuidePanel(bench, root, cx + 16, Math.Max(17, cy - 99), Math.Min(199, bottom - 18));
        var ids = bench.Slots.Where(id => id != 0).ToArray();
        if (paid)
            RenderOffers(bench, root, center, cy, ids, [AlchemyRecipes.Catalyst]);
        else if (ids.Length == 0)
            RenderOffers(bench, root, center, cy, [], []);
        else PreviewRecipes(bench, root, center, cy, ids);
    }

    // 一次查询仅能更新发起它的那组材料。更换、清空、关闭及续局都将废弃旧结果。
    private async void PreviewRecipes(Workbench bench, Control content, int cx, int cy, int[] ids)
    {
        if (_activeRunId is not { } run) return;
        var logger = GameEntryPoint.Architecture.Logger<DungeonPage>();
        var snap = bench.Snapshot;
        AlchemyPreview? result = null;
        try
        {
            var query = new GetAlchemyRecipesQuery(run, ids[0], ids.ElementAtOrDefault(1), ids.ElementAtOrDefault(2));
            result = await GameEntryPoint.Architecture.Requests.SendAsync(query).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to preview alchemy recipes.");
        }
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(bench.Session) || !ReferenceEquals(content, bench.Content) ||
                !ReferenceEquals(snap, bench.Snapshot) || !Current(bench)) return;
            if (result?.Sequence != snap.Hero.Alchemy.Sequence)
                Text(content, MenuWidgets.Local("无法获取配方", "無法取得配方", "Recipes unavailable"), cx - 40, cy - 10, 92, 20, 7);
            else RenderOffers(bench, content, cx, cy, ids, result.Recipes);
        }).CallDeferred();
    }

    private void RenderOffers(Workbench bench, Control root, int cx, int cy, int[] ids, IReadOnlyList<RecipeOffer> offers)
    {
        bool paid = bench.Snapshot.Hero.Alchemy.Choice != null;
        int enabled = offers.Count(o => o.Energy <= bench.Energy);
        int rows = Math.Max(offers.Count, 1);
        for (int i = 0; i < rows; i++)
        {
            int y = cy - 2 + (2 * i - rows + 1) * 18;
            var offer = offers.ElementAtOrDefault(i);
            bool enough = !paid && offer != null && offer.Energy <= bench.Energy;
            var result = bench.Result;
            var product = offer?.Product == null ? null : ItemCatalog.Get(offer.Product);
            string title = offer?.Recipe switch
            {
                "upgrade_trinket" => $"{product!.NameZh} +{OwnedItem(bench.Snapshot.Hero, ids[0])!.Level + 1}",
                "trinket_catalyst" => T("items.trinkets.trinketcatalyst.window_title"),
                "seed_to_potion" => "药剂",
                "scroll_to_stone" when product == null => "未知符石",
                "scroll_to_exotic" when product == null => "未知秘卷",
                "potion_to_exotic" when product == null => "未知合剂",
                _ => product?.NameZh ?? result?.DisplayNameZh ?? ""
            };
            void Craft()
            {
                if (offer == null || !enough || !ReferenceEquals(bench.Content, root) || _picker != null) return;
                SubmitAlchemy(bench, HeroIntent.Brew(bench.Snapshot.Hero.Alchemy.Sequence, offer.Recipe,
                    ids[0], ids.ElementAtOrDefault(1), ids.ElementAtOrDefault(2), bench.Pot), offer);
            }
            if (i == 0 && enabled == 1 && enough) bench.Craft = Craft;
            var arrow = Btn(root, "Brew_" + (offer?.Recipe ?? "empty"), "", cx - 15, y - 9, 30, 18, enough ? Craft : null, "red_button");
            var glyph = Art(arrow, "arrow", 7, 1, 16);
            if (paid) arrow.Modulate = Colors.White;
            if (enough || paid) glyph.Material = bench.ArrowTint;
            else glyph.Modulate = Colors.Black;
            arrow.TooltipText = title;
            if (offer is { Energy: > 0 })
                Text(root, T(AlchKey + "energy") + offer.Energy, cx - 30, y - 15, 60, 8, 6, enough || paid ? EnergyBlue : Colors.Red);
            var output = Btn(root, "Output" + i, "", cx + 37, y - 14, 28, 28, offer == null && result == null ? null :
                () => ShowProduct(title, product, result), "toast");
            output.TooltipText = title;
            if (result != null) InventoryIcon(output, result.SpriteRect, 6, 6);
            else if (product != null) InventoryIcon(output, product.SpriteRect, 6, 6);
            else if (offer != null) Art(output, offer.Recipe == "trinket_catalyst" ? "items/trinket_holder" : "items/something", 6, 6, 16);
            int count = offer?.Quantity ?? result?.Quantity ?? 1;
            if (count != 1) Text(output, count == 0 ? "?" : count.ToString(), 2, 0, 22, 10, 7, align: HorizontalAlignment.Left);
        }
    }
}
