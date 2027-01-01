// SPD 4.0.3 (0fbf411d), InventoryStone, StoneOfIntuition.WndGuess, StoneOfAugmentation.WndAugment.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham. GPL-3.0-or-later.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void OpenStonePicker(ItemSnapshot stone)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        if (snapshot.Hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune))
        {
            AppendLocalHint(MenuWidgets.Local("驱魔期间无法使用符石。", "驅魔期間無法使用符石。", "You cannot use runestones while magic immune."));
            return;
        }

        string prompt = T(MenuLibrary.CatalogItemKey(stone.DefinitionId) + ".inv_title");
        PickItem(snapshot, prompt, item => item != null && RunestoneRules.Selectable(stone.DefinitionId,
            ItemCatalog.Get(item.DefinitionId), item.CanDetectMagic, item.TypeIdentified), item =>
        {
            if (item == null) return;
            if (stone.DefinitionId == StoneOfIntuition) OpenStoneGuess(snapshot, stone, item);
            else if (stone.DefinitionId == StoneOfAugmentation) OpenAugment(snapshot, stone, item);
            else DispatchHeroIntent(HeroIntent.UseItem(stone.ItemId, item.ItemId));
        }, mainBag: true);
    }

    private void OpenStoneGuess(DungeonViewSnapshot snapshot, ItemSnapshot stone, ItemSnapshot target)
    {
        var known = snapshot.IdentificationCatalog.Where(i => i.IsKnown).Select(i => i.DefinitionId).ToHashSet();
        var guesses = RunestoneRules.Guesses(ItemCatalog.Get(target.DefinitionId), known.Contains).ToArray();
        if (guesses.Length == 0) return;
        var group = target.Category switch { ItemCategory.Ring => "rings", ItemCategory.Scroll => "scrolls", _ => "potions" };
        var layer = MenuLayer.Open(this, "StoneOption");
        var session = ViewSessionToken;
        var panel = InventoryDialog<StoneGuessView>(layer, "stone_guess");
        var names = Table("items");
        panel.Bind(target.SpriteRect, TitleCase(ItemTitle(target, includeLevel: false)),
            T("items.stones.stoneofintuition$wndguess.text"),
            guesses.Select(id => new StoneGuessView.Candidate(id,
                TitleCase(names.GetValueOrDefault(MenuLibrary.CatalogItemKey(id) + ".name", ItemCatalog.Get(id).NameZh)),
                "item_icons/" + MenuLibrary.TypeIcon(group, id))).ToArray());

        bool Current() => session == ViewSessionToken && HasActiveViewSession && !HasPendingIntentRequest &&
            ReferenceEquals(snapshot, _latestSnapshot);
        panel.GuessRequested += index =>
        {
            if ((uint)index >= (uint)guesses.Length || !Current() || !CanUseInventory(layer)) return;
            layer.Close();
            if (Current()) DispatchHeroIntent(HeroIntent.GuessType(stone.ItemId, target.ItemId, guesses[index]));
        };
    }

    private void OpenAugment(DungeonViewSnapshot snapshot, ItemSnapshot stone, ItemSnapshot target)
    {
        const string key = "items.stones.stoneofaugmentation$wndaugment.";
        var message = T(key + "choice");
        if (target.Augment != EquipmentAugment.None) message += "\n\n" + T(key + "already");
        var options = new List<ItemOption>();
        foreach (var aug in Enum.GetValues<EquipmentAugment>().OrderBy(a => a == EquipmentAugment.None))
        {
            if (target.Augment == aug || !EquipmentRules.ValidAugment(ItemCatalog.Get(target.DefinitionId), aug)) continue;
            options.Add(new($"Augment{aug}", T(key + aug.ToString().ToLowerInvariant()),
                () => DispatchHeroIntent(HeroIntent.AugmentEquipment(stone.ItemId, target.ItemId, aug))));
        }
        // WndAugment 的返回和取消都只退一层，继续选装备，不消耗符石。
        void Reselect() => OpenStonePicker(stone);
        options.Add(new("CancelAugment", T(key + "cancel"), Reselect));
        var title = TitleCase(ItemTitle(target)) + (target.Quantity > 1 ? $" x{target.Quantity}" : "");
        ShowItemOptions(snapshot, "StoneOption", title, target.SpriteRect, message, options, Reselect, bodyWidth: 120);
    }
}
