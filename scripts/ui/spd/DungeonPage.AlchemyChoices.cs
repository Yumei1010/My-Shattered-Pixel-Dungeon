// SPD 4.0.3 (0fbf411d), WndEnergizeItem, TrinketCatalyst.WndTrinket. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string EnergyKey = "windows.wndenergizeitem.";

    private void OpenTrinketChoice(Workbench bench, TrinketChoice choice)
    {
        var snap = bench.Snapshot;
        var layer = MenuLayer.Open(this, "TrinketChoice");
        layer.RequireChoice = true;
        const string key = "items.trinkets.trinketcatalyst.";
        var icon = ItemCatalog.Get(ItemDefinitionId.TrinketCatalyst).SpriteRect;
        var panel = RewardPanel(layer);
        var candidates = choice.Options.Select(id => ItemCatalog.Get(id)).ToArray();
        panel.BindTrinkets(new(SpdUiAtlas.GetItemSprite(icon), T(key + "window_title"), T(key + "window_text")),
            candidates.Select((def, index) => new RewardView.Option("Trinket" + index, def.NameZh, def.SpriteRect)).ToArray());
        panel.ChoiceRequested += index =>
        {
            if (!Current(bench) || !CanUseInventory(layer) || !ReferenceEquals(snap, bench.Snapshot) ||
                (uint)index >= (uint)candidates.Length) return;
            var def = candidates[index];
            var intent = HeroIntent.ChooseTrinket(snap.Hero.Alchemy.Sequence, choice.Catalyst, index);
            PreviewReward(snap, layer, def.NameZh, def.DescriptionZh, def.SpriteRect,
                () => SubmitAlchemy(bench, intent), "ConfirmTrinket", "BackToTrinkets");
        };
    }

    private void ShowProduct(string title, ItemDefinition? product, ItemSnapshot? result)
    {
        if (result != null && _latestSnapshot is { } snap)
        {
            ShowItemActions(snap, result, infoOnly: true);
            return;
        }
        var layer = MenuLayer.Open(this, "AlchemyOutput");
        var icon = product == null ? GD.Load<Texture2D>("res://resource/art/items/something.tres")
            : SpdUiAtlas.GetItemSprite(product.SpriteRect);
        RewardPanel(layer).BindOutput(new(icon, title, product?.DescriptionZh ?? title), T(GhostKey + "cancel"));
    }

    private static IEnumerable<(int Count, int Energy)> EnergyOptions(Workbench bench, ItemSnapshot item)
    {
        var def = ItemCatalog.Get(item.DefinitionId);
        int available = bench.Available(item);
        foreach (int count in new[] { 1, available }.Distinct())
            if (AlchemyEnergy.Value(def, available, count) is > 0 and var value)
                yield return (count, value);
    }

    private void OpenEnergyPicker(Workbench bench)
    {
        if (!Current(bench)) return;
        PickItem(bench.Snapshot, T(EnergyKey + "prompt"),
            item => item != null && bench.Snapshot.Hero.Backpack.Contains(item) && EnergyOptions(bench, item).Any(),
            item => ConfirmEnergy(bench, item!), available: bench.Available, itemPrefix: "EnergySource", preview: true);
    }

    private void ConfirmEnergy(Workbench bench, ItemSnapshot item)
    {
        var options = EnergyOptions(bench, item).ToArray();
        var layer = MenuLayer.Open(this, "EnergyConfirmation");
        int available = bench.Available(item);
        var title = ItemTitle(item) + (available == 1 ? "" : $" x{available}");
        bool trinket = item.Category == ItemCategory.Trinket;
        var description = trinket ? T(EnergyKey + "trinket_warn") : ItemMarkup(bench.Snapshot, item);
        var picker = _picker;
        var panel = RewardPanel(layer);
        var crystal = ItemCatalog.Get(ItemDefinitionId.EnergyCrystal).SpriteRect;
        panel.BindEnergy(new(SpdUiAtlas.GetItemSprite(item.SpriteRect), title, description), options.Select(option =>
        {
            string key = options.Length == 1 ? "energize" : option.Count == 1 ? "energize_1" : "energize_all";
            string caption = T(EnergyKey + key).Replace("%d", option.Energy.ToString());
            return new RewardView.Option($"Energize{item.ItemId}_{option.Count}", caption, crystal);
        }).ToArray());
        panel.ChoiceRequested += index =>
        {
            if (!Current(bench) || !CanUseInventory(layer) || picker == null || !ReferenceEquals(picker, _picker) ||
                (uint)index >= (uint)options.Length) return;
            layer.Close();
            FinishPicker(false);
            SubmitAlchemy(bench, HeroIntent.Energize(bench.Snapshot.Hero.Alchemy.Sequence, item.ItemId, options[index].Count, bench.Pot,
                reserved: item.Quantity - available));
        };
    }
}
