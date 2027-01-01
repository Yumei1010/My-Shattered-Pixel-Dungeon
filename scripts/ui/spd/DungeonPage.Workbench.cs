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

    private void DrawWorkbench(Workbench bench)
    {
        bench.Craft = null;
        var size = bench.Layer.Surface.Size;
        var root = bench.Frame.Rebuild(size);
        int cx = (int)size.X / 2, cy = (int)size.Y / 2, bottom = (int)size.Y;
        bool split = _splitGuide && CanSplitGuide(size);
        bool paid = bench.Snapshot.Hero.Alchemy.Choice != null;
        int center = cx - (split ? 75 : 0);
        bool Active() => Current(bench) && ReferenceEquals(root, bench.Content) && CanUseModal(bench.Layer);
        root.DismissRequested += () => { if (Active()) bench.Layer.Close(); };
        root.ClearRequested += () => { if (Active()) ResetIngredients(bench); };
        root.RepeatRequested += () => { if (Active()) RepeatRecipe(bench); };
        root.GuideRequested += () => { if (Active()) ToggleGuide(bench); };
        root.EnergyRequested += () => { if (Active()) OpenEnergyPicker(bench); };
        string count = T(AlchKey + "energy") + bench.Snapshot.Hero.AlchemyEnergy;
        if (bench.Kit != null) count += "+" + bench.Kit.CurCharges;
        root.Bind(center, bench.Slots.Any(id => id != 0), RepeatIds(bench) != null, count);
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            var item = bench.At(i);
            bool whole = item != null && (item.Category == ItemCategory.MissileWeapon || item.DefinitionId == ItemDefinitionId.LiquidMetal);
            if (!whole && item != null) item = item with { Quantity = 1 };
            var input = root.Ingredient(i, center, cy, item, item != null ? ItemTitle(item) : T(AlchKey + "select"));
            if (paid) input.Disabled = true;
            else BindHold(input, () => SelectMaterial(bench, slot),
                () => ShowItemActions(bench.Snapshot, item, infoOnly: true), () => item != null, bench.Layer);
        }
        if (split) GuidePanel(bench, root, cx + 16, Math.Max(17, cy - 99), Math.Min(199, bottom - 18));
        var ids = bench.Slots.Where(id => id != 0).ToArray();
        if (paid)
            RenderOffers(bench, root, center, cy, ids, [AlchemyRecipes.Catalyst]);
        else if (ids.Length == 0)
            RenderOffers(bench, root, center, cy, [], []);
        else PreviewRecipes(bench, root, center, cy, ids);
    }

    // 一次查询仅能更新发起它的那组材料。更换、清空、关闭及续局都将废弃旧结果。
    private async void PreviewRecipes(Workbench bench, WorkbenchView content, int cx, int cy, int[] ids)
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

    private void RenderOffers(Workbench bench, WorkbenchView root, int cx, int cy, int[] ids, IReadOnlyList<RecipeOffer> offers)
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
            root.Offer(i, cx, y, offer, result, product, title, paid, enough ? Craft : null,
                () => ShowProduct(title, product, result), bench.ArrowTint);
        }
    }
}
